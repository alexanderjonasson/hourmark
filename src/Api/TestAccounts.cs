using System.Security.Claims;
using Hourmark.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

/// <summary>
/// The test buttons on the start page. Every click makes an owner, a driver and machines that only this visitor sees,
/// and signs the visitor in as one of the two.
/// </summary>
public static class TestAccounts
{
    private const int Days = 1;

    public static void MapTestAccounts(this RouteGroupBuilder api)
    {
        RouteGroupBuilder account = api.MapGroup("/account").WithTags("Account");
        account.MapGet("/", GetAccount);
        account.MapPost("/test", Start).AllowAnonymous().RequireRateLimiting(AccountEndpoints.RateLimit);
    }

    private static async Task<Ok<AccountResponse>> GetAccount(
        ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        string userId = user.GetUserId();
        return TypedResults.Ok(new AccountResponse(
            await db.TestAccounts.AnyAsync(account => account.UserId == userId, cancellationToken)));
    }

    // The role comes as JSON and not in the address: another site can send a plain form here, but not JSON,
    // so it cannot swap the account that somebody is signed in to.
    private static async Task<Results<NoContent, ProblemHttpResult>> Start(
        StartTestRequest request,
        HourmarkDbContext db,
        UserManager<IdentityUser> users,
        SignInManager<IdentityUser> signIn,
        IConfiguration configuration,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        DateTimeOffset now = time.GetUtcNow();
        // Here and not on a timer, because the free server sleeps when nobody visits.
        await db.DeleteExpiredAsync(now, cancellationToken);
        if (await db.TestAccounts.CountAsync(cancellationToken) >= configuration.GetValue("MaxTestAccounts", 1000))
        {
            return TypedResults.Problem(
                "Too many people are testing right now. The demo still works.",
                statusCode: StatusCodes.Status503ServiceUnavailable);
        }

        string copy = Guid.NewGuid().ToString("N")[..12];
        IdentityUser owner = NewUser(users, $"test-owner-{copy}@example.com");
        IdentityUser driver = NewUser(users, $"test-driver-{copy}@example.com");
        // Saved together, so there is never half a copy.
        db.Users.AddRange(owner, driver);
        db.TestAccounts.AddRange(
            new TestAccount { UserId = owner.Id, ExpiresAt = now.AddDays(Days) },
            new TestAccount { UserId = driver.Id, ExpiresAt = now.AddDays(Days) });
        db.Drivers.Add(new Driver { OwnerId = owner.Id, DriverId = driver.Id });
        db.Machines.AddRange(Demo.CopyMachines(owner.Id, driver.Id, time.SwedishToday()));
        await db.SaveChangesAsync(cancellationToken);

        await signIn.SignInAsync(request.Role == TestRole.Owner ? owner : driver, isPersistent: true);
        return TypedResults.NoContent();
    }

    // Without a password nobody can sign in to it later, only the browser that got the cookie.
    private static IdentityUser NewUser(UserManager<IdentityUser> users, string email) => new()
    {
        UserName = email,
        NormalizedUserName = users.NormalizeName(email),
        Email = email,
        NormalizedEmail = users.NormalizeEmail(email),
    };

    private static async Task DeleteExpiredAsync(
        this HourmarkDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        IQueryable<string> expired = db.TestAccounts
            .Where(account => account.ExpiresAt <= now)
            .Select(account => account.UserId);

        // A visitor can have accepted a real owner's link. The hours on that owner's machines are kept.
        await db.Readings
            .Where(reading => expired.Contains(reading.EnteredById!))
            .ExecuteUpdateAsync(set => set.SetProperty(reading => reading.EnteredById, (string?)null), cancellationToken);
        await db.Drivers.Where(driver => expired.Contains(driver.DriverId)).ExecuteDeleteAsync(cancellationToken);
        // The database deletes the machines and everything else that belongs to the account.
        await db.Users.Where(user => expired.Contains(user.Id)).ExecuteDeleteAsync(cancellationToken);
    }
}
