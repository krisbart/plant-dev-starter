# syntax=docker/dockerfile:1
# Build context is the repository root (see compose.yaml).
ARG DOTNET_VERSION=10.0

# ---- dev: SDK + dotnet watch + remote debugger (used by compose.override.yml) ----
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS dev
RUN apt-get update \
    && apt-get install -y --no-install-recommends unzip curl \
    && rm -rf /var/lib/apt/lists/* \
    && curl -sSL https://aka.ms/getvsdbgsh | bash /dev/stdin -v latest -l /vsdbg
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_USE_POLLING_FILE_WATCHER=true
WORKDIR /src/src/Api
EXPOSE 8080
# Source code is bind-mounted at runtime; dotnet watch restores, builds and reloads on change.
CMD ["dotnet", "watch", "run", "--no-launch-profile", "--non-interactive"]

# ---- build: restore first (cached layer), then copy source and publish ----
FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Api/PlantApi.csproj src/Api/
RUN dotnet restore src/Api/PlantApi.csproj
COPY src/Api/ src/Api/
RUN dotnet publish src/Api/PlantApi.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---- final: small runtime image, non-root user ----
FROM mcr.microsoft.com/dotnet/aspnet:${DOTNET_VERSION} AS final
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "PlantApi.dll"]
