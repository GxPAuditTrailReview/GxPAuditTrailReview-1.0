# Product Requirements Document (PRD) v1.0

## Document Control
- **Product:** GxPAuditTrailReview
- **Version:** 1.0
- **Date:** 2026-12-01
- **Status:** Updated for release v1.0 (release date to be confirmed in `ReleaseNotes/RN v1.0.md`)
- **Previous version:** 0.9
- **Source of truth:** Current solution code and documents in `AuditTrailReview.Docs`

| Version | Date | Change |
|---|---|---|
| 0.9 | 2026 | Baseline after release v0.9 (FTP settings in the database, stored original file, per-record audit trail tabs, MCP server). |
| 1.0 | 2026-11-19 | Updated for release v1.0: scan reviewers, review period end and conclusion, Overdue reviews card, risk class and GxP impact, Upload Header Mapping, review report, dark mode, simplified FTP tab (plain FTP only), Docker Hub images; Mermaid diagrams added. |

---
## Current solution (codebase snapshot)

Summary of projects present in the solution (all projects target .NET 10 / net10.0):

- **AuditTrailReview.WebApp**: Razor Pages web application (UI, ASP.NET Core Identity, EF Core), containerized via its own `Dockerfile`.
- **AuditTrailReview.IntegrationHub.API**: ASP.NET Core Web API exposing `POST /api/ScanProcessing/scan`, authenticated with an `X-Api-Key` header checked against revocable keys kept encrypted in `dbo.ApiKeyCredential`; it only stores an upload and answers `202` with a job ID, and the Worker Service processes it; containerized.
- **AuditTrailReview.IntegrationHub.WorkerService**: hosts the Integration Hub Worker Service (`Worker.cs`, project file `AuditTrailReview.IntegrationHub.WorkerService.csproj`) plus the FTP polling logic (`FTP/FtpFileCheckerService.cs`) and the `ScanUploadJob` queue poller; containerized. FTP settings are not in `appsettings.json`: they are stored in `dbo.FtpConfiguration` and edited by an Admin under Application settings → FTP (off by default). The earlier duplicate, largely-empty folder has been removed; only this one project exists now.
- **AuditTrailReview.Database**: EF Core `ApplicationDbContext` and shared model access. Schema changes are managed via versioned raw SQL scripts in `Database schema/` (a full snapshot, currently `ATR 0.9`, plus the incremental scripts in the `Migration/` folders, e.g. `ATR 0.41` to `0.46` for v1.0), not EF Core code-first migrations.
- **AuditTrailReview.Engine**: core business logic: file parsing, header-keyword mapping to a common model, the 19-rule review engine, optional AI analysis (OpenAI or Azure OpenAI), and shared services (email, user activity logging, internal audit trail logging).
- **AuditTrailReview.Model**: shared domain model types (scan, system, rule, engine settings, review status, etc.).
- **AuditTrailReview.Console**: a single cross-platform console client (the earlier duplicate `AxteonAuditTrailReview.ConsoleApp` project has been removed) that posts a local file to the Integration Hub API, configured via a per-instance `appsettings.json` next to the exe, with an optional `appsettings.Development.json` override (file-only: there is no environment-variable fallback), meant for standalone deployment to many different machines without requiring OS-level environment variable setup on each one. It does not currently ship a `Dockerfile`.
- **AuditTrailReview.McpServer**: optional read-only Model Context Protocol server that lets an LLM chat client query systems, scans, findings and the application change log with an administrator-issued key.
- **AuditTrailReview.UnitTest**: MSTest unit tests for the Engine (parsing, mapping, rule execution, scan processing, the upload job queue), the WebApp page models, tag helpers and services, the Integration Hub API, the MCP server and the security helpers. They run on EF Core InMemory/SQLite, so no SQL Server is needed; see `Test/Matrix-TestCases-Tests.md`.
- **AuditTrailReview.UISeleniumTest**: UI tests using Selenium WebDriver (not run in CI).
- **AuditTrailReview.UIPlaywrightTest**: Playwright UI smoke tests (`TC-UI-xxx`) that can run against any running environment through the manual `pipeline-ui-tests-external-env` pipeline.
- **AuditTrailReview.Docs**: documentation project (this docs set).
- **Deployment assets** (outside the .NET solution): `docker/` holds the Docker Compose files for the SQL Server, PostgreSQL and SQLite flavors (the PostgreSQL flavor adds the MCP server and a nightly `pg_dump` backup service, 14 days' retention by default; the backup is written to the same host, so it has to be copied off it); `docker/docker-compose.desktop-postgres.yml` runs the published Docker Hub images (`adrkrz/gxpaudittrailreview`, pinned with `ATR_VERSION`) on Docker Desktop for evaluation, without the source code; `deploy/` and `pipelines/` hold the manual per-customer Azure deployment (build and push the images, apply the SQL scripts to Azure SQL, roll out Container Apps, smoke test; an alternative pipeline deploys the same environment to Azure Kubernetes Service (AKS) with the Helm chart in `deploy/helm/atr`), the VPS deployment pipeline (`pipeline-deploy-on-mikrus-vps.yml`) and the CI and UI-test pipelines; `CICD/` holds the step-by-step guides (for example the Mikrus VPS with Docker).

Refer to `AuditTrailReview.Docs/Tech/TechStack.md` for more detailed tech stack and project responsibilities.

### Component overview

All server components share one database (ADR-0002); the Console client only talks to the API, and the MCP server only reads.

```mermaid
flowchart LR
    Browser["Browser<br/>(Admin / Super User / User)"] --> WebApp["WebApp<br/>Razor Pages + Identity"]
    Console["Console client<br/>(CLI)"] -->|"X-Api-Key"| API["IntegrationHub.API<br/>202 + jobId"]
    Ext["External system"] -->|"X-Api-Key"| API
    Ftp[("FTP server<br/>(plain FTP)")] -->|"polled"| Worker["IntegrationHub<br/>Worker Service"]
    LLM["LLM chat client"] -->|"MCP key"| MCP["McpServer<br/>(optional, read-only)"]

    subgraph Core["Shared libraries"]
        Engine["Engine<br/>parse · map · 19 rules · AI"]
        Model["Model"]
        Database["Database<br/>ApplicationDbContext"]
    end

    WebApp & API & Worker & MCP --> Core
    Database --> DB[("Shared database<br/>SQL Server · PostgreSQL · SQLite")]
    API -. "queued jobs (ScanUploadJob)" .-> Worker
    Engine -. "optional, after the scan is saved" .-> AI["OpenAI /<br/>Azure OpenAI"]
```


## 1. Product Summary
GxPAuditTrailReview is a web-based audit trail review platform for GxP-relevant systems. The product enables users to upload audit trail files, standardize incoming records, apply configurable rule-based checks, review findings, and close scans with sign-off. It also includes an Integration Hub (a Worker Service that polls FTP, and an authenticated HTTP API) plus a console client, so audit trail files can be ingested automatically or scripted, in addition to manual upload; all paths write into the same shared database.

The current implementation is centered on:
- A Razor Pages web application for operational use
- A rule-based review engine (19 rules across 5 categories) with configurable thresholds and per-rule enablement
- An optional AI analysis step (OpenAI by default, or Azure OpenAI; provider and model configurable; off on a new installation until an Admin enables it) that runs automatically after every scan once enabled
- Database-backed persistence for systems, scans, findings, signatures, logs, and engine settings
- A Worker Service (FTP polling) and an authenticated HTTP API for background/external ingestion, both sharing the same processing pipeline
- A console client for scripted/CLI submission to the API
- Per-scan reviewers, a review period end and a mandatory review conclusion; per-system risk class and GxP impact (informational)
- A light and a dark display theme
- A one-sheet Excel review report for closed and approved scans
- An optional read-only MCP server that lets an LLM chat client explore selected data

### 1.1 What's new in v1.0
Release v1.0 builds on v0.9 (details in `ReleaseNotes/RN v1.0.md`; database scripts `ATR 0.41` to `0.46` in `Migration/v0.9 to v1.0/`):

| Area | v1.0 change | DB script |
|---|---|---|
| Review | More than one reviewer per scan; Dashboard tab "My scans to review / approval" | `0.41` |
| Systems | Risk class (High / Medium / Low) and GxP impact (Direct / Indirect / None), recorded on every signature | `0.42` |
| Review | Review period end (default 7 days, change needs a reason) and a mandatory review conclusion | `0.43` |
| Dashboard | "Overdue reviews" card and "Show overdue scans" button on the Scans list | — |
| Mapping | Upload Header Mapping: admin-added header keywords per field | `0.44` |
| FTP | Simpler FTP tab with Test connection; plain FTP only; default remote folder `/GxPAuditTrailReview` | `0.45` |
| Reporting | Review report (protected one-sheet Excel, A4 landscape) after close and approve | — |
| UI | Dark mode; Scan ID column and search; compact Dashboard; "Close review & approve" | — |
| Defaults | New installations: AI analysis off, idle timeout 15 min, maximum session 8 h | — |
| Deployment | Production deployments: Azure (Container Apps or AKS, with Azure SQL) and Docker on a VPS (PostgreSQL, deployment pipeline); images on Docker Hub for Docker Desktop evaluation | — |

```mermaid
flowchart LR
    V08["<b>v0.8</b><br/>Tiered upload queue for large files<br/>API stores, Worker Service processes<br/>SQLite and PostgreSQL Docker flavors"]
    V09["<b>v0.9</b><br/>FTP settings in the database<br/>Stored original file<br/>Per-record audit trail tabs · MCP server"]
    V10["<b>v1.0</b><br/>Reviewers, review period end, conclusion<br/>Risk class and GxP impact<br/>Header Mapping · review report · dark mode"]
    V08 --> V09 --> V10
```

---

## 2. Problem Statement
GxP-regulated organizations receive audit trails from multiple systems and vendors in inconsistent formats. Manual review is time-consuming, difficult to standardize, and hard to trace. Teams need a repeatable way to:
- ingest audit trail data from different sources,
- normalize it into a common structure,
- detect suspicious or non-compliant events,
- document review outcomes, and
- keep an auditable record of review and sign-off.

---

## 3. Product Vision
Provide a practical and traceable audit trail review platform that helps quality, validation, and system owners review audit trails consistently across vendors and file formats.

---

## 4. Goals
### 4.1 Business Goals
- Reduce manual effort required to review audit trail files.
- Standardize review across systems and vendors.
- Improve traceability of findings, review actions, and sign-off.
- Support scalable ingestion through manual upload, Integration Hub FTP polling, the Integration Hub API, and the console client.

### 4.2 Product Goals
- Support upload and processing of CSV, XML, and JSON audit trail files.
- Associate scans with systems and system types.
- Execute configurable rule-based checks against normalized records.
- Allow reviewers to assess findings and close scans, with review-completeness enforced in the UI and re-checked by the server-side close-and-sign handler.
- Provide dashboards, scan history, logs, and export capability.

### 4.3 Non-Goals for the Current Baseline
- Direct parsing of PDF, Excel, or live API payloads in the current release.
- Making the AI prompt's wording admin-configurable: the provider, endpoint and model are admin-configurable on the AI Analysis tab (the model restricted to an allow-list so the JSON output shape cannot break), but the fixed GxP/21 CFR Part 11 instruction text itself is not (see §7.5 and §12).
- Automated vendor-specific adapters for every system named in reference documents.

---

## 5. Target Users
The product defines three Identity roles (**Admin**, **Super User** and **User**), enforced server-side (see FR-002 and NFR-002 in the Functional & Configuration Specification):
- **Admin:** the whole Admin Panel (users, roles, application settings, AI analysis, MCP keys), plus everything a Super User can do.
- **Super user:** rule configuration, engine settings, system types, both Logs pages, and reopening or deleting scans, deleting systems and assigning a system from the scan details page, plus everything a User can do.
- **User:** uploads files, reviews findings, closes and approves scans, manages systems and works with the scans assigned to them.
- **Quality / Compliance reviewer:** Reviews findings and signs off completed scans.
- **System owner / process owner:** Associates scans with business systems and reviews outcomes.

The last two are business personas, not Identity roles; they work with the User (or higher) role. Each Identity role includes the permissions of the one below it:

```mermaid
flowchart TB
    Admin["<b>Admin</b><br/>Admin Panel: users, roles,<br/>application settings, AI, FTP,<br/>API and MCP keys"]
    Super["<b>Super User</b><br/>rules, engine settings, system types,<br/>logs, reopen / delete scans,<br/>delete systems, assign system"]
    User["<b>User</b><br/>upload, review findings,<br/>close review & approve,<br/>manage systems"]
    Admin -->|"includes"| Super -->|"includes"| User
```

---

## 6. Scope
### 6.1 In Scope
- Authentication and role-based access (Admin, Super User, User)
- Dashboard with scan and review metrics
- System registry with system type classification
- Manual audit trail upload from the UI, including a separate preview-only page
- Audit trail parsing for CSV, XML, and JSON
- Mapping to a common audit trail model via header-keyword heuristics, extendable by an administrator with additional keywords per field (Engine Settings, "Upload Header Mapping")
- Original uploaded file kept with the scan and downloadable from Scan Details
- Per-record "Audit trail" tabs (system, scan, system type, user, role, rule and settings pages)
- Session timeout and automatic logoff; deactivation of user accounts
- Configurable date/time display format and display time zone
- Rule-based scan result generation (19 rules, 5 categories)
- Automatic AI-assisted analysis on every scan, whatever the ingestion path
- Findings review workflow
- Scan close and sign workflow
- Reopen workflow (Admin and Super User)
- Scan reviewers, a review period end and a mandatory review conclusion per scan
- Risk class and GxP impact per system (informational)
- Light and dark display theme
- Overdue reviews tracking (Dashboard card, overdue filter on the Scans list)
- Review report (one-sheet, protected Excel) for closed and approved scans
- Optional read-only MCP server for LLM clients (key-based)
- Published Docker Hub images, used for evaluation on Docker Desktop (a single machine, not a production setup; production runs on Azure or on a VPS with Docker)
- Excel export of the Systems and Scans lists, system and scan details (every tab), settings pages, users, roles, logs and rule configuration; file preview
- User login log and internal audit trail log (systems, scan review/sign/reopen, rule and settings changes, user and role administration)
- User credential delivery by email (admin-triggered password reset link)
- Integration Hub FTP-based ingestion (Worker Service)
- Integration Hub HTTP API (API-key authenticated) for external/scripted submission
- Console client for CLI submission to the Integration Hub API

### 6.2 Out of Scope
- Workflow orchestration across external QMS systems
- Automated CAPA or deviation creation
- Native OCR/document intelligence for unstructured documents
- Full cloud connector coverage beyond the current FTP-focused Worker Service and the generic HTTP API
- Formal regulatory validation package generation

---

## 7. Core Capabilities
1. **System management**
   - Create and maintain systems.
   - Assign a system type.
   - Run scans at system level.
   - System create/edit/delete actions are recorded in the internal audit trail log.

2. **Audit trail ingestion**
   - Manual upload through the web UI (with an independent preview-only page).
   - Automated ingestion through the Integration Hub Worker Service (FTP polling).
   - Scripted/external ingestion through the Integration Hub HTTP API (API-key authenticated) and the console client.
   - Support for CSV, XML, and JSON input files; the file extension is also checked server-side (`AuditTrailFileParser.IsSupportedExtension`) on manual upload, preview and the API, in addition to the client-side `accept` hint.
   - WebApp upload size tiers (manual upload through the UI):
     - **Small (under 10 MB):** processed synchronously, inline in the request.
     - **Medium (10 MB to 50 MB):** processed asynchronously in the WebApp process (`Tier.Immediate`); lost and marked `Failed` on a WebApp restart, since the bytes only live in memory.
     - **Large (over 50 MB, up to 750 MB / 786,432,000 bytes, the hard upload ceiling):** processed asynchronously by the Integration Hub Worker Service (`Tier.Worker`), one file at a time.
   - Every API upload (any size) is validated and stored as a `Tier.Worker` row instead, and answered with `202` + a job ID for polling; the API itself never processes a file.
   - The original bytes of each processed file are stored (`dbo.ScanFile`) and Scan Details links the file name to a download. Scans processed before v0.9 have no stored copy.
   - FTP ingestion in v1.0 is plain FTP only (the SSL/TLS option was removed from the FTP tab; SFTP is not supported), so the FTP account should be restricted to the upload folder and used over a private network or VPN.

Every path ends in the same processing call (`ScanProcessingService.ProcessFileAsync`):

```mermaid
flowchart TD
    Manual["Manual upload<br/>(WebApp)"] --> Size{"File size?"}
    Size -->|"< 10 MB"| Inline["Processed inline<br/>in the request"]
    Size -->|"10–50 MB"| Imm["Tier.Immediate<br/>WebApp background queue<br/>(lost on restart → Failed)"]
    Size -->|"50–750 MB"| WorkerRow["Tier.Worker row<br/>in dbo.ScanUploadJob"]

    ApiUp["API / Console client<br/>(any size)"] -->|"validate · 202 + jobId"| WorkerRow
    FtpPoll["FTP polling<br/>(claimed in dbo.IngestedFile)"] --> Process

    WorkerRow -->|"Worker Service,<br/>one job at a time,<br/>up to 3 retries"| Process
    Inline --> Process
    Imm --> Process

    Process["ScanProcessingService.ProcessFileAsync"] --> Parse["Parse CSV / XML / JSON"]
    Parse --> Map["Map headers to common model<br/>(built-in + admin keywords)"]
    Map --> Rules["Apply 19 rules (A–E)"]
    Rules --> Save[("Save Scan + ScanResults<br/>in one transaction")]
    Save -.->|"if enabled, background,<br/>never fails the scan"| AiStep["AI analysis"]
```

3. **Normalization and rule execution**
   - Convert incoming files into a common internal structure using header-keyword mapping. A built-in keyword list per field (date/time, user, operation, object type, field, object, old value, new value, reason, source, unique identifier) is extended by the keywords an administrator adds under Engine Settings → Upload Header Mapping (stored in `EngineSettings`, 3 to 100 characters each, case-insensitive "header contains keyword", checked before the built-in ones). The built-in lists are shown read-only next to each box. It applies to every ingestion path for files processed after the change, and every change is audited.
   - Run the 19 configurable rule checks (categories A–E).
   - Persist scan results and findings, each tagged with its triggering rule code.

4. **Review and sign-off**
   - Review findings and capture review outcome (False Positive / Investigation Required / Deviation), comment, reviewer, and timestamp.
   - The **Close review & approve** button is disabled while findings remain unreviewed, and the server re-checks this and rejects a close request with unreviewed findings (NFR-022).
   - Close and approve completed scans: the reviewer writes a review conclusion (required, up to 4,000 characters) and re-enters their password in a signing pop-up (21 CFR 11.200(a)); a wrong password is written to the login log and counts toward account lockout. The signature entry records the user, role(s), UTC timestamp, reason and the system's risk class and GxP impact at that moment.
   - Reopen scans, recording a corresponding signature entry; restricted to the Admin and Super User roles.
   - Each scan has reviewers (the assigned user by default; more can be added until the review is closed; informational, not an access restriction) and a review period end (upload date plus a configurable number of days, 7 by default; a change needs a reason and is audited). The Dashboard lists the open scans you review and counts overdue reviews; the Scans list can be filtered to overdue scans. Scans created before the v1.0 upgrade have no review period end and never count as overdue.
   - Once a review is closed and approved, **Generate report** downloads a one-sheet, edit-protected Excel review report (scan and system data, a link back to the scan, finding counts by review decision, signatures, findings, AI analysis and the scan's audit trail), laid out for A4 landscape; every download is audited.

Scan review lifecycle:

```mermaid
stateDiagram-v2
    [*] --> Open: scan saved
    Open --> Open: review findings, add reviewers, change period end
    Open --> Overdue: review period end passed
    Overdue --> Open: review period end extended
    Open --> Closed: Close review and approve
    Overdue --> Closed: Close review and approve
    Closed --> Open: Reopen (Admin or Super User)
    Closed --> Closed: Generate report
```

Close review & approve needs every finding reviewed (False Positive / Investigation Required / Deviation), a review conclusion and the reviewer's password; Reopen records its own signature entry.

"Overdue" is not a stored status: it is an open scan whose review period end has passed.

5. **AI-assisted analysis**
   - After any scan's rule-based results are saved (manual upload, Worker Service, or API-ingested alike), and AI analysis is enabled (off by default on a new installation), the system automatically calls the configured AI provider and model (default OpenAI `gpt-4o-mini`; provider, endpoint and model are set on the AI Analysis tab) in the background with a GxP/21 CFR Part 11-focused prompt, storing the returned insights/recommendations against the scan.
   - What's sent is tiered by scan size, so a very large scan (up to ~5,000,000 rows) can't make the AI step unbounded in latency or cost: a scan at or under an admin-configurable row threshold (`AiSettings.FullScanRowThreshold`, default 300) still sends its entire result set, so the AI independently analyzes the whole audit trail for the common case; a larger scan instead sends an evenly-sampled set of rule-engine findings, up to a second admin-configurable cap (`AiSettings.MaxFindingsPerAnalysis`, default 200), plus a statistical summary covering every row of the scan (counts by user/operation/object type, hour-of-day and day-of-week distribution, missing-reason rate), so the AI can still reason about scan-wide patterns it doesn't see row-by-row.
   - Displayed in a dedicated AI Analysis tab and included in the Excel export.
   - Can be turned off globally (`EngineSettings.AiAnalysisEnabled`); this toggle and the two payload-tiering settings above are all configured together on the AI Analysis tab of `AdminPanel/Settings`.
   - Requires a configured API key (stored encrypted in the database); if absent, the AI step fails silently in the background and the scan itself is unaffected.

6. **Administration and configuration**
   - Configure rule enablement and engine thresholds (working hours and time zone, weekend handling, username length, shared/system-account patterns, mass-change burst threshold and window) and the extra upload header keywords (Upload Header Mapping).
   - Manage users (including role assignment and credential-email delivery) and roles; Admin-only. An account can be deactivated to block sign-in without deleting it (not your own account, not the last active Admin); repeated failed logins deactivate the account (default 5). A user who has uploaded or queued a scan cannot be deleted. Self-registration is switched off.
   - View user login and internal audit trail logs (Admin and Super User), with Excel export. Every tracked record also has its own "Audit trail" tab showing only that record's history from v0.9 onward.
   - Admins also configure, under Application settings (one tabbed page): General (date/time display format, display time zone, default review period), Security (password and lockout policy, session timeout: idle timeout default 15 minutes, maximum session 8 hours, sign-out warning 2 minutes before; no "Remember me"), Email (including SMTP credentials stored encrypted and a test button), AI (provider, endpoint, model, encrypted key, test connection; an **ON** badge while enabled), FTP ingestion (Enabled, host name with port, user name, encrypted password, optional system, remote folder and Processed/Failed subfolders, plus a **Test connection** button), and the API and MCP keys (generated once, stored encrypted, revocable).
   - New installations start with AI analysis off, an idle timeout of 15 minutes, a maximum session of 8 hours and a default review period of 7 days; upgraded installations keep their existing settings.

---

## 8. Functional Summary
The detailed requirements are defined in `3 Functional & Configuration Specification.md`. At a summary level, the product shall:
- authenticate users and enforce role-based authorization (Admin-only administration; Admin/Super User for configuration, deletion, reopen and reassignment),
- manage systems and system types,
- upload, parse, and scan audit trail files (manually, via FTP polling, or via the API/console client),
- generate findings from the 19 configurable rules,
- automatically run AI-assisted analysis on every scan, whatever the ingestion path,
- support review, sign-off, reopen, export, preview, and assignment workflows,
- record user login activity and internal audit trail activity (systems, scans, reviews, sign/reopen, configuration and user/role administration),
- process external files via the Integration Hub Worker Service and API.

---

## 9. Non-Functional Summary
The detailed requirements are defined in `3 Functional & Configuration Specification.md`. At a summary level, the product shall be:
- secure and role-aware (role enforcement is server-side; see that document's NFR-002; every page requires sign-in by default; responses carry Content-Security-Policy, `X-Frame-Options` and related headers; secrets stored in the database are encrypted with AES-256-GCM using `Security:EncryptionKey`),
- traceable and auditable,
- reliable during scan processing and background ingestion (already-ingested FTP files are tracked in `dbo.IngestedFile`, so a Worker Service restart does not re-ingest them; see NFR-011),
- maintainable through clear project separation (parsing is shared in `AuditTrailFileParser`; the former duplicate console-client project has been removed),
- observable through application logs,
- extensible through the shared processing pipeline that every ingestion path uses (vendor header keywords are built in and can be extended by an administrator without a code change).

---

## 10. Success Metrics
### 10.1 Operational Metrics
- Users can upload a supported audit trail file and receive persisted results without manual database intervention.
- Users can review findings and close a scan once review is marked complete in the UI.
- The Integration Hub can detect eligible FTP files and create scans in the shared database, and external systems can submit files via the API using a valid API key.

### 10.2 Product Adoption Metrics
- Number of systems registered
- Number of scans processed per period
- Number of scans ingested through Integration Hub (FTP or API) versus manual upload
- Average time from scan creation to sign-off
- Percentage of findings reviewed before closure

### 10.3 Quality Metrics
- Parsing success rate for supported file formats
- Failed scan rate, and AI-analysis failure rate across all ingestion paths tracked separately (an AI failure never fails the underlying scan, see NFR-014)
- Reopened scan rate
- Rule configuration coverage and usage
- Duplicate-scan rate from Worker Service restarts (see Risks and Gaps)

---

## 11. Constraints and Assumptions
- Current supported input formats are CSV, XML, and JSON.
- Current automated ingestion is implemented via FTP polling in the Integration Hub Worker Service, plus an API-key-authenticated HTTP API for direct/scripted submission.
- Scan rule execution depends on database-stored rule enablement and engine settings, read fresh at the start of each scan.
- The web application is implemented using Razor Pages.
- The platform currently uses a shared database for the web app, Worker Service, and API.
- Database schema is currently managed via versioned raw SQL scripts rather than EF Core migrations.
- AI analysis runs as a non-blocking background step after every scan's rule-based results are saved, regardless of ingestion path; it can be turned off globally and its failure never blocks or fails the underlying scan.

---

## 12. Risks and Gaps
Earlier drafts listed several gaps that have since been fixed in code and are no longer risks: missing role enforcement on configuration, reopen and system pages; close-and-sign not checked on the server (it now is); the in-memory FTP "already processed" list (now `dbo.IngestedFile`); a secret tracked in source control (secrets are now encrypted in the database or supplied through gitignored configuration); the audit log being limited to System records (it now also covers scans, reviews, sign/reopen, configuration and user/role administration); and file-parsing code duplicated three times (now shared in `AuditTrailFileParser`). The remaining items are:
- **AI prompt wording is not admin-configurable:** the provider, endpoint and model are configurable on the AI Analysis tab, but the fixed instruction text is not.
- Vendor audit trail structures vary significantly, increasing mapping complexity. Administrators can add header keywords for unrecognised columns, but matching is "header contains keyword" in a fixed field order, so a short or generic keyword can match unrelated columns (keywords under 3 characters are rejected).
- Poorly structured input files may reduce rule accuracy.
- Large files may create memory pressure, since files are fully read into memory before parsing (no streaming).
- Additional connector types shown in concept diagrams are not equivalent to implemented production support (only FTP and a generic HTTP API exist today).
- **FTP is plain FTP only in v1.0:** the user name, password and files travel unencrypted (FTPS was removed from the FTP tab because shared-hosting certificates did not match the customer's host name; SFTP is not supported).
- Preview does not show the column mapping, so whether a column is recognised (including Upload Header Mapping keywords) is only visible in a scan's records.
- Upgraded installations keep their earlier defaults (AI analysis, session timeouts, email From name) and should review them after the upgrade.
- The known limitations of the release (for example key-based API authentication, no SFTP, no tamper evidence on signature records) are listed in section 5 of the UAT protocol for the Business/Process Owner to accept.

---

## 13. Open Questions
- What are the approved processing-time limits for large files? (File size limits are now defined; see §7, "Audit trail ingestion".)
- Should reviewing findings and signing scans be restricted to different roles in regulated use?
- Should the scan reviewer list restrict who may review and approve a scan? (It is informational in v1.0.)
- Should the AI prompt's wording be made admin-configurable, beyond the existing on/off toggle, provider/model selection and payload-sizing settings?
- What is the expected retention period for scan records, signatures, and logs?
- Which vendor-specific mappings should be prioritized next?
- Should database schema management move to EF Core migrations?

---

