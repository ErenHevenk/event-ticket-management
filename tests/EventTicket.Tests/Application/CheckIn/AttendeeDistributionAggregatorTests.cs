using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Common;
using EventTicket.Application.Features.CheckIn.Dtos;
using Xunit;

namespace EventTicket.Tests.Application.CheckIn;

public class AttendeeDistributionAggregatorTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    [Fact]
    public void No_collected_metrics_means_no_charts()
    {
        var charts = AttendeeDistributionAggregator.Aggregate(
            new AttendeeDistributionInput(
                [],
                [new AttendeeSnapshot("Female", new DateOnly(1990, 1, 1), "Turkiye")]),
            Today);

        Assert.Empty(charts);
    }

    [Fact]
    public void One_metric_means_one_chart()
    {
        var charts = AttendeeDistributionAggregator.Aggregate(
            new AttendeeDistributionInput(
                [CollectedAttendeeMetric.Gender],
                [
                    new AttendeeSnapshot("Female", null, null),
                    new AttendeeSnapshot("Male", null, null),
                    new AttendeeSnapshot("Female", null, null)
                ]),
            Today);

        var chart = Assert.Single(charts);
        Assert.Equal(CollectedAttendeeMetric.Gender, chart.Metric);
        Assert.Equal(2, chart.Slices.Single(s => s.Key == "Female").Count);
        Assert.Equal(1, chart.Slices.Single(s => s.Key == "Male").Count);
        Assert.DoesNotContain(chart.Slices, s => s.Key == "PreferNotToSay");
    }

    [Fact]
    public void Prefer_not_to_say_is_its_own_slice()
    {
        var charts = AttendeeDistributionAggregator.Aggregate(
            new AttendeeDistributionInput(
                [CollectedAttendeeMetric.Gender],
                [
                    new AttendeeSnapshot("PreferNotToSay", null, null),
                    new AttendeeSnapshot("Female", null, null)
                ]),
            Today);

        var chart = Assert.Single(charts);
        Assert.Equal(1, chart.Slices.Single(s => s.Key == "PreferNotToSay").Count);
        Assert.Equal("Prefer not to say", chart.Slices.Single(s => s.Key == "PreferNotToSay").Label);
    }

    [Fact]
    public void Age_is_banded_from_date_of_birth_on_the_given_day()
    {
        var charts = AttendeeDistributionAggregator.Aggregate(
            new AttendeeDistributionInput(
                [CollectedAttendeeMetric.Age],
                [
                    new AttendeeSnapshot(null, new DateOnly(2010, 1, 1), null),
                    new AttendeeSnapshot(null, new DateOnly(2004, 6, 15), null),
                    new AttendeeSnapshot(null, new DateOnly(1996, 6, 16), null),
                    new AttendeeSnapshot(null, new DateOnly(1970, 1, 1), null)
                ]),
            Today);

        var chart = Assert.Single(charts);
        Assert.Equal(1, chart.Slices.Single(s => s.Key == "Under18").Count);
        Assert.Equal(1, chart.Slices.Single(s => s.Key == "Age18to24").Count);
        Assert.Equal(1, chart.Slices.Single(s => s.Key == "Age25to34").Count);
        Assert.Equal(1, chart.Slices.Single(s => s.Key == "Age55Plus").Count);
    }

    [Fact]
    public void A_birthday_that_has_not_happened_yet_this_year_stays_in_the_younger_band()
    {
        // 18 tomorrow, 17 today.
        Assert.Equal(17, AttendeeDistributionAggregator.AgeInYears(new DateOnly(2008, 6, 16), Today));
        Assert.Equal("Under18", AttendeeDistributionAggregator.AgeBand(17));
    }

    [Fact]
    public void An_unknown_nationality_lands_in_Other()
    {
        var charts = AttendeeDistributionAggregator.Aggregate(
            new AttendeeDistributionInput(
                [CollectedAttendeeMetric.Nationality],
                [
                    new AttendeeSnapshot(null, null, "Turkiye"),
                    new AttendeeSnapshot(null, null, "France")
                ]),
            Today);

        var chart = Assert.Single(charts);
        Assert.Equal(1, chart.Slices.Single(s => s.Key == "Turkiye").Count);
        Assert.Equal(1, chart.Slices.Single(s => s.Key == "Other").Count);
        Assert.Equal("Other", chart.Slices.Single(s => s.Key == "Other").Label);
    }

    [Fact]
    public void Three_metrics_produce_three_charts_in_the_order_they_were_asked()
    {
        var charts = AttendeeDistributionAggregator.Aggregate(
            new AttendeeDistributionInput(
                [
                    CollectedAttendeeMetric.Gender,
                    CollectedAttendeeMetric.Age,
                    CollectedAttendeeMetric.Nationality
                ],
                [new AttendeeSnapshot("Female", new DateOnly(1990, 1, 1), "Italia")]),
            Today);

        Assert.Equal(
            [
                CollectedAttendeeMetric.Gender,
                CollectedAttendeeMetric.Age,
                CollectedAttendeeMetric.Nationality
            ],
            charts.Select(chart => chart.Metric));
    }

    [Fact]
    public void A_collected_metric_with_nobody_registered_is_still_a_chart_with_no_slices()
    {
        var charts = AttendeeDistributionAggregator.Aggregate(
            new AttendeeDistributionInput([CollectedAttendeeMetric.Gender], []),
            Today);

        var chart = Assert.Single(charts);
        Assert.Empty(chart.Slices);
    }
}
