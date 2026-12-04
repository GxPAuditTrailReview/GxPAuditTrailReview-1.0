# 0005. Integration Hub as two ingestion paths: FTP-polling Worker Service and API-key-authenticated HTTP API

Status: Accepted
Date: 2026-09-01 - v1.0

## Context
Some source systems can only deliver audit trail exports to a location like an FTP drop; others (or scripts built around them) can make an outbound HTTP call directly. Both patterns needed to be supported without requiring reviewers to manually upload every file through the web UI.

## Decision
Build two independent front doors, both funneling into the same `ScanProcessingService.ProcessFileAsync` (ADR-0003):

### FTP path (Worker Service)
- `Worker.cs`, hosted from `AuditTrailReview.IntegrationHub.WorkerService`, loops forever: `FtpFileCheckerService.CheckForNewFilesAsync`, then `ScanUploadJobPoller.ProcessPendingAsync` (ADR-0008), then waits one polling interval.
- **Settings live in the database, not in `appsettings.json`.** The one-row `dbo.FtpConfiguration` table is edited under `AdminPanel/Settings`, FTP tab, and re-read on every loop (`FtpSettingsResolver`, `FtpClientFactory`), so changes apply without a restart. It holds the host, port, credentials, transport security, remote folder (default `/GxPAuditTrailReview`), the target `SystemId`, polling interval (default 30 s), the `ProcessedFolder` and `FailedFolder` names, and the stale-file settings below. The password is encrypted with `ApiKeyProtector` and never shown again or written to the audit trail. The data model and `FtpClientFactory` support plain FTP, explicit FTPS and implicit FTPS, but the tab currently has no TLS option and saves plain FTP (shared-hosting providers served certificates that failed validation), so credentials and files travel in clear text and the FTP account should be limited to the upload folder on a private network or VPN. SFTP is not supported.
- **FTP ingestion is off by default.** A master switch (`Enabled`) must be turned on by an admin. While it is off the loop still processes `ScanUploadJob` rows.
- **One Worker instance ingests for exactly one system** (`FtpConfiguration.SystemId`), so every file found is tagged with that system.
- **Dedup and crash recovery use `dbo.IngestedFile`.** A file is claimed (a row is written as `Processing`) before it is downloaded, then flipped to `Completed` (with the resulting `ScanId`) or `Failed` (with the error). At startup `RecoverStuckClaimsAsync` resets any row still `Processing` to `Pending`, since the pipeline is single-instance and sequential, so that can only mean the previous run died mid-file. A `Failed` file is retried up to 3 times. `ProcessFileAsync` saves the `Scan` and its `ScanResult` rows in one transaction, so a crash can no longer leave a scan with zero results.
- **Server-side housekeeping.** After the dedup decision is persisted, a successfully processed file is moved into the `ProcessedFolder` subfolder (default `Processed`) and a file that has used up its retries into `FailedFolder` (default `Failed`). Either can be disabled by leaving the name empty, and both folders are created on first use. A failed move is logged as a warning and never affects the scan or its `IngestedFile` status. A throttled sweep (`StaleFileCheckIntervalMinutes`, default 60) retries the move for files still sitting in the remote folder longer than `StaleUnmovedFileThresholdMinutes` (default 60). The move deletes an existing file at the destination first, because several FTP servers reject a rename onto an existing path with a `550`. For the housekeeping to work, the FTP account needs write, rename and create-directory permission; a read-only account still ingests fine.
- Startup recovery in `ExecuteAsync` is wrapped in try/catch on purpose: an unhandled exception there makes the generic host exit cleanly with code 0 and no error trail.

One pass of the Worker Service loop:

```mermaid
flowchart TD
    Tick(["Polling interval elapsed"]) --> Read["Re-read dbo.FtpConfiguration"]
    Read --> On{"Enabled?"}
    On -->|no| Jobs
    On -->|yes| List["List remote folder"]
    List --> Each{"For each file:<br/>IngestedFile state?"}
    Each -->|"Completed, or Failed 3×"| Skip["Skip"]
    Each -->|"new, Pending,<br/>or Failed #lt; 3×"| Claim["Claim: IngestedFile = Processing"]
    Claim --> Proc["Download →<br/>ScanProcessingService.ProcessFileAsync<br/>(SystemId from FtpConfiguration)"]
    Proc -->|success| Ok["IngestedFile = Completed + ScanId"]
    Proc -->|error| Fail["IngestedFile = Failed (attempt n)"]
    Ok --> MvP["Move to ProcessedFolder"]
    Fail -->|"n = 3"| MvF["Move to FailedFolder"]
    Fail -->|"n #lt; 3"| Retry["Retried next pass"]
    MvP & MvF & Skip & Retry --> Stale["Stale-file sweep<br/>(throttled, default hourly)"]
    Stale --> Jobs["ScanUploadJobPoller<br/>.ProcessPendingAsync (ADR-0008)"]
    Jobs --> Wait(["Wait one polling interval"])
```

