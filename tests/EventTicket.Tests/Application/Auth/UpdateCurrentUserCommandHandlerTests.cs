using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Auth.Commands.UpdateCurrentUser;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class UpdateCurrentUserCommandHandlerTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();

    [Fact]
    public async Task Saves_the_new_name_and_email()
    {
        await using var context = Arrange();
        var auditTrail = new AuditTrail();
        var handler = new UpdateCurrentUserCommandHandler(
            context, new FakeCurrentUser(UserId, UserRole.Participant), auditTrail);

        var result = await handler.Handle(
            new UpdateCurrentUserCommand("New Name", "New@Example.com", null, null, null, null), CancellationToken.None);

        Assert.Equal("New Name", result.Name);
        Assert.Equal("new@example.com", result.Email);

        // Unlike registration, there is a signed-in caller here, so the actor is left for
        // AuditLoggingBehavior to fill in from ICurrentUser rather than named explicitly.
        var recorded = Assert.Single(auditTrail.Entries);
        Assert.Equal("UserProfileUpdated", recorded.Action);
        Assert.Equal(nameof(User), recorded.EntityName);
        Assert.Equal(UserId, recorded.EntityId);
        Assert.Null(recorded.ActorUserId);
    }

    [Fact]
    public async Task Saves_the_profile_fields_and_reports_the_profile_complete()
    {
        await using var context = Arrange();
        var handler = new UpdateCurrentUserCommandHandler(
            context, new FakeCurrentUser(UserId, UserRole.Participant), new AuditTrail());

        var result = await handler.Handle(
            new UpdateCurrentUserCommand(
                "Pat Participant",
                "participant@example.com",
                new DateOnly(1995, 6, 1),
                Gender.Female,
                Nationality.UnitedKingdom,
                "12345678901"),
            CancellationToken.None);

        Assert.Equal(new DateOnly(1995, 6, 1), result.DateOfBirth);
        Assert.Equal(Gender.Female, result.Gender);
        Assert.Equal(Nationality.UnitedKingdom, result.Nationality);
        Assert.Equal("•••• 8901", result.NationalIdNumberMasked);
        Assert.True(result.IsProfileComplete);
    }

    [Fact]
    public async Task A_blank_national_id_number_leaves_the_stored_one_unchanged()
    {
        await using var context = Arrange();
        var user = context.Users.Single(u => u.Id == UserId);
        user.DateOfBirth = new DateOnly(1995, 6, 1);
        user.Gender = Gender.Male;
        user.Nationality = Nationality.Turkiye;
        user.NationalIdNumber = "11223344556";
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var handler = new UpdateCurrentUserCommandHandler(
            context, new FakeCurrentUser(UserId, UserRole.Participant), new AuditTrail());

        var result = await handler.Handle(
            new UpdateCurrentUserCommand(
                "Pat Participant", "participant@example.com",
                new DateOnly(1995, 6, 1), Gender.Male, Nationality.Turkiye, null),
            CancellationToken.None);

        Assert.Equal("•••• 4556", result.NationalIdNumberMasked);
    }

    [Fact]
    public async Task Keeping_the_same_email_is_not_a_conflict_with_itself()
    {
        await using var context = Arrange();
        var handler = new UpdateCurrentUserCommandHandler(
            context, new FakeCurrentUser(UserId, UserRole.Participant), new AuditTrail());

        var result = await handler.Handle(
            new UpdateCurrentUserCommand("Pat Participant", "participant@example.com", null, null, null, null), CancellationToken.None);

        Assert.Equal("participant@example.com", result.Email);
    }

    [Fact]
    public async Task Refuses_an_email_already_used_by_someone_else()
    {
        await using var context = Arrange();
        context.Users.Add(new User
        {
            Name = "Someone Else",
            Email = "taken@example.com",
            PasswordHash = "irrelevant",
            CreatedDate = FakeClock.DefaultNow,
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var auditTrail = new AuditTrail();
        var handler = new UpdateCurrentUserCommandHandler(
            context, new FakeCurrentUser(UserId, UserRole.Participant), auditTrail);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new UpdateCurrentUserCommand("Pat Participant", "taken@example.com", null, null, null, null), CancellationToken.None));

        Assert.Empty(auditTrail.Entries);
    }

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();

        context.Users.Add(new User
        {
            Id = UserId,
            Name = "Pat Participant",
            Email = "participant@example.com",
            PasswordHash = "irrelevant",
            Role = UserRole.Participant,
            CreatedDate = FakeClock.DefaultNow,
        });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
