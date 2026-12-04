# 0002. Single shared database across all components

Status: Accepted
Date: 2026-09-01 - v1.0

## Context
Scans can originate from several entry points (manual web upload, FTP-polled Worker Service, HTTP API) and are processed in more than one process (WebApp, Worker Service). Reviewers need to see and act on all of them from one place, the web UI, regardless of how they arrived.

## Decision
All components connect to the same database through the same `AuditTrailReview.Database.ApplicationDbContext`, configured via each component's own `ConnectionStrings:DefaultConnection` (the WebApp's dev settings point at LocalDB database `GxPAuditTrail`, while the API's own `appsettings.json` still names `AuditTrailReview`, so check every component's connection string when setting up). SQL Server is the supported provider; `Database:Provider` can also select SQLite or PostgreSQL for evaluation only (ADR-0009). There is no per-component database, no message broker, and no synchronization step between components: a row written by any of them is immediately visible to all of them because they're reading and writing the same tables.

The shared database is also the hand-off mechanism between processes. The API stores uploads as `dbo.ScanUploadJob` rows that the Worker Service picks up, FTP files are claimed in `dbo.IngestedFile`, and API keys and the FTP, email, AI and security settings are all rows that the WebApp edits and the other components re-read (ADR-0005, ADR-0008).

```mermaid
flowchart LR
    WebApp["WebApp"]
    API["IntegrationHub.API"]
    Worker["Worker Service"]
    MCP["McpServer"]

    subgraph DB["One shared database"]
        direction TB
        Scans[("Scan data<br/>Scan · ScanResult · ScanResultAI<br/>ScanReviewer · ScanSigned")]
        Queue[("Work hand-off<br/>ScanUploadJob · IngestedFile")]
        Config[("Configuration<br/>Rules · EngineSettings · FtpConfiguration<br/>AiSettings · EmailSettings · SecuritySettings")]
        Keys[("Credentials<br/>Identity · ApiKeyCredential<br/>McpApiKeyCredential")]
        Audit[("Audit #amp; logs<br/>AuditTrail · UserActivityLog<br/>ApplicationLog")]
    end

    WebApp -->|"reads / writes all;<br/>only editor of config #amp; keys"| Config
    WebApp --> Keys
    WebApp --> Scans
    WebApp -->|"jobs > 10 MB"| Queue
    API -->|"enqueue every upload"| Queue
    API -.->|"check X-Api-Key"| Keys
    Worker -->|"claim · process"| Queue
    Worker -.->|"re-read every loop"| Config
    Worker -->|"save results"| Scans
    MCP -.->|"read-only"| Scans
    MCP -.->|"check key"| Keys
    WebApp & API & Worker --> Audit
```

*Solid arrows write, dotted arrows only read. Every arrow between two processes goes through a table; no component calls another directly (the Console client, which calls the API over HTTP, is outside this picture).*

**Data retention and backup policy, confirmed 2026-09-02:** both are explicit customer/deployment decisions, not something the application defines or enforces. Backup/restore stays a manual SQL Server DBA procedure (`BACKUP DATABASE` / `RESTORE DATABASE`, see `Technical Manual.md` §5) -- scheduling, frequency, and retention of the backups themselves are the customer's own operational choice, made at the infrastructure level (SQL Server Agent job, managed-SQL backup policy, etc.), not a feature the product builds or prescribes. (The PostgreSQL evaluation compose file includes a nightly `pg_dump` backup container, for that flavor only.) Scan/audit data retention (how long records are kept before archival or deletion) is likewise left to the customer/deployment: the application persists all scan data indefinitely today, with no built-in archival or deletion job, and that is by design rather than an oversight -- retention periods are frequently dictated by a customer's own regulatory environment, which varies by industry and jurisdiction, so a single policy baked into the product would be wrong for some deployments. This resolves `Path to v1.0.md` item 22 (URS DI-05/DI-06) as a decision rather than a code change.

## Consequences

**Positive:**
- Zero-latency consistency: a scan ingested via FTP at 2am is visible on the Dashboard the moment a reviewer opens it the next morning, with no sync/replication step to reason about.
- Simple to reason about and operate for a single-instance deployment: one connection string to configure per component, one database to back up.
- The internal audit-trail log, user activity log, rule configuration, and engine settings are all naturally singular and consistent across every ingestion path, since there's only one copy of each.

**Negative / known gaps:**
- **No database-level tenant or environment isolation.** All components in an environment must point at exactly the same database, and a misconfigured connection string in one component (e.g. the Worker Service pointed at a different environment's database than the WebApp) would silently ingest into the wrong place with no cross-check.
- **Shared schema evolution risk**, because every component references the same `ApplicationDbContext`: a schema change has to be coordinated across WebApp, API, Worker Service and MCP server deployments simultaneously, and there's no API-versioning or schema-versioning boundary between them. The database carries no version marker either, so nothing stops a component starting against a schema older or newer than it expects (ADR-0004).
- **Rule/engine-settings changes apply globally and immediately** to every ingestion path with no environment- or system-specific override; see the Rule-Based Review Engine configuration described in `3 Functional & Configuration Specification.md` FR-015/FR-016.
- No resiliency policy (retry/circuit breaker) is layered on top of the raw EF Core provider in any component; retry logic exists only at the work-item level (`IngestedFile` and `ScanUploadJob`, ADR-0005 and ADR-0008).
- Restoring the database to an earlier point also rolls back the Worker Service's `IngestedFile` and `ScanUploadJob` state, so files processed after the backup may be ingested again (see `Technical Manual.md`).

## Alternatives considered
- **A message broker between ingestion and processing** (e.g. each front door publishes a "file received" event, a single consumer processes it). Would decouple the front doors from direct database writes and allow independent scaling of ingestion vs. processing, at the cost of operational complexity (broker to run, at-least-once delivery / idempotency to design), and idempotency would still have to be designed. The Worker Service's duplicate-ingestion problem was solved with the `IngestedFile` claim table (ADR-0005), and the upload queue in ADR-0008 is in effect a small database-backed version of this broker.
- **A dedicated read API for the web UI**, separate from the write paths. Rejected as unnecessary for the current scale and would add a network hop with no clear benefit while everything is co-located.
