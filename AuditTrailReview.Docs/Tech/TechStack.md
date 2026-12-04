# Tech Stack v1.0

- **Version:** 1.0 (previous: 0.9) · **Date:** 2026-12-01 · **Applies to:** release v1.0
- **Source of truth:** the `.csproj` files and `global.json`. Full package list with licenses: `ReleaseNotes/SBOM/SBOM v1.0.md`.

This document summarizes the current tech stack and the projects present in the solution.

## Platform

| Layer | Technology | Version |
|-------|-----------|---------|
| Runtime | .NET | 10 (net10.0), consistent across all 12 projects; SDK pinned in `global.json` to 10.0.400 (`rollForward: patch`) |
| Language | C# | latest (project `LangVersion` where set explicitly) |
| Web framework | ASP.NET Core Razor Pages / Web API | 10 |
| Background service | .NET Worker Service (`Microsoft.NET.Sdk.Worker`) | 10 |
| Database | SQL Server (Azure SQL in the Azure deployment, LocalDB for local dev) and PostgreSQL 16 (the Docker deployment on a VPS) are the production databases; SQLite is a demo-only Docker flavor (`Database:Provider`) | N/A |
| Data access | Entity Framework Core (SQL Server, Npgsql, SQLite providers) | 10.0.13 (Npgsql provider 10.0.3); `Microsoft.Data.SqlClient` 7.1.2 |
| Identity | ASP.NET Core Identity (EF Core stores, Identity UI) | 10.0.13 |
| Logging | Serilog (console, `dbo.ApplicationLog` via `Serilog.Sinks.MSSqlServer`; rolling file for the Console client), with `ATR-nnnn` error codes on every Warning-and-above event (`Error Codes.md`) | 4.4 / 10.0 |
| Front end | Bootstrap (light and dark theme via `data-bs-theme`), jQuery, jQuery Validation (in `wwwroot/lib`) | Bootstrap 5.3.8 |
| Containerization | Docker (Linux images); prebuilt images on Docker Hub (`adrkrz/gxpaudittrailreview`) since v1.0 | N/A |

How the layers fit together:

```mermaid
flowchart TB
    subgraph Clients["Clients"]
        Browser["Browser"]
        Script["Scripts / Console client"]
        Chat["MCP chat client"]
    end
    subgraph Hosts["Hosts: ASP.NET Core 10 / .NET Worker Service 10"]
        WebApp["WebApp<br/>Razor Pages + Identity"]
        API["IntegrationHub.API<br/>Web API controllers"]
        Worker["IntegrationHub.WorkerService<br/>Microsoft.NET.Sdk.Worker"]
        MCP["McpServer<br/>ModelContextProtocol.AspNetCore"]
    end
    subgraph Libs["Class libraries (net10.0)"]
        Engine["Engine<br/>parsing · rules · AI client · job processor"]
        Db["Database<br/>EF Core ApplicationDbContext"]
        Model["Model<br/>POCOs, no dependencies"]
    end
    subgraph Data["Database providers (Database:Provider)"]
        Sql[("SQL Server<br/>supported")]
        Pg[("PostgreSQL 16<br/>evaluation")]
        Lite[("SQLite<br/>evaluation")]
    end
    AI[("OpenAI / Azure OpenAI")]

    Browser --> WebApp
    Script --> API
    Chat --> MCP
    WebApp & API & Worker & MCP --> Engine
    Engine --> Db --> Model
    Db --> Sql
    Db -.-> Pg
    Db -.-> Lite
    Engine -.->|optional| AI
```

### Key libraries

| Library | Version | Used by | Purpose |
|---|---|---|---|
| CsvHelper | 33.1.0 | Engine, WebApp | Reading CSV audit trail files |
| Newtonsoft.Json | 13.0.4 | Engine | AI request and response bodies (JSON and XML audit trail files are read with the built-in `System.Text.Json` and `XDocument`) |
| FluentFTP | 55.0.0 | Engine, Worker Service | FTP polling and **Test connection** (plain FTP in v1.0; FTPS support kept in `FtpClientFactory`) |
| ClosedXML | 0.105.1 | WebApp | Every Excel export, including the v1.0 review report (protected, A4 landscape sheet) |
| Markdig | 1.4.0 | WebApp | Renders the User manual on **Help → User manual** |
| ModelContextProtocol.AspNetCore | 1.4.1 | McpServer | MCP server over Streamable HTTP |
| Swashbuckle.AspNetCore | 10.3.0 | IntegrationHub.API | Swagger UI (Development only) |
| Microsoft.Extensions.Hosting.WindowsServices | 10.0.13 | Worker Service | Running as a Windows Service |
| System.Security.Cryptography.Pkcs | 10.0.13 | Database, Engine, API, Worker | Cryptography dependency (stored secrets use AES-256-GCM via `ApiKeyProtector`) |

