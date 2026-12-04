# Error Codes

- **Applies to:** application release v1.0, database script `ATR 0.46` and later
- **Source of truth in code:** `AuditTrailReview.Engine/Logging/ErrorCodes.cs` (WebApp, IntegrationHub.API, IntegrationHub.WorkerService) and `AuditTrailReview.Console/ConsoleErrorCodes.cs` (Console client). Keep this document in step with both files.

Every log event at **Warning, Error or Fatal** level carries a stable error code in the form `ATR-nnnn`. The code identifies one specific situation in one place in the code. This makes a log row easy to find, to quote in a support request, and to link to a deviation or CAPA record.

## 1. Where the code appears

| Place | What you see |
|---|---|
| Console output of each component | The message starts with the code: `[ATR-4002] ScanUploadJob #17 failed permanently after 3 attempt(s).` |
| `dbo.ApplicationLog.Message` (SQL Server installs) | The same text as the console |
| `dbo.ApplicationLog.ErrorCode` (SQL Server installs, `ATR 0.46`) | The code alone, e.g. `ATR-4002`, indexed for filtering |
| WebApp error page (any server error) | **Error code** `ATR-1008` plus a **Reference**. The reference is the request id, stored in `dbo.ApplicationLog.CorrelationId`, so code + reference find the exact row |
| API response to an unexpected server error | JSON `{ "error": ..., "errorCode": "ATR-1009", "traceId": ... }` with HTTP 500 |
| Failed upload job (Notifications, API job status, Console client) | The job's error message ends with the code, e.g. `... (ATR-4002)` |
| Other messages shown to users | End with the code in brackets, e.g. `... Use the envelope button on the Users list to retry. (ATR-7001)` |
| Console client log file `Logs/console-*.log` | The message starts with the code (8xxx codes only) |

