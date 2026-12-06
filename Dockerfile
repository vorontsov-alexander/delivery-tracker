FROM mcr.microsoft.com/dotnet/sdk:10.0 AS sdk
WORKDIR /src

FROM sdk AS shipments-build
COPY dotnet-tools.json ./
COPY src/Shipments.Api/Shipments.Api.csproj src/Shipments.Api/
RUN dotnet restore src/Shipments.Api
COPY src/Shipments.Api/ src/Shipments.Api/
RUN dotnet publish src/Shipments.Api -c Release --no-restore -o /publish

FROM shipments-build AS migrations-build
RUN dotnet tool restore
RUN ConnectionStrings__Shipments='Host=localhost;Database=shipments' \
    dotnet ef migrations bundle --project src/Shipments.Api --configuration Release \
        --no-build --output /publish-migrations/efbundle

FROM sdk AS tracking-build
COPY src/Tracking.Api/Tracking.Api.csproj src/Tracking.Api/
RUN dotnet restore src/Tracking.Api
COPY src/Tracking.Api/ src/Tracking.Api/
RUN dotnet publish src/Tracking.Api -c Release --no-restore -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
USER app

FROM runtime AS shipments-migrate
COPY --from=migrations-build /publish-migrations/efbundle ./
ENTRYPOINT ["./efbundle"]

FROM runtime AS shipments-api
COPY --from=shipments-build /publish/ ./
ENTRYPOINT ["dotnet", "Shipments.Api.dll"]

FROM runtime AS tracking-api
COPY --from=tracking-build /publish/ ./
ENTRYPOINT ["dotnet", "Tracking.Api.dll"]
