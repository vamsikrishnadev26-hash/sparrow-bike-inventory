using Microsoft.EntityFrameworkCore;
using Sparrow.Api.Domain;

namespace Sparrow.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Item> Items => Set<Item>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Item>(item =>
        {
            // Check constraints are a last line of defence: the service already enforces these rules.
            item.ToTable("Items", table =>
            {
                table.HasCheckConstraint("CK_Items_Quantity", "\"Quantity\" >= 0");
                table.HasCheckConstraint("CK_Items_PriceCents", "\"PriceCents\" >= 0");
                table.HasCheckConstraint("CK_Items_ReorderLevel", "\"ReorderLevel\" >= 0");
            });

            // NOCASE makes SKU uniqueness, lookups and name sorting case-insensitive.
            item.Property(i => i.Sku).HasMaxLength(32).UseCollation("NOCASE");
            item.HasIndex(i => i.Sku).IsUnique();
            item.Property(i => i.Name).HasMaxLength(100).UseCollation("NOCASE");
            item.Property(i => i.Category).HasMaxLength(20);
            item.Property(i => i.Location).HasMaxLength(40);
        });

        modelBuilder.Entity<StockMovement>(movement =>
        {
            movement.Property(m => m.Type).HasMaxLength(10);
            movement.Property(m => m.Note).HasMaxLength(200);
            movement.HasOne(m => m.Item)
                .WithMany(i => i.Movements)
                .HasForeignKey(m => m.ItemId);
            movement.HasIndex(m => m.ItemId);
        });

        modelBuilder.Entity<User>(user =>
        {
            user.Property(u => u.Username).HasMaxLength(50).UseCollation("NOCASE");
            user.HasIndex(u => u.Username).IsUnique();
            user.Property(u => u.Role).HasMaxLength(10);
        });
    }
}
