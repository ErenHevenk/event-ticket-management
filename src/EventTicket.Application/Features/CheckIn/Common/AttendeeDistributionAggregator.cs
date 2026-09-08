using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.CheckIn.Dtos;

namespace EventTicket.Application.Features.CheckIn.Common;

/// <summary>
/// Turns attendee snapshots into pie-chart counts. Pure: the source decides who is in the
/// room and which metrics the event asked for; this only bands, buckets and omits zeros.
/// </summary>
public static class AttendeeDistributionAggregator
{
    public const string GenderFemale = "Female";
    public const string GenderMale = "Male";
    public const string GenderPreferNotToSay = "PreferNotToSay";

    public const string NationalityUnitedKingdom = "UnitedKingdom";
    public const string NationalityTurkiye = "Turkiye";
    public const string NationalityDeutschland = "Deutschland";
    public const string NationalityRussia = "Russia";
    public const string NationalityItalia = "Italia";
    public const string NationalityFrance = "France";
    public const string NationalityOther = "Other";

    public const string AgeUnder18 = "Under18";
    public const string Age18to24 = "Age18to24";
    public const string Age25to34 = "Age25to34";
    public const string Age35to44 = "Age35to44";
    public const string Age45to54 = "Age45to54";
    public const string Age55Plus = "Age55Plus";

    private static readonly string[] GenderOrder =
    [
        GenderFemale,
        GenderMale,
        GenderPreferNotToSay
    ];

    private static readonly string[] AgeOrder =
    [
        AgeUnder18,
        Age18to24,
        Age25to34,
        Age35to44,
        Age45to54,
        Age55Plus
    ];

    private static readonly string[] NationalityOrder =
    [
        NationalityUnitedKingdom,
        NationalityTurkiye,
        NationalityDeutschland,
        NationalityRussia,
        NationalityItalia,
        NationalityFrance,
        NationalityOther
    ];

    private static readonly HashSet<string> KnownGenders = [..GenderOrder];
    private static readonly HashSet<string> KnownNationalities = [..NationalityOrder];

    public static IReadOnlyList<DistributionChartDto> Aggregate(
        AttendeeDistributionInput input,
        DateOnly today)
    {
        var charts = new List<DistributionChartDto>(3);

        foreach (var metric in input.CollectedMetrics.Distinct())
        {
            var chart = metric switch
            {
                CollectedAttendeeMetric.Gender => GenderChart(input.Attendees),
                CollectedAttendeeMetric.Age => AgeChart(input.Attendees, today),
                CollectedAttendeeMetric.Nationality => NationalityChart(input.Attendees),
                _ => null
            };

            if (chart is not null)
            {
                charts.Add(chart);
            }
        }

        return charts;
    }

    private static DistributionChartDto GenderChart(IReadOnlyList<AttendeeSnapshot> attendees)
    {
        var counts = EmptyCounts(GenderOrder);

        foreach (var attendee in attendees)
        {
            var key = NormalizeGender(attendee.Gender);
            if (key is null)
            {
                continue;
            }

            counts[key]++;
        }

        return new DistributionChartDto(
            CollectedAttendeeMetric.Gender,
            "Gender",
            Slices(GenderOrder, counts, GenderLabel));
    }

    private static DistributionChartDto AgeChart(
        IReadOnlyList<AttendeeSnapshot> attendees,
        DateOnly today)
    {
        var counts = EmptyCounts(AgeOrder);

        foreach (var attendee in attendees)
        {
            if (attendee.DateOfBirth is not { } dateOfBirth || dateOfBirth > today)
            {
                continue;
            }

            counts[AgeBand(AgeInYears(dateOfBirth, today))]++;
        }

        return new DistributionChartDto(
            CollectedAttendeeMetric.Age,
            "Age",
            Slices(AgeOrder, counts, AgeLabel));
    }

    private static DistributionChartDto NationalityChart(IReadOnlyList<AttendeeSnapshot> attendees)
    {
        var counts = EmptyCounts(NationalityOrder);

        foreach (var attendee in attendees)
        {
            var key = NormalizeNationality(attendee.Nationality);
            if (key is null)
            {
                continue;
            }

            counts[key]++;
        }

        return new DistributionChartDto(
            CollectedAttendeeMetric.Nationality,
            "Nationality",
            Slices(NationalityOrder, counts, NationalityLabel));
    }

    private static string? NormalizeGender(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return KnownGenders.Contains(value) ? value : GenderPreferNotToSay;
    }

    private static string? NormalizeNationality(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return KnownNationalities.Contains(value) ? value : NationalityOther;
    }

    public static int AgeInYears(DateOnly dateOfBirth, DateOnly today)
    {
        var age = today.Year - dateOfBirth.Year;
        if (dateOfBirth > today.AddYears(-age))
        {
            age--;
        }

        return age;
    }

    public static string AgeBand(int age) => age switch
    {
        < 18 => AgeUnder18,
        <= 24 => Age18to24,
        <= 34 => Age25to34,
        <= 44 => Age35to44,
        <= 54 => Age45to54,
        _ => Age55Plus
    };

    private static string GenderLabel(string key) => key switch
    {
        GenderFemale => "Female",
        GenderMale => "Male",
        GenderPreferNotToSay => "Prefer not to say",
        _ => key
    };

    private static string AgeLabel(string key) => key switch
    {
        AgeUnder18 => "Under 18",
        Age18to24 => "18–24",
        Age25to34 => "25–34",
        Age35to44 => "35–44",
        Age45to54 => "45–54",
        Age55Plus => "55+",
        _ => key
    };

    private static string NationalityLabel(string key) => key switch
    {
        NationalityUnitedKingdom => "United Kingdom",
        NationalityTurkiye => "Türkiye",
        NationalityDeutschland => "Deutschland",
        NationalityRussia => "Россия",
        NationalityItalia => "Italia",
        NationalityFrance => "France",
        NationalityOther => "Other",
        _ => key
    };

    private static Dictionary<string, int> EmptyCounts(IReadOnlyList<string> keys) =>
        keys.ToDictionary(key => key, _ => 0);

    private static IReadOnlyList<DistributionSliceDto> Slices(
        IReadOnlyList<string> order,
        IReadOnlyDictionary<string, int> counts,
        Func<string, string> label) =>
        order
            .Where(key => counts[key] > 0)
            .Select(key => new DistributionSliceDto(key, label(key), counts[key]))
            .ToList();
}
