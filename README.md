# Delivery Tracker

Shipments.Api creates shipments and looks them up by tracking number. Shipment data is stored in PostgreSQL.

## Local setup

Requires .NET 10 SDK and Docker Compose. Run from the repository root in PowerShell.

    docker compose up -d --wait postgres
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
