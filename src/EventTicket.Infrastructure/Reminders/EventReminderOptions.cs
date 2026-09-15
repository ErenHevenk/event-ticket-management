using EventTicket.Domain.Rules;

namespace EventTicket.Infrastructure.Reminders;

/// <summary>
/// How <see cref="EventReminderWorker"/> runs (ADR-0213). The defaults are what the team agreed
/// on; the section exists so a rehearsal can shorten both without a code change -
/// <c>EventReminders__PollInterval=00:00:10</c> is how the feature was watched working.
/// </summary>
public sealed class EventReminderOptions
{
    public const string SectionName = "EventReminders";

    /// <summary>Off switches the scheduler off entirely; nothing else changes.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>How long before an event starts its ticket holders are reminded.</summary>
    public TimeSpan LeadTime { get; set; } = EventReminderRules.DefaultLeadTime;

    /// <summary>
    /// How often the scheduler looks. Also the most a reminder can be late by, and the most a
    /// late buyer waits for theirs.
    /// </summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMinutes(5);
}
