using StackExchange.Redis;
using Tracking.Api;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddHealthChecks();
builder.Services.AddSingleton<IConnectionMultiplexer>(services =>
{
    var configuration = services.GetRequiredService<IConfiguration>();
    var options = ConfigurationOptions.Parse(configuration["Redis:ConnectionString"] ?? "localhost:6379");
    options.AbortOnConnectFail = false;
    options.ConnectTimeout = 2000;
    options.SyncTimeout = 2000;
    options.AsyncTimeout = 2000;
    return ConnectionMultiplexer.Connect(options);
});
builder.Services.AddSingleton<TrackingStore>();
builder.Services.AddHostedService<ShipmentStatusConsumer>();

var app = builder.Build();
app.MapHealthChecks("/health");

app.MapGet("/tracking/{trackingNumber:guid}", async (Guid trackingNumber, TrackingStore tracking) =>
{
    try
    {
        var status = await tracking.GetAsync(trackingNumber);
        return status is null
            ? Results.NotFound()
            : Results.Ok(new { status.TrackingNumber, status.Status, status.ChangedAt });
    }
    catch (Exception exception) when (exception is RedisException or RedisTimeoutException)
    {
        return Results.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Tracking data is temporarily unavailable.");
    }
});

app.Run();
