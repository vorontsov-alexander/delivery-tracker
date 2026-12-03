using System.Collections.Concurrent;
using Shipments.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();

var app = builder.Build();
var shipments = new ConcurrentDictionary<Guid, Shipment>();

app.MapHealthChecks("/health");

app.MapPost("/shipments", (CreateShipmentRequest request) =>
{
    var errors = new Dictionary<string, string[]>();
    if (string.IsNullOrWhiteSpace(request.Origin))
        errors["origin"] = ["Origin is required."];
    if (string.IsNullOrWhiteSpace(request.Destination))
        errors["destination"] = ["Destination is required."];
    if (errors.Count > 0)
        return Results.ValidationProblem(errors);

    Shipment shipment;
    do
    {
        shipment = new Shipment(
            Guid.NewGuid(), request.Origin!.Trim(), request.Destination!.Trim(),
            ShipmentStatus.Created, DateTimeOffset.UtcNow);
    } while (!shipments.TryAdd(shipment.TrackingNumber, shipment));

    return Results.CreatedAtRoute("GetShipment", new { shipment.TrackingNumber }, shipment);
});

app.MapGet("/shipments/{trackingNumber:guid}", (Guid trackingNumber) =>
    shipments.TryGetValue(trackingNumber, out var shipment)
        ? Results.Ok(shipment)
        : Results.NotFound())
    .WithName("GetShipment");

app.Run();

file sealed record CreateShipmentRequest(string? Origin = null, string? Destination = null);
