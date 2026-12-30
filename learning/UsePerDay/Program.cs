using System.Diagnostics;
using System.Globalization;

// Swedish Windows reads and writes "5,2". The file format uses "5.2" on every computer.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

CheckExamples();

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: UsePerDay <file with one 'yyyy-MM-dd hours' per line>");
    return 1;
}

string[] lines = await File.ReadAllLinesAsync(args[0]);

List<Reading> readings = lines
    .Where(line => !string.IsNullOrWhiteSpace(line))
    .Select(ParseReading)
    .ToList();

decimal? usePerDay = CalculateUsePerDay(readings);

Console.WriteLine(usePerDay is null
    ? "Use per day: unknown (needs readings from two different days)"
    : $"Use per day: {usePerDay:0.##} h");

return 0;

static Reading ParseReading(string line)
{
    string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    if (parts.Length != 2
        || !DateOnly.TryParseExact(parts[0], "yyyy-MM-dd", out DateOnly date)
        || !decimal.TryParse(parts[1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal hours))
    {
        throw new FormatException($"Expected 'yyyy-MM-dd hours' but got '{line}'.");
    }

    return new Reading(date, hours);
}

// shortcut: compares the oldest and latest reading, the 28-day rule comes with the domain class in step 1
static decimal? CalculateUsePerDay(List<Reading> readings)
{
    Reading? oldest = readings.MinBy(reading => reading.Date);
    Reading? latest = readings.MaxBy(reading => reading.Date);

    if (oldest is null || latest is null || oldest.Date == latest.Date)
    {
        return null;
    }

    int days = latest.Date.DayNumber - oldest.Date.DayNumber;
    return (latest.Hours - oldest.Hours) / days;
}

// Runs in Debug builds only. Real tests with xUnit come in step 1.
static void CheckExamples()
{
    Reading first = new(new DateOnly(2026, 12, 1), 1060);
    Reading last = new(new DateOnly(2026, 12, 29), 1200);

    Debug.Assert(CalculateUsePerDay([last, first]) == 5);
    Debug.Assert(CalculateUsePerDay([first]) is null);
    Debug.Assert(CalculateUsePerDay([]) is null);
}

record Reading(DateOnly Date, decimal Hours);
