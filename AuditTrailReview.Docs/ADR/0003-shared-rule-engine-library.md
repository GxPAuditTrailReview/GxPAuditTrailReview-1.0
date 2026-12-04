# 0003. Shared rule engine library reused by all ingestion paths

Status: Accepted
Date: 2026-09-01 - v1.0

## Context
Audit trail files must be evaluated against the same 19 rules (categories A to E: Data Integrity, Action Consistency, Temporal Checks, User Validation, Anomaly Detection) no matter how they were ingested: a reviewer shouldn't have to know or care whether a scan came from a manual upload, an FTP drop, or an API call in order to trust that it was evaluated consistently.

## Decision
The rule evaluation logic lives in one place, `AuditTrailReview.Engine.ScanResultService.ApplyRulesAndGenerateResults`, and is reached by two code paths:
- `AuditTrailReview.Engine.ScanProcessingService.ProcessFileAsync`: parse (`AuditTrailFileParser`), map headers (`AuditTrailMapper`), evaluate the rules, then save the `Scan` and `ScanResult` rows in one explicit transaction. It serves the FTP poller, the `ScanUploadJob` queue (every API upload, and web uploads above 10 MB; ADR-0008) and the WebApp's `Tier.Immediate` jobs.
- The manual web-upload handler (`Pages/Scan/Scan.cshtml.cs`), for web uploads of up to 10 MB, which runs the same parse, map, evaluate and save steps inline in the request and calls `ApplyRulesAndGenerateResults` itself.

```mermaid
flowchart LR
    subgraph Entry["Ingestion paths"]
        Small["Web upload ≤ 10 MB"]
        Imm["Web upload 10–50 MB<br/>(Tier.Immediate)"]
        Big["Web upload #gt; 50 MB<br/>and every API upload<br/>(Tier.Worker)"]
        Ftp["FTP file"]
    end

    Inline["Scan.cshtml.cs<br/><i>inline orchestration</i>"]
    SPS["ScanProcessingService<br/>.ProcessFileAsync"]

    subgraph Shared["Shared in Engine (identical for every path)"]
        direction TB
        Parse["AuditTrailFileParser<br/>CSV · XML · JSON"] --> Map["AuditTrailMapper<br/>headers → common model"]
        Map --> Rules["ScanResultService<br/>.ApplyRulesAndGenerateResults"]
    end

    Cfg[("Rules + EngineSettings<br/>loaded per scan")]

    Small --> Inline
    Imm --> SPS
    Big --> SPS
    Ftp --> SPS
    Inline --> Parse
    SPS --> Parse
    Cfg -.-> Rules
    Rules --> Save["Save Scan + ScanResult<br/>then queue AI analysis"]
```

*The rule evaluation is one piece of code; only the orchestration around it (the two boxes on the left of the shared block) exists twice.*

Both paths load the rule-enablement flags (the `Rules` table) and `EngineSettings` from the database at the start of each scan, so behavior is driven entirely by stored configuration, not by which code path invoked it. Rules are toggled and configured on `ConfigPanel/RuleBasedReviewEngine` (Admin and Super User) and apply globally. Rule ids are stable numbers in `RulesEnum`; retired rules keep their id, which is never reused, so findings already stored with an old rule's text stay intact.

## Consequences

**Positive:**
- A rule fix or a threshold change in `EngineSettings` behaves identically regardless of ingestion path: there is exactly one rule engine to validate, not one per path.
- New rules only need to be added in one place (`ScanResultService`, `Rule.cs`'s `RulesEnum`, and the rule seed data in the WebApp's `Program.cs`) to apply everywhere. The seed only runs against an empty `Rules` table, so an already-installed database needs the new row added by a script.
- Dataset-wide checks (record-chain continuity for A2, duplicate composite records for A3, chronological order for C1, mass-change bursts for E1) are pre-computed once per scan before per-row evaluation, keeping the whole evaluation close to linear in the number of rows.
- File parsing is shared as well (`AuditTrailFileParser` is used by the upload page, the preview page and `ScanProcessingService`), so the row data the rules see no longer depends on the entry point.

**Negative / known gaps:**
- **The inline manual-upload path still duplicates the orchestration** of `ProcessFileAsync` (map, evaluate, save, queue AI analysis). The rules themselves cannot diverge, but a change to the steps around them has to be made twice (also noted in ADR-0001).
- The AI-analysis step is queued by both paths, gated by the same `EngineSettings.AiAnalysisEnabled` flag (ADR-0006), so all ingestion paths are symmetric in that respect.
- Rule configuration changes (enabling or disabling a rule, changing a threshold) are written to the internal audit trail through `IAuditTrailService`; scans already stored are not re-evaluated, so a scan reflects the rule configuration at the time it was processed.

## Alternatives considered
- **Duplicating a lightweight rule check per ingestion path** (e.g. a cut-down rule set for the API to avoid a dependency on the full Engine project). Rejected, since this is exactly the kind of drift the current design avoids, and the Engine project has no heavyweight dependencies that would justify skipping it.
- **A rules-as-data / external rules engine** (e.g. a business-rules-engine product, or externally hosted rule definitions). Rejected as unnecessary complexity for 19 rules that are stable in shape and only need enable/disable plus a handful of numeric/boolean thresholds.
