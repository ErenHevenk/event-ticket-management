namespace EventTicket.Application.Features.Events.Common;

/// <summary>
/// The two percentages the organizer report answers with, and the one place they are rounded.
///
/// Deliberately two numbers rather than one - see ADR-0205. The live dashboard's single
/// occupancy figure is checked-in over capacity, which is the right number to watch at a door
/// and the wrong one for comparing finished events: it cannot tell a half-sold event whose
/// registrants all turned up from a sold-out one where half of them never arrived.
/// </summary>
internal static class ReportRates
{
    /// <summary>How much of the room was claimed: seats held over capacity.</summary>
    public static double Fill(int seatsTaken, int capacity) => Percentage(seatsTaken, capacity);

    /// <summary>How many of the people holding a seat came: checked in over seats held.</summary>
    public static double Turnout(int checkedIn, int seatsTaken) => Percentage(checkedIn, seatsTaken);

    /// <summary>
    /// A percentage to one decimal, matching the dashboard's rounding so two screens quoting
    /// the same event never disagree in the last digit. A zero denominator answers 0 rather
    /// than dividing: an event nobody registered for had a turnout of nothing, not of
    /// everything.
    /// </summary>
    private static double Percentage(int part, int whole) =>
        whole <= 0
            ? 0d
            : Math.Round(100d * part / whole, 1, MidpointRounding.AwayFromZero);

    /// <summary>
    /// A mean rating to two decimals, matching <c>FeedbackSummaryStatsDto</c>. Zero answers
    /// have no average, and 0 reads as "no answers" beside a count that is also zero - it is
    /// never a real rating, because the scale starts at 1.
    /// </summary>
    public static double AverageRating(int ratingSum, int answerCount) =>
        answerCount <= 0
            ? 0d
            : Math.Round((double)ratingSum / answerCount, 2, MidpointRounding.AwayFromZero);
}
