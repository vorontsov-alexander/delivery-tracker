using Microsoft.EntityFrameworkCore;
using Shipments.Api;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Shipments")
    ?? throw new InvalidOperationException("Set ConnectionStrings__Shipments to connect to PostgreSQL.");

builder.Services.AddDbContext<ShipmentsDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddHealthChecks();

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

    var now = DateTimeOffset.UtcNow;
    var createdAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    var shipment = new Shipment(
        Guid.NewGuid(), request.Origin!.Trim(), request.Destination!.Trim(),
        ShipmentStatus.Created, createdAt);

    db.Shipments.Add(shipment);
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

app.Run();

file sealed record CreateShipmentRequest(string? Origin = null, string? Destination = null);
