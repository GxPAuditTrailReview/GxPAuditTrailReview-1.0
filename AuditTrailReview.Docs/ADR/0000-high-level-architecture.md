# 0000. High-Level Architecture Overview

Status: 2026-11-20 (last updated, version 1.0)

This is the entry point to the `ADR/` folder: the architecture overview, the index of decisions, and the template for new ones. The folder holds Architecture Decision Records for **GxPAuditTrailReview**. An ADR captures one significant architectural decision, the context that drove it, and its consequences, so future contributors (and validation/QA reviewers) can understand *why* the system is built the way it is, not just *what* it does.

The overview below is loosely structured after arc42 (drivers, context, building blocks, runtime, deployment, cross-cutting concepts, risks) with C4-style diagrams at the context and container levels. It describes the system **as implemented in v1.0**; the individual ADRs record how each decision evolved. For requirement-by-requirement behavior, see `3 Functional & Configuration Specification.md` in `Validation Package/`.

**About C4.** The C4 model (Simon Brown) describes software architecture as a set of diagrams at four zoom levels, each one opening up a box from the level above. Each level answers a different question for a different reader:

| Level | Diagram | Question it answers | In this document |
|---|---|---|---|
| 1 | System context | Who uses the system and which other systems does it talk to? | [Section 2](#2-system-context) |
| 2 | Container | Which separately deployable processes and data stores make up the system, and how do they communicate? (A "container" here is any runnable unit, such as a web app, a service or a database, not necessarily a Docker container.) | [Section 3.1](#31-container-view) |
| 3 | Component | What are the main building blocks inside one container? | Not drawn; [section 3.2](#32-code-level-dependency-rule) gives the dependency rule between projects instead |
| 4 | Code | How is one component implemented (classes, interfaces)? | Not drawn; the source code and class remarks are the reference |

Levels 1 and 2 change rarely and are the ones most readers need, so this overview keeps only those as diagrams. Runtime and deployment views (sections 4 and 6) are supplementary diagrams that sit next to the C4 levels rather than being one of them.

**Contents**

1. [Architectural drivers](#1-architectural-drivers)
2. [System context](#2-system-context)
3. [Building blocks](#3-building-blocks)
4. [Runtime views](#4-runtime-views)
5. [Data view](#5-data-view)
6. [Deployment view](#6-deployment-view)
7. [Cross-cutting concepts](#7-cross-cutting-concepts)
8. [Quality goals and how the architecture meets them](#8-quality-goals-and-how-the-architecture-meets-them)
9. [Architectural risks and technical debt](#9-architectural-risks-and-technical-debt)
10. [ADR index, status values and template](#10-adr-index)

---

## 1. Architectural drivers

### 1.1 What the system does

GxPAuditTrailReview ingests audit-trail exports (CSV, XML, JSON) from regulated computerized systems, maps their heterogeneous headers onto one common audit-trail model, evaluates them against a deterministic rule set (19 rules in five categories: Data Integrity, Action Consistency, Temporal Checks, User Validation, Anomaly Detection), optionally adds an AI-assisted second opinion, and lets a human reviewer work through the findings and **close and approve** the review with an electronic signature (password re-entry plus a mandatory review conclusion). Since v1.0 a scan also has a reviewer list and a review period end, so overdue reviews are visible on the Dashboard. The product exists to make periodic audit-trail review (21 CFR Part 11, EU GMP Annex 11, ALCOA+) faster and more consistent, not to replace the reviewer's judgment.

### 1.2 Quality goals (ranked)

| # | Quality goal | What it means here | Main ADRs |
|---|---|---|---|
| Q1 | **Consistency of evaluation** | A file gives the same findings regardless of how it arrived (web, FTP, API) | 0003, 0008 |
| Q2 | **Data integrity and traceability** | A scan and its results are saved atomically; configuration and review actions are attributable and audited; timestamps are UTC | 0002, 0003, 0007 |
| Q3 | **Robustness with real-world file sizes** | Multi-hundred-MB, multi-million-row exports are processed without timeouts and survive process restarts | 0008, 0005 |
| Q4 | **Security and segregation of duties** | Authenticated access on every entry point, role-gated irreversible actions, secrets encrypted at rest | 0005, 0007, 0010 |
| Q5 | **Operability in a validated environment** | Changes are reviewable (plain SQL, settings audited), deployable per component, and the supported path stays narrow | 0001, 0004, 0009 |

### 1.3 Constraints

- **Technology:** .NET 10 (`global.json` pins SDK 10.0.400), ASP.NET Core, EF Core; every project targets `net10.0`.
- **Database:** SQL Server (Azure SQL on Azure) and PostgreSQL (Docker on a VPS) are the production providers; the Validation Package templates are written around SQL Server. SQLite is demo only (ADR-0009).
- **Schema change control:** schema is delivered as reviewable, re-runnable SQL scripts, not generated migrations (ADR-0004).
- **Regulatory:** the product sits inside a customer's GxP-validated landscape, so retention, backup, MFA and data residency of the AI call are explicit customer/deployment decisions rather than product features (ADR-0002, ADR-0006, ADR-0007).
- **Infrastructure footprint:** no message broker, cache, or external identity provider is required; one database is the only shared infrastructure.

---

## 2. System context

C4 level 1: who and what the system interacts with.

```mermaid
flowchart LR
    Reviewer["👤 Reviewer / Super User / Admin<br/><i>reviews findings, signs scans,<br/>configures rules and settings</i>"]
    QA["👤 QA / Tester<br/><i>explores data via an MCP chat client</i>"]
    Source["🏭 Regulated source system<br/><i>(LIMS, MES, CDS, …)<br/>exports audit trails</i>"]
    Script["⚙️ Integration script /<br/>bundled Console client"]

    ATR(["<b>GxPAuditTrailReview</b><br/>ingest · map · evaluate · review · sign"])

    FTP[("FTP server<br/>(customer-run drop folder)")]
    AI[("OpenAI / Azure OpenAI<br/><i>optional, off by default</i>")]
    SMTP[("SMTP server<br/><i>notifications</i>")]

    Reviewer -->|HTTPS, browser| ATR
    QA -->|MCP over HTTPS| ATR
    Script -->|HTTPS + X-Api-Key| ATR
    Source -->|drops export files| FTP
    ATR -->|polls| FTP
    ATR -->|scan summary / sampled findings| AI
    ATR -->|e-mail| SMTP
```

| Neighbour | Direction | Interface | Notes |
|---|---|---|---|
| Browser users | in | HTTPS, cookie session | Three roles: Admin, Super User, User (ADR-0007) |
| Integration scripts, Console client | in | REST, `X-Api-Key`, async `202` + polling | Upload only, never synchronous processing (ADR-0005, ADR-0008) |
| FTP server | out (pull) | FTP client (plain FTP in v1.0: FTPS exists in code but the tab offers no TLS option) | Off by default; one Worker instance serves one system (ADR-0005) |
| MCP chat client | in | MCP Streamable HTTP, API key | Strictly read-only (ADR-0010) |
| OpenAI / Azure OpenAI | out | HTTPS | Audit-trail data leaves the deployment only when an Admin enables it (ADR-0006) |
| SMTP server | out | SMTP | Settings in `dbo.EmailSettings` |

---

## 3. Building blocks

### 3.1 Container view

C4 level 2: the deployable processes and the one shared database.

```mermaid
flowchart LR
    subgraph Users[People]
        Reviewer["Reviewer / Admin<br/>(browser)"]
        QA["QA / Tester<br/>(MCP chat client, e.g. Claude)"]
    end

    subgraph ExternalSystems[External Systems]
        FTPServer[("FTP server")]
        ThirdParty["Third-party system<br/>or script"]
        CLI["AuditTrailReview.Console<br/>(CLI client)"]
    end

    subgraph App["GxPAuditTrailReview (application tier)"]
        WebApp["<b>WebApp</b><br/>Razor Pages + Identity<br/>inline #amp; Tier.Immediate processing"]
        API["<b>IntegrationHub.API</b><br/>validate #amp; enqueue only<br/>(X-Api-Key)"]
        Worker["<b>IntegrationHub.WorkerService</b><br/>FTP poller + Tier.Worker queue"]
        MCP["<b>McpServer</b><br/>Streamable HTTP, read-only"]
        Engine[["<b>Engine</b> (library, in-process)<br/>parse · map · 19 rules · AI · job processor"]]
    end

    OpenAI[("OpenAI / Azure OpenAI")]
    DB[("<b>SQL Server</b><br/>single shared database<br/>data + config + job queue")]

    Reviewer -->|HTTPS| WebApp
    ThirdParty -->|HTTPS + X-Api-Key| API
    CLI -->|HTTPS + X-Api-Key| API
    FTPServer -->|polled on interval| Worker
    QA -->|MCP over Streamable HTTP| MCP

    WebApp -.uses.-> Engine
    API -.uses.-> Engine
    Worker -.uses.-> Engine
    MCP -.uses.-> Engine

    WebApp -->|AI analysis, if enabled| OpenAI
    Worker -->|AI analysis, if enabled| OpenAI

    WebApp -->|read/write| DB
    API -->|"enqueue ScanUploadJob"| DB
    Worker -->|"claim · process · save"| DB
    MCP -->|read-only| DB
```

| Component | Project | Responsibility | Writes to DB? | Hosting |
|---|---|---|---|---|
| **Web application** | `AuditTrailReview.WebApp` | Razor Pages UI + ASP.NET Core Identity: systems, upload/preview, findings review, sign/reopen, rule engine configuration, user/role administration, all settings, logs. Seeds reference data at startup. | yes | container |
| **Integration Hub API** | `AuditTrailReview.IntegrationHub.API` | `POST /api/ScanProcessing/scan` (validate, store as `Tier.Worker` job, answer `202` + `jobId`) and `GET /api/ScanProcessing/scan/{jobId}` (status). Never processes a file. | queue rows only | container |
| **Integration Hub Worker Service** | `AuditTrailReview.IntegrationHub.WorkerService` | (a) polls the FTP folder configured under Settings > FTP; (b) drains `Tier.Worker` jobs, one at a time. | yes | container / Windows Service (Inno Setup installer) |
| **MCP server** | `AuditTrailReview.McpServer` | Six read-only query tools for a chat client; never calls `SaveChanges`. | **no** | container |
| **Console client** | `AuditTrailReview.Console` | Posts a local file to the API and polls the job until it finishes. No DB reference. | n/a | short-lived CLI |
| **Engine** | `AuditTrailReview.Engine` | All business logic: `AuditTrailFileParser`, `AuditTrailMapper`, `ScanResultService` (rules), `ScanProcessingService`, `ScanUploadJobProcessor`, AI prompt/client, background queue, e-mail, audit-trail and activity logging, `ApiKeyProtector`. | via callers | library |
| **Database** | `AuditTrailReview.Database` | `ApplicationDbContext`, Identity user, provider selection (`Database:Provider`), SQL schema scripts. | — | library + scripts |
| **Model** | `AuditTrailReview.Model` | Entity and enum types shared by all projects. | — | library |
| **Tests** | `UnitTest`, `UISeleniumTest`, `UIPlaywrightTest` | MSTest unit tests (EF InMemory/SQLite, in CI); Selenium (self-hosting, not in CI); Playwright (manual pipeline against a running environment). | — | — |
| **Docs** | `AuditTrailReview.Docs` | This documentation set; `Product/User manual.md` is also runtime content rendered by the WebApp. | — | — |

### 3.2 Code-level dependency rule

Dependencies point one way only; nothing below a layer knows about the layer above it (ADR-0001).

```mermaid
flowchart BT
    Model["Model<br/><i>entities, enums</i>"]
    Database["Database<br/><i>ApplicationDbContext</i>"]
    Engine["Engine<br/><i>business logic</i>"]
    WebApp["WebApp"]
    API["IntegrationHub.API"]
    Worker["IntegrationHub.WorkerService"]
    Mcp["McpServer"]
    Console["Console"]

    Database --> Model
    Engine --> Database
    WebApp --> Engine
    API --> Engine
    Worker --> Engine
    Mcp --> Engine
    Console -. "HTTP only<br/>(no project reference)" .-> API
```

Practical consequence: a change in `Engine` or `Database` rebuilds and redeploys every host together; there is no versioned contract between them (ADR-0002).

---

## 4. Runtime views

### 4.1 The single processing pipeline

Every ingestion path ends in `ScanProcessingService.ProcessFileAsync` (or, for web uploads up to 10 MB, an inline equivalent in `Pages/Scan/Scan.cshtml.cs` that calls the same parser, mapper and rule service). This is the heart of the system's **consistency** goal (Q1).

```mermaid
sequenceDiagram
    autonumber
    participant Caller as Ingestion path<br/>(inline / Immediate / Worker / FTP)
    participant SPS as ScanProcessingService
    participant Parser as AuditTrailFileParser
    participant Mapper as AuditTrailMapper
    participant Rules as ScanResultService
    participant DB as SQL Server
    participant Q as IBackgroundTaskQueue
    participant AI as OpenAI / Azure OpenAI

    Caller->>SPS: ProcessFileAsync(stream, system, …)
    SPS->>Parser: parse CSV / XML / JSON
    Parser-->>SPS: raw rows
    SPS->>Mapper: map headers → common model
    Mapper-->>SPS: audit-trail records
    SPS->>DB: load Rules + EngineSettings
    SPS->>Rules: ApplyRulesAndGenerateResults
    Note over Rules: dataset-wide checks pre-computed once<br/>(A2 chain, A3 duplicates, C1 order, E1 bursts)
    Rules-->>SPS: findings per record
    SPS->>DB: BEGIN TRAN · insert Scan + ScanResult rows · COMMIT
    alt AiAnalysisEnabled
        SPS->>Q: enqueue AI work item (after commit)
        Q-)AI: prompt (full rows ≤ 300, else sampled findings + statistics)
        AI--)Q: insights / recommendations
        Q-)DB: insert ScanResultAI rows
    end
    SPS-->>Caller: ScanId
```

Key properties: rules and thresholds are read from the database **per scan**, so behaviour follows stored configuration, not the code path; the scan is durable before AI runs, and an AI failure is logged, never propagated (ADR-0003, ADR-0006).

### 4.2 Choosing where a file is processed

```mermaid
flowchart TD
    Start([File arrives]) --> From{Entry point?}
    From -->|FTP drop| Claim["Claim in dbo.IngestedFile<br/>(Processing)"] --> WorkerRun
    From -->|Integration Hub API| Validate["Validate system, extension,<br/>non-empty"] --> WorkerJob
    From -->|WebApp upload| Size{Size?}
    Size -->|"≤ 10 MB"| Inline["Inline in the HTTP request"]
    Size -->|"10 – 50 MB"| Immediate["ScanUploadJob, Tier.Immediate<br/>bytes in memory, WebApp background queue"]
    Size -->|"> 50 MB (≤ 750 MiB)"| WorkerJob["ScanUploadJob, Tier.Worker<br/>bytes in FileContent, Status = Queued"]
    WorkerJob --> WorkerRun["Worker Service<br/>one job at a time, oldest first"]
    Inline --> Pipeline[[ProcessFileAsync pipeline]]
    Immediate --> Pipeline
    WorkerRun --> Pipeline
```

### 4.3 Asynchronous API upload

```mermaid
sequenceDiagram
    autonumber
    participant C as Console client / script
    participant API as IntegrationHub.API
    participant DB as SQL Server
    participant W as Worker Service

    C->>API: POST /api/ScanProcessing/scan (file, systemId, X-Api-Key)
    API->>API: rate limit → API key check → validation
    API->>DB: INSERT ScanUploadJob (Tier.Worker, Source=Api, Queued, FileContent)
    API-->>C: 202 Accepted { jobId }
    loop every polling interval
        W->>DB: claim oldest Queued job → Processing (ExecuteUpdate)
        W->>DB: stream FileContent (SequentialAccess)
        W->>W: ProcessFileAsync pipeline
        W->>DB: Completed + ScanId, clear FileContent<br/>(or requeue, Failed after 3 attempts)
    end
    loop until Completed / Failed
        C->>API: GET /api/ScanProcessing/scan/{jobId}
        API-->>C: status (+ ScanId)
    end
```

### 4.4 Failure and restart behaviour

| Situation | What happens | Mechanism |
|---|---|---|
| Worker Service dies mid-job | On next start, `Tier.Worker` rows left in `Processing` go back to `Queued` | `RecoverStuckWorkerJobsAsync`; Windows Service auto-restart via `sc failure` |
| Worker Service dies mid-FTP-file | `IngestedFile` rows left in `Processing` reset to `Pending`; retried up to 3 times | `RecoverStuckClaimsAsync` |
| WebApp restarts with `Tier.Immediate` jobs in flight | Those jobs are marked `Failed` (bytes were only in memory); user re-uploads | `FailStuckImmediateJobsAsync` |
| Crash between saving `Scan` and `ScanResult` | Cannot happen: both are in one explicit transaction | `ProcessFileAsync` |
| AI service down or key invalid | Scan unaffected; error logged; AI tab shows neutral message after 10 minutes | in-memory background queue, per-item timeout |
| Startup recovery itself throws | Caught and logged, host keeps running (an unhandled exception would exit with code 0 and no trace) | try/catch in `Worker.ExecuteAsync` |

---

## 5. Data view

One database serves as **system of record, configuration store and work queue** at the same time (ADR-0002). The main tables, grouped by concern:

| Concern | Tables | Notes |
|---|---|---|
| Systems under review | `SystemATR`, `SystemType` | A scan always belongs to one system; `SystemATR` carries the risk class and GxP impact (v1.0, informational) |
| Scan results | `Scan`, `ScanResult`, `ScanResultAI`, `ScanFile` | `Scan` + `ScanResult` written atomically; `ScanResultAI` added asynchronously; `Scan` holds the review period end and review conclusion (v1.0) |
| Review & e-signature | `ScanReviewer`, `ScanSigned` | Reviewers per scan (informational, v1.0); close review & approve and reopen, each signature with the system's risk class and GxP impact at that moment; reopen restricted to Admin / Super User |
| Rule engine configuration | `RuleCategories`, `Rules`, `EngineSettings` | Global, read per scan, changes audited; rule ids are never reused; `EngineSettings` also holds the Upload Header Mapping keywords (v1.0) |
| Work coordination | `ScanUploadJob`, `IngestedFile` | Claim-before-work state machines; the only "queues" in the system |
| Integration & platform settings | `FtpConfiguration`, `AiSettings`, `EmailSettings`, `GeneralSettings`, `SecuritySettings` | Edited in Admin Panel > Settings, re-read at runtime, no restart needed; `GeneralSettings.ReviewPeriodDays` sets each new scan's review period end |
| Credentials | Identity tables, `ApiKeyCredential`, `McpApiKeyCredential` | Two separate key pools; key material AES-256-GCM encrypted |
| Audit & logs | `AuditTrail` (internal audit trail), `UserActivityLog`, `ApplicationLog` (Serilog) | The product's own Part 11 audit trail plus technical logs; `ApplicationLog.ErrorCode` holds the `ATR-nnnn` code of every Warning-and-above event (v1.0) |

```mermaid
stateDiagram-v2
    direction LR
    [*] --> Queued: API / WebApp > 50 MB
    Queued --> Processing: Worker claims (oldest first)
    Processing --> Completed: scan saved, FileContent cleared
    Processing --> Queued: failure, attempt < 3
    Processing --> Failed: failure, attempt = 3
    Processing --> Queued: Worker restart recovery
    Completed --> [*]
    Failed --> [*]
```

*`ScanUploadJob` lifecycle for `Tier.Worker`. `IngestedFile` follows the same claim-before-work pattern for FTP files.*

Schema delivery: a full snapshot (`ATR 0.9 20261116`, SQL2025 and SQL2012 variants) plus numbered, re-runnable incremental scripts under `Migration/` (v1.0 adds `ATR 0.41` to `0.46`); there is no schema-version table (ADR-0004).

---

## 6. Deployment view

| Topology | Database | Components | Status |
|---|---|---|---|
| **Production: Azure (Container Apps)** | Azure SQL (SQL Server schema) | WebApp; API **+** Worker Service (always together); optionally MCP server, as Container Apps | Schema via SQL scripts (`deploy/Deploy-Database.ps1` in the Azure pipeline). The Validation Package templates are written around the SQL Server install, so this path stays closest to them. |
| **Production: Azure (AKS)** | Azure SQL (SQL Server schema, same as Container Apps) | The same four components as pods of one Helm release: WebApp and Worker Service one replica each, API, optionally MCP server; reached through a Gateway (Gateway API) with HTTPS certificates from Let's Encrypt | Cluster by `deploy/infra/aks.bicep`, applications by the Helm chart `deploy/helm/atr`, both deployed by `pipelines/pipeline-deploy-on-azure-cloud-container-aks.yml`; schema as for Container Apps. For customers that require Kubernetes. The cluster configuration becomes part of the validated system, and the deployment should be tested in the customer's environment before production use. |
| **Production: Docker on a VPS** | PostgreSQL 16 container | WebApp (8080), API (8081), MCP (8082), Worker Service, nightly `pg_dump` | `docker/docker-compose.postgres.yml`, deployed by the VPS pipeline. Schema from the EF model, **no upgrade path yet**. The customer runs the server (patching, backups, monitoring, HTTPS) and adapts the validation evidence to this stack. |
| Reference install | SQL Server (on-prem or LocalDB) | WebApp; optionally API **+** Worker Service; optionally MCP server | Manual install per `Installation Manual.md`; Worker Service also available as a Windows Service installer. The path the Validation Package templates describe. |
| Evaluation: local Docker | PostgreSQL 16 container, or SQLite for a demo | As the VPS flavor; SQLite has WebApp only (no Worker, so `Tier.Worker` jobs stay `Queued`) | `docker/docker-compose.desktop-postgres.yml` runs the prebuilt Docker Hub images (`adrkrz/gxpaudittrailreview`) behind Caddy on one machine; `docker/docker-compose.sqlite.yml` is demo only. |

Deployment rules that follow from the architecture:

- **The API must never be deployed without a Worker Service** pointed at the same database.
- **All components must point at exactly the same database**; nothing cross-checks connection strings (ADR-0002).
- **One Worker Service instance per FTP-ingested system**; the job queue is drained sequentially, so running more Worker instances for throughput is not a supported pattern today.
- Schema scripts are applied **before** deploying new component versions; every host shares the same `ApplicationDbContext`.

---

## 7. Cross-cutting concepts

### 7.1 Security

| Entry point | Authentication | Authorization | Abuse protection |
|---|---|---|---|
| WebApp | ASP.NET Core Identity, cookie session; password, lockout and idle/absolute timeouts from `dbo.SecuritySettings` | Three roles via `[Authorize(Roles=…)]` plus an in-handler check for reopen | Account lockout; antiforgery; security headers (CSP, `X-Frame-Options: DENY`, HSTS) |
| Integration Hub API | `X-Api-Key` validated per request against `dbo.ApiKeyCredential` (revocation is immediate) | Any valid key may upload; target system must exist | Fixed-window rate limit before auth (per key, or per IP); Swagger only in Development |
| MCP server | `X-Api-Key` or Bearer against `dbo.McpApiKeyCredential` | Read-only by construction | Per-IP rate limit before auth; 200-row cap per call |

Secrets (API keys, FTP password, AI key) are encrypted with `ApiKeyProtector` (AES-256-GCM) and never shown again or written to the audit trail. MFA and external identity providers are out of scope by decision (ADR-0007).

### 7.2 Data integrity and auditability

- **Atomic results:** a scan and all its findings commit together or not at all.
- **Configuration is data, and data changes are audited:** rule toggles, thresholds and settings go through `IAuditTrailService` into the internal audit trail; logins, logouts, failed logins and lockouts go to `UserActivityLog`.
- **Results are immutable with respect to configuration:** stored scans are never re-evaluated, so a scan reflects the rule configuration in force when it was processed.
- **Time:** all timestamps the application writes are UTC (`DateTime.UtcNow`, NFR-042). Timestamps *inside* imported audit-trail records are kept as delivered.
- **Retention and backup** are customer decisions; the product keeps all scan data indefinitely by design (ADR-0002).

### 7.3 Configuration

Almost all runtime behaviour is configured **in the database**, edited through the WebApp and re-read by the other processes on use: rules, engine thresholds and Upload Header Mapping keywords, AI provider/model/limits, FTP connection and switch, e-mail, security policy, display settings and the default review period, API and MCP keys. `appsettings.json` is limited to connection strings, the database provider, logging, rate-limit windows and the seed admin account. Benefit: no redeploy for operational changes, and every change is audited. Cost: an empty or wrongly seeded database changes behaviour, and seed data only fills empty tables.

### 7.4 Asynchrony and work coordination

The system has exactly two asynchronous mechanisms, deliberately different in durability:

| Mechanism | Used for | Durable? | Concurrency |
|---|---|---|---|
| `ScanUploadJob` / `IngestedFile` tables | File processing (`Tier.Worker`, FTP) | **yes**, survives restarts, retried | one at a time per Worker |
| `IBackgroundTaskQueue` (in-memory channel) | AI analysis, `Tier.Immediate` uploads | no, lost on restart | one at a time per host |

No message broker is used; the shared database is the hand-off between processes (ADR-0002, ADR-0008).

### 7.5 Large-data handling

Blob columns are never loaded through EF change tracking: status changes use set-based `ExecuteUpdateAsync`, file bytes are streamed with a `SequentialAccess` reader (and a provider-neutral second connection on PostgreSQL). The AI payload is bounded by row caps and sampling. Parsing is not yet streaming, so peak memory still grows with row count (ADR-0008).

### 7.6 Observability

Serilog in the WebApp, API and Worker Service, writing to the console and to `dbo.ApplicationLog`, with a per-request correlation id (`RequestCorrelationMiddleware`) in the WebApp. Since v1.0 every Warning-and-above event carries a stable `ATR-nnnn` error code (`Engine/Logging/ErrorCodes.cs`, the Console client's own `ConsoleErrorCodes.cs`, catalogue in `Tech/Error Codes.md`), stored in `ApplicationLog.ErrorCode`. The MCP server uses standard ASP.NET Core console logging, logs one attributed line per request, and exposes `GET /health`. Job and file state is observable in `ScanUploadJob` / `IngestedFile` and, for users, through the notification bell and the API status endpoint.

---

## 8. Quality goals and how the architecture meets them

| Goal | Scenario | Architectural answer | Residual risk |
|---|---|---|---|
| Q1 Consistency | The same file is sent by FTP, API and web upload | One parser, mapper and rule service in `Engine`; rules loaded from DB per scan | Inline web path still duplicates the orchestration around the rules (R4) |
| Q2 Integrity | Process is killed while saving a 2-million-row scan | Single transaction for `Scan` + `ScanResult`; claim-before-work with restart recovery | AI results can be lost on restart (R6) |
| Q2 Traceability | An auditor asks who disabled rule C1 and when | Rule changes audited via `IAuditTrailService`, UTC timestamps, scans keep their evaluation-time results | MCP access only in console log (R8) |
| Q3 Robustness | A 714 MB, 5-million-row export is uploaded | `Tier.Worker` queue, streamed blob read, async `202` API | Sequential queue blocks later jobs; memory scales with rows (R3) |
| Q4 Security | A User tries to delete a scan; a revoked API key is replayed | Role attributes; per-request key lookup with immediate revocation; rate limits before auth | Role names are repeated strings; no MFA |
| Q5 Operability | DBA needs to review the v1.0 schema change before go-live | Plain, re-runnable SQL scripts; DB-backed settings without redeploy | No schema-version tracking or rollback (R1) |

---

## 9. Architectural risks and technical debt

Collected from the "Negative / known gaps" sections of the ADRs, ranked by impact on a validated production deployment.

| # | Risk / debt | Impact | Source | Possible direction |
|---|---|---|---|---|
| R1 | No schema-version marker; components can start against a mismatched schema; no rollback | High | 0004 | Version table checked at startup, or EF migrations scripted for change control |
| R2 | Two schema definitions (SQL scripts vs. EF model for SQLite/PostgreSQL), nothing checks they agree | Medium | 0004, 0009 | Schema comparison test in CI |
| R3 | Strictly sequential job processing; non-streaming parser | Medium | 0008 | Streaming parser; bounded parallelism with row-level claims |
| R4 | Inline web upload (≤ 10 MB) duplicates `ProcessFileAsync` orchestration | Medium | 0001, 0003 | Route inline uploads through `ProcessFileAsync` |
| R5 | API without Worker silently leaves jobs `Queued`; no health endpoint on WebApp/API/Worker | Medium | 0008 | Health checks that report queue age and Worker heartbeat |
| R6 | AI analysis queue is in-memory: lost on restart, no retry, no persisted "failed" state | Low–Medium | 0006 | Database outbox reusing the `ScanUploadJob` pattern |
| R7 | Misconfigured connection string ingests into the wrong environment unnoticed | Medium | 0002 | Environment identifier stored in DB and checked by each host |
| R8 | MCP access attribution only in console log; DB login not forced read-only | Low | 0010 | Persisted access log; read-only DB login for the MCP host |
| R9 | PostgreSQL is a production deployment (Docker on a VPS) but has no schema upgrade path, and the validation templates do not describe it | High (open) | 0009 | Add a PostgreSQL migration mechanism; adapt the IQ/OQ templates to the Docker/PostgreSQL stack |

---

## How these were produced

ADRs 0001 to 0007 were **reconstructed retroactively** from the v0.6 codebase rather than transcribed from original design discussions, which weren't captured at the time; ADRs 0008 to 0010 were written shortly after the work shipped. All of them were reviewed against the v1.0 code on 2026-11-19 and 2026-11-20 and describe the decision **as it is implemented now**, with the trade-offs and open gaps that remain. Earlier designs that were replaced (for example the synchronous AI call, the static API key lists, the in-memory FTP tracking) are mentioned in the Alternatives sections only; git history has the rest. Going forward, new architectural decisions should get a new ADR at decision time, not after the fact, and an ADR should be edited in place when the code it describes changes. When an ADR changes, check whether sections 3 to 9 of this overview need the same change.

## 10. ADR index

| # | Title | Status | Primary concern |
|---|---|---|---|
| 0000 | High-Level Architecture Overview (this file) | Living document (2026-11-20, v1.0) | — |
| [0001](0001-modular-multi-project-solution.md) | Modular multi-project .NET solution | Accepted | Structure |
| [0002](0002-shared-database-across-components.md) | Single shared database across all components | Accepted | Data, integration |
| [0003](0003-shared-rule-engine-library.md) | Shared rule engine library reused by all ingestion paths | Accepted | Consistency (Q1) |
| [0004](0004-raw-sql-schema-scripts.md) | Database schema managed via raw SQL scripts, not EF Core migrations | Accepted (contested; see Consequences) | Change control (Q5) |
| [0005](0005-integration-hub-ftp-and-api.md) | Integration Hub as two ingestion paths: FTP-polling Worker Service and API-key-authenticated HTTP API | Accepted | Integration, security |
| [0006](0006-automatic-ai-analysis-on-manual-upload.md) | Automatic, asynchronous AI-assisted analysis of ingested scans (optional, off by default) | Accepted | AI, resilience |
| [0007](0007-aspnet-core-identity-three-role-model.md) | ASP.NET Core Identity with a three-role model (Admin / Super User / User) | Accepted | Security (Q4) |
| [0008](0008-tiered-large-upload-queue.md) | Tiered large-upload processing through a database-backed job queue (`ScanUploadJob`) | Accepted | Robustness (Q3) |
| [0009](0009-evaluation-docker-flavors-sqlite-postgres.md) | Self-contained SQLite and PostgreSQL Docker flavors for evaluation | Accepted | Deployment |
| [0010](0010-mcp-server-for-qa-data-exploration.md) | Read-only MCP server for QA data exploration, kept separate from the Integration Hub API | Accepted | Data access, security |

## Status values used

- **Proposed**: under discussion, not yet implemented.
- **Accepted**: implemented and in active use.
- **Accepted (contested)**: implemented, but review surfaced consequences serious enough that the decision should be revisited.
- **Superseded by NNNN**: replaced by a later ADR (link included).
- **Deprecated**: no longer applicable; kept for history.

## Template for new ADRs

```markdown
# NNNN. Title

Status: Proposed | Accepted | Superseded by NNNN | Deprecated
Date: YYYY-MM-DD - vX.Y
Related: ADR-XXXX, FR-/NFR-xxx (if any)

## Context
What forces / constraints / problem led to this decision? Which quality goal (Q1–Q5) is at stake?

## Decision
What did we decide to do?

## Consequences
What becomes easier or harder as a result? Include known trade-offs and follow-ups honestly.
Note any GxP / validation impact (validated path changed? IQ/OQ scripts or manuals to update?).

## Alternatives considered
What else was possible, and why wasn't it chosen?
```

After adding an ADR, add it to the index above and update the affected overview sections (3 to 9).
