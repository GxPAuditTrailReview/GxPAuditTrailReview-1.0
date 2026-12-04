# Deployment Options v1.0

- **Version:** 1.0 (previous: 0.9) · **Date:** 2026-12-01 · **Applies to:** release v1.0, database scripts up to `ATR 0.46`
- **New in v1.0:** prebuilt images on Docker Hub (run on Docker Desktop without the source code), an Azure DevOps pipeline that deploys the PostgreSQL flavor to a VPS, the HTTPS requirement for signing in stated as a shared fact, and Azure Kubernetes Service (AKS) as an alternative to Container Apps on Azure.

Start here to decide how to run GxPAuditTrailReview. There are two **production platforms**: **Azure** (Azure SQL, with the applications on Container Apps or, where a customer requires Kubernetes, on AKS) and **Docker Compose on a VPS** (PostgreSQL). The Installation Manual is the manual, step-by-step install on SQL Server, and the reference the Validation Package templates are written around. The other runbooks cover one platform each and link back here for the facts they share.

Computer system validation is the customer's responsibility under the customer's own quality system. The Validation Package is a set of templates to adapt and execute, written around the manual SQL Server install; on Azure (Container Apps or AKS) or Docker/PostgreSQL the IQ/OQ steps and test evidence need adapting to that stack, and QA has to approve the approach.

## Which deployment do I choose?

| Target | Database | Files | Intended use | Runbook |
|---|---|---|---|---|
| **Azure (Container Apps)** | Azure SQL (SQL scripts applied by the pipeline, managed identity, no SQL password) | `pipelines/pipeline-deploy-on-azure-cloud-container-apps.yml`, `deploy/infra`, `deploy/README.md` | **Production.** Managed service: built-in availability, point-in-time backups, platform patching. Same SQL Server schema as the manual install, so it stays closest to the Validation Package templates | [Azure Pipelines](../CICD/Azure%20Pipelines.md), `deploy/README.md`, blog article *Deploying GxPAuditTrailReview on Azure - Container Apps* |
| **Azure Kubernetes Service (AKS)** | Azure SQL, same as Container Apps (same foundation, scripts and managed identity, signed in through workload identity) | `pipelines/pipeline-deploy-on-azure-cloud-container-aks.yml`, `deploy/infra/aks.bicep`, Helm chart `deploy/helm/atr`, `deploy/README.md` | **Production, when a customer requires Kubernetes**, private networking, or several environments on one cluster. More to operate than Container Apps: cluster upgrades (weekly maintenance window), the gateway, certificates, and the cluster configuration becomes part of the validated system. WebApp and Worker stay at one replica each | [Azure Pipelines](../CICD/Azure%20Pipelines.md) section 5, `deploy/README.md`, blog article *Deploying GxPAuditTrailReview on Azure - AKS* (including setting up your own domain) |
| **Docker on a VPS** | PostgreSQL 16 (`docker/docker-compose.postgres.yml`) | Compose files in `docker/`, run from the repository root; `pipelines/pipeline-deploy-on-mikrus-vps.yml` sets up or updates the PostgreSQL flavor from SSH access alone | **Production, self-managed.** The customer (or its IT partner) runs the server: OS and Docker patching, backups and restore tests, monitoring, HTTPS. **No schema upgrade path yet**, see the points below | [Run docker compose on VPS](../CICD/Run%20docker%20compose%20on%20VPS.md) (section 8 for the pipeline), blog article *Running GxPAuditTrailReview on a VPS with Docker* |
| Windows or Linux host, manual install | SQL Server (LocalDB or full) | SQL scripts in `AuditTrailReview.Database/Database schema/` | Reference install, first trials and development. The path the Validation Package templates are written around | [Installation Manual](Installation%20Manual.md) |
| Docker on a developer machine, built from source | PostgreSQL or SQLite | Same compose files, plus `docker/docker-compose.local-proxy.yml` for HTTPS on `https://localhost:8443` | Local evaluation and development. SQLite is demo only | [Run docker compose locally](../CICD/Run%20docker%20compose%20locally.md) |
| Docker Desktop from Docker Hub | PostgreSQL 16 | `docker/docker-compose.desktop-postgres.yml` only; images `adrkrz/gxpaudittrailreview` (`webapp-`, `api-`, `worker-`, `mcp-` + `ATR_VERSION`, e.g. `1.0`) | **Trying the product without the source code.** Evaluation only, on a single machine | [Run docker compose locally](../CICD/Run%20docker%20compose%20locally.md), "Run from Docker Hub"; publishing the images: [Build Docker Hub images from source code](../CICD/Build%20Docker%20Hub%20images%20from%20source%20code.md) |

