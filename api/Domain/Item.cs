using System.ComponentModel.DataAnnotations.Schema;

namespace Sparrow.Api.Domain;

public static class Categories
{
    public static readonly string[] All = ["Parts", "Accessories", "Tools", "Bikes"];
}

public static class MovementTypes
{
    public const string Receive = "RECEIVE";
    public const string Sell = "SELL";
    public const string Adjust = "ADJUST";

    public static readonly string[] All = [Receive, Sell, Adjust];
}

public class Item
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Location { get; set; } = "";
    public int PriceCents { get; set; }

    /// <summary>Only changed through stock movements, never edited directly.</summary>
    public int Quantity { get; set; }

    public int ReorderLevel { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public List<StockMovement> Movements { get; set; } = [];

    /// <summary>
    /// Low when at or below the reorder level. A reorder level of 0 means
    /// "don't restock automatically" (e.g. a one-off bike on the floor).
    /// </summary>
    [NotMapped]
    public bool IsLowStock => ReorderLevel > 0 && Quantity <= ReorderLevel;
}

/// <summary>One change to an item's quantity. Together they form the item's audit trail.</summary>
public class StockMovement
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public Item? Item { get; set; }
    public string Type { get; set; } = "";
    public int QuantityChange { get; set; }
    public int QuantityAfter { get; set; }
    public string Note { get; set; } = "";

    /// <summary>Username of the person who made the change ("system" for sample data).</summary>
    public string CreatedBy { get; set; } = "";

    public DateTimeOffset CreatedAt { get; set; }
}