An Admin can search the same rows in the WebApp without SQL access: **Admin panel → System log** filters by error code, correlation ID (the error page's Reference), level, application and date, and shows the full exception on the Details page.

`dbo.ApplicationLog` only receives Warning and above (see the `Serilog` section of each `appsettings.json`). On the PostgreSQL flavor there is no `dbo.ApplicationLog` table, so the codes appear in the console output only.

Find every occurrence of one code:

```sql
SELECT TOP (200) TimeStamp, Level, Application, ErrorCode, Message, Exception
FROM dbo.ApplicationLog
WHERE ErrorCode = 'ATR-4002'
ORDER BY TimeStamp DESC;
```

Count events per code over the last 7 days:

```sql
SELECT ErrorCode, Level, COUNT(*) AS Events, MAX(TimeStamp) AS LastSeenUtc
FROM dbo.ApplicationLog
WHERE TimeStamp >= DATEADD(day, -7, SYSUTCDATETIME())
GROUP BY ErrorCode, Level
ORDER BY Events DESC;
```

`TimeStamp` is UTC (NFR-042). Rows written before `ATR 0.46` have `ErrorCode = NULL`.

**What users see.** Every failure a user can run into shows an error code: the error page (`ATR-1008`), an API 500 (`ATR-1009`), a failed upload job (`ATR-4001`/`4002`/`4004`), and the messages marked **Shown to user** in section 3. Input checks (for example "unsupported file type" or a required field) are not faults and show no code. Background work with no user present (FTP polling, AI analysis, startup) is logged with a code only.

**Reporting a problem.** Ask the user for the error code, the reference if one is shown, and the time. Then:

```sql
SELECT TimeStamp, Level, Application, ErrorCode, Message, Exception
FROM dbo.ApplicationLog
WHERE CorrelationId = '<reference from the error page>'
ORDER BY TimeStamp;
```

## 2. Code ranges

| Range | Area |
|---|---|
| `ATR-1xxx` | Host startup and configuration |
| `ATR-2xxx` | Security and sign-in |
| `ATR-3xxx` | Scan processing and rules |
| `ATR-4xxx` | Upload job queue and background tasks |
| `ATR-5xxx` | FTP ingestion |
| `ATR-6xxx` | AI analysis |
| `ATR-7xxx` | Email |
| `ATR-8xxx` | Console client |

## 3. Catalogue

Component: **Web** = WebApp, **API** = IntegrationHub.API, **Worker** = IntegrationHub.WorkerService, **Console** = Console client.

### 3.1 Host startup and configuration (1xxx)

| Code | Level | Component | Meaning | What to do |
|---|---|---|---|---|
| `ATR-1001` | Fatal | Web | The WebApp stopped during startup. | Read the exception. Usual causes: database unreachable, bad `appsettings.json`, missing `Security:EncryptionKey`. |
| `ATR-1002` | Fatal | API | The API stopped during startup. | As `ATR-1001`. |
| `ATR-1003` | Fatal | Worker | The Worker Service stopped during startup. | As `ATR-1001`. The Windows Service restarts automatically (`sc failure`); repeated restarts mean the cause is still there. |
| `ATR-1004` | Warning | Web | `dbo.SecuritySettings` could not be read at startup; the default password and lockout policy is used. | Check the database connection and that the `SecuritySettings` table exists. Restart the WebApp once fixed. |
| `ATR-1005` | Warning | Web | `SeedAccount:Email`/`SeedAccount:Password` is not set; no service account was created. | Expected if you do not use a seed account. Otherwise set both values. |
| `ATR-1006` | Error | Web | Creating the seed account failed (Identity errors listed in the message). | Usually the password does not meet the password policy. Fix the value and restart. |
| `ATR-1007` | Warning | Web | The display time zone (`GeneralSettings.DisplayTimeZone`) is not known on this server; dates are shown in UTC. Logged at most once per 5 minutes. | Pick a valid zone in Admin Panel > Application Settings > General. |
| `ATR-1008` | Error | Web | A page request failed with a server error (5xx), usually an unhandled exception. The user saw the error page. **Shown to user** with the reference. | Find the row by `CorrelationId` = the reference; the `Exception` column has the stack trace. Report as a defect. |
| `ATR-1009` | Error | API | An API request hit an unhandled exception; the caller got HTTP 500 with this code and a `traceId`. **Shown to user** (API response). | Find the row by the trace id in `Message`; report as a defect. |

### 3.2 Security and sign-in (2xxx)

| Code | Level | Component | Meaning | What to do |
|---|---|---|---|---|
| `ATR-2001` | Warning | Web | A user account was locked out after failed sign-ins (password, authenticator or recovery code). | Confirm with the user; repeated lockouts can indicate an attack. Admin can unlock in User management. |
| `ATR-2002` | Warning | Web | Wrong authenticator (2FA) code entered. | Usually user error or clock drift on the phone. |
| `ATR-2003` | Warning | Web | Wrong 2FA recovery code entered. | As `ATR-2002`. |
| `ATR-2004` | Error | API, MCP | API keys cannot be checked because `Security:EncryptionKey` is missing or invalid. Every API call is rejected. Logged once per process. | Set a valid base64 32-byte key, the same one the WebApp uses, and restart the API. |
| `ATR-2005` | Warning | API, MCP | A stored API key could not be decrypted while checking a request. | The key was encrypted with a different `Security:EncryptionKey`. Regenerate that API key. |
| `ATR-2006` | Warning | API | A caller exceeded the API rate limit (HTTP 429). | Expected for a misbehaving client; check the remote IP if it repeats. |

### 3.3 Scan processing and rules (3xxx)

| Code | Level | Component | Meaning | What to do |
|---|---|---|---|---|
| `ATR-3001` | Error | Web, Worker | A file was submitted for a system ID that does not exist. | Check the system in Config Panel > Systems, and the system ID the caller or FTP configuration uses. |
| `ATR-3002` | Error | Web, Worker | Unsupported file type (only `.csv`, `.xml`, `.json`). | Export the audit trail in a supported format. |
| `ATR-3003` | Warning | Web, Worker | The workday time zone (`EngineSettings.WorkdayTimeZone`) is not known on this server; the outside-working-hours rule (C3) used UTC for this scan. **Results of rule C3 for that scan may be wrong.** | Set a valid zone in Config Panel > Rule-based review engine, then re-run affected scans. |
| `ATR-3004` | Error | API | An upload was rejected with HTTP 503 because the database is unavailable. **Shown to user** (API response). | Check that SQL Server is running and the `DefaultConnection` string. The caller should retry. |

### 3.4 Upload job queue and background tasks (4xxx)

| Code | Level | Component | Meaning | What to do |
|---|---|---|---|---|
| `ATR-4001` | Warning | Worker, Web | A `ScanUploadJob` failed and was requeued (attempt n of 3). **Shown to user** in the job's error message while it waits for the retry. | No action unless it becomes `ATR-4002`. The exception explains the cause. |
| `ATR-4002` | Error | Worker, Web | A `ScanUploadJob` failed permanently (after 3 attempts for Worker jobs, at once for in-memory jobs). **Shown to user** at the end of the job's error message. | Read `ScanUploadJob.ErrorMessage` and the exception; fix the file or the cause and upload again. |
| `ATR-4003` | Warning | Worker | Jobs left in `Processing` by a previous run were reset to `Queued` at startup. | Expected after a crash or forced stop. Find why the previous run stopped. |
| `ATR-4004` | Warning | Web, API | In-memory (10-50 MB) jobs were marked `Failed` because the application restarted while they ran. **Shown to user** in the job's error message. | Upload the listed files again. |
| `ATR-4005` | Error | Web, API | A queued background work item threw an unhandled exception. | Read the exception; report it as a defect. |
| `ATR-4006` | Error | Worker | Startup recovery of stuck jobs failed; the Worker continues anyway. | Check the database. Stuck jobs stay in `Processing` until the next successful start. |
| `ATR-4007` | Error | Worker | One poll of the job queue failed; the next poll runs after the polling interval. | Repeated events mean a persistent problem (often the database). |

### 3.5 FTP ingestion (5xxx)

| Code | Level | Component | Meaning | What to do |
|---|---|---|---|---|
| `ATR-5001` | Error | Worker | Startup recovery of stuck FTP claims failed; the Worker continues anyway. | Check the database. |
| `ATR-5002` | Error | Worker | One FTP check failed (connection, login, listing). | Use Settings > FTP > Test connection. Repeated events mean the server or credentials are wrong. |
| `ATR-5003` | Warning | Worker | FTP files left in `Processing` by a previous run were reset to `Pending`. | Expected after a crash or forced stop. |
| `ATR-5004` | Warning | Worker | FTP is enabled but host or target system is not set; the check is skipped. | Complete Admin Panel > Application Settings > FTP, or switch FTP off. |
| `ATR-5005` | Error | Worker | Processing one FTP file failed; it is retried. | Read the exception and `IngestedFile.ErrorMessage`. |
| `ATR-5006` | Warning | Worker | An FTP file failed on every retry and will not be retried. | Fix the file or cause, then put it back in the remote folder under a new name. |
| `ATR-5007` | Warning | Worker | A processed file could not be moved because it is no longer in the source folder. | Usually someone or something else moved it. No data is lost. |
| `ATR-5008` | Warning | Worker | Moving a processed file to the processed/failed subfolder failed; it stays in place. | Check the FTP account's rename and create-directory rights. The stale-file sweep retries. |
| `ATR-5009` | Warning | Worker | Follow-up hint to `ATR-5008` when the server answered `550` although the destination was free. | Check rename permission on the source folder; try the same rename in another FTP client. |
| `ATR-5010` | Warning | Worker | Files that should have been moved earlier were found and the move is retried. | Follows `ATR-5008`; same action. |
| `ATR-5011` | Warning | Web | Settings > FTP > Test connection failed. **Shown to user.** | Check host, port, user, password and remote folder. |

### 3.6 AI analysis (6xxx)

AI analysis runs after the scan is saved and never fails the scan itself.

| Code | Level | Component | Meaning | What to do |
|---|---|---|---|---|
| `ATR-6001` | Warning | Web, Worker | AI analysis timed out and was abandoned. | Increase `AiSettings.RequestTimeoutSeconds` or lower the row thresholds. |
| `ATR-6002` | Error | Web, Worker | AI analysis failed (missing key, network, service error, an error status from the provider, or an empty reply such as a model that used up Max output tokens). The message carries the provider's own error text. | Read the exception message. Test connection sends only a tiny prompt, so it can pass while a real analysis is still rejected (for example temperature not supported by the model, or a request too large for the account's rate limit). |
| `ATR-6003` | Warning | Web, Worker | The AI answer was not valid JSON (the raw answer is stored as the recommendations text), or it held neither insights nor recommendations (nothing is stored). | Occasional events are harmless. Frequent events suggest a model or prompt change. |

