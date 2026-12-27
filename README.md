# StayHub

StayHub is an API-first hospitality management and integration platform. It
provides a .NET MAUI application for managing properties, guests, users, and
reservations backed by an ASP.NET Core API and SQL Server.

The project is a production-oriented learning system with a native iPhone
client. It was first hosted in Azure and is moving to a self-hosted server.

## Current MVP

- JWT authentication with Admin, Receptionist, and Viewer roles
- Property, guest, source, user, and reservation workflows
- Reservation search, filtering, sorting, and server-side pagination
- Reservation validation and Admin-only deletion
- Idempotent reservation synchronization from a deterministic Mock PMS
- Synchronization history with conflict and failure reporting
- Read-only AI assistant that answers reservation questions in Russian or German
- Deterministic demonstration data
- Liveness and database-readiness health checks
- Native .NET MAUI client for iOS
- Containerized API with a self-hosted Docker Compose stack
- SQL Server persistence

<p align="center">
  <img src="docs/images/stayhub-mobile-reservations.png"
       alt="StayHub reservation list running on an iPhone"
       width="360" />
</p>

## Architecture

```mermaid
flowchart LR
    Mobile[.NET MAUI iOS app]
    API[ASP.NET Core API]
    Business[Business managers]
    Repositories[EF Core repositories]
    Database[(SQL Server)]
    MockPms[Mock PMS API]

    Mobile -->|HTTPS + JWT| API
    API -->|HTTP import| MockPms
    API --> Business
    Business --> Repositories
    Repositories --> Database
```

The solution follows explicit layer boundaries:

| Project | Responsibility |
| --- | --- |
| `StayHub.Mobile` | MAUI user interface and API clients |
| `StayHub.Api` | HTTP endpoints, authentication, authorization, and composition |
| `StayHub.Business` | Business rules, validation, and managers |
| `StayHub.Contracts` | API request and response models |
| `StayHub.Dal` | EF Core context, repositories, and migrations |
| `StayHub.Domain` | Domain entities and enums |
| `StayHub.Mapping` | Explicit domain/contract mapping |

See [the architecture documentation](docs/ARCHITECTURE.md) for more detail.

## Run locally

### Requirements

- .NET 10 SDK
- Docker Desktop
- For iOS: macOS, Xcode, the .NET MAUI iOS workload, and Rider or another
  MAUI-capable IDE

Start the local SQL Server from the repository root:

```bash
docker compose up -d
```

Configure the development administrator password without committing it:

```bash
dotnet user-secrets set SeedAdmin:Password '<your-password>' \
  --project src/StayHub.Api
```

Run the API:

```bash
dotnet run --project src/StayHub.Api
```

Swagger is available locally at
[`http://localhost:5071/swagger`](http://localhost:5071/swagger). Pending EF
Core migrations and deterministic development seed data are applied during
startup.

The MAUI app is in `src/StayHub.Mobile`. A Debug build reads
`Configuration/appsettings.Development.json` and connects to the local API.
Select an iOS simulator and run `StayHub.Mobile` from Rider.

Stop the local database with:

```bash
docker compose down
```

### Integration tests

Keep Docker Desktop running, then execute:

```bash
dotnet run --project tests/StayHub.Api.IntegrationTests
```

The test suite starts one temporary SQL Server container, runs the real StayHub
API against it, resets the database between tests, and removes the container
when finished. It does not connect to the Azure API or Azure SQL Database.

### Continuous integration

GitHub Actions runs the backend build, unit tests, and Docker-based integration
tests for pull requests targeting `develop`. Repeated pushes cancel an older run
for the same pull request. The workflow uses GitHub-hosted runner and Docker
resources only; it does not connect to or deploy anything in Azure.

The MAUI iOS project is intentionally excluded because the backend workflow
runs on Linux and does not have Xcode or the iOS workload. Mobile builds remain
a separate local validation step for now.

### Local AI assistant

The development AI provider is [Ollama](https://ollama.com/), so local chat does
not consume Azure resources or require a paid API key. Install Ollama and
download the multilingual model once:

```bash
brew install ollama
ollama pull qwen3:4b-instruct
```

Start Ollama in a separate terminal before running the StayHub API:

```bash
ollama serve
```

Open **Assistant** in the MAUI app and ask a question in Russian or German. The
API gives the model today's date, booking counts by status and up to 14 relevant
bookings: current guests, next arrivals and the latest past arrivals. It asks
the model to answer in the language of the latest question. Guest email addresses and
phone numbers are not sent to the model. The model never connects directly to
SQL Server and cannot modify StayHub data.

The assistant is enabled in Development and disabled in Production by default.
Production can use Azure AI Foundry after its endpoint, deployment name, and
secret API key are configured. StayHub limits response length and the daily
number of assistant requests. See
[Azure deployment](docs/AZURE_DEPLOYMENT.md#azure-ai-foundry-assistant).

## Deployment

The stack in `deploy/` runs the API, SQL Server and Mock PMS on a Linux server
with Docker Compose. It includes resource limits, health checks, a separate
migration step, and backup and restore scripts. See
[Self-hosted deployment](docs/SELF_HOSTED.md).

The earlier Azure environment (Container Apps and Azure SQL Database) is no
longer running. Its setup is kept in
[Azure deployment](docs/AZURE_DEPLOYMENT.md) for reference. The Release build of
the MAUI app still contains the old Azure address and cannot connect until it
is changed.

Commands for local startup, health checks, API requests and synchronization are
in the [operations runbook](docs/RUNBOOK.md).

## Security

Production database credentials, the JWT signing key, and the seeded Admin
password are not stored in Git. Local development uses a disposable SQL Server
container and an intentionally non-production database password. Use .NET
user-secrets locally. The self-hosted stack reads its generated secrets from an
untracked `.env` file.

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Authentication](docs/authentication.md)
- [Domain model](docs/domain.md)
- [UI terminology](docs/UI_TERMINOLOGY.md)
- [Operations dashboard](docs/OPERATIONS_DASHBOARD.md)
- [Operations runbook](docs/RUNBOOK.md)
- [Self-hosted deployment](docs/SELF_HOSTED.md)
- [Azure deployment](docs/AZURE_DEPLOYMENT.md) (no longer running)
- [Reservation synchronization](docs/SYNCHRONIZATION.md)
- [Synchronization transaction ADR](docs/adr/0001-synchronization-transaction-boundaries.md)
- [Reservation concurrency ADR](docs/adr/0002-reservation-optimistic-concurrency.md)
- [Roadmap](docs/roadmap.md)
