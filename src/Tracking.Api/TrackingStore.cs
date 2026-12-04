using System.Globalization;
using System.Text.Json;
using StackExchange.Redis;

namespace Tracking.Api;

internal sealed record ShipmentStatusChanged(long EventId, Guid TrackingNumber, string Status, DateTimeOffset ChangedAt);

internal sealed class TrackingStore(IConnectionMultiplexer redis)
{
    private const string ApplyStatusScript = """
        local current = redis.call('HGET', KEYS[1], 'version')
        if not current or ARGV[1] > current then
            redis.call('HSET', KEYS[1], 'version', ARGV[1], 'status', ARGV[2])
        end
        """;

    public Task ApplyAsync(ShipmentStatusChanged change)
    {
        var version = change.EventId.ToString("D19", CultureInfo.InvariantCulture);
        var status = JsonSerializer.Serialize(change, JsonSerializerOptions.Web);
        return redis.GetDatabase().ScriptEvaluateAsync(ApplyStatusScript, [Key(change.TrackingNumber)], [version, status]);
    }

    public async Task<ShipmentStatusChanged?> GetAsync(Guid trackingNumber)
    {
        var status = await redis.GetDatabase().HashGetAsync(Key(trackingNumber), "status");
        return status.IsNull ? null : JsonSerializer.Deserialize<ShipmentStatusChanged>((string)status!, JsonSerializerOptions.Web);
    }

    private static RedisKey Key(Guid trackingNumber) => $"tracking:{trackingNumber}";
}
