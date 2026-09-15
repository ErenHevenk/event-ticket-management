using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Common.Models;
using EventTicket.Application.Features.Events.Common;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Events;

public class EventReminderEmailTests
{
    private static readonly IAppUrlProvider AppUrls = UrlsAt("http://localhost:4200");

    private static readonly Guid FirstTicket = Guid.Parse("01a05c2b-0000-7000-8000-000000000001");
    private static readonly Guid SecondTicket = Guid.Parse("01a05c2b-0000-7000-8000-000000000002");

    [Fact]
    public void Tells_the_time_in_Turkiye_whatever_offset_the_start_arrives_in()
    {
        // 10:00 UTC is 13:00 in Türkiye. Given in UTC or already at +03:00, it reads the same.
        var utc = Build(new DateTimeOffset(2026, 10, 8, 10, 0, 0, TimeSpan.Zero));
        var local = Build(new DateTimeOffset(2026, 10, 8, 13, 0, 0, TimeSpan.FromHours(3)));

        Assert.Equal("Reminder: Istanbul Angular Summit starts Thu 8 Oct, 13:00", utc.Subject);
        Assert.Contains("Thursday 8 October 2026 at 13:00 (Türkiye time)", utc.Body);
        Assert.Equal(utc, local);
    }

    [Fact]
    public void Never_says_tomorrow_because_a_late_buyer_can_be_hours_away()
    {
        var message = Build(new DateTimeOffset(2026, 10, 8, 10, 0, 0, TimeSpan.Zero));

        Assert.DoesNotContain("tomorrow", message.Subject, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("tomorrow", message.Body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void When_and_where_each_sit_on_a_line_of_their_own()
    {
        // Found by reading the .eml the running API wrote: a body wrapped by hand in the source
        // broke "at Main Auditorium," away from its own address.
        var lines = Build(new DateTimeOffset(2026, 10, 8, 10, 0, 0, TimeSpan.Zero)).Body.Split('\n');

        Assert.Contains("When:  Thursday 8 October 2026 at 13:00 (Türkiye time)", lines);
        Assert.Contains("Where: Main Auditorium — Teknopark İstanbul, Pendik, İstanbul", lines);
    }

    [Fact]
    public void Does_not_name_the_province_twice()
    {
        // An address already ends in its province, which is how the seeded venues read. Adding
        // venues.city on top printed "Pendik, İstanbul, İstanbul" in the first live run.
        var body = Build(new DateTimeOffset(2026, 10, 8, 10, 0, 0, TimeSpan.Zero)).Body;

        Assert.DoesNotContain("İstanbul, İstanbul", body);
    }

    [Fact]
    public void Greets_the_account_and_links_the_one_ticket()
    {
        var message = Build(new DateTimeOffset(2026, 10, 8, 10, 0, 0, TimeSpan.Zero));

        Assert.Equal("participant@eventticket.local", message.To);
        Assert.Contains("Hi Pat Participant,", message.Body);
        Assert.Contains("Your ticket number is EVT-2026-000001.", message.Body);
        Assert.Contains($"EVT-2026-000001: http://localhost:4200/tickets/{FirstTicket}", message.Body);
    }

    [Fact]
    public void Lists_every_ticket_of_a_party_in_one_email()
    {
        var message = EventReminderEmail.Build(
            "participant@eventticket.local",
            "Pat Participant",
            "Istanbul Angular Summit",
            new DateTimeOffset(2026, 10, 8, 10, 0, 0, TimeSpan.Zero),
            "Main Auditorium",
            "Teknopark İstanbul, Pendik, İstanbul",
            [(FirstTicket, "EVT-2026-000001"), (SecondTicket, "EVT-2026-000002")],
            AppUrls);

        Assert.Contains("You hold 2 tickets, one per attendee.", message.Body);
        Assert.Contains($"EVT-2026-000001: http://localhost:4200/tickets/{FirstTicket}", message.Body);
        Assert.Contains($"EVT-2026-000002: http://localhost:4200/tickets/{SecondTicket}", message.Body);
    }

    private static EmailMessage Build(DateTimeOffset startDate) =>
        EventReminderEmail.Build(
            "participant@eventticket.local",
            "Pat Participant",
            "Istanbul Angular Summit",
            startDate,
            "Main Auditorium",
            "Teknopark İstanbul, Pendik, İstanbul",
            [(FirstTicket, "EVT-2026-000001")],
            AppUrls);

    private static IAppUrlProvider UrlsAt(string baseUrl)
    {
        var urls = Substitute.For<IAppUrlProvider>();
        urls.FrontendBaseUrl.Returns(baseUrl);
        return urls;
    }
}
