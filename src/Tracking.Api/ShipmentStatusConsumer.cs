using System.Text.Json;
using Confluent.Kafka;
using StackExchange.Redis;

namespace Tracking.Api;

internal sealed class ShipmentStatusConsumer(
    IConfiguration configuration,
    TrackingStore tracking,
    ILogger<ShipmentStatusConsumer> logger) : BackgroundService
{
    private const string Topic = "shipment-status-changed";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var config = new ConsumerConfig
        {
            BootstrapServers = configuration["Kafka:BootstrapServers"] ?? "localhost:9092",
            GroupId = configuration["Kafka:ConsumerGroup"] ?? "tracking-api",
            AutoOffsetReset = AutoOffsetReset.Earliest,
            EnableAutoCommit = false
        };

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ConsumeAsync(config, stoppingToken);
            }
            catch (Exception exception) when ((exception is KafkaException or RedisException or RedisTimeoutException)
                && !stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(exception, "Tracking consumer failed. Retrying from the last committed offset.");
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }

    private async Task ConsumeAsync(ConsumerConfig config, CancellationToken stoppingToken)
    {
        using var consumer = new ConsumerBuilder<string, string>(config).Build();
        try
        {
            consumer.Subscribe(Topic);
            while (!stoppingToken.IsCancellationRequested)
            {
                var message = consumer.Consume(stoppingToken);
                var change = ReadChange(message.Message);
                if (change is null)
                    logger.LogWarning("Skipping an invalid shipment event at {Offset}.", message.TopicPartitionOffset);
                else
                    await tracking.ApplyAsync(change);

                consumer.Commit(message);
            }
        }
        finally
        {
            consumer.Close();
        }
    }

    private static ShipmentStatusChanged? ReadChange(Message<string, string> message)
    {
        if (message.Value is null || !Guid.TryParse(message.Key, out var trackingNumber))
            return null;

        try
        {
            var change = JsonSerializer.Deserialize<ShipmentStatusChanged>(message.Value, JsonSerializerOptions.Web);
            return change is not null && change.EventId > 0 && change.TrackingNumber != Guid.Empty
                && change.TrackingNumber == trackingNumber && !string.IsNullOrWhiteSpace(change.Status)
                && change.ChangedAt != default
                ? change
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
