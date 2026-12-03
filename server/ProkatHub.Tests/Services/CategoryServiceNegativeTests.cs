using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;

namespace ProkatHub.Tests.Services;

/// <summary>Negative counterparts of <see cref="CategoryServiceTests"/>.</summary>
public class CategoryServiceNegativeTests
{
    private readonly ICategoryRepository _repository = Substitute.For<ICategoryRepository>();
    private readonly CategoryService _service;

    public CategoryServiceNegativeTests() => _service = new CategoryService(_repository, NullLogger<CategoryService>.Instance);

    // Counterpart of Slug_is_made_from_the_name.
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("!!! ???")]
    [InlineData("Õõ Ää")]
    public void Name_without_latin_letters_or_digits_gives_no_slug(string? name)
    {
        Assert.Equal(string.Empty, CategoryService.ToSlug(name));
    }

    // Counterpart of List_counts_active_items_and_gives_zero_to_empty_categories.
    [Fact]
    public async Task Counts_for_categories_that_do_not_exist_are_not_shown()
    {
        _repository.GetAllAsync(Arg.Any<CancellationToken>()).Returns([new Category { Id = 1, Name = "Cameras", Slug = "cameras" }]);
        _repository.CountActiveItemsAsync(Arg.Any<CancellationToken>()).Returns(new Dictionary<int, int> { [99] = 7 });

        var result = await _service.GetAllAsync();

        Assert.Equal(0, Assert.Single(result).ItemCount);
    }

    // Counterpart of Create_without_slug_uses_one_made_from_the_name.
    [Theory]
    [InlineData("&&", null)]
    [InlineData("!!!", "   ")]
    public async Task Create_whose_name_gives_no_slug_is_a_validation_error(string name, string? slug)
    {
        var error = await Assert.ThrowsAsync<RequestValidationException>(
            () => _service.CreateAsync(new CategoryRequest(name, slug, null)));

        Assert.Contains(nameof(CategoryRequest.Slug), error.Errors.Keys);
        _repository.DidNotReceive().Add(Arg.Any<Category>());
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Create_with_a_name_in_use_is_a_conflict.
    [Fact]
    public async Task Name_in_use_with_extra_spaces_is_still_a_conflict()
    {
        _repository.FindDuplicatesAsync("Cameras", "cameras", null, Arg.Any<CancellationToken>()).Returns((true, true));

        var error = await Assert.ThrowsAsync<ConflictException>(
            () => _service.CreateAsync(new CategoryRequest("   Cameras   ", null, null)));

        Assert.Equal(nameof(CategoryRequest.Name), error.Field);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Create_with_a_slug_in_use_is_a_conflict_about_the_slug.
    [Fact]
    public async Task Slug_in_use_with_extra_spaces_is_still_a_conflict()
    {
        _repository.FindDuplicatesAsync("Photo", "cameras", null, Arg.Any<CancellationToken>()).Returns((false, true));

        var error = await Assert.ThrowsAsync<ConflictException>(
            () => _service.CreateAsync(new CategoryRequest("Photo", "  cameras ", null)));

        Assert.Equal(nameof(CategoryRequest.Slug), error.Field);
    }

    // Counterpart of Update_ignores_the_category_itself_when_looking_for_duplicates.
    [Fact]
    public async Task Update_to_the_name_of_another_category_is_a_conflict_and_changes_nothing()
    {
        var category = new Category { Id = 3, Name = "Audio", Slug = "audio" };
        _repository.GetByIdAsync(3, Arg.Any<CancellationToken>()).Returns(category);
        _repository.FindDuplicatesAsync("Cameras", "cameras", 3, Arg.Any<CancellationToken>()).Returns((true, true));

        await Assert.ThrowsAsync<ConflictException>(() => _service.UpdateAsync(3, new CategoryRequest("Cameras", null, null)));

        Assert.Equal("Audio", category.Name);
        Assert.Equal("audio", category.Slug);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Update_of_missing_category_throws_not_found.
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Update_with_an_id_that_cannot_exist_is_not_found(int id)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.UpdateAsync(id, new CategoryRequest("Audio", null, null)));
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Delete_of_category_with_items_is_a_conflict.
    [Fact]
    public async Task Delete_of_missing_category_is_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(42));
        _repository.DidNotReceive().Remove(Arg.Any<Category>());
    }

    // Counterpart of Delete_removes_an_empty_category.
    [Theory]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    public async Task Delete_with_an_id_that_cannot_exist_does_not_look_for_items(int id)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(id));
        await _repository.DidNotReceive().HasItemsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
