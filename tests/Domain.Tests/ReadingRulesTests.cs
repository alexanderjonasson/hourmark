namespace Hourmark.Domain.Tests;

public class ReadingRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 30);

    private static readonly Reading[] Saved =
    [
        new(new DateOnly(2026, 12, 29), 1200),
        new(new DateOnly(2026, 12, 1), 1060),
    ];

    [Fact]
    public void First_reading_is_accepted() =>
        Assert.Null(ReadingRules.FindError(new Reading(Today, 0), [], Today));

    [Theory]
    [InlineData(1200)] // stood still
    [InlineData(1205)]
    public void Reading_that_is_not_lower_than_the_latest_is_accepted(int hours) =>
        Assert.Null(ReadingRules.FindError(new Reading(Today, hours), Saved, Today));

    [Fact]
    public void Reading_lower_than_the_one_before_is_refused() =>
        Assert.Equal(
            "The reading cannot be lower than 1200 h from 2026-12-29.",
            ReadingRules.FindError(new Reading(Today, 1199.5m), Saved, Today));

    [Theory]
    [InlineData(1060)]
    [InlineData(1100)]
    [InlineData(1200)]
    public void Reading_added_between_two_others_is_accepted_when_it_fits(int hours) =>
        Assert.Null(ReadingRules.FindError(new Reading(new DateOnly(2026, 12, 15), hours), Saved, Today));

    [Theory]
    [InlineData(1059, "The reading cannot be lower than 1060 h from 2026-12-01.")]
    [InlineData(1201, "The reading cannot be higher than 1200 h from 2026-12-29.")]
    public void Reading_added_between_two_others_is_refused_when_it_does_not_fit(int hours, string error) =>
        Assert.Equal(error, ReadingRules.FindError(new Reading(new DateOnly(2026, 12, 15), hours), Saved, Today));

    [Fact]
    public void Reading_is_compared_with_its_nearest_neighbours()
    {
        Reading[] saved =
        [
            new(new DateOnly(2026, 12, 1), 1000),
            new(new DateOnly(2026, 12, 8), 1050),
            new(new DateOnly(2026, 12, 22), 1100),
            new(new DateOnly(2026, 12, 29), 1200),
        ];
        DateOnly between = new(2026, 12, 15);

        Assert.Equal(
            "The reading cannot be lower than 1050 h from 2026-12-08.",
            ReadingRules.FindError(new Reading(between, 1020), saved, Today));
        Assert.Equal(
            "The reading cannot be higher than 1100 h from 2026-12-22.",
            ReadingRules.FindError(new Reading(between, 1150), saved, Today));
    }

    // Services done are compared as well, and two of them can have the same date.
    [Theory]
    [InlineData(15, 1202, "The reading cannot be lower than 1204 h from 2026-12-10.")]
    [InlineData(5, 1202, "The reading cannot be higher than 1200 h from 2026-12-10.")]
    public void Closest_hours_count_when_two_values_have_the_same_date(int day, int hours, string error)
    {
        DateOnly sameDay = new(2026, 12, 10);
        Reading typed = new(new DateOnly(2026, 12, day), hours);

        Assert.Equal(error, ReadingRules.FindError(typed, [new(sameDay, 1200), new(sameDay, 1204)], new(2026, 12, 30)));
        Assert.Equal(error, ReadingRules.FindError(typed, [new(sameDay, 1204), new(sameDay, 1200)], new(2026, 12, 30)));
    }

    [Fact]
    public void Reading_in_the_future_is_refused() =>
        Assert.Equal(
            "The date cannot be in the future.",
            ReadingRules.FindError(new Reading(Today.AddDays(1), 1300), Saved, Today));

    [Fact]
    public void Second_reading_on_the_same_day_is_refused() =>
        Assert.Equal(
            "There is already a reading from 2026-12-29.",
            ReadingRules.FindError(new Reading(new DateOnly(2026, 12, 29), 1200), Saved, Today));

    [Fact]
    public void Negative_reading_is_refused() =>
        Assert.Equal(
            "The reading cannot be negative.",
            ReadingRules.FindError(new Reading(Today, -1), [], Today));

    [Fact]
    public void Correct_reading_is_accepted_after_the_wrong_latest_one_is_deleted()
    {
        Reading wrong = new(new DateOnly(2026, 12, 29), 12000);
        Reading correct = wrong with { Hours = 1200 };
        List<Reading> readings = [new(new DateOnly(2026, 12, 1), 1060), wrong];

        readings.Remove(wrong);

        Assert.Null(ReadingRules.FindError(correct, readings, Today));
    }
}
