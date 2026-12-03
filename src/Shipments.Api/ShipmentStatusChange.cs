namespace Shipments.Api;

internal sealed record ShipmentStatusChange(Guid TrackingNumber, ShipmentStatus Status, DateTimeOffset ChangedAt)
{
    public long Id { get; private set; }
    public DateTimeOffset? PublishedAt { get; set; }
}
