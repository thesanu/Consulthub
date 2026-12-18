# Build from the repository root:
#   docker build -f src/Gateway/ConsultHub.Gateway/Dockerfile -t consulthub-gateway .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY src/BuildingBlocks/ConsultHub.Shared/ConsultHub.Shared.csproj src/BuildingBlocks/ConsultHub.Shared/
COPY src/BuildingBlocks/ConsultHub.Logic/ConsultHub.Logic.csproj src/BuildingBlocks/ConsultHub.Logic/
COPY src/BuildingBlocks/ConsultHub.Shared.Security/ConsultHub.Shared.Security.csproj src/BuildingBlocks/ConsultHub.Shared.Security/
COPY src/Gateway/ConsultHub.Gateway/ConsultHub.Gateway.csproj src/Gateway/ConsultHub.Gateway/
RUN dotnet restore src/Gateway/ConsultHub.Gateway/ConsultHub.Gateway.csproj
COPY src/ src/
RUN dotnet publish src/Gateway/ConsultHub.Gateway/ConsultHub.Gateway.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_HTTP_PORTS=8080
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "ConsultHub.Gateway.dll"]
