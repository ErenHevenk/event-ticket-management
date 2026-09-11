using EventTicket.Application;
using EventTicket.Application.Common.Behaviors;
using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Cart.Commands.AddToCart;
using EventTicket.Application.Features.Cart.Dtos;
using EventTicket.Application.Features.Tickets;
using EventTicket.Application.Features.Tickets.Commands.RegisterForEvent;
using EventTicket.Application.Features.Tickets.Common;
using EventTicket.Application.Features.Tickets.Dtos;
using EventTicket.Domain.Enums;
using EventTicket.Tests.TestSupport;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace EventTicket.Tests.Application.Common;

/// <summary>
/// The observability net for the four doors a ticket or a cart line can come through -
/// checked here at the seam (does it log, does it still rethrow, does it ever say what an
/// attendee's own details were) rather than inside any of the four handlers themselves, since
/// nothing in any of them needed to change for this to exist.
/// </summary>
public class PurchaseAttemptLoggingBehaviorTests
{
    private static readonly Guid UserId = Guid.CreateVersion7();
    private static readonly Guid EventId = Guid.CreateVersion7();

    private static PurchaseAttemptLoggingBehavior<AddToCartCommand, CartDto> BehaviorFor(
        FakeLogger<PurchaseAttemptLoggingBehavior<AddToCartCommand, CartDto>> logger) =>
        new(new FakeCurrentUser(UserId, UserRole.Participant), logger);

    [Fact]
    public async Task Logs_once_and_returns_the_response_unchanged_on_success()
    {
        var logger = new FakeLogger<PurchaseAttemptLoggingBehavior<AddToCartCommand, CartDto>>();
        var behavior = BehaviorFor(logger);
        var expected = new CartDto([], 0, 0m);

        var result = await behavior.Handle(
            new AddToCartCommand(EventId, 2), _ => Task.FromResult(expected), CancellationToken.None);

        Assert.Same(expected, result);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains("succeeded", entry.Message);
    }

