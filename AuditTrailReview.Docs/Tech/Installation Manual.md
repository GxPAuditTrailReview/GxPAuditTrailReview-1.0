# Installation Manual v1.0 

## Document control
- **Product:** GxPAuditTrailReview
- **Version:** 1.0 (previous: 0.9)
- **Date:** 2026-11-20
- **Applies to:** application release v1.0 (`ReleaseNotes/RN v1.0.md`): the `ATR 0.9 20261116` snapshot plus `Migration/v0.9 to v1.0/` (`ATR 0.41` to `0.46`)

**New in this version of the manual:** the v1.0 database scripts (§3), the settings seeded on a new v1.0 installation (§6), first checks after login (§7), the simplified FTP tab, plain FTP only (§8), and running the published Docker Hub images (§8). **Upgrading an existing v0.9 or v0.8 installation** is not covered here; follow `Technical Manual.md` section 4.

## Purpose
This is a basic, step-by-step guide to get **GxPAuditTrailReview** (the `AuditTrailReview.WebApp`) running on a single machine for the first time: local development, a demo, or a first test install. It covers the web application only; Integration Hub (Worker Service / API) and Docker are covered briefly at the end as optional next steps. This is the manual install on SQL Server. The two production deployments are **Azure** and **Docker on a VPS**; to choose between those and this manual, see [Deployment Options](Deployment%20Options.md).

**The install at a glance:**

```mermaid
flowchart TD
    P["§1 Prerequisites<br/>.NET 10 SDK · SQL Server / LocalDB · Git"] --> C["§2 Clone the repository"]
    C --> S["§3 Run snapshot<br/>ATR 0.9 20261116 (SQL2025 or SQL2012)<br/><i>creates database GxPAuditTrail</i>"]
    S --> M["§3 Run Migration/v0.9 to v1.0/<br/>ATR 0.41 → 0.46, in version order"]
    M --> Cfg["§4–5 appsettings<br/>connection string · SeedAccount ·<br/>Security:EncryptionKey · (SMTP)"]
    Cfg --> R["§6 dotnet run<br/><i>first start seeds roles, admin,<br/>19 rules, system types, settings</i>"]
    R --> L["§7 Log in as the seed admin,<br/>create a system, upload a sample file"]
    L -.->|optional| IH["§8 Integration Hub<br/>API + Worker Service, same DB and key"]
    L -.->|optional| D["§8 Docker<br/>build from source, or<br/>Docker Hub images (evaluation)"]
```

---

## 1. Prerequisites

| Requirement | Notes |
|---|---|
| **.NET 10 SDK** | All projects target `net10.0`. If it's not already installed, use `scripts/install-dotnet.ps1` (Windows) or `scripts/install-dotnet.sh` (macOS/Linux) from the repo root; these install a user-local SDK with no admin rights needed. |
| **SQL Server** | LocalDB (bundled with Visual Studio) is enough for a first install. A full SQL Server instance works the same way; just adjust the connection string. |
| **Git** | To clone the repository. |
| **A code editor** | Visual Studio 2022+ (easiest, has a built-in "Run" button) or the `dotnet` CLI with any editor (VS Code, Rider, etc.). Visual Studio is not required. |
| **(Optional) An OpenAI or Azure OpenAI API key** | Only needed for the supplementary AI analysis, which is **off on a new installation** and switched on by an Admin (Admin Panel → Application Settings → AI Analysis). When on, it runs in the background after each scan is saved; a missing or invalid key never fails an upload, the scan just has no AI result. See step 5. |
| **(Optional) SMTP credentials** | Only needed if you want the "Send Credentials" (password reset email) feature to work. Everything else works without it. Normally entered on **Admin Panel → Application Settings → Email** after the first login. |

### WebApp upload size tiers

A manual upload through the WebApp UI is handled differently depending on its size:
- **Small (under 10 MB):** processed synchronously, inline in the request.
- **Medium (10 MB to 50 MB):** processed asynchronously in the WebApp process itself (`Tier.Immediate`). The bytes only live in memory, so a WebApp restart while one of these is still running marks it `Failed`.
- **Large (over 50 MB, up to the 750 MiB / 786,432,000-byte hard upload ceiling):** processed asynchronously by the Integration Hub **Worker Service** (`Tier.Worker`), one file at a time. The Worker Service must be running wherever files this size are uploaded, or they stay queued indefinitely.

