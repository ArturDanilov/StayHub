# Self-hosted deployment

StayHub can run on a small x86_64 Linux server with Docker Compose. The stack in `deploy/` is a
separate Compose project, `stayhub-home`, and does not touch other containers on the host.

```text
HTTPS reverse proxy on the host → 127.0.0.1:5080 → stayhub-api
                                                   ├→ stayhub-sqlserver:1433
                                                   └→ stayhub-mock-pms:8080
```

| Service | Memory limit | CPU limit | Reachable from |
| --- | --- | --- | --- |
| `stayhub-sqlserver` | 3 GB (SQL Server itself: 2 GB) | 1.5 | The stack only |
| `stayhub-api` | 1 GB | 1.0 | `127.0.0.1:5080` on the host |
| `stayhub-mock-pms` | 512 MB | 0.25 | The stack only |
| `stayhub-ollama` (optional) | 5 GB | Two CPUs, low priority | The stack only |

The defaults for Ollama fit a dual-core CPU with four threads. Set `OLLAMA_CPUS` in `.env` for
another layout, and keep `num_thread` in `scripts/assistant.sh` equal to the number of CPUs.

SQL Server and Mock PMS are on an internal network without outbound access. SQL Server uses the
Developer edition, which is licensed for development and testing, not production.

## Images

The `Publish images` workflow builds both images for each relevant push to `develop` and pushes them
to GitHub Container Registry. The tag is the full commit SHA. If a package is private, either make it
public in its GitHub settings or run `docker login ghcr.io` on the server.

## First start

Copy the contents of `deploy/` to the server, for example to `~/stayhub`, and run the commands there.
Use `sudo` if your user cannot access Docker.

```bash
scripts/init-env.sh
scripts/deploy.sh <commit-sha>
curl -i http://127.0.0.1:5080/health/ready
```

`init-env.sh` writes random secrets to `.env`, readable only by its owner. Sign in as `admin` with
`ADMIN_PASSWORD` from that file. SQL Server and the admin user keep the password they were created
with, so later edits in `.env` do not change them.

## Update and rollback

`scripts/deploy.sh <commit-sha>` pulls the images, backs up the database, runs the `stayhub-migrate`
step and waits until the services are healthy. It saves the tag in `.env` only after that succeeds.

To roll back, deploy the previous tag. If the newer version changed the schema, also restore the
backup made before the update, because migrations are not reverted.

## Backup and restore

```bash
scripts/backup.sh
scripts/restore.sh backups/<file>.bak
```

Backups are verified, kept for 14 days in `backups/`, and are not encrypted. Copy them to another
machine as well: they do not survive a failed disk. Nothing schedules `backup.sh` yet.

`restore.sh` replaces the current database and asks for confirmation.

## AI assistant

The assistant is off by default. This downloads a model, starts Ollama and turns the assistant on:

```bash
scripts/assistant.sh benchmark qwen3:4b-instruct
scripts/assistant.sh enable qwen3:4b-instruct
```

`scripts/assistant.sh disable` turns it off and stops Ollama. The API gives up after 110 seconds.

Use a model without a thinking mode. `qwen3:4b` ignores the request to skip its reasoning and spends
the whole answer on it. `qwen3:1.7b` is about twice as fast but gave wrong answers about the demo data.

## Reverse proxy

The API reads `X-Forwarded-For` and `X-Forwarded-Proto` only from networks listed in
`ReverseProxy:TrustedNetworks`. The stack trusts the gateway of its `edge` network, which is where
requests to the published port come from. This keeps the login rate limit separate for each client.

If `172.30.50.0/24` is already used on the host, change the subnet, the gateway and
`ReverseProxy__TrustedNetworks__0` together in `compose.yaml`.

## Not included yet

- HTTPS access from the iPhone and the new API address in the Release build
- A separate SQL login for the API, which currently connects as `sa`
