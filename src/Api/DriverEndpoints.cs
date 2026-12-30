using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

/// <summary>
/// An owner lets drivers in with a link and not by typing an email. The app does not check that an email is real,
/// so anyone could have registered the driver's address and been let in.
/// </summary>
public static class DriverEndpoints
{
    private const int InviteDays = 7;

    public static void MapDrivers(this RouteGroupBuilder api)
    {
        RouteGroupBuilder drivers = api.MapGroup("/drivers").WithTags("Drivers");
        drivers.MapGet("/", ListDrivers);
        drivers.MapDelete("/{driverId}", RemoveDriver);
        drivers.MapPost("/invites", CreateInvite);
        drivers.MapPost("/join", Join);
    }

    private static async Task<Ok<List<DriverResponse>>> ListDrivers(
        ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        string ownerId = user.GetUserId();
        return TypedResults.Ok(await db.Drivers
            .Where(driver => driver.OwnerId == ownerId)
            .Join(db.Users, driver => driver.DriverId, account => account.Id, (_, account) => account)
            .OrderBy(account => account.Email)
            .Select(account => new DriverResponse(account.Id, account.Email!))
            .ToListAsync(cancellationToken));
    }

    private static async Task<Results<NoContent, NotFound>> RemoveDriver(
        string driverId, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        string ownerId = user.GetUserId();
        int deleted = await db.Drivers
            .Where(driver => driver.OwnerId == ownerId && driver.DriverId == driverId)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Ok<InviteResponse>> CreateInvite(
        ClaimsPrincipal user, HourmarkDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        string ownerId = user.GetUserId();
        DateTimeOffset now = time.GetUtcNow();
        await db.DriverInvites
            .Where(invite => invite.OwnerId == ownerId && invite.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        string token = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        db.DriverInvites.Add(new DriverInvite
        {
            TokenHash = Hash(token),
            OwnerId = ownerId,
            ExpiresAt = now.AddDays(InviteDays),
        });
        await db.SaveChangesAsync(cancellationToken);

        return TypedResults.Ok(new InviteResponse(token));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Join(
        JoinRequest request, ClaimsPrincipal user, HourmarkDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        string driverId = user.GetUserId();
        byte[] hash = Hash(request.Token);
        DateTimeOffset now = time.GetUtcNow();
        DriverInvite? invite = await db.DriverInvites
            .SingleOrDefaultAsync(saved => saved.TokenHash == hash && saved.ExpiresAt > now, cancellationToken);
        if (invite is null)
        {
            return Refuse("This link has been used or is too old. Ask for a new one.");
        }

        if (invite.OwnerId == driverId)
        {
            return Refuse("This is your own link. Send it to the driver.");
        }

        // Saved together: the link is used up and the driver is let in, or neither.
        db.DriverInvites.Remove(invite);
        if (!await db.Drivers.AnyAsync(
            driver => driver.OwnerId == invite.OwnerId && driver.DriverId == driverId, cancellationToken))
        {
            db.Drivers.Add(new Driver { OwnerId = invite.OwnerId, DriverId = driverId });
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Somebody else used the link after the check above.
            return Refuse("This link has been used or is too old. Ask for a new one.");
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateKey())
        {
            // Another link from the same owner let this driver in at the same moment.
        }

        return TypedResults.NoContent();
    }

    private static byte[] Hash(string token) => SHA256.HashData(Encoding.UTF8.GetBytes(token));

    private static ProblemHttpResult Refuse(string error) =>
        TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest);
}