### Hardware sizing for large audit trail files

There is no hard minimum for small files, but **scanning a very large file is memory-hungry**: the
Worker Service (or the WebApp, for a manual upload of up to 50 MB) reads the whole file, turns every
row into an in-memory record, and evaluates all rules over that list before saving. The figures
below combine what has been measured with rough estimates, so treat them as guidance, not limits.

| File size | Basis | Suggested machine for the process doing the scan |
|---|---|---|
| Up to ~300,000 records / ~42 MB | Measured (original performance series, `Test/TestStrategy.md` §2) | 8 GB RAM free for the scan process |
| ~5,000,000 records / ~714 MB | Measured once: ~19-22 min on an i7-13620H with **32 GB RAM** (SQL Server) | **32 GB RAM** and a fast SSD; 16 GB is likely not enough |

What drives memory (estimates from reading the code, not profiler measurements): the file content
is held as a .NET string (two bytes per character, so about twice the file size, with a higher peak
while it is built); every row then becomes a dictionary, is mapped to a second object, and the
findings are tracked by Entity Framework before the save. A manual upload also buffers the file in
the WebApp (roughly 2-3x the file size briefly) before storing it in `dbo.ScanUploadJob`. Only one
queued job is processed at a time, so memory use does not multiply with the queue length.

Practical guidance:
- **Use SQL Server (or the PostgreSQL flavor) on a separate machine from the Worker Service** for
  multi-million-record files, so the database server and the scan do not compete for the same RAM.
- **Docker Desktop on Windows/macOS limits the whole Docker VM** (WSL2 defaults to about half the
  machine's RAM). Running Postgres, the WebApp, the API and the Worker Service together and scanning
  a multi-million-record file can exhaust it and make Docker and the WebApp unresponsive. Raise the
  limit in `%UserProfile%\.wslconfig` (for example `memory=24GB` and `swap=16GB` under `[wsl2]`, then
  `wsl --shutdown`) or run fewer containers.
- Keep free disk space for the stored file (up to 750 MiB per queued upload, cleared once the job
  completes), the scan results, and the database transaction log.
- Files larger than 786,432,000 bytes (750 MiB) cannot be uploaded through the WebApp or API at
  all; use the FTP integration instead (§8).

---

## 2. Get the code

```bash
git clone <repository-url> GxPAuditTrail
cd GxPAuditTrail
```

---

## 3. Create the database

The application does **not** create or migrate its own database schema at startup: the schema must exist before you run the app. It's provided as a ready-to-run SQL script.

1. Open **SQL Server Management Studio** (or `sqlcmd`) and connect to your SQL Server / LocalDB instance.
2. You don't need to create the database by hand: the script below begins with `CREATE DATABASE [GxPAuditTrail]`, so running it against your server creates the database too. (If you'd rather create it yourself first, use that same name, `GxPAuditTrail` and not `AuditTrailReview`, to match the connection string in step 4.)
3. Run the latest full schema script:
   `AuditTrailReview.Database/Database schema/ATR 0.9 20261116-SQL2025.sql`
   (an `-SQL2012` variant of the same script exists in the same folder for older SQL Server
   compatibility targets -- use it instead if your instance needs it; the two are otherwise
   equivalent). This is the newest full "create from scratch" snapshot: it already contains every
   change up to and including `ATR 0.40` (the v0.9 schema). `ATR 0.8 20261020` in the same folder is
   the previous snapshot, and `Not supported version/` holds older ones kept for history only. The
   snapshot includes the ASP.NET Identity tables, the application's own core tables (Scan,
   ScanResult, SystemATR, Rules, EngineSettings, logs, etc.), `SecuritySettings`, `GeneralSettings`,
   `EmailSettings`, `AiSettings`, `IngestedFile`, `ScanFile`, `ScanUploadJob`, `ApiKeyCredential`,
   `McpApiKeyCredential` and `FtpConfiguration`.
