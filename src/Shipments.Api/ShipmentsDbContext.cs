using Microsoft.EntityFrameworkCore;

namespace Shipments.Api;

internal sealed class ShipmentsDbContext(DbContextOptions<ShipmentsDbContext> options) : DbContext(options)
{
    public DbSet<Shipment> Shipments => Set<Shipment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var shipment = modelBuilder.Entity<Shipment>();
        shipment.ToTable("shipments");
        shipment.HasKey(entry => entry.TrackingNumber);
        shipment.Property(entry => entry.TrackingNumber).ValueGeneratedNever();
        shipment.Property(entry => entry.Status).HasConversion<string>();
    }
}
