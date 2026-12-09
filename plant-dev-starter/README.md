# Plant dev starter

A small, realistic stack for practicing **container-based development** with .NET, React and SQL Server, plus a taste of **Industrial IoT** over MQTT. It mirrors what a team lead would set up so any developer can go from `git clone` to a running system with one command.

```
 simulator (.NET)  --MQTT-->  mosquitto  --MQTT-->  api (.NET 10 + EF Core)  -->  SQL Server
 "press-01", ...              broker                 /api/telemetry/latest
                                                     /api/machines
                                                            ^
                                                            |  /api (proxied)
                                                     web (React + Vite)
```

| Service     | What it is                                   | Dev URL / port            |
| ----------- | -------------------------------------------- | ------------------------- |
| `web`       | React dashboard (Vite dev server in dev)     | http://localhost:5173     |
| `api`       | ASP.NET Core minimal API, MQTT ingestion     | http://localhost:5000     |
| `db`        | SQL Server 2022 Developer                    | `localhost,1433` (user `sa`) |
| `mqtt`      | Eclipse Mosquitto broker                     | `localhost:1883`          |
| `simulator` | Publishes fake machine telemetry every 2 s   | —                         |

## Prerequisites

- Docker Desktop (or Docker Engine) with **Compose 2.24+** (`docker compose version`)
- Optional: VS Code with the **Dev Containers** and **C# Dev Kit** extensions
- Optional for the Kubernetes exercise: `kind` or `minikube` (or Docker Desktop's Kubernetes)

> **Apple Silicon:** the SQL Server image is x64 only. Docker Desktop runs it under emulation; turn on "Use Rosetta for x86/amd64 emulation" in Docker Desktop settings if it's slow or crashes.

## Quick start (one command)

```bash
cp .env.example .env          # then set a strong MSSQL_SA_PASSWORD
docker compose up --build
```

Open http://localhost:5173. Within ~30 seconds you should see three machines and readings streaming in.

`docker compose up` loads **compose.yaml** (the base) **and compose.override.yml** (dev settings) automatically:

- **api** runs `dotnet watch` against your source (bind-mounted). Edit `src/Api/Program.cs`, save, and it rebuilds.
- **web** runs the Vite dev server with hot module reload. Edit `web/src/App.tsx` and the page updates instantly.

### Production-like run (no dev override)

```bash
docker compose -f compose.yaml up --build
```

This builds the multi-stage **final** images: the API on the small `aspnet` runtime image as a non-root user, and the React app as static files served by unprivileged nginx at http://localhost:8081.

## Everyday commands

```bash
docker compose ps                     # what's running, health status
docker compose logs -f api            # follow one service's logs
docker compose exec api bash          # shell into the api container
docker compose restart simulator
docker compose down                   # stop (keeps the database volume)
docker compose down -v                # stop AND wipe the database (fresh start)
docker compose build --no-cache api   # rebuild one image from scratch
```

Query the database directly:

```bash
docker compose exec db /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P "$MSSQL_SA_PASSWORD" -C \
  -Q "SELECT TOP 5 * FROM Plant.dbo.TelemetryReadings ORDER BY Id DESC"
```

Watch raw MQTT traffic:

```bash
docker compose exec mqtt mosquitto_sub -t 'plant/#' -v
```

## Debugging

**Option A: attach to the running Compose container**

1. `docker compose up` (the dev image already includes the `vsdbg` debugger).
2. In VS Code, run **"API: attach to Compose container"**.
3. Pick the process running **PlantApi.dll** (not `dotnet watch`), then set breakpoints in `src/Api`.

**Option B: Dev Container (whole toolchain in Docker)**

1. Run **Dev Containers: Reopen in Container** in VS Code.
2. It starts SQL Server, MQTT and the simulator, plus a workspace container with .NET 10 and Node 22.
3. Press F5 on **"API: launch (local / dev container)"**, then run `npm run dev` in `web/`.

Nothing needs to be installed on your machine except Docker and VS Code.

## Kubernetes (optional)

Using kind:

```bash
docker compose -f compose.yaml build                # builds plant-api:dev, plant-simulator:dev, plant-web:dev
kind create cluster --name plant
kind load docker-image plant-api:dev plant-simulator:dev plant-web:dev --name plant

kubectl create namespace plant-dev
kubectl -n plant-dev create secret generic sql --from-literal=sa-password='Change_Me_123!'
kubectl apply -k k8s

kubectl -n plant-dev get pods -w
kubectl -n plant-dev port-forward svc/web 8081:8080   # then open http://localhost:8081
```

What to notice:

- There's no `depends_on` in Kubernetes. The API retries the database on startup, and the **readiness probe** (`/health/ready`) keeps traffic away until SQL is reachable.
- Configuration comes from a **ConfigMap** and the password from a **Secret**.
- The same images run in Compose and Kubernetes; only the wiring changes.

## Practice exercises

Work through these. Each one is a realistic thing a team lead gets asked to do.

1. **Image hygiene.** Run `docker images` and compare the size of `plant-api:devloop` with `plant-api:dev`. Explain the multi-stage build and why the final image runs as a non-root user.
2. **Layer caching.** Change a `.cs` file and rebuild the final image. Notice that `dotnet restore` is cached. Then change the `.csproj` and see the difference.
3. **Break and fix startup order.** Remove the `condition: service_healthy` lines and watch the API's retry logic. Then put them back.
4. **Add a health check for the api container** in `compose.yaml`. Hint: the `aspnet` image has no `curl`, so what are your options?
5. **Add a service.** Add Adminer or another DB UI to the dev override only, so it never ships.
6. **Add tests.** Create an xUnit project, run it in CI, and add a `compose` profile that runs integration tests against the real SQL container.
7. **Secrets.** Move `MSSQL_SA_PASSWORD` out of `.env` into Docker secrets (Compose) and keep using a Secret in Kubernetes.
8. **Scale the ingester.** Set `replicas: 2` for the API in Kubernetes. Every message is now stored twice. Fix it with MQTT shared subscriptions (`$share/plant/plant/+/telemetry`) and explain why.
9. **Secure the broker.** Turn off anonymous access in `mosquitto.conf`, add a password file, and pass credentials through config.
10. **Onboarding doc.** Pretend a new hire starts Monday. Write what they need, in under one page.

## Interview talking points

- **Why containerized dev environments:** onboarding in an hour instead of days, "works on my machine" problems gone, and dev matching CI and prod images.
- **Compose base + override:** one source of truth for services, with dev-only behavior (hot reload, debugger, bind mounts) kept out of production images.
- **Dev Containers vs plain Compose:** dev containers also standardize the toolchain and editor extensions, at the cost of some setup complexity and file-sync speed on Mac and Windows.
- **Standards to define for a team:** base-image versions pinned and updated on a schedule, env var naming, secrets handling, structured JSON logging, health endpoints, image tagging, and vulnerability scanning in CI.
- **Troubleshooting order:** `docker compose ps` (health) → `logs` → `exec` in and test connectivity (`getent hosts db`, port checks) → `inspect` for env and mounts.
- **IoT angle:** machines (or Kepware, or an OPC UA gateway) publish to an MQTT broker, and services subscribe and store or act. Containers make it easy to run the broker and a simulator locally, so developers don't need plant-floor access to build features.

## Project layout

```
compose.yaml              base services (production-like images)
compose.override.yml      dev loop: hot reload, debugger, bind mounts
.env.example              copy to .env
src/Api/                  ASP.NET Core API + MQTT ingestion (Dockerfile: dev/build/final stages)
src/Simulator/            telemetry publisher
web/                      React + Vite + TypeScript (Dockerfile: dev/build/final stages)
infra/mosquitto/          broker config
.devcontainer/            VS Code Dev Container
.vscode/                  debug configs
k8s/                      Kubernetes manifests (kubectl apply -k k8s)
.github/workflows/ci.yml  build .NET, lint/build web, build images
```
