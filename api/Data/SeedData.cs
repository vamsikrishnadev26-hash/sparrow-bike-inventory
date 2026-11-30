using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sparrow.Api.Domain;
using Sparrow.Api.Services;

namespace Sparrow.Api.Data;

/// <summary>
/// Realistic starting stock for a small bike shop. Several items start at or below
/// their reorder level so the low-stock filter and reorder list have something to show.
/// </summary>
public static class SeedData
{
    private static readonly ItemInput[] Items =
    [
        new("TUB-700-25", "Inner tube 700x25c (Presta)", "Parts", "A1", 899, 10, 24),
        new("TUB-29-24", "Inner tube 29x2.4 (Presta)", "Parts", "A1", 1199, 8, 6),
        new("TUB-26-21", "Inner tube 26x2.1 (Schrader)", "Parts", "A1", 899, 6, 12),
        new("TIR-ROAD-28", "Road tire 700x28c, folding", "Parts", "A2", 7499, 4, 4),
        new("TIR-MTB-29", "Trail tire 29x2.4, tubeless ready", "Parts", "A2", 8999, 2, 5),
        new("BRK-PAD-RES", "Disc brake pads, resin", "Parts", "B1", 2499, 6, 2),
        new("BRK-PAD-MET", "Disc brake pads, metallic", "Parts", "B1", 2999, 4, 7),
        new("CHN-11SP", "Chain, 11-speed", "Parts", "B2", 4499, 4, 9),
        new("CHN-12SP", "Chain, 12-speed", "Parts", "B2", 5999, 3, 0),
        new("CAS-11-34", "Cassette 11-speed 11-34T", "Parts", "B3", 8999, 2, 3),
        new("CBL-SHIFT", "Shift cable and housing kit", "Parts", "B4", 1999, 5, 15),
        new("BAR-TAPE-BLK", "Handlebar tape, black", "Accessories", "C1", 2499, 4, 8),
        new("CO2-16G-2", "CO2 cartridges 16g (2-pack)", "Accessories", "C2", 999, 12, 30),
        new("LGT-SET-USB", "USB light set, front and rear", "Accessories", "C3", 4999, 5, 3),
        new("LCK-U-STD", "U-lock, standard", "Accessories", "C4", 6999, 3, 6),
        new("HLM-M-BLK", "Commuter helmet, M, black", "Accessories", "D1", 8999, 2, 4),
        new("LUB-WET-120", "Chain lube, wet, 120 ml", "Accessories", "C5", 1499, 6, 18),
        new("SEAL-TL-500", "Tubeless sealant, 500 ml", "Accessories", "C5", 2999, 3, 1),
        new("TL-MULTI-16", "Multi-tool, 16 function", "Tools", "D2", 3499, 2, 5),
        new("TL-PATCH", "Patch kit", "Tools", "D2", 599, 8, 20),
        new("BK-HYB-M-2026", "Hybrid bike, medium (2026)", "Bikes", "Floor", 74999, 0, 2),
    ];

    // A little history so the item detail view isn't empty.
    private static readonly (string Sku, int Quantity, string Note)[] Sales =
    [
        ("TUB-700-25", 3, "Walk-in sale"),
        ("BRK-PAD-RES", 2, "Used on repair job"),
        ("CO2-16G-2", 4, "Walk-in sale"),
        ("LGT-SET-USB", 1, "Walk-in sale"),
    ];

    /// <summary>
    /// On a brand-new database, creates the demo accounts: one owner and one staff member.
    /// Passwords are hashed with ASP.NET Core Identity's PasswordHasher (never stored as plain text).
    /// </summary>
    public static async Task EnsureDefaultUsersAsync(
        AppDbContext db, IPasswordHasher<User> hasher, IEnumerable<(string Username, string Password, string Role)> accounts)
    {
        if (await db.Users.AnyAsync()) return;

        foreach (var (username, password, role) in accounts)
        {
            var user = new User { Username = username, Role = role };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
        }
        await db.SaveChangesAsync();
    }

    public static async Task ApplyAsync(InventoryService inventory)
    {
        var idsBySku = new Dictionary<string, int>();
        foreach (var input in Items)
        {
            var item = await inventory.CreateAsync(input);
            idsBySku[item.Sku] = item.Id;
        }

        foreach (var (sku, quantity, note) in Sales)
        {
            // Receive the sold amount first so the quantities above stay as listed.
            await inventory.RecordMovementAsync(idsBySku[sku], MovementTypes.Receive, quantity, "Supplier delivery");
            await inventory.RecordMovementAsync(idsBySku[sku], MovementTypes.Sell, quantity, note);
        }
    }
}
