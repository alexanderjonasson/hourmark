using System.Security.Claims;
using Hourmark.Api.Data;
using Hourmark.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

public static class ReadingEndpoints
{
    // The server runs in UTC, but the users are in Sweden. Without this, today's reading is refused just after midnight.
    private static readonly TimeZoneInfo SwedishTime = TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm");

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
        if (!await OwnsMachine(machineId, user, db, cancellationToken))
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
        if (!await OwnsMachine(machineId, user, db, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        // The database would round more decimals without telling the user.
        if (decimal.Round(request.Hours, 2) != request.Hours)
        {
            return Refuse("The reading can have at most two decimals.");
        }

        List<Reading> savedReadings = await db.Readings
            .Where(reading => reading.MachineId == machineId)
            .Select(reading => new Reading(reading.Date, reading.Hours))
            .ToListAsync(cancellationToken);
        DateOnly today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), SwedishTime).DateTime);

        // shortcut: two readings with different dates saved in the same instant are not compared with each other,
        // use a serializable transaction when one machine has several people entering readings
        string? error = ReadingRules.FindError(new Reading(request.Date, request.Hours), savedReadings, today);
        if (error is not null)
        {
            return Refuse(error);
        }

        db.Readings.Add(new MachineReading { MachineId = machineId, Date = request.Date, Hours = request.Hours });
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

    private static async Task<Results<NoContent, NotFound>> DeleteLatestReading(
        int machineId, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken)
    {
        if (!await OwnsMachine(machineId, user, db, cancellationToken))
        {
            return TypedResults.NotFound();
        }

        int deleted = await db.Readings
            .Where(reading => reading.MachineId == machineId)
            .OrderByDescending(reading => reading.Date)
            .Take(1)
            .ExecuteDeleteAsync(cancellationToken);

        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    // Someone else's machine is treated as one that does not exist.
    private static Task<bool> OwnsMachine(
        int id, ClaimsPrincipal user, HourmarkDbContext db, CancellationToken cancellationToken) =>
        db.Machines.OwnedBy(user).AnyAsync(machine => machine.Id == id, cancellationToken);

    private static ProblemHttpResult Refuse(string error) =>
        TypedResults.Problem(error, statusCode: StatusCodes.Status400BadRequest);
}