### 3.7 Email (7xxx)

| Code | Level | Component | Meaning | What to do |
|---|---|---|---|---|
| `ATR-7001` | Error | Web | A user was created but the credentials email could not be sent. **Shown to user.** The log names the user by ID, not email address. | Fix Settings > Email, then resend with the envelope button in User management. |
| `ATR-7002` | Error | Web | Resending the credentials email failed. **Shown to user.** | As `ATR-7001`. |
| `ATR-7003` | Warning | Web | Settings > Email > Send test email failed. **Shown to user.** | Check SMTP host, port, SSL, user and password; the message names the cause. |

### 3.8 Console client (8xxx)

Written to the console window and to `Logs/console-*.log` next to the Console client; never to the database.

| Code | Level | Meaning | What to do |
|---|---|---|---|
| `ATR-8001` | Fatal | The Console client stopped unexpectedly. | Read the exception in the log file. |
| `ATR-8002` | Warning | No `appsettings.json` found; a template was created. | Fill in `ApiBaseUrl` and the API key. |
| `ATR-8003` | Warning | The template configuration file could not be created. | Check write permission in the program folder. |
| `ATR-8004` | Warning | The configuration file could not be read. | Check the file is valid JSON. |
| `ATR-8005` | Warning | The file to scan does not exist. | Check the path. |
| `ATR-8006` | Warning | No API base URL configured. | Set it in `appsettings.json`. |
| `ATR-8007` | Warning | No API key configured. | Set it in `appsettings.json`. |
| `ATR-8008` | Warning | The API rejected the upload (status and body logged). | Read the response; for 503 see `ATR-3004`, for 401 check the key. |
| `ATR-8009` | Error | The upload request failed (network, DNS, TLS). | Check the API URL and that the API is running. |
| `ATR-8010` | Warning | The API's 202 answer had no readable job ID; the client stops waiting. | The upload was accepted; check the result in the WebApp. |
| `ATR-8011` | Warning | Checking the job status returned an error status. | Check the API is running. |
| `ATR-8012` | Warning | The scan job failed on the server. | Look up the matching `ATR-4002` row in `dbo.ApplicationLog`. |
| `ATR-8013` | Warning | The client stopped waiting for the job result. | The job may still finish; check the WebApp. Large files wait behind other jobs. |

