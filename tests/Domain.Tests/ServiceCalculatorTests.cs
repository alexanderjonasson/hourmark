namespace Hourmark.Domain.Tests;

public class ServiceCalculatorTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    private static readonly ServicePlan HoursOnly = new("Engine oil", 250, null);
    private static readonly ServicePlan MonthsOnly = new("Engine oil", null, 12);
    private static readonly ServicePlan HoursAndMonths = new("Engine oil", 250, 12);

    private static readonly ServiceDone DoneInMarch = new(new DateOnly(2026, 3, 1), 1000);

    // 140 h in 28 days = 5 h a day
    private static readonly Reading[] FiveHoursADay =
    [
        new(new DateOnly(2026, 12, 1), 1060),
        new(new DateOnly(2026, 12, 29), 1200),
    ];

    [Fact]
    public void Example_from_the_plan_is_due_by_hours_on_8_January()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(HoursAndMonths, FiveHoursADay, [DoneInMarch], Today);

        Assert.Equal(
            new ServiceForecast(ServiceStatus.DueSoon, new DateOnly(2027, 1, 8), DueReason.Hours, 50, 5),
            forecast);
    }

    [Fact]
    public void Months_decide_when_they_come_first()
    {
        ServiceDone done = new(new DateOnly(2026, 1, 5), 1000);

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursAndMonths, FiveHoursADay, [done], Today);

        Assert.Equal(new DateOnly(2027, 1, 5), forecast.DueDate);
        Assert.Equal(DueReason.Months, forecast.Reason);
    }

    [Fact]
    public void Order_of_the_readings_does_not_matter()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(
            HoursOnly, FiveHoursADay.Reverse().ToList(), [DoneInMarch], Today);

        Assert.Equal(new DateOnly(2027, 1, 8), forecast.DueDate);
    }

    [Fact]
    public void Part_of_a_day_is_rounded_down_so_the_service_is_not_late()
    {
        ServiceDone done = new(new DateOnly(2026, 3, 1), 1002); // 52 h left = 10.4 days

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, FiveHoursADay, [done], Today);

        Assert.Equal(new DateOnly(2027, 1, 8), forecast.DueDate);
    }

    [Fact]
    public void Use_with_endless_decimals_does_not_lose_a_day()
    {
        Reading[] readings = [new(new DateOnly(2026, 12, 1), 1196), new(new DateOnly(2026, 12, 29), 1200)];
        ServiceDone done = new(new DateOnly(2026, 3, 1), 951); // 1 h left at 4 h in 28 days = exactly 7 days

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, readings, [done], Today);

        Assert.Equal(new DateOnly(2027, 1, 5), forecast.DueDate);
    }

    [Fact]
    public void One_reading_uses_months()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(
            HoursAndMonths, [new(new DateOnly(2026, 12, 29), 1200)], [DoneInMarch], Today);

        Assert.Equal(new DateOnly(2027, 3, 1), forecast.DueDate);
        Assert.Equal(DueReason.Months, forecast.Reason);
    }

    [Fact]
    public void One_reading_without_months_is_unknown()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(
            HoursOnly, [new(new DateOnly(2026, 12, 29), 1200)], [DoneInMarch], Today);

        Assert.Equal(new ServiceForecast(ServiceStatus.Unknown, null, null, 50, null), forecast);
    }

    [Fact]
    public void Machine_that_stood_still_uses_months()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(HoursAndMonths, StoodStillAt(1200), [DoneInMarch], Today);

        Assert.Equal(new DateOnly(2027, 3, 1), forecast.DueDate);
        Assert.Equal(DueReason.Months, forecast.Reason);
    }

    [Fact]
    public void Machine_that_stood_still_without_months_is_unknown()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, StoodStillAt(1200), [DoneInMarch], Today);

        Assert.Equal(ServiceStatus.Unknown, forecast.Status);
        Assert.Null(forecast.DueDate);
    }

    [Fact]
    public void Machine_that_stood_still_past_its_hours_is_overdue()
    {
        DateOnly dayOfLatestReading = new(2026, 12, 29);

        ServiceForecast forecast = ServiceCalculator.Calculate(
            HoursOnly, StoodStillAt(1260), [DoneInMarch], dayOfLatestReading);

        Assert.Equal(
            new ServiceForecast(ServiceStatus.Overdue, dayOfLatestReading, DueReason.Hours, -10, 0),
            forecast);
    }

    [Fact]
    public void Passed_hours_are_overdue_from_the_day_they_ran_out()
    {
        Reading[] readings = [new(new DateOnly(2026, 12, 1), 1120), new(new DateOnly(2026, 12, 29), 1260)];

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, readings, [DoneInMarch], Today);

        Assert.Equal(ServiceStatus.Overdue, forecast.Status);
        Assert.Equal(new DateOnly(2026, 12, 27), forecast.DueDate);
    }

    [Fact]
    public void Use_is_measured_from_the_newest_reading_at_least_28_days_older()
    {
        Reading[] readings =
        [
            new(new DateOnly(2026, 10, 1), 500),
            new(new DateOnly(2026, 12, 1), 1060), // exactly 28 days before the latest
            new(new DateOnly(2026, 12, 2), 1061),
            new(new DateOnly(2026, 12, 29), 1200),
        ];

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, readings, [DoneInMarch], Today);

        Assert.Equal(5, forecast.UsePerDay);
    }

    [Fact]
    public void Oldest_reading_is_used_when_none_is_28_days_older()
    {
        Reading[] readings =
        [
            new(new DateOnly(2026, 12, 15), 1130), // 70 h in 14 days
            new(new DateOnly(2026, 12, 22), 1190),
            new(new DateOnly(2026, 12, 29), 1200),
        ];

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, readings, [DoneInMarch], Today);

        Assert.Equal(5, forecast.UsePerDay);
    }

    [Theory]
    [InlineData(30, 1050)]
    [InlineData(31, 1045)]
    public void Readings_a_month_apart_are_divided_by_the_real_number_of_days(int daysApart, int firstHours)
    {
        DateOnly latest = new(2026, 12, 29);
        Reading[] readings = [new(latest.AddDays(-daysApart), firstHours), new(latest, 1200)];

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, readings, [DoneInMarch], Today);

        Assert.Equal(5, forecast.UsePerDay);
        Assert.Equal(new DateOnly(2027, 1, 8), forecast.DueDate);
    }

    [Fact]
    public void Hours_of_a_service_never_done_count_from_the_first_reading()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, FiveHoursADay, [], Today);

        Assert.Equal(110, forecast.HoursLeft); // 1,060 + 250 - 1,200
        Assert.Equal(new DateOnly(2027, 1, 20), forecast.DueDate);
    }

    [Fact]
    public void Months_of_a_service_never_done_count_from_the_first_reading()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(MonthsOnly, FiveHoursADay, [], Today);

        Assert.Equal(new DateOnly(2027, 12, 1), forecast.DueDate);
    }

    [Fact]
    public void Latest_service_counts()
    {
        ServiceDone older = new(new DateOnly(2025, 3, 1), 750);

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, FiveHoursADay, [DoneInMarch, older], Today);

        Assert.Equal(50, forecast.HoursLeft);
    }

    [Fact]
    public void Highest_hours_count_when_two_services_were_done_the_same_day()
    {
        ServiceDone laterThatDay = DoneInMarch with { Hours = 1010 };

        ServiceForecast forecast = ServiceCalculator.Calculate(
            HoursOnly, FiveHoursADay, [DoneInMarch, laterThatDay], Today);
        ServiceForecast otherOrder = ServiceCalculator.Calculate(
            HoursOnly, FiveHoursADay, [laterThatDay, DoneInMarch], Today);

        Assert.Equal(60, forecast.HoursLeft);
        Assert.Equal(60, otherOrder.HoursLeft);
    }

    [Fact]
    public void One_month_after_31_January_is_28_February()
    {
        ServicePlan monthly = new("Grease", null, 1);
        ServiceDone done = new(new DateOnly(2027, 1, 31), 1000);

        ServiceForecast forecast = ServiceCalculator.Calculate(monthly, [], [done], new DateOnly(2027, 1, 31));

        Assert.Equal(new DateOnly(2027, 2, 28), forecast.DueDate);
    }

    [Theory]
    [InlineData("2026-12-30", ServiceStatus.Later)]   // 31 days left
    [InlineData("2026-12-31", ServiceStatus.DueSoon)] // 30 days left
    [InlineData("2027-01-30", ServiceStatus.DueSoon)] // the due date
    [InlineData("2027-01-31", ServiceStatus.Overdue)]
    public void Status_follows_the_days_left(string today, ServiceStatus expected)
    {
        ServiceDone done = new(new DateOnly(2026, 1, 30), 1000);

        ServiceForecast forecast = ServiceCalculator.Calculate(
            MonthsOnly, [], [done], DateOnly.ParseExact(today, "yyyy-MM-dd"));

        Assert.Equal(expected, forecast.Status);
    }

    [Fact]
    public void Nothing_to_count_from_is_unknown()
    {
        ServiceForecast forecast = ServiceCalculator.Calculate(HoursAndMonths, [], [], Today);

        Assert.Equal(new ServiceForecast(ServiceStatus.Unknown, null, null, null, null), forecast);
    }

    [Fact]
    public void Use_too_low_for_a_real_date_gives_no_forecast_by_hours()
    {
        Reading[] readings = [new(new DateOnly(2025, 12, 29), 1000), new(new DateOnly(2026, 12, 29), 1000.01m)];

        ServiceForecast forecast = ServiceCalculator.Calculate(HoursOnly, readings, [DoneInMarch], Today);

        Assert.Equal(ServiceStatus.Unknown, forecast.Status);
    }

    private static Reading[] StoodStillAt(decimal hours) =>
        [new(new DateOnly(2026, 12, 1), hours), new(new DateOnly(2026, 12, 29), hours)];
}
