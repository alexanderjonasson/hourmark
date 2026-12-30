using Hourmark.Api.Data;
using Hourmark.Domain;
using Microsoft.EntityFrameworkCore;

namespace Hourmark.Api;

/// <summary>Checks hours typed by the user, from a reading or from a service that was done.</summary>
public static class MeterChecks
{
    // The server runs in UTC, but the users are in Sweden. Without this, today's reading is refused just after midnight.
    private static readonly TimeZoneInfo SwedishTime = TimeZoneInfo.FindSystemTimeZoneById("Europe/Stockholm");

    public static DateOnly SwedishToday(this TimeProvider time) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(time.GetUtcNow(), SwedishTime).DateTime);

    public static Task<string?> FindReadingErrorAsync(
        this HourmarkDbContext db, int machineId, Reading typed, DateOnly today, CancellationToken cancellationToken) =>
        FindErrorAsync(db, db.Readings, machineId, typed, today, cancellationToken);

    // A service may be done on a day that already has a reading, so that day is not compared.
    public static Task<string?> FindServiceErrorAsync(
        this HourmarkDbContext db, int machineId, Reading typed, DateOnly today, CancellationToken cancellationToken) =>
        FindErrorAsync(
            db, db.Readings.Where(reading => reading.Date != typed.Date), machineId, typed, today, cancellationToken);

    private static async Task<string?> FindErrorAsync(
        HourmarkDbContext db,
        IQueryable<MachineReading> readings,
        int machineId,
        Reading typed,
        DateOnly today,
        CancellationToken cancellationToken)
    {
        // The database would round more decimals without telling the user.
        if (decimal.Round(typed.Hours, 2) != typed.Hours)
        {
            return "The reading can have at most two decimals.";
        }

        List<Reading> known = await readings
            .Where(reading => reading.MachineId == machineId)
            .Select(reading => new Reading(reading.Date, reading.Hours))
            .ToListAsync(cancellationToken);
        // Services count too. Otherwise a service typed as 12,000 h instead of 1,200 h hides the next one for years.
        known.AddRange(await db.Plans
            .Where(plan => plan.MachineId == machineId)
            .SelectMany(plan => plan.Done)
            .Where(done => done.Date != typed.Date)
            .Select(done => new Reading(done.Date, done.Hours))
            .ToListAsync(cancellationToken));

        return ReadingRules.FindError(typed, known, today);
    }
}
