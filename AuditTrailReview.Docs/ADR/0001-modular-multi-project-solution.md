# 0001. Modular multi-project .NET solution

Status: Accepted
Date: 2026-09-01 - v1.0

## Context
The product needs to run in more than one shape: an interactive web application for reviewers, a background service that polls FTP and processes queued uploads, an HTTP API for external/scripted submission, a CLI client for one-off submissions, and (added later) a read-only MCP server for QA data exploration. All of these need to share the same parsing, mapping, rule-evaluation, and data-access logic, or that logic would drift between paths.

## Decision
Split the solution into focused projects with a clear dependency direction:

- `AuditTrailReview.Model`: domain types, depended on by everything.
- `AuditTrailReview.Database`: EF Core `DbContext`, depended on by everything that touches data.
- `AuditTrailReview.Engine`: parsing, mapping, rule engine, AI analysis, shared services; depends on Model and Database.
- `AuditTrailReview.WebApp`, `AuditTrailReview.IntegrationHub.API`, `AuditTrailReview.IntegrationHub.WorkerService` (Worker Service), and `AuditTrailReview.Console`, the four "front doors," each depending on Engine (directly or, for the Console client, indirectly via the API over HTTP; the Console has no database reference).
- `AuditTrailReview.McpServer`: read-only MCP host depending on Engine for its data access (ADR-0010).
- `AuditTrailReview.UnitTest` (MSTest with EF Core InMemory/SQLite; covers Engine, WebApp page models, the API controller, the MCP server and security code), `AuditTrailReview.UISeleniumTest` (starts its own WebApp; disabled in CI because CI cannot provision the database) and `AuditTrailReview.UIPlaywrightTest` (runs against an already running environment from a manual pipeline): test projects.
- `AuditTrailReview.Docs`: documentation, versioned alongside the code. One file, `Product/User manual.md`, is also copied into the WebApp output and rendered at runtime.

All twelve projects (including `AuditTrailReview.Docs`) target `net10.0` uniformly.

### Project reference graph

The `ProjectReference` entries as they are in the `.csproj` files. Arrows point from the referencing project to the referenced one; dependencies only ever point downwards.

```mermaid
flowchart TB
    subgraph Hosts["Front doors (hostable)"]
        WebApp["WebApp<br/><i>Razor Pages + Identity</i>"]
        API["IntegrationHub.API"]
        Worker["IntegrationHub.WorkerService"]
        Mcp["McpServer"]
    end

    subgraph Core["Shared libraries"]
        Engine["Engine<br/><i>parse · map · rules · AI · jobs</i>"]
        Database["Database<br/><i>ApplicationDbContext</i>"]
        Model["Model<br/><i>entities, enums</i>"]
    end

    subgraph Tests["Test projects"]
        Unit["UnitTest<br/><i>MSTest</i>"]
        Selenium["UISeleniumTest"]
        Playwright["UIPlaywrightTest"]
    end

    Console["Console<br/><i>CLI client</i>"]
    Docs["Docs<br/><i>no code references</i>"]

    WebApp --> Engine
    WebApp --> Database
    WebApp --> Model
    API --> Engine
    API --> Database
    Worker --> Engine
    Mcp --> Engine
    Engine --> Database
    Engine --> Model
    Database --> Model

    Unit --> Engine
    Unit --> Database
    Unit --> WebApp
    Unit --> API
    Unit --> Mcp

    Console -. "HTTP only" .-> API
    Selenium -. "starts WebApp process,<br/>drives it over HTTP" .-> WebApp
    Playwright -. "HTTP against a running<br/>environment" .-> WebApp
    WebApp -. "copies Product/User manual.md<br/>into its output" .-> Docs
```

Solid arrows are compile-time project references; dotted arrows are runtime-only relationships. The Worker Service and the MCP server reach `Database` and `Model` transitively through `Engine`. The Console client and both UI test projects have no project references at all.

### Runtime shape

How the projects become processes. Every host loads the same `Engine` and `Database` assemblies in-process; the only thing they share at runtime is the database.

```mermaid
flowchart LR
    subgraph P1["WebApp process (Dockerfile)"]
        W1[WebApp] --- E1[[Engine + Database]]
    end
    subgraph P2["API process (Dockerfile)"]
        A2[IntegrationHub.API] --- E2[[Engine + Database]]
    end
    subgraph P3["Worker Service process (Dockerfile / Windows Service)"]
        W3[IntegrationHub.WorkerService] --- E3[[Engine + Database]]
    end
    subgraph P4["MCP server process (Dockerfile)"]
        M4[McpServer] --- E4[[Engine + Database]]
    end
    CLI["Console<br/>(short-lived CLI run)"]

    DB[("Shared database")]

    CLI -->|HTTPS + X-Api-Key| A2
    E1 --> DB
    E2 --> DB
    E3 --> DB
    E4 -->|read-only| DB
```

## Consequences

**Positive:**
- The rule engine and parsing logic are genuinely shared, so a rule change in `AuditTrailReview.Engine` applies identically to the WebApp, the Worker Service, and the API in one place, for the *rule evaluation* itself.
- Each front door can be deployed, scaled, and versioned independently (each of WebApp, API, Worker Service and MCP server ships its own `Dockerfile`).
- Test projects can reference `Engine` directly without pulling in ASP.NET Core hosting concerns.

**Negative / known gaps:**
- **Parsing is shared, ingestion orchestration is not fully.** CSV/XML/JSON row extraction lives in `Engine/AuditTrailFileParser` and is used by the manual upload page, the preview page and `ScanProcessingService`. What is still duplicated is the orchestration around it: `Pages/Scan/Scan.cshtml.cs` runs its own parse, map, evaluate and save sequence for uploads up to 10 MB (see ADR-0003), so a change to the save or AI-queueing steps has to be made there and in `ScanProcessingService`.
- Every front door references `Engine` directly, so a change to `Engine` means all of them are rebuilt and redeployed together; there is no versioned boundary between them (see ADR-0002).

  ```mermaid
  flowchart LR
      Change(["Change in Engine,<br/>Database or Model"]) --> Rebuild["Rebuild"]
      Rebuild --> R1["WebApp"]
      Rebuild --> R2["IntegrationHub.API"]
      Rebuild --> R3["IntegrationHub.WorkerService"]
      Rebuild --> R4["McpServer"]
      R1 & R2 & R3 & R4 --> Deploy(["Redeploy together,<br/>against the same schema"])
  ```
- The two UI test projects overlap (menu navigation is covered by both); consolidating on one framework is an open decision.

## Alternatives considered
- **A single monolithic ASP.NET Core project** hosting both the UI and the API endpoints, with the Worker Service as a hosted `IHostedService` inside it. Simpler to deploy as one unit, but would prevent independently scaling or restarting the FTP poller without restarting the web UI, and would couple the Worker Service's uptime to the web app's.

  ```mermaid
  flowchart LR
      subgraph Rejected["Rejected: one process"]
          Mono["Single ASP.NET Core host<br/>UI + API endpoints +<br/>FTP poller as IHostedService"]
      end
      subgraph Chosen["Chosen: separate hosts, shared library"]
          C1["WebApp"]
          C2["API"]
          C3["Worker Service"]
          C4["MCP server"]
          Lib[["Engine"]]
          C1 & C2 & C3 & C4 --> Lib
      end
      Rejected ~~~ Chosen
  ```

- **A microservice-per-rule-category** split of the Engine. Rejected as unnecessary complexity for a rule set that's currently small (19 rules) and evaluated in-process against an in-memory row set.
