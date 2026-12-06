# API image. Build context: the repository root.
#   docker build -f src/Emissions.Api/Dockerfile -t emissions-api .

# ---------- build ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# global.json is not copied on purpose: the SDK image decides its own SDK version.
COPY Directory.Build.props Directory.Packages.props .editorconfig ./

# Project files first: "dotnet restore" is cached until a .csproj or package version changes.
COPY src/Emissions.Domain/Emissions.Domain.csproj src/Emissions.Domain/
COPY src/Emissions.Application/Emissions.Application.csproj src/Emissions.Application/
COPY src/Emissions.Infrastructure/Emissions.Infrastructure.csproj src/Emissions.Infrastructure/
COPY src/Emissions.Api/Emissions.Api.csproj src/Emissions.Api/
RUN dotnet restore src/Emissions.Api/Emissions.Api.csproj

COPY src/ src/
RUN dotnet publish src/Emissions.Api/Emissions.Api.csproj \
    --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

# ---------- runtime ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Serilog writes a daily file to ./logs: the non-root user needs that folder.
RUN mkdir -p /app/logs && chown app:app /app/logs

COPY --from=build /app/publish .

# Run without root rights ("app" user of the official .NET images); listens on port 8080.
USER app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "Emissions.Api.dll"]
