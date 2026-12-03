using System.Text.Json.Serialization;

namespace Shipments.Api;

internal sealed record Shipment(
    Guid TrackingNumber,
    string Origin,
    string Destination,
    ShipmentStatus Status,
    DateTimeOffset CreatedAt);

[JsonConverter(typeof(JsonStringEnumConverter<ShipmentStatus>))]
internal enum ShipmentStatus
{
    Created
}