4. **Then run the v1.0 scripts in `Migration/v0.9 to v1.0/`, in version order** (sort by the
   version number, not the file name: `0.7` sorts after `0.20` alphabetically; see ADR-0004). They
   are small `ALTER`/`CREATE` scripts layered on the `ATR 0.9` snapshot, and each is safe to run
   more than once:

| Script | Change |
|---|---|
| `ATR 0.41` | Add `ScanReviewer` table (reviewers per scan); makes the user already assigned to each existing scan its reviewer |
| `ATR 0.42` | `SystemATR`: add `RiskClass` and `GxpImpact`; `ScanSigned`: add the risk snapshot taken at signing |
| `ATR 0.43` | `Scan`: add `ReviewPeriodEndUtc` and `ReviewConclusion`; `GeneralSettings`: add `ReviewPeriodDays` (default 7) |
| `ATR 0.44` | `EngineSettings`: add 11 nullable `*Keywords` columns (admin-added upload header keywords) |
| `ATR 0.45` | `FtpConfiguration`: default `RemoteFolder` becomes `/GxPAuditTrailReview` (also updates the row while FTP was never configured) |
| `ATR 0.46` | `ApplicationLog`: add `Application` if missing and `ErrorCode` (`ATR-nnnn` codes, see `Error Codes.md`), with index `IX_ApplicationLog_ErrorCode` |

   `Migration/v0.8 to v0.9/` holds `ATR 0.20` to `ATR 0.40`. You need them only when upgrading a
   v0.8 database (see `Technical Manual.md` section 4), not on a new install from the 0.9 snapshot.
   Check `Migration/` for a folder or script newer than `0.46` in case one was added after this
   manual was written. The WebApp never runs any of these for you: it does not call `Migrate()` or
   `EnsureCreated()` against SQL Server. Skipping one is not safe: the application will fail at
   runtime on the first query that touches a missing column or table.

> Once the tables exist, the application fills them with starter data automatically the first time it runs (see step 6); you do not need to insert any rows yourself.

---

## 4. Point the app at your database

Open `AuditTrailReview.WebApp/appsettings.json` (or, for local development, `appsettings.Development.json`, where values override `appsettings.json`) and set the connection string to match your SQL Server instance:

```json
"ConnectionStrings": {
  "DefaultConnection": "Server=(localdb)\\mssqllocaldb;Database=GxPAuditTrail;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True"
}
```

The default value works out of the box with LocalDB and the database name from step 3. For a full SQL Server instance, replace `Server=` with your instance name and adjust authentication as needed.

---

## 5. Set the initial admin account and (optional) API keys

Still in `appsettings.json` / `appsettings.Development.json`:

```json
"SeedAccount": {
  "Email": "admin@yourcompany.com",
  "Password": "Choose-A-Strong-Password1!"
},
"OpenAI": {
  "ApiKey": "sk-...your-key-here..."
},
"Security": {
  "EncryptionKey": "...base64, 32 random bytes..."
},
"SmtpSettings": {
  "Host": "", "Port": "587", "EnableSsl": "true",
  "SenderEmail": "", "SenderName": "", "UserName": "", "Password": ""
}
```

- **SeedAccount**: the email/password here become your first login, automatically created with the **Admin** role the first time the app starts against an empty user table. If you leave `Password` blank, no seed account is created and you'll need another way to get your first user in.
- **OpenAI**: optional. Scans upload, parse and evaluate without it. The key is only used by the background AI analysis, which is off until an Admin switches it on (see the note in §1). This config value is only a fallback: the normal place for the provider (OpenAI or Azure OpenAI), model and key is **Admin Panel → Application Settings → AI Analysis**, where the key is stored encrypted in the database rather than in a config file.
- **Security:EncryptionKey**: the master key (AES-256-GCM) used to encrypt every secret the application stores in the database: the AI provider key (AI Analysis tab), the SMTP password (Email tab), the FTP password (FTP tab) and the Integration Hub API and MCP keys (API and MCP tabs). Set it before the first start: without a valid key, saving any of those secrets fails with an error and no API or MCP key can be used. Generate one once with `[Convert]::ToBase64String([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32))` in PowerShell, and set the *same* value on every machine that runs the WebApp, the Integration Hub API, the Worker Service or the MCP server: whichever process saved a secret, only a process with this same key can read it back. Keep a copy somewhere safe; a lost key cannot be recovered.
- **SmtpSettings**: only needed for the admin "Send Credentials" email feature; safe to leave blank otherwise. The host, port, SSL and sender values are copied into the database on the first start (the From name defaults to `GxPAuditTrailReview`); after that, edit them, and the SMTP user name and password, on **Admin Panel → Application Settings → Email**, which has a test button. Values left blank there fall back to this section.

