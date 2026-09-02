using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Auth.Queries.GetCurrentUser;
using EventTicket.Domain.Entities;
using EventTicket.Domain.Enums;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Auth;

public class GetCurrentUserQueryHandlerTests
{
    [Fact]
    public async Task Returns_the_signed_in_users_own_profile()
    {
        var userId = Guid.CreateVersion7();
        await using var context = Arrange(userId);
        var handler = new GetCurrentUserQueryHandler(context, new FakeCurrentUser(userId, UserRole.Participant));

        var result = await handler.Handle(new GetCurrentUserQuery(), CancellationToken.None);

        Assert.Equal(userId, result.Id);
        Assert.Equal("participant@example.com", result.Email);
    }

    [Fact]
    public async Task Refuses_a_request_with_no_signed_in_user()
    {
        await using var context = TestDatabase.Create();
        var handler = new GetCurrentUserQueryHandler(context, new FakeCurrentUser(null, null));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => handler.Handle(
            new GetCurrentUserQuery(), CancellationToken.None));
    }

    [Fact]
    public async Task Reports_a_deleted_account_as_not_found()
    {
        // The token was valid, but the account it names is gone by the time it is used.
        await using var context = TestDatabase.Create();
        var handler = new GetCurrentUserQueryHandler(
            context, new FakeCurrentUser(Guid.CreateVersion7(), UserRole.Participant));

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new GetCurrentUserQuery(), CancellationToken.None));
    }

    private static ApplicationDbContext Arrange(Guid userId)
    {
        var context = TestDatabase.Create();

        context.Users.Add(new User
        {
            Id = userId,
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
