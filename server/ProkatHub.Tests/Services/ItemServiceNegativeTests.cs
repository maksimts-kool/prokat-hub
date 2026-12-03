using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProkatHub.Api.Domain;
using ProkatHub.Api.Dtos;
using ProkatHub.Api.Infrastructure;
using ProkatHub.Api.Repositories;
using ProkatHub.Api.Services;
using ProkatHub.Tests.Support;

namespace ProkatHub.Tests.Services;

/// <summary>Negative counterparts of <see cref="ItemServiceTests"/>.</summary>
public class ItemServiceNegativeTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 12, 9, 30, 0, TimeSpan.Zero);

    private readonly IItemRepository _repository = Substitute.For<IItemRepository>();
    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly IRentalRepository _rentals = Substitute.For<IRentalRepository>();
    private readonly ItemService _service;

    public ItemServiceNegativeTests() => _service = new ItemService(
        _repository, _categories, _rentals, new FixedTimeProvider(Now), NullLogger<ItemService>.Instance);

    private static Item Camera(int id) => new()
    {
        Id = id,
        Name = $"Camera {id}",
        Brand = "Sony",
        Description = "Mirrorless camera",
        CategoryId = 1,
        Category = new Category { Id = 1, Name = "Cameras", Slug = "cameras" },
        DailyPrice = 45m,
        Deposit = 800m,
    };

    private static ItemRequest Request(int categoryId = 1) => new(
        categoryId, "Sony ZV-E10 II", "Sony", "Vlogging camera", ["https://example.test/zv-e10.png"], 20m, 300m, 30m);

    // Counterpart of Page_passes_the_query_to_the_repository_and_maps_the_result.
    [Fact]
    public async Task Page_with_reversed_dates_is_a_validation_error_and_reads_nothing()
    {
        var query = new ItemListQuery { From = new(2026, 11, 26), To = new(2026, 11, 20) };

        await Assert.ThrowsAsync<RequestValidationException>(() => _service.GetPageAsync(query));
        await _repository.DidNotReceiveWithAnyArgs().GetPageAsync(default!, default);
    }

    // Counterpart of Page_without_dates_leaves_availability_empty_and_does_not_check_rentals.
    [Fact]
    public async Task Page_with_only_one_date_does_not_claim_any_availability()
    {
        var query = new ItemListQuery { From = new(2026, 11, 20) };
        _repository.GetPageAsync(query, Arg.Any<CancellationToken>()).Returns(([Camera(1)], 1));

        var result = await _service.GetPageAsync(query);

        Assert.Null(result.Items[0].IsAvailable);
        await _rentals.DidNotReceiveWithAnyArgs().GetTakenItemIdsAsync(default!, default, default, default, default);
    }

    // Counterpart of Page_with_dates_marks_the_items_taken_on_those_days.
    [Fact]
    public async Task Page_with_both_dates_in_the_past_is_a_validation_error()
    {
        var query = new ItemListQuery { From = new(2026, 11, 1), To = new(2026, 11, 3) };

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => _service.GetPageAsync(query));

        Assert.Contains(nameof(ItemListQuery.From), error.Errors.Keys);
        await _rentals.DidNotReceiveWithAnyArgs().GetTakenItemIdsAsync(default!, default, default, default, default);
    }

    // Counterpart of Page_with_dates_in_the_past_is_a_validation_error.
    [Fact]
    public async Task Page_starting_on_the_first_possible_day_is_a_validation_error()
    {
        var query = new ItemListQuery { From = DateOnly.MinValue, To = new(2026, 11, 13) };

        await Assert.ThrowsAsync<RequestValidationException>(() => _service.GetPageAsync(query));
    }

    // Counterpart of Missing_item_throws_not_found.
    [Theory]
    [InlineData(0)]
    [InlineData(-7)]
    public async Task Item_id_that_cannot_exist_is_not_found(int id)
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.GetByIdAsync(id));
    }

    // Counterpart of Create_trims_the_fields_and_returns_the_new_item_with_its_category.
    [Fact]
    public async Task Create_in_a_missing_category_adds_nothing()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _service.CreateAsync(Request(categoryId: 0)));

        _repository.DidNotReceive().Add(Arg.Any<Item>());
    }

    // Counterpart of Create_with_unknown_category_is_a_validation_error.
    [Fact]
    public async Task Update_to_a_missing_category_is_a_validation_error_and_leaves_the_item_unchanged()
    {
        var camera = Camera(5);
        _repository.GetForUpdateAsync(5, Arg.Any<CancellationToken>()).Returns(camera);

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => _service.UpdateAsync(5, Request(categoryId: 77)));

        Assert.Contains(nameof(ItemRequest.CategoryId), error.Errors.Keys);
        Assert.Equal("Camera 5", camera.Name);
        Assert.Equal(1, camera.CategoryId);
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Update_of_missing_item_throws_not_found.
    [Fact]
    public async Task Update_with_id_zero_is_not_found_and_saves_nothing()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.UpdateAsync(0, Request()));
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Delete_retires_the_item_instead_of_removing_it.
    [Fact]
    public async Task Delete_of_missing_item_is_not_found_and_saves_nothing()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(42));
        await _repository.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // Counterpart of Delete_of_item_with_open_rentals_is_a_conflict.
    [Fact]
    public async Task Delete_with_a_negative_id_does_not_look_for_rentals()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.DeleteAsync(-1));
        await _rentals.DidNotReceive().HasOpenRentalsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
    }
}
