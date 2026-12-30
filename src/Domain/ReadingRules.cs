using System.Globalization;

namespace Hourmark.Domain;

public static class ReadingRules
{
    /// <summary>Returns why the reading is refused, or null when it is accepted.</summary>
    public static string? FindError(Reading newReading, IReadOnlyCollection<Reading> savedReadings, DateOnly today)
    {
        if (newReading.Date > today)
        {
            return "The date cannot be in the future.";
        }

        if (newReading.Hours < 0)
        {
            return "The reading cannot be negative.";
        }

        if (savedReadings.Any(reading => reading.Date == newReading.Date))
        {
            return $"There is already a reading from {Format(newReading.Date)}.";
        }

        Reading? before = savedReadings.Where(reading => reading.Date < newReading.Date).MaxBy(reading => (reading.Date, reading.Hours));
        Reading? after = savedReadings.Where(reading => reading.Date > newReading.Date).MinBy(reading => (reading.Date, reading.Hours));

        if (newReading.Hours < before?.Hours)
        {
            return $"The reading cannot be lower than {Format(before)}.";
        }

        if (newReading.Hours > after?.Hours)
        {
            return $"The reading cannot be higher than {Format(after)}.";
        }

        return null;
    }

    private static string Format(Reading reading) =>
        string.Create(CultureInfo.InvariantCulture, $"{reading.Hours:0.##} h from {Format(reading.Date)}");

    private static string Format(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
