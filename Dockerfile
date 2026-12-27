# ==============================================================================
# Stage 1: Build & Publish RechLee.API (.NET 10 SDK)
# ==============================================================================
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy only backend project files first to leverage Docker layer caching on restore
COPY ["src/RechLee.Domain/RechLee.Domain.csproj", "src/RechLee.Domain/"]
COPY ["src/RechLee.Application/RechLee.Application.csproj", "src/RechLee.Application/"]
COPY ["src/RechLee.Infrastructure/RechLee.Infrastructure.csproj", "src/RechLee.Infrastructure/"]
COPY ["src/RechLee.API/RechLee.API.csproj", "src/RechLee.API/"]

RUN dotnet restore "src/RechLee.API/RechLee.API.csproj"

# Copy only the 4 backend project source directories (exclude frontend and tests)
COPY ["src/RechLee.Domain/", "src/RechLee.Domain/"]
COPY ["src/RechLee.Application/", "src/RechLee.Application/"]
COPY ["src/RechLee.Infrastructure/", "src/RechLee.Infrastructure/"]
COPY ["src/RechLee.API/", "src/RechLee.API/"]

RUN dotnet publish "src/RechLee.API/RechLee.API.csproj" -c Release -o /app/publish /p:UseAppHost=false --no-restore

# ==============================================================================
# Stage 2: Runtime (ASP.NET Core 10)
# ==============================================================================
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

# Create default media storage directory for MagicByteMediaStorageService and grant non-root ownership
RUN mkdir -p /app/App_Data/media && chown -R "$APP_UID:$APP_UID" /app

USER $APP_UID

EXPOSE 8080

# Bind to Render's dynamic PORT (default 8080) and exec dotnet as PID 1 for SIGTERM handling
ENTRYPOINT ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet RechLee.API.dll"]
