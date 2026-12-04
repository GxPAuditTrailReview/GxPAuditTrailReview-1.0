# 0006. Automatic AI-assisted analysis of ingested scans

Status: Accepted
Date: 2026-09-01 - v1.0

The file name still says "manual upload" because the feature began there; it now applies to every ingestion path.

## Context
The deterministic rules (19 today) catch well-defined, pattern-matchable issues, but the product's vision also calls for a broader, GxP and 21 CFR Part 11 aware second opinion on an audit trail: the kind of qualitative read a human QA reviewer with domain experience would give, which is hard to express as a fixed rule.

## Decision
After a scan's rule-based results are computed and **durably saved**, the AI analysis is queued as background work and the request or job returns immediately; it never waits for the AI service and its failure never fails the scan.

- **Mechanism.** The work item goes onto `IBackgroundTaskQueue` (`Engine/BackgroundTasks`, an in-memory channel drained by `QueuedHostedService`, one item at a time), each host registering its own instance. It runs on its own DI scope with a timeout of `AiSettings.RequestTimeoutSeconds` (default 60), builds the prompt (`AuditTrailPromptBuilder`), calls `OpenAIService.QueryJsonWithPromptAsync`, and stores the parsed `insights` and `recommendations` as `ScanResultAI` rows, shown on the scan's AI Analysis tab and in its Excel export.
- **All ingestion paths queue it.** The inline manual upload (`Scan.cshtml.cs`) and `ScanProcessingService.ProcessFileAsync` (FTP, API and large web uploads) behave the same way, so the AI Analysis tab does not reveal how a scan arrived.
- **Provider and model are admin settings.** `AdminPanel/Settings`, AI Analysis tab, edits `dbo.AiSettings`: provider (`OpenAI` or `AzureOpenAI`; the former `MicrosoftFoundry` value is treated as Azure OpenAI), endpoint (optional for OpenAI, so a proxy or gateway can be used), model (default `gpt-4o-mini`), the encrypted API key, the request timeout and the two payload limits below. The prompt wording is fixed and shown read-only on the same tab.
- **Global on/off switch.** `EngineSettings.AiAnalysisEnabled`, on the same tab, audited like other engine settings. **A new installation starts with it off**; an Admin turns it on. When off, no work item is queued, results already stored stay visible, and the AI Analysis tab says analysis is disabled instead of showing the neutral "none available" text.
- **The payload is tiered by scan size.** A scan with `AiSettings.FullScanRowThreshold` rows or fewer (default 300) sends its entire row set. A larger scan sends only rows with a non-empty rule `Finding`, capped at `MaxFindingsPerAnalysis` (default 200) and **evenly sampled across the whole ordered set** (first, last and spread between), plus a whole-scan statistical summary (counts per user, operation and object type, an hour-of-day and day-of-week histogram, and the missing-reason count). The prompt tells the model when findings were sampled and that the statistics cover every row. The call runs in both tiers even when there are zero findings, because the independent read matters most for scans the rules found clean.
- **UI feedback.** While the result is pending, the Details page shows a "give us a few seconds" message and polls every 5 seconds (`DetailsModel.OnGetAiAnalysisAsync`) for up to 10 minutes (`AiAnalysisPendingWindow`), then swaps in the table, or falls back to the neutral message.

The whole flow, from a saved scan to the AI tab:

```mermaid
sequenceDiagram
    autonumber
    participant P as Ingestion path<br/>(Scan.cshtml.cs or ProcessFileAsync)
    participant DB as Database
    participant Q as IBackgroundTaskQueue<br/>(in-memory, one at a time)
    participant AI as OpenAI / Azure OpenAI
    participant B as Browser<br/>(Scan Details page)

    P->>DB: COMMIT Scan + ScanResult
    alt EngineSettings.AiAnalysisEnabled
        P->>Q: enqueue work item
        P-->>P: return immediately (scan is done)
        Q->>DB: load scan rows + AiSettings
        Q->>AI: prompt (timeout RequestTimeoutSeconds, default 60 s)
        alt valid response
            AI-->>Q: insights + recommendations (JSON)
            Q->>DB: INSERT ScanResultAI rows
        else error, timeout or malformed
            Q-->>Q: log only, scan unaffected
        end
    end
    loop every 5 s, for up to 10 minutes
        B->>DB: OnGetAiAnalysisAsync
    end
    DB-->>B: AI table, or neutral / "disabled" message
```

What goes into the prompt depends on the scan size:

```mermaid
flowchart TD
    S(["Scan saved"]) --> T{"Rows ≤ FullScanRowThreshold<br/>(default 300)?"}
    T -->|yes| Full["Send every row"]
    T -->|no| F["Take rows with a rule Finding"]
    F --> C{"More than MaxFindingsPerAnalysis<br/>(default 200)?"}
    C -->|no| AllF["Send all of them"]
    C -->|yes| Sample["Sample evenly: first, last,<br/>spread across the ordered set"]
    AllF --> Stats
    Sample --> Stats["+ whole-scan statistics<br/>users · operations · object types ·<br/>hour / weekday histogram · missing reasons"]
    Full --> Call["Call the model,<br/>even with zero findings"]
    Stats --> Call
```

## Consequences

**Positive:**
- Every scan automatically gets a supplementary AI read with no extra reviewer action, framed around GxP and 21 CFR Part 11 review.
- AI-side problems (missing or invalid key, slow or malformed response) never affect scan ingestion; they are caught and logged inside the background item.
- Organizations that cannot send audit trail data to a third-party service can leave the switch off, which is the default.
- Bounded request size and time even for multi-million-row scans.

**Negative / known gaps:**
- **The queue is in-memory and single-worker.** A queued item is lost if the process restarts before it runs, and a burst of scans queues AI calls rather than running them concurrently. There is no retry.
- **The "pending" state is a 10-minute time window, not a persisted flag.** Nothing on `ScanInfo` distinguishes "AI never ran" from "AI failed", so a scan opened after the window looks the same either way; the application logs tell them apart.
- **For a scan above the row threshold the AI cannot do a true row-by-row review** of the whole trail. The statistical summary gives aggregate signal across every row but does not restore that capability.
- **The limits are row-count caps, not token or byte caps**, so unusually verbose `OldValue`, `NewValue` or `Reason` text can still produce a large payload.
- The prompt wording is not configurable, and there is no per-scan opt-out, only the global switch.
- Audit trail data leaves the deployment whenever the switch is on, which is a data-residency and contractual decision for the operator.

## Alternatives considered
- **Synchronous AI call inside the upload request** (the original design). Replaced: a missing key or a slow response failed or stalled the whole upload.
- **A durable queue** (a database outbox table or a message broker) instead of the in-memory channel. Not done, to keep the change small; worth revisiting if lost AI analyses after a restart become a real concern. (The scan upload queue in ADR-0008 is database-backed, but it covers file processing, not AI analysis.)
- **A per-scan toggle.** Not implemented; nothing in the requirements asks for that granularity.
- **Skipping the AI call for scans with no findings.** Rejected, because it would remove the AI's independence exactly where it matters.
