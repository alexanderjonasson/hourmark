using System.Security.Claims;
using Hourmark.Api.Data;
using Hourmark.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

public static class ReadingEndpoints
{
    public static void MapReadings(this RouteGroupBuilder api)
    {
        RouteGroupBuilder readings = api.MapGroup("/machines/{machineId:int}/readings").WithTags("Readings");
        readings.MapGet("/", ListReadings);
        readings.MapPost("/", AddReading);
        readings.MapDelete("/latest", DeleteLatestReading);
    }

    private static async Task<Results<Ok<List<ReadingResponse>>, NotFound>> ListReadings(
        int machineId, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        if (!await SeesMachine(machineId, user, db, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        return TypedResults.Ok(await db.Readings
            .Where(reading => reading.MachineId == machineId)
            .OrderByDescending(reading => reading.Date)
            .Select(reading => new ReadingResponse(reading.Date, reading.Hours))
            .ToListAsync(cancellationToken));
    }

    private static async Task<Results<Created<ReadingResponse>, NotFound, ProblemHttpResult>> AddReading(
        int machineId,
        AddReadingRequest request,
        ClaimsPrincipal user,
        HourmarkDbContext db,
        TimeProvider time,
        CancellationToken cancellationToken)
    {
        if (!await SeesMachine(machineId, user, db, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        // shortcut: two readings with different dates saved in the same instant are not compared with each other,
        // use a serializable transaction when one machine has several people entering readings
        string? error = await db.FindReadingErrorAsync(
            machineId, new Reading(request.Date, request.Hours), time.SwedishToday(), cancellationToken);
        if (error is not null)
        {
            return Refuse(error);
        }

        db.Readings.Add(new MachineReading
        {
            MachineId = machineId,
            Date = request.Date,
            Hours = request.Hours,
            EnteredById = user.GetUserId(),
        });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicateKey())
        {
            // A double click: the same date was saved after the check above.
            return Refuse($"There is already a reading from {request.Date:yyyy-MM-dd}.");
        }

        return TypedResults.Created(
            $"/api/machines/{machineId}/readings", new ReadingResponse(request.Date, request.Hours));
    }

    private static async Task<Results<NoContent, NotFound, ProblemHttpResult>> DeleteLatestReading(
        int machineId, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        string userId = user.GetUserId();
        var latest = await db.MachinesVisibleTo(user)
            .Where(machine => machine.Id == machineId)
            .SelectMany(machine => machine.Readings, (machine, reading) => new
            {
                reading.Date,
                MayDelete = machine.OwnerId == userId || reading.EnteredById == userId,
            })
            .OrderByDescending(reading => reading.Date)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is null)
        {
            return TypedResults.NotFound();
        }

        // Otherwise a driver could remove the whole history, one reading at a time.
        if (!latest.MayDelete)
        {
            return Refuse("Somebody else entered this reading. Ask the owner to remove it.");
        }

        await db.Readings
            .Where(reading => reading.MachineId == machineId && reading.Date == latest.Date)
            .ExecuteDeleteAsync(cancellationToken);

        return TypedResults.NoContent();
    }

    // A machine the user neither owns nor drives is treated as one that does not exist.
    private static Task<bool> SeesMachine(
        int id, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken) =>
        db.MachinesVisibleTo(user).AnyAsync(machine => machine.Id == id, cancellationToken);

    private static ProblemHttpResult Refuse(string error) =>
        TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest);
}