    [Fact]
    public async Task Logs_the_refusal_and_still_rethrows_it()
    {
        // The part that matters most: a behavior that swallowed this would be a worse bug than
        // the one having no log line at all was.
        var logger = new FakeLogger<PurchaseAttemptLoggingBehavior<AddToCartCommand, CartDto>>();
        var behavior = BehaviorFor(logger);
        var thrown = new ConflictException("This event is fully booked.", TicketErrorCodes.FullyBooked);

        RequestHandlerDelegate<CartDto> next = _ => throw thrown;

        var caught = await Assert.ThrowsAsync<ConflictException>(
            () => behavior.Handle(new AddToCartCommand(EventId, 2), next, CancellationToken.None));

        Assert.Same(thrown, caught);
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Information, entry.Level);
        Assert.Contains(TicketErrorCodes.FullyBooked, entry.Message);
    }

    /// <summary>
    /// The gap this behavior actually had, found in review: registered innermost of the
    /// pipeline, it sat behind <c>ValidationBehavior</c> - so a request refused before it ever
    /// reached a handler (a tampered quantity, an oversized party) threw before this behavior's
    /// own <c>next()</c> was ever called, and nothing was logged for the most tampered-looking
    /// requests of all. Registered outermost instead, it sees the raw request and the thrown
    /// <see cref="ValidationException"/> both.
    /// </summary>
    [Fact]
    public async Task Logs_a_validation_refusal_and_still_rethrows_it()
    {
        var logger = new FakeLogger<PurchaseAttemptLoggingBehavior<AddToCartCommand, CartDto>>();
        var behavior = BehaviorFor(logger);
        var thrown = new ValidationException([new ValidationFailure("Quantity", "must be between 1 and 10")]);

        RequestHandlerDelegate<CartDto> next = _ => throw thrown;

        var caught = await Assert.ThrowsAsync<ValidationException>(
            () => behavior.Handle(new AddToCartCommand(EventId, 11), next, CancellationToken.None));

        Assert.Same(thrown, caught);
        var entry = Assert.Single(logger.Entries);
        Assert.Contains("refused", entry.Message);
        Assert.Contains(nameof(ValidationException), entry.Message);
    }

    /// <summary>
    /// <see cref="ValidationException"/> and <see cref="NotFoundException"/> never carry an
    /// <c>ErrorCode</c> the way a <see cref="ConflictException"/> does - this pins that the
    /// missing code is left out of the line rather than rendered as the literal text "(null)".
    /// </summary>
    [Fact]
    public async Task Omits_the_error_code_entirely_when_the_exception_does_not_carry_one()
    {
        var logger = new FakeLogger<PurchaseAttemptLoggingBehavior<AddToCartCommand, CartDto>>();
        var behavior = BehaviorFor(logger);

        RequestHandlerDelegate<CartDto> next = _ => throw new ValidationException("bad request");

        await Assert.ThrowsAsync<ValidationException>(
            () => behavior.Handle(new AddToCartCommand(EventId, 11), next, CancellationToken.None));

        var entry = Assert.Single(logger.Entries);
        Assert.DoesNotContain("null", entry.Message, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith($"{nameof(ValidationException)}.", entry.Message);
    }

    [Fact]
    public async Task Logs_nothing_for_a_request_it_does_not_recognize()
    {
        // Cheap for every other request in the pipeline is the whole point of matching on
        // type rather than touching the four handlers - this is what proves that claim.
        var logger = new FakeLogger<PurchaseAttemptLoggingBehavior<PingRequest, string>>();
        var behavior = new PurchaseAttemptLoggingBehavior<PingRequest, string>(
            new FakeCurrentUser(UserId, UserRole.Participant), logger);

        var result = await behavior.Handle(new PingRequest(), _ => Task.FromResult("pong"), CancellationToken.None);

        Assert.Equal("pong", result);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task Never_logs_an_attendees_own_details()
    {
        const string marker = "Zzyzx-Marker-Surname";

        var logger = new FakeLogger<PurchaseAttemptLoggingBehavior<RegisterForEventCommand, IReadOnlyList<TicketDetailsDto>>>();
        var behavior = new PurchaseAttemptLoggingBehavior<RegisterForEventCommand, IReadOnlyList<TicketDetailsDto>>(
            new FakeCurrentUser(UserId, UserRole.Participant), logger);

        var command = new RegisterForEventCommand(
            EventId, [new AttendeeDetails("Pat", marker, null, null, null, "12345678901")]);

        await behavior.Handle(command, _ => Task.FromResult<IReadOnlyList<TicketDetailsDto>>([]), CancellationToken.None);

        Assert.Single(logger.Entries);
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains(marker));
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains("12345678901"));
    }

    /// <summary>
    /// The earlier tests in this file call <see cref="PurchaseAttemptLoggingBehavior{TRequest,TResponse}.Handle"/>
    /// directly, which proves the <c>catch</c> clause but nothing about where
    /// <c>DependencyInjection.AddApplication</c> actually registers this behavior in the
    /// pipeline - found in review: moving the registration back to its original position,
    /// behind <c>ValidationBehavior</c>, left the whole suite green including those two, since
    /// none of them build the pipeline the real way. This test resolves the registrations
    /// <c>AddApplication</c> makes and checks the one fact that matters - this behavior comes
    /// before <c>ValidationBehavior</c> in that list - because
    /// <c>Microsoft.Extensions.DependencyInjection</c> returns <c>IEnumerable&lt;IPipelineBehavior&lt;,&gt;&gt;</c>
    /// in registration order, and MediatR wraps them in that same order, first-registered
    /// outermost.
    /// </summary>
    [Fact]
    public void Is_registered_before_ValidationBehavior_so_it_sees_a_request_validation_would_refuse()
    {
        var services = new ServiceCollection();
        services.AddApplication();

        var pipelineBehaviors = services
            .Where(descriptor => descriptor.ServiceType == typeof(IPipelineBehavior<,>))
            .Select(descriptor => descriptor.ImplementationType)
            .ToList();

        var purchaseLoggingIndex = pipelineBehaviors.IndexOf(typeof(PurchaseAttemptLoggingBehavior<,>));
        var validationIndex = pipelineBehaviors.IndexOf(typeof(ValidationBehavior<,>));

        Assert.True(purchaseLoggingIndex >= 0, "PurchaseAttemptLoggingBehavior is not registered at all.");
        Assert.True(validationIndex >= 0, "ValidationBehavior is not registered at all.");
        Assert.True(
            purchaseLoggingIndex < validationIndex,
            "PurchaseAttemptLoggingBehavior must be registered before ValidationBehavior - " +
            "otherwise a request validation refuses never reaches it at all.");
    }

    public sealed record PingRequest : IRequest<string>;
}
