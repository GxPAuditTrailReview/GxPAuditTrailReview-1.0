# Future features candidates

These candidate requirements come from a comparison of GxP Audit Trail Review with the risk-based audit trail review guidance published by GxP Integrity (https://gxpintegrity.com/). The guide covers risk-based audit trail review: how to set review scope, method and frequency from risk, and how to document each review so it can be reconstructed later.

Each candidate is checked against the current code (date of comparison: 2026-11-16). None of them is approved yet. Before implementation, each one needs a URS/PRD entry, a risk assessment, and a test case under the Validation Package.

## Already covered by the product

| Guide expectation | Where the product covers it |
|---|---|
| Audit trail entries capture user, timestamp, old/new values and change reasons | Rules A1, B1-B7 |
| Trustworthy timestamps and unusual timing | Rules C1-C3 |
| Attributable, non-generic user accounts | Rules D1-D2 |
| Unusual activity: mass changes, overrides, data wiped out | Rules E1-E3 |
| Reviewers must not have an operational interest in the data | Rule B8 (segregation of duties inside the data); scan reviewers assigned per scan |
| Findings, follow-up and approval recorded per review | Per-finding status, comment, reviewer and time (`ScanResultInfo`); signed scan close (`ScanSigned`) |

## Candidates for v1.0

These are small, close clear gaps in what the guide expects from an executed review record, and get more expensive to add later.

### FC-01 Complete review record per scan

**Guidance:** for each executed review, record the reviewer, period, scope, evidence reviewed, filters applied, findings, follow-up, conclusion and approval. A review that cannot be reconstructed later is a weak control.

**Gap:** `ScanInfo` has no review period (the date range the audit trail covers) and no overall review conclusion.

**Status: implemented (schema ATR 0.43) with a simpler period model than first proposed:** only `Scan.ReviewPeriodEndUtc`, defaulting to upload date + `GeneralSettings.ReviewPeriodDays` (Settings > General, default 7) and editable with a reason, audited, while the review is open. A mandatory `Scan.ReviewConclusion` is captured in the Close review & approve pop-up. Both show on the scan details page, in the Excel export and in the MCP `get_scan_summary` tool. The data-derived start/end below was not built, so the period actually covered by the file is still not recorded; revisit together with FC-07.

**Original proposal:** add `ReviewPeriodStartUtc` / `ReviewPeriodEndUtc` (defaulting to the min/max entry timestamp in the file, editable by the reviewer) and a mandatory `Conclusion` text captured when the review is closed and approved. Show both on the scan details page and in exports.

### FC-02 Fingerprint of the evidence file

**Guidance:** protect audit evidence from modification or deletion. Plain files on locally accessible drives are a concern, and cryptographic integrity protection is one of the controls the guide lists.

**Gap:** the hash of the uploaded audit trail file is not stored, so nothing proves which exact file was reviewed.

**Proposal:** compute a SHA-256 of the original file bytes in `ScanProcessingService.ProcessFileAsync` (all ingestion paths: manual upload, `ScanUploadJob`, FTP) and store it on the scan. Show it on the scan details page and in exports. Optionally warn when the same hash was already scanned for the same system.

### FC-03 Block reviewing your own actions

**Guidance:** nobody should review their own actions without independent oversight.

**Gap:** rule B8 checks segregation of duties between actors inside the audit trail, but it does not check the reviewer who closes the scan against those actors.

**Proposal:** when closing or approving a scan, check whether the reviewer's username matches any `UserID` in the scanned audit trail. If it matches, show a warning and require a justification, or block the close, depending on a setting.

### FC-04 Risk class per system (implemented in v1.0)

**Implemented:** URS-036 / FR-044. A risk class (High / Medium / Low) and a GxP impact (Direct / Indirect / None) per system, both optional ("Not assessed" when empty, never a default). Shown in the Systems list, on both Dashboard scan tabs, on Scan details, in the Excel export and in the MCP tools, and snapshotted on every review signature. Changes are logged in the audit trail. Schema script ATR 0.42. The optional reference to the external risk assessment document was dropped from scope.

**Guidance:** set review scope, method and frequency from a risk assessment (GxP impact, usage frequency, number of users with modification access, opportunity and intent, detectability by other controls).

**Gap:** `SystemATRInfo` has no risk or GxP-impact attribute.

**Proposal:** add a risk class (High / Medium / Low) and a GxP impact (Direct / Indirect) to each system, plus an optional reference to the external risk assessment document. Show these on the dashboard and in the review record. In v1.0 they are informational only. FC-07 builds on them.

## Candidates for later versions (v1.x)

### FC-05 Rule category for high-risk event types

**Guidance:** reviews should cover failed or unauthorized logins, user account and privilege changes, date/time setting changes, disabling or changing the audit trail itself, configuration changes, remote access, and unexpected overrides or bypasses.

**Proposal:** add a new rule category F (high-risk events) that flags entries whose `Operation` / `ObjectType` / `Field` match configurable keyword patterns per system type (for example "login failed", "role", "privilege", "audit trail disabled", "system time").

### FC-06 Rule configuration per system

**Guidance:** define review scope by event type, object, role, configuration area or record type rather than reviewing every entry the same way. Do not treat all entries as equally important.

**Gap:** rules and `EngineSettings` are applied globally to every system.

**Proposal:** allow enabling or disabling rules and overriding thresholds per system or system type, with the global configuration as the default. Add a severity per rule so findings can be ranked.

### FC-07 Review frequency and due dates

**Guidance:** frequency is decided after risk, evidence and controls are understood, not taken from a fixed table. Data that feeds a critical GxP decision must be reviewed in time to inform that decision.

**Proposal:** store an expected review interval per system (set from FC-04, with a documented justification), calculate the next due date from the last closed review period, and show "due soon" / "overdue" on the dashboard and in e-mail notifications.

### FC-08 Recorded filters

**Guidance:** the filter logic used in a review must be verified for its intended use and recorded as part of the review.

**Proposal:** when a reviewer closes a scan, save the filters and views used (for example "findings only", rule categories, users) with the review record, and include them in exports.

### FC-09 Reassessment triggers

**Guidance:** reassess the review strategy after application updates, workflow or access changes, logging configuration changes, infrastructure changes (including time synchronization), new interfaces, incidents, deviations, audit findings and recurring review findings.

**Proposal:** mark a system "reassessment required" when its system type mapping or applicable rule configuration changes, or when the same finding recurs across consecutive scans, and let a reviewer record the reassessment outcome.

## Out of scope for the software

The guide's assessment steps (classifying data by impact, analysing which roles can change data through which routes, documenting residual risk, and approving the overall review strategy, including "no review required" decisions) are a documented procedure that people decide on. The product can reference that procedure (FC-04) but should not try to replace it.

## Regulatory references in the guide

- 21 CFR Part 11
- EU GMP Annex 11 (2011 revision; 2025 consultation draft also considered)
- ISPE GAMP 5, Second Edition (2022)
- MHRA GxP Data Integrity Guidance and Definitions (2018)
- PIC/S PI 041-1
- FDA Computer Software Assurance (CSA)