```mermaid
flowchart TD
    Start(["Where will it run?"]) --> P{"Production<br/>(real data)?"}
    P -->|yes| M{"Who runs the<br/>infrastructure?"}
    M -->|"managed by the cloud provider"| K{"Kubernetes<br/>required?"}
    K -->|no| Azure["<b>Azure Container Apps + Azure SQL</b><br/>Azure Pipelines runbook"]
    K -->|"yes: Kubernetes, private networking,<br/>several environments on one cluster"| Aks["<b>Azure AKS + Azure SQL</b><br/>Azure Pipelines, section 5"]
    M -->|"customer or IT partner,<br/>lowest cost"| Vps["<b>Docker Compose on a VPS</b><br/>PostgreSQL, Mikrus pipeline<br/><i>no schema upgrade path yet</i>"]
    P -->|"no: trial, demo,<br/>development"| S{"Which machine?"}
    S -->|"SQL Server, step by step"| Manual["<b>Manual install on SQL Server</b><br/>Installation Manual"]
    S -->|"own machine, have the source"| Local["<b>Docker Compose locally</b><br/>PostgreSQL or SQLite"]
    S -->|"own machine, no source"| Hub["<b>Docker Desktop from Docker Hub</b><br/>prebuilt images, ATR_VERSION=1.0"]
```

Two points that are easy to miss:

- The **Azure** paths (Container Apps and AKS) do not use PostgreSQL. It runs the same SQL Server schema as the Installation Manual, so a schema change reaches it through the numbered SQL scripts (the pipeline's Database stage applies them).
- **Docker Compose with PostgreSQL** builds its schema from the EF model at first start, not from the SQL scripts (`EnsureCreatedAsync`, ADR-0009). Nothing upgrades an existing database, so a release that changes the schema **cannot be applied to a running VPS deployment**: take a backup, check the release notes for schema changes, and be prepared to start from an empty database. Changing `ATR_VERSION` pulls new images but does not migrate the data. This is the main open gap on the VPS production path.

## Facts that apply to every deployment

These are stated once here. Runbooks should link to this section rather than repeat it.

1. **Five components, one database.** WebApp, Integration Hub API, Worker Service, MCP server and the Console client. All server components share one database (ADR-0002); the Console client talks only to the API.
2. **A Worker Service must run wherever the API runs.** Every API upload becomes a queued job; without a worker, jobs stay `Queued`. The SQLite flavor has no worker, so uploads that need the queue also stay `Queued`.
3. **Schema is raw SQL scripts, not EF migrations**, on the SQL Server path, which includes Azure (ADR-0004). Install the newest snapshot (`ATR 0.9`), then the scripts in `Migration/v0.9 to v1.0/` in version order (`0.7` sorts after `0.20` alphabetically, so sort by version number); see `Installation Manual.md` section 3. The Docker/PostgreSQL deployments are the exception (see above).
4. **First admin account.** It is created once from `SeedAccount__Email` / `SeedAccount__Password` against an empty user table. Change the placeholder values before exposing any server.
5. **One shared encryption key.** `Security__EncryptionKey` must be identical on the WebApp, API, Worker and MCP server. It encrypts stored secrets and the generated API keys; if it is empty, API and MCP requests are rejected with `401`.
6. **Large uploads need memory.** See *Hardware sizing* in the Installation Manual and *Large-file processing* in the Technical Manual.
7. **Timestamps are stored as UTC.**
8. **Sign-in needs HTTPS.** The WebApp's login and antiforgery cookies are Secure-only, so signing in over plain HTTP fails with HTTP 500. Put the WebApp behind HTTPS: IIS or Kestrel with a certificate, Container Apps ingress, the AKS Gateway (certificates from Let's Encrypt through cert-manager), a reverse proxy on a VPS (which must send `X-Forwarded-Proto` and be listed in `ForwardedHeaders:KnownProxies`/`KnownNetworks`), or the Caddy proxy in the local Docker files.
9. **FTP ingestion is plain FTP in v1.0.** The FTP tab has no SSL/TLS option and SFTP is not supported, so credentials and files travel unencrypted. Where FTP is used, keep the Worker Service and the FTP server on a private network or VPN and limit the FTP account to its upload folder.
10. **New installations start with safe defaults** (AI analysis off, 15-minute idle timeout, 8-hour maximum session, 7-day review period); an upgraded database keeps its existing values. See `Technical Manual.md` section 3.

Facts 1, 2 and 5 in one picture:

```mermaid
flowchart LR
    Console["Console client"] -->|"HTTPS + API key"| API
    subgraph Servers["Server components (any deployment)"]
        WebApp["WebApp"]
        API["Integration Hub API"]
        Worker["Worker Service"]
        MCP["MCP server<br/>(optional)"]
    end
    API ==>|"must be deployed with"| Worker
    Key{{"Security__EncryptionKey<br/>identical value everywhere"}}
    DB[("One shared database")]
    WebApp & API & Worker & MCP --> DB
    Key -.-> WebApp & API & Worker & MCP
```

## Related documents

- [Installation Manual](Installation%20Manual.md) and [Technical Manual](Technical%20Manual.md): the core documents.
- [Run docker compose locally](../CICD/Run%20docker%20compose%20locally.md), [Run docker compose on VPS](../CICD/Run%20docker%20compose%20on%20VPS.md), [Azure Pipelines](../CICD/Azure%20Pipelines.md) and [Build Docker Hub images from source code](../CICD/Build%20Docker%20Hub%20images%20from%20source%20code.md): one runbook per platform.
- `ReleaseNotes/RN v1.0.md`: what changed in v1.0.
- ADR-0002 (shared database), ADR-0004 (raw SQL schema), ADR-0009 (Docker evaluation flavors) in `AuditTrailReview.Docs/ADR/`.
