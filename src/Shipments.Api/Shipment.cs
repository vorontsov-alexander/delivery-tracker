using System.Text.Json.Serialization;

namespace Shipments.Api;

internal sealed record Shipment(
    Guid TrackingNumber,
    string Origin,
    string Destination,
    ShipmentStatus Status,
    DateTimeOffset CreatedAt)
{
    public ShipmentStatus Status { get; private set; } = Status;

    public bool TryChangeStatus(ShipmentStatus nextStatus)
    {
        var allowed = (Status, nextStatus) is
            (ShipmentStatus.Created, ShipmentStatus.InTransit) or
            (ShipmentStatus.InTransit, ShipmentStatus.Delivered);

        if (!allowed)
            return false;

        Status = nextStatus;
        return true;
    }
}

[JsonConverter(typeof(JsonStringEnumConverter<ShipmentStatus>))]
internal enum ShipmentStatus
{
    Created,
    InTransit,
    Delivered
}