*A failed move is only logged; it never changes the scan or the `IngestedFile` status. At startup, rows left in `Processing` are reset to `Pending` before the first pass.*

### HTTP API (`AuditTrailReview.IntegrationHub.API`, `ScanProcessingController`)
- `POST /api/ScanProcessing/scan` takes a multipart file plus a `systemId`. It validates the request (400 for an empty file, an over-long name, an unsupported extension or an unknown system), stores the file as a `Tier.Worker` `ScanUploadJob` with `Source = Api`, and answers `202 Accepted` with a `jobId`. **The API never processes a file.** The Worker Service does, so a Worker Service must run wherever the API does, or jobs stay `Queued` (ADR-0008).
- `GET /api/ScanProcessing/scan/{jobId}` returns the job's status. The bundled `AuditTrailReview.Console` client posts the file and polls this endpoint itself (20-minute HTTP timeout, up to 60 minutes of waiting for the scan).
- Uploads up to 786,432,000 bytes (750 MiB) are accepted, the same ceiling as the WebApp.
- **Authentication is an API key in the `X-Api-Key` header.** Keys are generated and revoked by an admin under `AdminPanel/Settings`, API tab, and stored encrypted (`ApiKeyProtector`, AES-256-GCM) in `dbo.ApiKeyCredential`. `ApiKeyAuthenticationHandler` checks that table on every request, so a revoked key stops working immediately and there is no placeholder key in configuration; the table starts empty on every install. The MCP server uses a separate table (`McpApiKeyCredential`, ADR-0010) that shares only the decrypt and compare code (`ApiKeyCredentialValidator`).
- **Rate limiting.** A global fixed-window limiter (`RateLimiting` section, default 60 requests per 60 s) runs before authentication. It is partitioned by the presented `X-Api-Key` value, or by remote IP when no key is sent, and answers `429` with a `Retry-After` header.
- **Swagger UI and the OpenAPI document are mapped only when the environment is Development**, so a production deployment does not publish a browsable schema. The API contract is documented in the Technical Manual and `TechStack.md`.

How an upload request passes through the API:

```mermaid
flowchart LR
    Req(["POST /api/ScanProcessing/scan"]) --> RL{"Rate limit<br/>per key, else per IP"}
    RL -->|exceeded| R429["429 + Retry-After"]
    RL --> Auth{"X-Api-Key valid in<br/>ApiKeyCredential?"}
    Auth -->|no| R401["401"]
    Auth --> Val{"File non-empty, name length,<br/>extension, system exists?"}
    Val -->|no| R400["400"]
    Val --> Store["INSERT ScanUploadJob<br/>Tier.Worker · Source=Api · Queued"]
    Store --> R202["202 Accepted + jobId"]
    R202 -.->|"caller polls<br/>GET …/scan/{jobId}"| Status["Queued → Processing →<br/>Completed / Failed"]
```

Both paths validate that the target system exists. Both reach the same rule evaluation and the same optional AI-analysis step (ADR-0006).

## Consequences

**Positive:**
- Either integration style can be adopted per source system without forcing every vendor integration through the same mechanism.
- A scan looks and behaves identically in the UI regardless of which door it came through.
- API keys can be issued, rotated and revoked without a deployment, and are never stored in a file.
- FTP settings can be changed live, and the FTP path is safe against restarts and crashes.
- A queued API upload survives an API restart, and the API holds no connection open for the length of a scan.

**Negative / known gaps:**
- **A Worker Service is mandatory next to the API**, and callers have to poll for the result. Up to one polling interval of latency is added to every API upload.
- **No per-caller identity beyond the key.** Anyone with a valid key can submit for any `systemId`, and there is no request auditing beyond normal logging.
- **One FTP system per Worker Service instance.** Ingesting for several systems means running several Worker Services against separate settings.
- **No health endpoint or ingestion-lag metric** on the API or the Worker Service (for example "time since the last successful FTP poll" or "jobs waiting").
- Both paths depend on `ScanProcessingService`; a future third ingestion path that does not reuse it would have to re-establish the consistency guarantee deliberately.

## Alternatives considered
- **A single unified ingestion API with FTP as a scheduled job that calls it internally**, rather than two code paths both calling `ScanProcessingService` directly. Would reduce the Worker Service to a thin scheduler over the HTTP surface external systems use. Not implemented; sharing the service layer in-process gives most of the same consistency without a network hop.
- **Processing API uploads synchronously inside the API request.** This was the original design. Replaced because large files outlived the request, were lost on a restart, and gave callers no way to ask whether a long upload had finished (ADR-0008).
- **Static key lists in configuration** (the original design, one list for the API and one for the MCP server). Replaced by the encrypted, revocable, per-service key tables above.
- **SFTP or cloud-storage connectors in addition to FTP/FTPS** were not built; both ingestion paths converging on `ScanProcessingService` is meant to make adding one straightforward later.
