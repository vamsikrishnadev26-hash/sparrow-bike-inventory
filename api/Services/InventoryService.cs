using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Sparrow.Api.Data;
using Sparrow.Api.Domain;

namespace Sparrow.Api.Services;

public class NotFoundException(string message) : Exception(message);
public class ConflictException(string message) : Exception(message);

/// <summary>Validated input for creating or editing an item.</summary>
public record ItemInput(
    string Sku,
    string Name,
    string Category,
    string Location,
    int PriceCents,
    int ReorderLevel,
    int Quantity);

/// <summary>
/// All inventory business rules live here. The endpoints only validate input and map
/// results and exceptions to HTTP, so these rules can be tested without HTTP.
/// </summary>
public class InventoryService(AppDbContext db, TimeProvider clock)
{
    public async Task<List<Item>> ListAsync(string? search, string? category, bool lowStockOnly)
    {
        var query = db.Items.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            query = query.Where(i => EF.Functions.Like(i.Name, pattern) || EF.Functions.Like(i.Sku, pattern));
        }
        if (!string.IsNullOrEmpty(category))
        {
            query = query.Where(i => i.Category == category);
        }
        if (lowStockOnly)
        {
            query = query.Where(i => i.ReorderLevel > 0 && i.Quantity <= i.ReorderLevel);
        }

        return await query.OrderBy(i => i.Name).ToListAsync();
    }

    /// <summary>The item plus its 50 most recent stock movements, newest first.</summary>
    public async Task<(Item Item, List<StockMovement> Movements)> GetAsync(int id)
    {
        var item = await db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.Id == id)
            ?? throw new NotFoundException($"Item {id} not found");

        var movements = await db.StockMovements.AsNoTracking()
            .Where(m => m.ItemId == id)
            .OrderByDescending(m => m.Id)
            .Take(50)
            .ToListAsync();

        return (item, movements);
    }

    public async Task<Item> CreateAsync(ItemInput input, string createdBy = "system")
    {
        if (await db.Items.AnyAsync(i => i.Sku == input.Sku))
        {
            throw new ConflictException($"SKU {input.Sku} already exists");
        }

        var now = clock.GetUtcNow();
        var item = new Item
        {
            Sku = input.Sku,
            Name = input.Name,
            Category = input.Category,
            Location = input.Location,
            PriceCents = input.PriceCents,
            ReorderLevel = input.ReorderLevel,
            Quantity = input.Quantity,
            CreatedAt = now,
            UpdatedAt = now,
        };

        // Opening stock is recorded as a delivery so the history explains every unit.
        if (input.Quantity > 0)
        {
            item.Movements.Add(new StockMovement
            {
                Type = MovementTypes.Receive,
                QuantityChange = input.Quantity,
                QuantityAfter = input.Quantity,
                Note = "Opening stock",
                CreatedBy = createdBy,
                CreatedAt = now,
            });
        }

        db.Items.Add(item);
        await SaveAsync(input.Sku);
        return item;
    }

    /// <summary>Edits the item's details. Quantity is deliberately not editable here.</summary>
    public async Task<Item> UpdateAsync(int id, ItemInput input)
    {
        var item = await db.Items.FirstOrDefaultAsync(i => i.Id == id)
            ?? throw new NotFoundException($"Item {id} not found");

        if (await db.Items.AnyAsync(i => i.Sku == input.Sku && i.Id != id))
        {
            throw new ConflictException($"SKU {input.Sku} already exists");
        }

        item.Sku = input.Sku;
        item.Name = input.Name;
        item.Category = input.Category;
        item.Location = input.Location;
        item.PriceCents = input.PriceCents;
        item.ReorderLevel = input.ReorderLevel;
        item.UpdatedAt = clock.GetUtcNow();

        await SaveAsync(input.Sku);
        return item;
    }

    /// <summary>
    /// RECEIVE adds stock, SELL removes it, ADJUST sets it to a counted amount.
    /// The quantity update and the history row are saved in one transaction,
    /// and stock can never go below zero.
    /// </summary>
    public async Task RecordMovementAsync(int id, string type, int quantity, string note, string createdBy = "system")
    {
        await using var transaction = await db.Database.BeginTransactionAsync();

        var item = await db.Items.FirstOrDefaultAsync(i => i.Id == id)
            ?? throw new NotFoundException($"Item {id} not found");

        var change = type switch
        {
            MovementTypes.Receive => quantity,
            MovementTypes.Sell => -quantity,
            MovementTypes.Adjust => quantity - item.Quantity,
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, "Unknown movement type"),
        };

        var after = item.Quantity + change;
        if (after < 0)
        {
            throw new ConflictException($"Only {item.Quantity} of {item.Name} in stock");
        }

        var now = clock.GetUtcNow();
        item.Quantity = after;
        item.UpdatedAt = now;
        db.StockMovements.Add(new StockMovement
        {
            ItemId = id,
            Type = type,
            QuantityChange = change,
            QuantityAfter = after,
            Note = note,
            CreatedBy = createdBy,
            CreatedAt = now,
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    /// <summary>Items at or below their reorder level, most urgent first.</summary>
    public async Task<List<Item>> ReorderListAsync()
    {
        return await db.Items.AsNoTracking()
            .Where(i => i.ReorderLevel > 0 && i.Quantity <= i.ReorderLevel)
            .OrderBy(i => i.Quantity - i.ReorderLevel)
            .ThenBy(i => i.Name)
            .ToListAsync();
    }

    /// <summary>Brings stock back up to twice the reorder level.</summary>
    public static int SuggestedOrder(Item item) => item.ReorderLevel * 2 - item.Quantity;

    private async Task SaveAsync(string sku)
    {
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            // Unique constraint hit by a concurrent request that passed the check above.
            throw new ConflictException($"SKU {sku} already exists");
        }
    }
}
