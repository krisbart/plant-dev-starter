# syntax=docker/dockerfile:1
# Build context is the repository root (see compose.yaml).
ARG DOTNET_VERSION=10.0

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_VERSION} AS build
WORKDIR /src
COPY Directory.Build.props ./
COPY src/Simulator/PlantSimulator.csproj src/Simulator/
RUN dotnet restore src/Simulator/PlantSimulator.csproj
COPY src/Simulator/ src/Simulator/
RUN dotnet publish src/Simulator/PlantSimulator.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:${DOTNET_VERSION} AS final
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "PlantSimulator.dll"]
