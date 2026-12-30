namespace Hourmark.Domain;

public static class ServiceCalculator
{
    private const int MinDaysForUse = 28;
    private const int DueSoonDays = 30;

    public static ServiceForecast Calculate(
        ServicePlan plan,
        IReadOnlyCollection<Reading> readings,
        IReadOnlyCollection<ServiceDone> servicesDone,
        DateOnly today)
    {
        Reading? first = readings.MinBy(reading => reading.Date);
        Reading? latest = readings.MaxBy(reading => reading.Date);
        ServiceDone? lastDone = servicesDone.MaxBy(done => (done.Date, done.Hours));

        // A service that was never done counts from the first reading.
        DateOnly? startDate = lastDone?.Date ?? first?.Date;
        decimal? startHours = lastDone?.Hours ?? first?.Hours;

        decimal? hoursLeft = startHours + plan.IntervalHours - latest?.Hours;
        decimal? usePerDay = CalculateUsePerDay(readings);

        DateOnly? dueByHours = FindDateWhenHoursRunOut(latest, hoursLeft, usePerDay);
        DateOnly? dueByMonths = plan.IntervalMonths is int months ? startDate?.AddMonths(months) : null;

        // A comparison with null is false, so a missing date never wins.
        bool monthsComeFirst = dueByHours is null || dueByMonths < dueByHours;
        DateOnly? dueDate = monthsComeFirst ? dueByMonths : dueByHours;

        if (dueDate is null)
        {
            return new ServiceForecast(ServiceStatus.Unknown, null, null, hoursLeft, usePerDay);
        }

        ServiceStatus status =
            hoursLeft < 0 || dueDate < today ? ServiceStatus.Overdue
            : dueDate <= today.AddDays(DueSoonDays) ? ServiceStatus.DueSoon
            : ServiceStatus.Later;

        return new ServiceForecast(
            status, dueDate, monthsComeFirst ? DueReason.Months : DueReason.Hours, hoursLeft, usePerDay);
    }

    private static decimal? CalculateUsePerDay(IReadOnlyCollection<Reading> readings)
    {
        Reading? latest = readings.MaxBy(reading => reading.Date);
        if (latest is null)
        {
            return null;
        }

        Reading? start = readings
            .Where(reading => reading.Date <= latest.Date.AddDays(-MinDaysForUse))
            .MaxBy(reading => reading.Date)
            ?? readings.MinBy(reading => reading.Date);

        if (start is null || start.Date == latest.Date)
        {
            return null;
        }

        return (latest.Hours - start.Hours) / (latest.Date.DayNumber - start.Date.DayNumber);
    }

    private static DateOnly? FindDateWhenHoursRunOut(Reading? latest, decimal? hoursLeft, decimal? usePerDay)
    {
        if (latest is null || hoursLeft is null)
        {
            return null;
        }

        if (usePerDay > 0)
        {
            // Rounded down: a day too early is better than a day too late.
            // Round first, because 1 h left at 4 h in 28 days gives 6.999... days and not 7.
            decimal daysLeft = Math.Floor(Math.Round(hoursLeft.Value / usePerDay.Value, 6));
            decimal dayNumber = latest.Date.DayNumber + daysLeft;

            // Very low use can give a year that DateOnly cannot hold.
            if (dayNumber >= 0 && dayNumber <= DateOnly.MaxValue.DayNumber)
            {
                return DateOnly.FromDayNumber((int)dayNumber);
            }
        }

        // Without a use figure there is no forecast, but hours that already ran out are a fact.
        return hoursLeft <= 0 ? latest.Date : null;
    }
}
