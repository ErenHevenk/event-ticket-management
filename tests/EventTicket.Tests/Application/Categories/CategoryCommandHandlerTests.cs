using EventTicket.Application.Common.Exceptions;
using EventTicket.Application.Features.Categories.Commands.CreateCategory;
using EventTicket.Application.Features.Categories.Commands.UpdateCategory;
using EventTicket.Domain.Entities;
using EventTicket.Infrastructure.Persistence;
using EventTicket.Tests.TestSupport;
using Xunit;

namespace EventTicket.Tests.Application.Categories;

/// <summary>
/// The vocabulary must not grow near-duplicates. "Software" and "software" would render as
/// two filters meaning one thing, so the comparison ignores case even though the stored
/// name keeps the casing it was given.
/// </summary>
public class CategoryCommandHandlerTests
{
    private static readonly Guid SoftwareId = Guid.CreateVersion7();
    private static readonly Guid MusicId = Guid.CreateVersion7();

    [Fact]
    public async Task Adds_a_category_and_keeps_the_casing_it_was_given()
    {
        await using var context = Arrange();
        var handler = new CreateCategoryCommandHandler(context);

        var result = await handler.Handle(
            new CreateCategoryCommand("  Business  "), CancellationToken.None);

        Assert.Equal("Business", result.Name);
        Assert.Equal(3, context.Categories.Count());
    }

    [Theory]
    [InlineData("Software")]
    [InlineData("software")]
    [InlineData("  SOFTWARE  ")]
    public async Task Refuses_a_name_that_is_already_in_the_vocabulary(string name)
    {
        await using var context = Arrange();
        var handler = new CreateCategoryCommandHandler(context);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new CreateCategoryCommand(name), CancellationToken.None));

        Assert.Equal(2, context.Categories.Count());
    }

    [Fact]
    public async Task Renames_a_category()
    {
        await using var context = Arrange();
        var handler = new UpdateCategoryCommandHandler(context);

        var result = await handler.Handle(
            new UpdateCategoryCommand(MusicId, "Live Music"), CancellationToken.None);

        Assert.Equal("Live Music", result.Name);
        Assert.Equal("Live Music", context.Categories.Single(c => c.Id == MusicId).Name);
    }

    [Fact]
    public async Task Refuses_a_rename_onto_a_name_another_category_already_holds()
    {
        await using var context = Arrange();
        var handler = new UpdateCategoryCommandHandler(context);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new UpdateCategoryCommand(MusicId, "software"), CancellationToken.None));

        Assert.Equal("Music", context.Categories.Single(c => c.Id == MusicId).Name);
    }

    [Fact]
    public async Task A_category_does_not_collide_with_itself()
    {
        // Re-saving the row, or only correcting its casing, is not a duplicate.
        await using var context = Arrange();
        var handler = new UpdateCategoryCommandHandler(context);

        var result = await handler.Handle(
            new UpdateCategoryCommand(SoftwareId, "SOFTWARE"), CancellationToken.None);

        Assert.Equal("SOFTWARE", result.Name);
    }

    [Fact]
    public async Task Reports_an_unknown_category_as_not_found()
    {
        await using var context = Arrange();
        var handler = new UpdateCategoryCommandHandler(context);

        await Assert.ThrowsAsync<NotFoundException>(() => handler.Handle(
            new UpdateCategoryCommand(Guid.CreateVersion7(), "Anything"), CancellationToken.None));
    }

    // -----------------------------------------------------------------------------------

    private static ApplicationDbContext Arrange()
    {
        var context = TestDatabase.Create();

        context.Categories.AddRange(
            new Category { Id = SoftwareId, Name = "Software" },
            new Category { Id = MusicId, Name = "Music" });

        context.SaveChanges();
        context.ChangeTracker.Clear();

        return context;
    }
}