> ⚠️ Do not commit real secrets into `appsettings.Development.json` if it's tracked in your git repository; check first with `git status`/`git ls-files`.

---

## 6. Build and run

**Using the `dotnet` CLI:**
```bash
cd AuditTrailReview.WebApp
dotnet restore
dotnet build
dotnet run
```

**Using Visual Studio:** open the solution, set `AuditTrailReview.WebApp` as the startup project, and press F5 (or Ctrl+F5 to run without debugging).

On first startup the app automatically seeds:
- the three roles (Admin, Super User, User),
- your admin account from `SeedAccount` (if configured),
- the 19 rule-engine rules (all enabled by default) and their 5 categories,
- 8 default system types (LIMS, MES, CDS, ERP, QMS, SCADA, DMS, ELN),
- default engine settings (working hours 7-18, weekends not allowed, user name length, mass-change
  threshold, etc.) with **AI analysis switched off**, editable from **Config Panel → Rule-based
  review engine** (Admin or Super User),
- one row each of the application settings below, all editable from **Admin Panel → Application
  Settings** (Admin only):

| Tab | Seeded default on a new v1.0 installation |
|---|---|
| General | Date/time format `dd-MMM-yy HH:mm`, display time zone empty (UTC), **default review period 7 days** |
| Security | Password at least 8 characters with digit, lower case, upper case and symbol; lockout after 5 failed attempts for 5 minutes; **idle timeout 15 minutes, maximum session 8 hours**, warning 2 minutes before sign-out |
| Email | Host, port, SSL and sender copied from `SmtpSettings`; From name `GxPAuditTrailReview` if blank |
| AI Analysis | OpenAI defaults (timeout 60 s and so on); analysis itself **off** until an Admin switches it on |
| FTP | Disabled, default remote folder `/GxPAuditTrailReview` |

Each seed step runs only if its table is still empty, so restarting the app never overwrites
what an Admin has changed.

---

## 7. Log in and verify

