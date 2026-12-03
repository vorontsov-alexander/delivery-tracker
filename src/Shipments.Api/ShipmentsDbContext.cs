using Microsoft.EntityFrameworkCore;

namespace Shipments.Api;

internal sealed class ShipmentsDbContext(DbContextOptions<ShipmentsDbContext> options) : DbContext(options)
{
    public DbSet<Shipment> Shipments => Set<Shipment>();
    public DbSet<ShipmentStatusChange> StatusChanges => Set<ShipmentStatusChange>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var shipment = modelBuilder.Entity<Shipment>();
        shipment.ToTable("shipments");
        shipment.HasKey(entry => entry.TrackingNumber);
        shipment.Property(entry => entry.TrackingNumber).ValueGeneratedNever();
        shipment.Property(entry => entry.Status).HasConversion<string>().IsConcurrencyToken();

        var statusChange = modelBuilder.Entity<ShipmentStatusChange>();
        statusChange.ToTable("shipment_status_history");
        statusChange.HasKey(change => change.Id);
        statusChange.HasIndex(change => change.Id).HasFilter("\"PublishedAt\" IS NULL");
        statusChange.Property(change => change.Status).HasConversion<string>();
        statusChange.HasOne<Shipment>().WithMany().HasForeignKey(change => change.TrackingNumber);
    }
}
