using EventTicket.Application.Common.Interfaces;
using EventTicket.Application.Features.Tickets.Common;
using NSubstitute;
using Xunit;

namespace EventTicket.Tests.Application.Tickets;

/// <summary>
/// Direct coverage for the party case neither handler's own tests reach today:
/// <c>RegisterForEventCommandHandler</c> on this branch always calls
/// <c>BuildForRegistration</c> with exactly one ticket, so a second entry has never actually
/// been exercised. See the PR #137 review that asked for this rather than leaving it to a
/// future merge to discover.
/// </summary>
public class TicketConfirmationEmailTests
{
    private static readonly Guid TicketId = Guid.CreateVersion7();
    private static readonly Guid SecondTicketId = Guid.CreateVersion7();

    private static IAppUrlProvider AppUrls()
    {
        var appUrls = Substitute.For<IAppUrlProvider>();
        appUrls.FrontendBaseUrl.Returns("http://localhost:4200");
        return appUrls;
    }

    [Fact]
    public void A_single_ticket_reads_like_registration_always_has()
    {
        var message = TicketConfirmationEmail.BuildForRegistration(
            "pat@example.com", "Pat Participant", "Angular Meetup",
            [(TicketId, "EVT-2026-000001")], AppUrls());

        Assert.Equal("pat@example.com", message.To);
        Assert.Equal("Your ticket for Angular Meetup", message.Subject);
        Assert.Contains("EVT-2026-000001", message.Body);
        Assert.Contains($"http://localhost:4200/tickets/{TicketId}", message.Body);
        // Singular wording - "tickets" (plural) only belongs to the party case below.
        Assert.DoesNotContain("tickets, one per attendee", message.Body);
    }

    [Fact]
    public void A_party_lists_every_ticket_in_one_email_not_one_email_each()
    {
        var message = TicketConfirmationEmail.BuildForRegistration(
            "pat@example.com", "Pat Participant", "Angular Meetup",
            [(TicketId, "EVT-2026-000001"), (SecondTicketId, "EVT-2026-000002")], AppUrls());

        // The subject line survives unchanged between the one-ticket and party cases - only
        // the body lists more than one, per the PR review's own guidance.
        Assert.Equal("Your ticket for Angular Meetup", message.Subject);
        Assert.Contains("EVT-2026-000001", message.Body);
        Assert.Contains($"http://localhost:4200/tickets/{TicketId}", message.Body);
        Assert.Contains("EVT-2026-000002", message.Body);
        Assert.Contains($"http://localhost:4200/tickets/{SecondTicketId}", message.Body);
    }

    [Fact]
    public void A_party_is_still_exactly_one_email()
    {
        // The point of the whole design decision: three friends registered together must not
        // land three near-identical messages in the same inbox.
        var message = TicketConfirmationEmail.BuildForRegistration(
            "pat@example.com", "Pat Participant", "Angular Meetup",
            [(TicketId, "EVT-2026-000001"), (SecondTicketId, "EVT-2026-000002")], AppUrls());

        Assert.Equal(1, message.Body.Split("EVT-2026-000001").Length - 1);
        Assert.Equal(1, message.Body.Split("EVT-2026-000002").Length - 1);
    }

    [Fact]
    public void The_promotion_email_names_the_waitlist_and_is_always_one_ticket()
    {
        var message = TicketConfirmationEmail.BuildForPromotion(
            "pat@example.com", "Pat Participant", "Angular Meetup", TicketId, "EVT-2026-000001",
            AppUrls());

        Assert.Contains("waitlist", message.Body);
        Assert.Contains("EVT-2026-000001", message.Body);
        Assert.Contains($"http://localhost:4200/tickets/{TicketId}", message.Body);
    }
}
