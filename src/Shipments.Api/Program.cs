using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;
using Shipments.Api;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Shipments")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Shipments to connect to PostgreSQL.");

builder.Services.AddDbContext<ShipmentsDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<IProducer<string, string>>(services =>
{
    var config = services.GetRequiredService<IConfiguration>();
    return new ProducerBuilder<string, string>(new ProducerConfig
    {
        BootstrapServers = config["Kafka:BootstrapServers"] ?? "localhost:9092",
        EnableIdempotence = true,
        MessageTimeoutMs = 5000
    }).Build();
});
builder.Services.AddHostedService<ShipmentStatusPublisher>();

var app = builder.Build();
app.MapHealthChecks("/health");

app.MapPost("/shipments", async (
    CreateShipmentRequest request, ShipmentsDbContext db, CancellationToken cancellationToken) =>
{
    var errors = new Dictionary<string, string[]>();
    if (string.IsNullOrWhiteSpace(request.Origin))
        errors["origin"] = ["Origin is required."];
    if (string.IsNullOrWhiteSpace(request.Destination))
        errors["destination"] = ["Destination is required."];
    if (errors.Count > 0)
        return Results.ValidationProblem(errors);

    var createdAt = CurrentTimestamp();
    var shipment = new Shipment(
        Guid.NewGuid(), request.Origin!.Trim(), request.Destination!.Trim(),
        ShipmentStatus.Created, createdAt);

    db.Shipments.Add(shipment);
    db.StatusChanges.Add(new ShipmentStatusChange(shipment.TrackingNumber, shipment.Status, createdAt));
    await db.SaveChangesAsync(cancellationToken);

    return Results.CreatedAtRoute("GetShipment", new { shipment.TrackingNumber }, shipment);
});

app.MapGet("/shipments/{trackingNumber:guid}", async (
    Guid trackingNumber, ShipmentsDbContext db, CancellationToken cancellationToken) =>
{
    var shipment = await db.Shipments
        .AsNoTracking()
        .SingleOrDefaultAsync(shipment => shipment.TrackingNumber == trackingNumber, cancellationToken);

    return shipment is null ? Results.NotFound() : Results.Ok(shipment);
}).WithName("GetShipment");

app.MapPatch("/shipments/{trackingNumber:guid}/status", async (
    Guid trackingNumber, ChangeShipmentStatusRequest request, ShipmentsDbContext db, CancellationToken cancellationToken) =>
{
    var statusName = request.Status?.Trim();
    if (!Enum.TryParse<ShipmentStatus>(statusName, ignoreCase: true, out var status)
        || !string.Equals(Enum.GetName(status), statusName, StringComparison.OrdinalIgnoreCase))
    {
        return Results.ValidationProblem(new Dictionary<string, string[]>
        {
            ["status"] = ["Use Created, InTransit or Delivered."]
        });
    }

    var shipment = await db.Shipments.SingleOrDefaultAsync(
        shipment => shipment.TrackingNumber == trackingNumber, cancellationToken);
    if (shipment is null)
        return Results.NotFound();
    if (shipment.Status == status)
        return Results.Ok(shipment);
    if (!shipment.TryChangeStatus(status))
        return Results.Conflict(new { error = $"Cannot change shipment from {shipment.Status} to {status}." });

    db.StatusChanges.Add(new ShipmentStatusChange(trackingNumber, status, CurrentTimestamp()));
    try
    {
        await db.SaveChangesAsync(cancellationToken);
    }
    catch (DbUpdateConcurrencyException)
    {
        return Results.Conflict(new { error = "Shipment status changed concurrently. Fetch the current status and retry." });
    }

    return Results.Ok(shipment);
});

app.MapGet("/shipments/{trackingNumber:guid}/history", async (
    Guid trackingNumber, ShipmentsDbContext db, CancellationToken cancellationToken) =>
{
    var history = await db.StatusChanges
        .Where(change => change.TrackingNumber == trackingNumber)
        .OrderBy(change => change.Id)
        .Select(change => new { change.Status, change.ChangedAt })
        .ToListAsync(cancellationToken);

    return history.Count == 0 ? Results.NotFound() : Results.Ok(history);
});

app.Run();

static DateTimeOffset CurrentTimestamp()
{
    var now = DateTimeOffset.UtcNow;
    return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
}

file sealed record CreateShipmentRequest(string? Origin = null, string? Destination = null);
file sealed record ChangeShipmentStatusRequest(string? Status = null);