1. Open the URL shown in the console (by default `https://localhost:7190` or `http://localhost:5059`; check `AuditTrailReview.WebApp/Properties/launchSettings.json` if it's different on your machine).
2. Sign in with the `SeedAccount` email/password from step 5.
3. You should land on the Dashboard. From there:
   - Create a system (**Systems → Create**).
   - Upload a sample `.csv`/`.xml`/`.json` audit trail file from that system's page to confirm parsing, rule evaluation, and (if you saved a key and switched AI analysis on) AI analysis all work end-to-end.
   - Check **AdminPanel → Users/Roles** to create additional accounts as needed.
   - Open the new scan's details: it should show you as its reviewer and a **Review period end**
     7 days after the upload (or whatever **Default review period (days)** is set to on the General
     tab).
4. Before real use, go through **Admin Panel → Application Settings** once: the General tab
   (date format, display time zone, default review period), the Security tab (password and
   session policy), Email (then **Test connection**, which sends one test email), and AI Analysis if you want AI analysis
   (save the key, **Test connection**, switch it on; the tab then shows **ON**). If your systems'
   exports use column names the application does not recognise, add them under **Config Panel →
   Rule-based review engine → Engine Settings → Upload Header Mapping**.
5. Optionally, check the **sun/moon** button at the right end of the top menu: it switches the
   application between the light and dark theme. Nothing needs configuring for it. Each user's
   choice is kept only in their own browser, and with no choice the theme follows the operating
   system's light/dark setting. If the WebApp sits behind a reverse proxy that adds its own,
   stricter Content-Security-Policy, see `Technical Manual.md` section 2 ("Per-browser settings"):
   the theme needs inline scripts to be allowed.

If something doesn't work, see Troubleshooting below.

---

## 8. Optional: Integration Hub (Worker Service and API)

These are separate, optional components for automated/scripted file ingestion, not required to use the web application. If you deploy the API, deploy the Worker Service with it.

- **`AuditTrailReview.IntegrationHub.API`**: an HTTP API for external systems. Configure `ConnectionStrings:DefaultConnection` (same database) and `Security:EncryptionKey` (base64, 32 bytes -- must be byte-identical to the WebApp's own value) in its `appsettings.json`, then `dotnet run` from that project folder. Callers must send a valid API key in an `X-Api-Key` header; keys are generated and revoked from the WebApp's AdminPanel -> Settings -> API tab (stored encrypted in `dbo.ApiKeyCredential`), not configured in `appsettings.json` -- no key works out of the box, so sign in to the WebApp as an admin and generate one before testing the API. Uploads are capped at 786,432,000 bytes (750 MiB) server-side; a caller sending a larger file should use the FTP integration above instead. The API only validates and stores an upload (HTTP 202 with a `jobId`); **the Worker Service below must be running** to process it, so deploy the two together. Callers poll `GET /api/ScanProcessing/scan/{jobId}` for the result; the bundled `AuditTrailReview.Console` client does this itself.
- **Worker Service (`AuditTrailReview.IntegrationHub.WorkerService`)**: polls an FTP location on a schedule and ingests new files automatically. Configure `ConnectionStrings:DefaultConnection` and `Security:EncryptionKey` (the same key as the web app) in its `appsettings.json`, then `dotnet run` from that project folder. **FTP settings are no longer in `appsettings.json`.** They are kept in the database (`dbo.FtpConfiguration`, script `ATR 0.40`) and edited in the web app under **Admin Panel > Application Settings > FTP**: a master switch (**off by default**, so a fresh or upgraded install does not poll any FTP server until an admin turns it on), **Host name** (`host` or `host:port`; blank port = 21), user name, password (stored encrypted), target system (optional when saving, but nothing is ingested until one is set), **Remote folder** (blank = `/GxPAuditTrailReview`; it must already exist on the server, and `/` means the FTP account's root folder, which is what most hosted FTP accounts that lock you into your home folder need) and the **Processed**/**Failed** subfolders covered below. **Test connection** checks the login and that the remote folder exists. The other settings (server-certificate validation, on; pinned thumbprint; polling/stale-file intervals) are not on the tab: they keep their stored or default values and can only be changed in `dbo.FtpConfiguration`. Changes apply on the Worker's next poll without a restart. The SSL/TLS (FTPS) option is removed from the tab for now, and saving the tab sets plain FTP: credentials and files are sent in clear text, so keep the FTP account limited to the upload folder and use a private network or VPN where possible. SFTP (SSH) is not supported. **Upgrading an install that used the old `Ftp` section:** re-enter those values in the FTP tab and switch it on. **On Windows**, it can instead be installed as a proper Windows Service (survives reboots/logoff) via the installer built from `installer/WorkerService/` (see that folder's `README.md` for the build steps); the installer copies the same `appsettings.json` you'd otherwise hand-edit here, so the configuration above still applies after installing. **As of 2026-09-18**, the installer also configures the service to auto-restart itself (1 minute after the 1st failure, 5 minutes after each one after that) if the process ever stops unexpectedly, so an outage doesn't leave scans sitting unprocessed until someone notices and restarts it by hand: the Worker Service's own startup recovery (`ScanUploadJobProcessor.RecoverStuckWorkerJobsAsync`/`FtpFileCheckerService.RecoverStuckClaimsAsync`) then picks the backlog back up automatically. If you register the service by hand instead of using the installer, replicate this with `sc create AuditTrailReviewWorkerService binPath= "<path>\AuditTrailReview.IntegrationHub.WorkerService.exe" start= auto`, then `sc failure AuditTrailReviewWorkerService reset= 86400 actions= restart/60000/restart/300000/restart/300000` and `sc failureflag AuditTrailReviewWorkerService 1`. **As of 2026-09-15, the FTP account needs write, rename, and create-directory permission in `RemoteFolder`, not just read/download.** After a file is processed, the Worker Service moves it into a `ProcessedFolder` subfolder (default `Processed`) on success, or a `FailedFolder` subfolder (default `Failed`) once it has been retried 3 times and given up on, creating either subfolder automatically the first time it's needed. This keeps `RemoteFolder` itself showing only files still awaiting processing, and gives an admin/IT a place to review and delete already-handled files. Leave either subfolder blank on the FTP tab to disable that move and leave files where they were found (the previous behavior); useful if the FTP account genuinely can't be granted write access. A failure to move a file (e.g. insufficient permission) is logged as a warning only; it does not affect the scan or the file's `IngestedFile` status either way. **As of 2026-09-15**, a throttled background sweep (the stale-file check interval, default 60 minutes between checks) also retries the move for any file that's still sitting in `RemoteFolder` more than the stale-unmoved threshold (default 60 minutes) after it should have been moved, covering the case where the original move attempt itself failed and would otherwise never be retried.

Both share the same database as the web app, so anything they ingest shows up immediately in the web UI.

### Optional: running in Docker

`AuditTrailReview.WebApp`, `AuditTrailReview.IntegrationHub.API`, `AuditTrailReview.IntegrationHub.WorkerService` (Worker Service) and `AuditTrailReview.McpServer` each ship a `Dockerfile`. Build and run any of them the standard way, e.g.:

The console client (`AuditTrailReview.Console`) does not ship a `Dockerfile`; run it directly with `dotnet run` from its project folder, or `dotnet publish` it and run the resulting binary.
```bash
docker build -f AuditTrailReview.WebApp/Dockerfile -t audittrailreview-webapp .
docker run -p 8080:8080 -p 8081:8081 audittrailreview-webapp
```
Supply the same configuration (connection string, seed account, API keys) via environment variables or a mounted `appsettings.json`.

**Try-it-out flavors without SQL Server.** Compose files in the repository's `docker/` folder run the WebApp
against a database that needs no separate server, creating the schema from the EF Core model at startup
(`Database:Provider` = `Sqlite` or `Postgres`, set by `appsettings.Sqlite.json` / `appsettings.Postgres.json`
and `ASPNETCORE_ENVIRONMENT`). Run them from the repository root, after creating a `.env` file there
(`ENCRYPTION_KEY`, `POSTGRES_PASSWORD`, `SEED_ADMIN_EMAIL`, `SEED_ADMIN_PASSWORD`; `.env.example` lists every variable):

```bash
docker compose --project-directory . -f docker/docker-compose.sqlite.yml up --build     # WebApp + embedded Sqlite file
docker compose --project-directory . -f docker/docker-compose.postgres.yml -f docker/docker-compose.local-proxy.yml up --build -d   # Postgres + WebApp + Integration Hub API (8081) + MCP server (8082) + Worker Service + backup, HTTPS on 8443
```

- Open the WebApp at **`https://localhost:8443`** (the Caddy proxy from `docker-compose.local-proxy.yml`), not
  `http://localhost:8080`: the login and antiforgery cookies are Secure-only, so signing in over plain HTTP fails
  with HTTP 500. Accept the one-time certificate warning.
- Sign in with the seed account from `.env` and change its password (and the database password) before
  using the stack for anything beyond local testing.
- The SQLite flavor has no Worker Service, so uploads large enough to need the Worker Service queue stay `Queued`.
  The PostgreSQL flavor includes the Worker Service and the API; its FTP check only does something once you point
  FTP at a reachable server and a system in the web app (Settings > FTP).
- **As of v0.9**, `docker/docker-compose.postgres.yml` also starts a `backup` service that runs a nightly `pg_dump`
  (03:00, `TZ` configurable) into `./backups/daily`, gzipped, keeping 14 days by default (`BACKUP_KEEP_DAYS`).
  Copy `./backups` off the host, since a backup on the same disk doesn't survive losing that disk, and replace the
  `POSTGRES_PASSWORD` placeholder (used identically by the `postgres` and `backup` services) before deploying
  this flavor beyond local trials. The compose file's own comments document how to restore a dump or run one
  on demand.
- Run locally these flavors are for evaluation and functional testing, not a performance benchmark. The PostgreSQL
  flavor is also the production deployment on a VPS (see `Deployment Options.md`), where there is no schema upgrade
  path yet. SQL Server (ADR-0002, ADR-0004) is the only database the SQL scripts above apply to.
- For the full local walkthrough see `AuditTrailReview.Docs/CICD/Run docker compose locally.md`. For a remote
  Linux VPS over SSH, see `AuditTrailReview.Docs/CICD/Run docker compose on VPS.md`; since v1.0,
  `pipelines/pipeline-deploy-on-mikrus-vps.yml` can also set up or update such a VPS from SSH access alone.

**New in v1.0: run the published images from Docker Hub, without the source code.** The WebApp, API,
Worker Service and MCP server images are published as `adrkrz/gxpaudittrailreview` (tags `webapp-1.0`,
`api-1.0`, `worker-1.0`, `mcp-1.0`, and `<component>-latest`). `docker/docker-compose.desktop-postgres.yml`
is the same PostgreSQL stack with the HTTPS proxy, using those images instead of building them:

1. Put `docker-compose.desktop-postgres.yml` in an empty folder, with a `.env` next to it containing
   `ENCRYPTION_KEY`, `POSTGRES_PASSWORD`, `SEED_ADMIN_EMAIL`, `SEED_ADMIN_PASSWORD`, `POSTGRES_BIND=127.0.0.1`
   and `ATR_VERSION=1.0` (pin a release rather than relying on `latest`).
2. Run `docker compose -f docker-compose.desktop-postgres.yml up -d`.
3. Open `https://localhost:8443` and sign in with the seed account.

To update, change `ATR_VERSION`, then `pull` and `up -d` again. Like the other Docker flavors this is for
evaluation only, and there is no schema upgrade path between versions, so treat the data as disposable.
See `CICD/Run docker compose locally.md`, "Run from Docker Hub".

**Memory:** containers share the Docker VM's memory limit; see *Hardware sizing for large audit trail files* in §1 before scanning a multi-million-record file in Docker.

---

## 9. Troubleshooting

| Symptom | Likely cause / fix |
|---|---|
| App won't start / DB connection errors | Confirm the database from step 3 exists and the connection string in step 4 matches your SQL Server instance name. |
| Can't log in with the seed account | Check that `SeedAccount:Password` was set *before* the app's first run against an empty database: the seed only runs once, when no users exist yet. If you already ran the app once without a password, create a user manually via SQL or restart against a fresh database with the password set. |
| Uploading a scan fails with an error | A missing or invalid AI key does not fail an upload: the AI step runs in the background after the scan is saved and only affects the AI Analysis tab. Look at the WebApp log (`dbo.ApplicationLog`) for the actual error, and check the file extension, size and that the system exists. |
| "Send Credentials" email doesn't send | SMTP is not configured. Fill in host, port, sender, user name and password on **Admin Panel → Application Settings → Email** and use the test button (or set them in `SmtpSettings` before the first start). |
| Scans never get an AI Analysis result | AI analysis is off on a new v1.0 installation. Save a key on the AI Analysis tab, press **Test connection** and switch it on (the tab shows **ON**). |
| Saving the AI key, SMTP password or FTP password fails, or every API/MCP call returns `401` | `Security:EncryptionKey` is missing or still the placeholder, or differs between the WebApp and the API / Worker Service / MCP server (§5). |
| FTP **Test connection** fails | Check the host name (`host:port`), that the account can log in with plain FTP (v1.0 has no FTPS option on the tab) and that the remote folder exists (default `/GxPAuditTrailReview`; `/` is the account's root). The error message names the port, user name and where the password came from. |
| Docker: the login page returns HTTP 500 | You opened `http://localhost:8080`. Use `https://localhost:8443` through the local proxy (§8). |
| Port already in use | Change the port in `AuditTrailReview.WebApp/Properties/launchSettings.json`, or stop whatever else is using it. |
| Errors such as "Invalid column name 'ReviewPeriodEndUtc'" or "Invalid object name 'dbo.ScanReviewer'" | One of the v1.0 scripts in `Migration/v0.9 to v1.0/` was not run after the 0.9 snapshot (step 3, item 4). Run the missing ones in version order; each is safe to run again. |
