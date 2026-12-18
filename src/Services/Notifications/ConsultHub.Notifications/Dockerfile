# Build from the repository root:
#   docker build -f src/Services/Notifications/ConsultHub.Notifications/Dockerfile -t consulthub-notifications .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
# Migrations are provider-specific; images are built for the production database (PostgreSQL / Supabase).
# For a SQL Server image: docker build --build-arg CONSULTHUB_DB_PROVIDER=SqlServer ...
ARG CONSULTHUB_DB_PROVIDER=PostgreSql
ENV CONSULTHUB_DB_PROVIDER=$CONSULTHUB_DB_PROVIDER
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/BuildingBlocks/ConsultHub.Shared/ConsultHub.Shared.csproj src/BuildingBlocks/ConsultHub.Shared/
COPY src/BuildingBlocks/ConsultHub.Shared.Platform/ConsultHub.Shared.Platform.csproj src/BuildingBlocks/ConsultHub.Shared.Platform/
COPY src/BuildingBlocks/ConsultHub.Logic/ConsultHub.Logic.csproj src/BuildingBlocks/ConsultHub.Logic/
COPY src/BuildingBlocks/ConsultHub.Shared.Security/ConsultHub.Shared.Security.csproj src/BuildingBlocks/ConsultHub.Shared.Security/
COPY src/Services/Notifications/ConsultHub.Notifications/ConsultHub.Notifications.csproj src/Services/Notifications/ConsultHub.Notifications/
RUN dotnet restore src/Services/Notifications/ConsultHub.Notifications/ConsultHub.Notifications.csproj
COPY src/ src/
RUN dotnet publish src/Services/Notifications/ConsultHub.Notifications/ConsultHub.Notifications.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "ConsultHub.Notifications.dll"]
