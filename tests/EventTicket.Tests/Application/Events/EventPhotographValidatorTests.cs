using EventTicket.Application.Features.Events.Commands.CreateEvent;
using EventTicket.Application.Features.Events.Commands.UpdateEvent;
using EventTicket.Domain.Rules;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Events;

/// <summary>
/// Both photographs are required, on create and on update (ADR-0212). Two rules rather than
/// one so a refusal names the photograph that is missing: an organizer told "an image is
/// required" on a form with two of them has to guess which.
///
/// Written against the validators rather than the handlers because that is where the answer
/// is decided - the handler never sees a request that fails here.
/// </summary>
public class EventPhotographValidatorTests
{
    private const string Cover = "https://cdn.example.com/events/cover.jpg";
    private const string Poster = "https://cdn.example.com/events/poster.jpg";

    private static CreateEventCommand CreateCommand(
        string coverImageUrl = Cover,
        string posterImageUrl = Poster) =>
        new(
            VenueId: EventWorld.MainHallId,
            CategoryId: EventWorld.SoftwareId,
            Title: "Angular and .NET Meetup",
            Description: "Hands-on sessions.",
            CoverImageUrl: coverImageUrl,
            PosterImageUrl: posterImageUrl,
            StartDate: EventWorld.At(10),
            EndDate: EventWorld.At(14),
            RegistrationStartDate: EventWorld.Now,
            RegistrationEndDate: EventWorld.At(10),
            Capacity: 100,
            Price: 0m,
            RequiredAttendeeFields: null);

    private static UpdateEventCommand UpdateCommand(
        string coverImageUrl = Cover,
        string posterImageUrl = Poster) =>
        new(
            Id: Guid.CreateVersion7(),
            VenueId: EventWorld.MainHallId,
            CategoryId: EventWorld.SoftwareId,
            Title: "Angular and .NET Meetup",
            Description: "Hands-on sessions.",
            CoverImageUrl: coverImageUrl,
            PosterImageUrl: posterImageUrl,
            StartDate: EventWorld.At(10),
            EndDate: EventWorld.At(14),
            RegistrationStartDate: EventWorld.Now,
            RegistrationEndDate: EventWorld.At(10),
            Capacity: 100,
            Price: 0m,
            RequiredAttendeeFields: null);

    private static string[] FailingProperties(
        FluentValidation.Results.ValidationResult result) =>
        [.. result.Errors.Select(error => error.PropertyName).Order()];

    // --- create ------------------------------------------------------------------------

    [Fact]
    public void Creating_with_both_photographs_is_accepted()
    {
        var result = new CreateEventCommandValidator().Validate(CreateCommand());

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Creating_without_a_cover_is_refused_and_names_the_cover()
    {
        var result = new CreateEventCommandValidator().Validate(CreateCommand(coverImageUrl: ""));

        Assert.False(result.IsValid);
        Assert.Equal(
            nameof(CreateEventCommand.CoverImageUrl),
            Assert.Single(FailingProperties(result)));
    }

    [Fact]
    public void Creating_without_a_poster_is_refused_and_names_the_poster()
    {
        var result = new CreateEventCommandValidator().Validate(CreateCommand(posterImageUrl: ""));

        Assert.False(result.IsValid);
        Assert.Equal(
            nameof(CreateEventCommand.PosterImageUrl),
            Assert.Single(FailingProperties(result)));
    }

    [Fact]
    public void Creating_with_neither_photograph_is_refused_for_both_separately()
    {
        var result = new CreateEventCommandValidator()
            .Validate(CreateCommand(coverImageUrl: "", posterImageUrl: ""));

        Assert.False(result.IsValid);
        Assert.Equal(
            [nameof(CreateEventCommand.CoverImageUrl), nameof(CreateEventCommand.PosterImageUrl)],
            FailingProperties(result));
    }

    /// <summary>
    /// The ordering question the handler's Cleaned() raised. A whitespace-only string used to
    /// pass validation and become null on the way to the column; NotEmpty treats it as empty,
    /// so it is refused here and Trimmed() is never handed a blank to turn into anything.
    /// Measured rather than assumed - this test is what says which way it goes.
    /// </summary>
    [Theory]
    [InlineData(" ")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void A_photograph_of_nothing_but_whitespace_is_refused(string blank)
    {
        var result = new CreateEventCommandValidator().Validate(CreateCommand(coverImageUrl: blank));

        Assert.False(result.IsValid);
        Assert.Equal(
            nameof(CreateEventCommand.CoverImageUrl),
            Assert.Single(FailingProperties(result)));
    }

    [Fact]
    public void A_url_at_the_length_limit_is_accepted()
    {
        var atTheLimit = new string('u', EventRules.MaxImageUrlLength);

        var result = new CreateEventCommandValidator().Validate(CreateCommand(coverImageUrl: atTheLimit));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void A_url_one_character_over_the_limit_is_refused()
    {
        var overTheLimit = new string('u', EventRules.MaxImageUrlLength + 1);

        var result = new CreateEventCommandValidator().Validate(CreateCommand(posterImageUrl: overTheLimit));

        Assert.False(result.IsValid);
        Assert.Equal(
            nameof(CreateEventCommand.PosterImageUrl),
            Assert.Single(FailingProperties(result)));
    }

    // --- update ------------------------------------------------------------------------

    [Fact]
    public void Updating_with_both_photographs_is_accepted()
    {
        var result = new UpdateEventCommandValidator().Validate(UpdateCommand());

        Assert.True(result.IsValid);
    }

    /// <summary>
    /// The sentence in #195: an update that blanks one is a 400, not a silent null. Before
    /// this rule the same request stored null and the page quietly lost its banner.
    /// </summary>
    [Fact]
    public void Blanking_the_cover_on_an_update_is_refused()
    {
        var result = new UpdateEventCommandValidator().Validate(UpdateCommand(coverImageUrl: ""));

        Assert.False(result.IsValid);
        Assert.Equal(
            nameof(UpdateEventCommand.CoverImageUrl),
            Assert.Single(FailingProperties(result)));
    }

    [Fact]
    public void Blanking_the_poster_on_an_update_is_refused()
    {
        var result = new UpdateEventCommandValidator().Validate(UpdateCommand(posterImageUrl: ""));

        Assert.False(result.IsValid);
        Assert.Equal(
            nameof(UpdateEventCommand.PosterImageUrl),
            Assert.Single(FailingProperties(result)));
    }

    [Fact]
    public void Replacing_only_the_poster_leaves_the_cover_rule_satisfied()
    {
        var result = new UpdateEventCommandValidator()
            .Validate(UpdateCommand(posterImageUrl: "https://cdn.example.com/events/new-poster.jpg"));

        Assert.True(result.IsValid);
    }

    [Fact]
    public void An_update_url_over_the_limit_is_refused()
    {
        var overTheLimit = new string('u', EventRules.MaxImageUrlLength + 1);

        var result = new UpdateEventCommandValidator().Validate(UpdateCommand(coverImageUrl: overTheLimit));

        Assert.False(result.IsValid);
        Assert.Equal(
            nameof(UpdateEventCommand.CoverImageUrl),
            Assert.Single(FailingProperties(result)));
    }
}
