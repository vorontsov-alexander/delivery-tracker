using System.Text.Json;
using Confluent.Kafka;
using Microsoft.EntityFrameworkCore;

namespace Shipments.Api;

internal sealed class ShipmentStatusPublisher(
    IServiceScopeFactory scopeFactory,
    IProducer<string, string> producer,
    ILogger<ShipmentStatusPublisher> logger) : BackgroundService
{
    private const string Topic = "shipment-status-changed";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await PublishNextAsync(stoppingToken))
                    continue;
            }
            catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Shipment status publication failed. Retrying.");
            }

            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task<bool> PublishNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ShipmentsDbContext>();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var pending = await db.StatusChanges.FromSqlRaw("""
            SELECT *
            FROM shipment_status_history
            WHERE "PublishedAt" IS NULL
            ORDER BY "Id"
            LIMIT 1
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        var change = pending.SingleOrDefault();

        if (change is null)
            return false;

        var statusChanged = new ShipmentStatusChanged(change.Id, change.TrackingNumber, change.Status, change.ChangedAt);
        var delivery = await producer.ProduceAsync(Topic, new Message<string, string>
        {
            Key = change.TrackingNumber.ToString(),
            Value = JsonSerializer.Serialize(statusChanged, JsonSerializerOptions.Web)
        }, cancellationToken);

        if (delivery.Status != PersistenceStatus.Persisted)
            throw new InvalidOperationException($"Kafka did not confirm event {change.Id}.");

        change.PublishedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private sealed record ShipmentStatusChanged(
        long EventId, Guid TrackingNumber, ShipmentStatus Status, DateTimeOffset ChangedAt);
}