## 4. Rules for developers

- Every `LogWarning`, `LogError`, `LogCritical`, `Log.Warning`, `Log.Error` and `Log.Fatal` call starts its message template with `[{ErrorCode:l}] ` and passes a constant from `ErrorCodes` (or `ConsoleErrorCodes`) as the first argument after the exception:

  ```csharp
  _logger.LogError(ex, "[{ErrorCode:l}] Failed to process file '{FileName}'",
      ErrorCodes.FtpFileProcessingFailed, file);
  ```

  `:l` stops Serilog from putting the code in quotes. The `ErrorCode` property it creates is what the MSSqlServer sink writes to `dbo.ApplicationLog.ErrorCode`.
- A `catch` block that handles an error must log it with a code, unless it only rethrows, cleans up and rethrows, converts user input validation into a form error, or is a deliberate parse fallback.
- A message shown to a user because of a logged error ends with the same code: `$"... ({ErrorCodes.X})"`. Unhandled exceptions need nothing extra: the WebApp error page (`ATR-1008`) and the API exception handler (`ATR-1009`) log and show the code.
- Never log passwords, API keys, file contents or personal data such as email addresses; log IDs instead.
- Add a new code at the end of its range. Never reuse or renumber a released code; if a situation no longer exists, mark the row **Retired** here and keep the constant.
