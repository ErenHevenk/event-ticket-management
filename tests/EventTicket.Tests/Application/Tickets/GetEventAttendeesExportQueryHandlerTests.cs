using System.Text;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Application.Features.Tickets.Queries.GetEventAttendeesExport;
using EventTicket.Domain.Enums;
using EventTicket.Tests.TestSupport;
using Xunit;
using CheckInEntity = EventTicket.Domain.Entities.CheckIn;

namespace EventTicket.Tests.Application.Tickets;

public class GetEventAttendeesExportQueryHandlerTests
{
    [Fact]
    public async Task Exports_every_ticket_including_cancelled_ones_in_registration_order()
    {
        using var fixture = EventFixture.Completed();
        fixture.AddParticipant("Pat Participant", TicketStatus.Active);
        fixture.AddParticipant("Robin Participant", TicketStatus.Cancelled);

        var result = await Handler(fixture, fixture.AsOrganizer())
            .Handle(new GetEventAttendeesExportQuery(fixture.EventId), CancellationToken.None);

        var lines = Csv(result);

        Assert.Equal("Ticket number,Name,Email,Status,Registered,Checked in", lines[0]);
        Assert.StartsWith("EVT-2026-000001,Pat Participant,", lines[1]);
        Assert.Contains(",Active,", lines[1]);
        Assert.StartsWith("EVT-2026-000002,Robin Participant,", lines[2]);
        Assert.Contains(",Cancelled,", lines[2]);
        Assert.Equal(3, lines.Length);
        Assert.Equal("attendees-angular-and-net-meetup.csv", result.FileName);
    }

    [Fact]
    public async Task Records_the_check_in_time_only_for_a_ticket_that_was_actually_scanned()
    {
        using var fixture = EventFixture.Completed();
        var admittedId = fixture.AddParticipant("Pat Participant", TicketStatus.CheckedIn);
        fixture.AddParticipant("Robin Participant", TicketStatus.Active);

        var admittedTicket = fixture.Context.Tickets.Single(ticket => ticket.UserId == admittedId);
        var checkedInDate = EventFixture.Now.AddDays(-19);
        fixture.Context.CheckIns.Add(new CheckInEntity
        {
            TicketId = admittedTicket.Id,
            CheckedInBy = fixture.AdminId,
            CheckedInDate = checkedInDate
        });
        fixture.Context.SaveChanges();
        fixture.Context.ChangeTracker.Clear();

        var result = await Handler(fixture, fixture.AsOrganizer())
            .Handle(new GetEventAttendeesExportQuery(fixture.EventId), CancellationToken.None);

        var lines = Csv(result);

        Assert.EndsWith($"{checkedInDate.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC", lines[1]);
        // Nothing after the last comma - Robin was never scanned.
        Assert.EndsWith(",", lines[2]);
    }

    [Fact]
    public async Task Quotes_a_name_that_would_otherwise_break_the_csv()
    {
        using var fixture = EventFixture.Completed();
        fixture.AddParticipant("O'Brien, Jr. \"Robbie\"", TicketStatus.Active);

        var result = await Handler(fixture, fixture.AsOrganizer())
            .Handle(new GetEventAttendeesExportQuery(fixture.EventId), CancellationToken.None);

        var lines = Csv(result);

        Assert.StartsWith(
            "EVT-2026-000001,\"O'Brien, Jr. \"\"Robbie\"\"\",", lines[1]);
    }

    [Fact]
    public async Task Returns_the_header_alone_when_nobody_registered()
    {
        using var fixture = EventFixture.Completed();

        var result = await Handler(fixture, fixture.AsOrganizer())
            .Handle(new GetEventAttendeesExportQuery(fixture.EventId), CancellationToken.None);

        Assert.Equal(["Ticket number,Name,Email,Status,Registered,Checked in"], Csv(result));
    }

    [Fact]
    public async Task Refuses_an_organizer_who_does_not_run_this_event()
    {
        using var fixture = EventFixture.Completed();
        fixture.AddParticipant("Pat Participant");

        await Assert.ThrowsAsync<ForbiddenAccessException>(() =>
            Handler(fixture, fixture.AsOtherOrganizer())
                .Handle(new GetEventAttendeesExportQuery(fixture.EventId), CancellationToken.None));
    }

    [Fact]
    public async Task Lets_an_admin_export_an_event_they_do_not_organize()
    {
        using var fixture = EventFixture.Completed();
        fixture.AddParticipant("Pat Participant");

        var result = await Handler(fixture, fixture.AsAdmin())
            .Handle(new GetEventAttendeesExportQuery(fixture.EventId), CancellationToken.None);

        Assert.Equal(2, Csv(result).Length);
    }

    [Fact]
    public async Task Reports_an_unknown_event_as_not_found()
    {
        using var fixture = EventFixture.Completed();

        await Assert.ThrowsAsync<NotFoundException>(() =>
            Handler(fixture, fixture.AsOrganizer())
                .Handle(new GetEventAttendeesExportQuery(Guid.CreateVersion7()), CancellationToken.None));
    }

    private static GetEventAttendeesExportQueryHandler Handler(EventFixture fixture, FakeCurrentUser user) =>
        new(fixture.Context, user);

    /// <summary>Decodes the export back to lines, dropping the UTF-8 BOM the same way a real
    /// reader would.</summary>
    private static string[] Csv(AttendeeExportDto result) =>
        Encoding.UTF8.GetString(result.Content)
            .TrimStart((char)0xFEFF)
            .Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
}
