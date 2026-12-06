# Delivery Tracker

Shipments.Api manages shipments and their history in PostgreSQL. Tracking.Api reads shipment events from Kafka and serves the latest status from Redis.

## Run with Docker Compose

From the repository root, start both APIs and their dependencies.

    docker compose up --build -d

Compose applies the PostgreSQL migrations and creates the Kafka topic before starting the APIs. Shipments.Api listens at http://localhost:5000 and Tracking.Api at http://localhost:5001.

PowerShell demo.

    $shipment = Invoke-RestMethod http://localhost:5000/shipments -Method Post -ContentType 'application/json' -Body '{"origin":"Moscow","destination":"Irkutsk"}'
    $id = $shipment.trackingNumber
    Invoke-RestMethod "http://localhost:5000/shipments/$id/status" -Method Patch -ContentType 'application/json' -Body '{"status":"InTransit"}'
    Invoke-RestMethod "http://localhost:5001/tracking/$id"

Retry the tracking request if Kafka is still processing the event. Use docker compose down to stop the stack and keep its data volumes.

If a port is occupied, set SHIPMENTS_API_PORT, TRACKING_API_PORT, SHIPMENTS_POSTGRES_PORT, SHIPMENTS_KAFKA_PORT or TRACKING_REDIS_PORT before starting Compose.

## Run the APIs from source

Requires .NET 10 SDK and Docker Compose. Run from the repository root in PowerShell.

    docker compose up -d --wait postgres kafka redis
    docker compose exec kafka /opt/kafka/bin/kafka-topics.sh --bootstrap-server kafka:19092 --create --if-not-exists --topic shipment-status-changed --partitions 1 --replication-factor 1
    $env:ConnectionStrings__Shipments = 'Host=localhost;Port=5432;Database=shipments;Username=shipments;Password=delivery_dev'
    dotnet tool restore
    dotnet ef database update --project src/Shipments.Api
    dotnet run --project src/Shipments.Api -- --urls http://localhost:5000

    POST /shipments
    Content-Type: application/json

    {"origin":"Moscow","destination":"Irkutsk"}

Follow the response's Location header to retrieve the shipment.

## Shipment status

The status flow is Created → InTransit → Delivered.

    PATCH /shipments/{trackingNumber}/status
    Content-Type: application/json

    {"status":"InTransit"}

Repeating the current status returns 200 without adding a history entry. Skipped or backward transitions return 409.

    GET /shipments/{trackingNumber}/history

History lists status changes in order, starting with Created.

## Shipment events

Shipments.Api publishes ShipmentStatusChanged to Kafka topic shipment-status-changed. The message key is the tracking number. The JSON payload contains eventId, trackingNumber, status and changedAt.

Shipment history also serves as the transactional outbox. The publisher marks each row after Kafka acknowledges it and retries pending rows after a failure. Existing history is published after migration. Delivery is at least once, so consumers should use eventId to detect duplicate deliveries.

    docker compose exec kafka /opt/kafka/bin/kafka-console-consumer.sh --bootstrap-server kafka:19092 --topic shipment-status-changed --from-beginning --property print.key=true

Containers on the Compose network use kafka:19092. When running either API from source, match its settings to any overridden host ports.

## Tracking API

In a second terminal, start Tracking.Api from the repository root.

    dotnet run --project src/Tracking.Api -- --urls http://localhost:5001

    GET /tracking/{trackingNumber}

The response contains the tracking number, latest status and change time. Expect 404 until an event has been processed and 503 while Redis is unavailable.

Tracking.Api commits Kafka offsets after updating Redis. It ignores events whose eventId is older than or equal to the stored version. Redis persists the projection using AOF. If the Redis data is lost, start the consumer with a new Kafka__ConsumerGroup to replay events still retained by Kafka.

Kafka__BootstrapServers defaults to localhost:9092. Redis__ConnectionString defaults to localhost:6379. If you set TRACKING_REDIS_PORT for Compose, use the same host port in Redis__ConnectionString.