The AI analysis calls OpenAI or Azure OpenAI directly with `HttpClient` (`Engine/AI/OpenAIService.cs`); there is no AI SDK dependency.

### Tooling and delivery

| Area | Technology |
|---|---|
| Tests | MSTest 4 with EF Core InMemory/SQLite (unit), Playwright for .NET 1.64 and Selenium WebDriver 4.51 (UI) |
| CI/CD | Azure DevOps YAML pipelines in `pipelines/`: CI build and unit tests, Azure Container Apps deployment and Azure Kubernetes Service (AKS) deployment (Bicep in `deploy/infra`, Helm chart in `deploy/helm/atr` for AKS), Mikrus VPS deployment (new in v1.0), UI tests against any environment |
| Azure | Container Apps or AKS (Kubernetes 1.36 on Azure Linux 3), Azure SQL with managed identity (workload identity on AKS), Key Vault for secrets (referenced by Container Apps, Secrets Store CSI driver on AKS) |
| Kubernetes (AKS only) | Helm chart `deploy/helm/atr`, Gateway API through the AKS application routing implementation (`approuting-istio`), cert-manager 1.21 for Let's Encrypt certificates, Container Insights with a data collection rule into Log Analytics |
| Docker | Compose files in `docker/` (PostgreSQL, SQLite, local Caddy HTTPS proxy, Docker Desktop from Docker Hub); nightly `pg_dump` backup container |
| Windows installer | Inno Setup script for the Worker Service in `installer/WorkerService/` (registers the Windows Service with auto-restart). Used with the manual install on a Windows host; the production deployments (Azure, Docker on a VPS) run the Worker as a container |
| Database schema | Raw SQL scripts in `AuditTrailReview.Database/Database schema/` (ADR-0004); v1.0 = `ATR 0.9` snapshot + `ATR 0.41`-`0.46` |

---

## Projects (solution overview)

- **AuditTrailReview.WebApp**: Razor Pages web application (UI, ASP.NET Core Identity, EF Core). Ships a `Dockerfile`.
- **AuditTrailReview.IntegrationHub.API**: ASP.NET Core Web API for integration scenarios. Ships a `Dockerfile`.
- **AuditTrailReview.IntegrationHub.WorkerService**: hosts the Integration Hub Worker Service (project file `AuditTrailReview.IntegrationHub.WorkerService.csproj`, `Microsoft.NET.Sdk.Worker`) plus the FTP-polling connector logic. Ships a `Dockerfile`.
- **AuditTrailReview.Database**: EF Core `ApplicationDbContext` and shared data-access code, referenced by every component that touches the database.
- **AuditTrailReview.Engine**: core business logic, including file parsing (CSV/XML/JSON), header-keyword mapping (built-in keywords plus the admin-added Upload Header Mapping keywords, new in v1.0), the 19-rule review engine, optional AI analysis (OpenAI or Azure OpenAI), the `ScanUploadJob` processor, the `ATR-nnnn` error-code catalogue (`Logging/ErrorCodes.cs`), and shared services (email, user activity logging, internal audit-trail logging, API-key encryption).
- **AuditTrailReview.Model**: shared domain model types (POCOs only, no package dependencies).
- **AuditTrailReview.Console**: cross-platform CLI client that submits a local file to the Integration Hub API. Uses plain `System.Net.Http.HttpClient` for the API calls and Serilog (console and a rolling local file) for logging, with its own error codes in `ConsoleErrorCodes.cs`; **no `Dockerfile`**; it's meant to run as a short-lived CLI invocation via `dotnet run` / `dotnet AuditTrailReview.Console.dll`, not as a hosted service.
- **AuditTrailReview.McpServer**: ASP.NET Core host exposing a read-only Model Context Protocol (MCP) server (`ModelContextProtocol.AspNetCore`) over Streamable HTTP (stateless mode), for QA to explore scan/system data from a chat client (e.g. Claude). References only `AuditTrailReview.Engine` (same as the Worker Service). Logs through the default ASP.NET Core console logger, not Serilog. Ships a `Dockerfile`; `/mcp` is protected by an admin-generated API key (stored encrypted in the database) and a per-IP rate limit, with an unauthenticated `/health` probe (see ADR-0010).
- **AuditTrailReview.UnitTest**: unit tests (MSTest, EF Core InMemory/SQLite, so no SQL Server is needed to run them).
- **AuditTrailReview.UISeleniumTest**: UI tests using Selenium WebDriver (MSTest). Starts its own WebApp; intentionally disabled in CI.
- **AuditTrailReview.UIPlaywrightTest**: UI tests using Playwright for .NET (MSTest), run against an already running environment (manual pipeline `pipeline-ui-tests-external-env.yml`).
- **AuditTrailReview.Docs**: this documentation project.

