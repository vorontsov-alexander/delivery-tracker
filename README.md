# Delivery Tracker

Shipments.Api creates shipments and looks them up by tracking number. Shipment data is stored in PostgreSQL.

## Local setup

Requires .NET 10 SDK and Docker Compose. Run from the repository root in PowerShell.

    docker compose up -d --wait postgres kafka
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

Containers on the Compose network use kafka:19092. If a host port is occupied, set SHIPMENTS_POSTGRES_PORT or SHIPMENTS_KAFKA_PORT before starting Compose. Match ConnectionStrings__Shipments or Kafka__BootstrapServers to the chosen host port.
