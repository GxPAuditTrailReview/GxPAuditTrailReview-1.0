# 0009. Self-contained SQLite and PostgreSQL Docker flavors for evaluation

Status: Accepted
Date: 2026-10-19 - v1.0

## Context
ADR-0002 and ADR-0004 make a SQL Server database, created from hand-written scripts, the supported deployment. That is a high bar for someone who only wants to try the product, run a demo, or exercise the Worker Service quickly. We wanted a one-command way to run the application without installing SQL Server, without weakening the supported path.

## Update 2026-11-23: PostgreSQL on a VPS is now a production deployment
This ADR was written for evaluation. Since then the project's production deployments are **Azure** (Container Apps or AKS, with Azure SQL) and **Docker on a VPS** (the PostgreSQL flavor, deployed by `pipelines/pipeline-deploy-on-mikrus-vps.yml`). The decision below (schema created from the EF model through `EnsureCreatedAsync`) was not changed, so its consequences now matter for production: a release that changes the schema cannot be applied to an existing PostgreSQL database, and nothing checks that the EF model and the SQL scripts agree. Closing that gap (a migration mechanism for PostgreSQL) is open work. The SQLite flavor and the Docker Desktop / local compose use remain evaluation and demo only. Where the text below says "evaluation", read it as "the local flavors".

## Decision
Provide self-contained Docker Compose flavors under `docker/`, selected through `Database:Provider` (default `SqlServer`):

| File | Provider | Services | Notes |
|---|---|---|---|
| `docker/docker-compose.sqlite.yml` | `Sqlite` | WebApp only, database file on a volume | No Worker Service, so uploads that need the `Tier.Worker` queue stay `Queued` |
| `docker/docker-compose.postgres.yml` | `Postgres` | PostgreSQL 16, WebApp (8080), Integration Hub API (8081), MCP server (8082), Worker Service, and a nightly `pg_dump` backup container | The FTP path needs enabling under Settings > FTP and pointing at a reachable server |
| `docker/docker-compose.desktop-postgres.yml` | `Postgres` | The same services behind a Caddy reverse proxy (`https://localhost:8443`), using **prebuilt images from Docker Hub** (`adrkrz/gxpaudittrailreview`, tag pinned with `ATR_VERSION`) instead of building from source | Variant of the PostgreSQL flavor, added in v1.0 so the product can be tried without the source code |
| `docker/docker-compose.local-proxy.yml` | any | Adds a Caddy reverse proxy in front of the WebApp | Overlay, not a flavor of its own |

```mermaid
flowchart LR
    subgraph PG["docker-compose.postgres.yml"]
        direction TB
        W8080["webapp :8080"]
        A8081["api :8081"]
        M8082["mcp :8082"]
        Wk["worker<br/>(no port)"]
        Pg[("postgres 16<br/>volume")]
        Bk["backup<br/>nightly pg_dump"]
        W8080 & A8081 & Wk --> Pg
        M8082 -->|read-only| Pg
        Bk --> Pg
    end

    subgraph SL["docker-compose.sqlite.yml"]
        direction TB
        W2["webapp"] --> Db2[("SQLite file<br/>volume")]
        NoWk["no worker:<br/>Tier.Worker jobs stay Queued"]:::gap
    end

    Ftp[("FTP server<br/>(optional, enable in Settings)")] -.-> Wk

    classDef gap stroke-dasharray: 4 3
```

*The desktop variant runs the same PostgreSQL services from the Docker Hub images behind Caddy, and the local-proxy overlay adds Caddy in front of the WebApp of either flavor. Caddy matters because the WebApp's cookies are Secure-only: signing in over plain HTTP fails.*

Both create the schema from the EF Core model at startup (`EnsureCreatedAsync`) instead of running the SQL scripts, and the WebApp's reference-data seeding runs as usual. `appsettings.Sqlite.json` and `appsettings.Postgres.json` carry the provider and a connection string; the real password comes from the compose file via `ConnectionStrings__DefaultConnection`. `ScanUploadJobProcessor` has a provider-neutral second connection for streaming stored files on PostgreSQL. The flavors are for evaluation and functional testing only: not for real GxP use, and not a performance benchmark.

## Consequences
**Positive:**
- A working system in one command (`docker compose --project-directory . -f docker/docker-compose.postgres.yml up --build`), including the Worker Service, API and MCP server.
- The same code paths run on three providers, which keeps provider-specific SQL honest.

**Negative / known trade-offs:**
- Two schema definitions now exist: the SQL scripts (SQL Server) and the EF model (SQLite and PostgreSQL). A change must be made in both, and nothing checks that they agree.
- Only the SQL Server path is covered by validation documents. Behavior that differs by provider (for example `ExecuteUpdateAsync` and the stored-file streaming) is only partly unit-tested; the SQL text for the file read is tested, the live stream is not.
- Compose files contain placeholder passwords that must be changed.
- The SQLite and PostgreSQL flavors are not covered by validation; a real PostgreSQL deployment is therefore running a path that the validation documents do not describe.
- Large files need a lot of memory in Docker; see `Technical Manual.md`, *Large-file processing*.

## Alternatives considered
- **A SQL Server container.** Rejected for the evaluation flavors: heavier, licence terms, and it would not remove the need to run the SQL scripts.
- **EF Core migrations for all providers.** Rejected for now (see ADR-0004): it would change the supported deployment story.
- **Documenting only the SQL Server install.** Rejected: too much friction for evaluation.
