using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Sparrow.Api.Data;
using Sparrow.Api.Domain;
using Sparrow.Api.Services;

namespace Sparrow.Api.Tests;

/// <summary>Business rules, tested directly against a real (in-memory) SQLite database.</summary>
public sealed class InventoryServiceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly AppDbContext _db;
    private readonly InventoryService _inventory;

    public InventoryServiceTests()
    {
        _connection.Open(); // an in-memory database lives as long as its connection
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _inventory = new InventoryService(_db, TimeProvider.System);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static ItemInput Tube(string sku = "TUB-1", int quantity = 10, int reorderLevel = 5, string category = "Parts") =>
        new(sku, "Inner tube", category, "A1", 899, reorderLevel, quantity);

    [Fact]
    public async Task Create_records_opening_stock_as_a_receive_movement()
    {
        var item = await _inventory.CreateAsync(Tube());

        var (detail, movements) = await _inventory.GetAsync(item.Id);
        Assert.Equal(10, detail.Quantity);
        var movement = Assert.Single(movements);
        Assert.Equal(MovementTypes.Receive, movement.Type);
        Assert.Equal(10, movement.QuantityChange);
    }

    [Fact]
    public async Task Create_with_zero_stock_records_no_movement()
    {
        var item = await _inventory.CreateAsync(Tube(quantity: 0));

        var (_, movements) = await _inventory.GetAsync(item.Id);
        Assert.Empty(movements);
    }

    [Fact]
    public async Task Create_rejects_duplicate_sku_ignoring_case()
    {
        await _inventory.CreateAsync(Tube("TUB-1"));

        await Assert.ThrowsAsync<ConflictException>(() => _inventory.CreateAsync(Tube("tub-1")));
    }

    [Fact]
    public async Task Receive_adds_and_sell_removes_stock()
    {
        var item = await _inventory.CreateAsync(Tube());

        await _inventory.RecordMovementAsync(item.Id, MovementTypes.Receive, 5, "");
        await _inventory.RecordMovementAsync(item.Id, MovementTypes.Sell, 3, "");

        var (detail, movements) = await _inventory.GetAsync(item.Id);
        Assert.Equal(12, detail.Quantity);
        Assert.Equal(12, movements[0].QuantityAfter);
    }

    [Fact]
    public async Task Cannot_sell_more_than_in_stock_and_nothing_changes()
    {
        var item = await _inventory.CreateAsync(Tube());

        await Assert.ThrowsAsync<ConflictException>(() =>
            _inventory.RecordMovementAsync(item.Id, MovementTypes.Sell, 11, ""));

        _db.ChangeTracker.Clear();
        var (detail, movements) = await _inventory.GetAsync(item.Id);
        Assert.Equal(10, detail.Quantity);
        Assert.Single(movements);
    }

    [Fact]
    public async Task Adjust_sets_stock_to_counted_amount_and_records_the_difference()
    {
        var item = await _inventory.CreateAsync(Tube());

        await _inventory.RecordMovementAsync(item.Id, MovementTypes.Adjust, 7, "Shelf count");

        var (detail, movements) = await _inventory.GetAsync(item.Id);
        Assert.Equal(7, detail.Quantity);
        Assert.Equal(-3, movements[0].QuantityChange);
    }

    [Fact]
    public async Task Movement_on_unknown_item_throws_not_found()
    {
        await Assert.ThrowsAsync<NotFoundException>(() =>
            _inventory.RecordMovementAsync(999, MovementTypes.Receive, 1, ""));
    }

    [Fact]
    public async Task Item_is_low_when_quantity_reaches_reorder_level()
    {
        var item = await _inventory.CreateAsync(Tube(quantity: 10, reorderLevel: 5));
        Assert.False(item.IsLowStock);

        await _inventory.RecordMovementAsync(item.Id, MovementTypes.Sell, 5, "");

        var (detail, _) = await _inventory.GetAsync(item.Id);
        Assert.True(detail.IsLowStock);
    }

    [Fact]
    public async Task Items_with_reorder_level_zero_are_never_flagged()
    {
        await _inventory.CreateAsync(Tube("BIKE-1", quantity: 0, reorderLevel: 0, category: "Bikes"));

        Assert.Empty(await _inventory.ReorderListAsync());
    }

    [Fact]
    public async Task Reorder_list_is_most_urgent_first_with_suggested_quantity()
    {
        await _inventory.CreateAsync(Tube("A", quantity: 4, reorderLevel: 5)); // 1 under
        await _inventory.CreateAsync(Tube("B", quantity: 0, reorderLevel: 3)); // 3 under
        await _inventory.CreateAsync(Tube("C", quantity: 9, reorderLevel: 5)); // fine

        var list = await _inventory.ReorderListAsync();

        Assert.Equal(new[] { "B", "A" }, list.Select(i => i.Sku));
        Assert.Equal(new[] { 6, 6 }, list.Select(InventoryService.SuggestedOrder));
    }

    [Fact]
    public async Task List_filters_by_search_category_and_low_stock()
    {
        await _inventory.CreateAsync(Tube("TUB-1"));
        await _inventory.CreateAsync(new ItemInput("LCK-1", "U-lock", "Accessories", "C4", 6999, 2, 1));

        Assert.Single(await _inventory.ListAsync("tube", null, false));
        Assert.Single(await _inventory.ListAsync("lck", null, false));
        Assert.Equal("LCK-1", Assert.Single(await _inventory.ListAsync(null, "Accessories", false)).Sku);
        Assert.Equal("LCK-1", Assert.Single(await _inventory.ListAsync(null, null, true)).Sku);
    }
}
