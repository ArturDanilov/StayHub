# CLAUDE.md

@AGENTS.md

`AGENTS.md` holds the project purpose, domain, architecture rules and review expectations for every
assistant. This file adds the commands and facts needed to work in the repository.

## Beyond the layers listed in AGENTS.md

- `src/StayHub.Mobile`: .NET MAUI iOS client. It needs Xcode and the iOS workload, and CI does not
  build it.
- `src/StayHub.MockPms`: a small API with deterministic external reservations.
- `tests/StayHub.Business.Tests`: unit tests, no Docker.
- `tests/StayHub.Api.IntegrationTests`: runs the real API against a temporary SQL Server container.
- `deploy/`: the self-hosted Docker Compose stack. The root `docker-compose.yml` is only the local
  development database.

## Commands

Requires the .NET 10 SDK from `global.json` and Docker.

```bash
docker compose up -d                                   # development SQL Server on localhost:1433
dotnet run --project src/StayHub.Api                   # http://localhost:5071/swagger
dotnet run --project src/StayHub.MockPms               # http://localhost:5095

dotnet run --project tests/StayHub.Business.Tests
dotnet run --project tests/StayHub.Api.IntegrationTests

dotnet ef migrations add <Name> --project src/StayHub.Dal --startup-project src/StayHub.Api
```

The test projects are xUnit v3 executables, so start them with `dotnet run`.

## Things to know

- Package versions are central: edit `Directory.Packages.props`, not the project files.
- In development the API applies migrations and seed data at startup. The self-hosted stack turns
  that off and runs `StayHub.Api.dll migrate` as a separate step.
- The repository is public. Keep secrets, private host names and home network addresses out of it.
- Azure hosting is no longer running. See `docs/SELF_HOSTED.md` for its replacement.
