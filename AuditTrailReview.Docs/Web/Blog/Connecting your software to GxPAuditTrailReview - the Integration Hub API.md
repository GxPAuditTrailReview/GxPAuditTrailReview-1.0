# Connecting your software to GxPAuditTrailReview: how any system can deliver its audit trail through the Integration Hub API

Periodic audit trail review only works if the audit trail actually arrives. In a real plant that is the hard part. The LIMS exports a file, someone saves it, someone else remembers to upload it, and the review happens when the calendar says so, not when the data exists.

**GxPAuditTrailReview** removes the human relay with the **Integration Hub API**: a small, authenticated HTTP endpoint that any system, script or workflow tool can call to hand over an audit trail file. The file is reviewed with the same 19 checks as a manual upload, and the result is waiting for the reviewer.

This article is the overview: what the API is, who can use it, which integration patterns it enables and what to think about before you connect something. A companion article, *Integration Hub API for developers*, covers the calls themselves with working examples.

## What the Integration Hub API is

The Integration Hub is the part of GxPAuditTrailReview that receives audit trail files without a person clicking *Upload*. It has two front doors:

| Front door | Best for |
|---|---|
| **HTTP API** (this article) | A system, script or workflow that can make an outbound HTTPS call, and where you want delivery to be immediate and confirmed |
| **FTP / FTPS drop folder** | A system that can only write a file to a folder and has no way to call anything |

Both lead to the same processing: the file is parsed, its columns are translated into the common audit trail record, the review checks run, and the scan and its findings are stored. A scan that arrives through the API looks identical in the application to one uploaded by hand. (How the translation of different vendors' column names works is described in *One review process for every system*.)

The API itself is deliberately small:

| Call | Purpose |
|---|---|
| `POST /api/ScanProcessing/scan?systemId=<id>` | Send one audit trail file (CSV, XML or JSON) for one system |
| `GET /api/ScanProcessing/scan/<jobId>` | Ask what happened to a file you sent |

That is the whole surface. It is an **ingestion** interface: it takes files in and reports on them. It does not return findings, list systems or change settings. Reading results back is the job of the web application, or of the read-only MCP server (see *MCP: connecting AI to live business data*).

## Who can integrate

Anything that can send an HTTPS request with a file attached:

- **The vendor's own software**, if it has a "run a script after export" hook, a webhook or an extensible reporting module.
- **A scheduled script** next to the system: PowerShell with Task Scheduler on Windows, a shell script with cron on Linux, Python anywhere.
- **A workflow tool** such as n8n, Power Automate or Node-RED, using a plain HTTP request step.
- **An in-house application**, calling the endpoint from its own code in any language.
- **The bundled Console client** (`AuditTrailReview.Console`), a ready-made command line tool that uploads a file and waits for the result, for cases where you do not want to write anything at all.

You do not need an SDK, a certified connector or a change to GxPAuditTrailReview. If the source system can produce the export, the API can receive it.

## How a delivery works

The important design decision is that **the API never processes a file itself**. It checks the request, stores the file safely and answers immediately. A separate Worker Service does the heavy work.

1. **Your system sends the file.** The request carries an API key and the file, and says which system it belongs to.
2. **The API validates and stores it.** It rejects, at once and with a readable message, a missing or empty file, an unsupported file type, a file that is too large, or a system that does not exist.
3. **The API answers `202 Accepted`** with a `jobId`. The file is now safely queued in the database, so even a restart of the API cannot lose it.
4. **The Worker Service picks the job up** and processes it, one job at a time, in order.
5. **Your system (optionally) asks for the outcome.** `GET .../scan/<jobId>` returns `Queued`, `Processing`, `Completed` (with the `scanId` of the finished scan) or `Failed` (with the reason).

Two consequences are worth planning for:

- **A Worker Service must run wherever the API runs.** Without one, files are accepted and then wait in the queue. (The standard Docker Compose setup includes both.)
- **A large file delays the ones behind it.** Jobs are processed sequentially, so a queued job is waiting, not stuck. If a failure is temporary, the Worker retries a job up to three times before it is marked `Failed`.

## Integration patterns

### 1. Scheduled export and push

The most common pattern. A scheduled task on or near the source system exports the audit trail since the last run, saves it as CSV, and posts it to the API.

- Nightly or weekly, matching your review frequency.
- One file per system per run, so each scan has a clear scope.
- The script records the `jobId` and checks the result later, or the next morning.

This turns a monthly chore into something that happens on its own, and the reviewer opens the application to find the scan already there.

### 2. Event-driven push from the source system

If the source system can run something when an export completes (a post-export script, a webhook, a "report finished" event), send the file at that moment. The scan then exists minutes after the export, and a person can be notified when it finishes with findings.

### 3. Workflow tool as the glue

A tool such as **n8n** can sit between a system that cannot be modified and GxPAuditTrailReview: fetch or receive the export (from a mailbox, a file share, a system's own REST API), send it to the Integration Hub API with an HTTP request node, wait, check the job status and notify the QA team of the result. Combined with the MCP server, the same workflow can then fetch the findings and have an AI step draft a summary. Ingestion is the write path; MCP is the read path; the workflow connects them.

### 4. One-off and migration loads

For a backlog (a year of exports from a system you have just onboarded) a short loop over a folder of files is faster than uploading them by hand and leaves a record of exactly what was sent.

### 5. API or FTP?

| Question | API | FTP drop folder |
|---|---|---|
| Can the source system make an outbound HTTPS call? | Required | Not needed |
| Do you want immediate, per-file confirmation? | Yes: `202` and a status endpoint | No: the file is picked up on the next poll |
| Are there very large exports (hundreds of MB)? | Possible, with limits (see below) | Better suited |
| Who initiates? | The source system | The application polls |
| Network exposure | The API must be reachable by the sender | The FTP server must be reachable by both |

They are not exclusive: different systems can use different front doors, and both feed the same review.

## What you need before you start

1. **The system exists in GxPAuditTrailReview.** Every scan belongs to a system (your LIMS, your SCADA, and so on). Create it in the web application first. Its numeric ID appears in the address of the system's pages. If you send `systemId=0`, or leave it out, the scan is stored as *unassigned*; that works but defeats cross-system comparison.
2. **An API key.** An administrator generates one in the web application under *Admin Panel, Settings, API*. The key is shown **once**, so it must be copied into the caller's secret store immediately. Keys are stored encrypted and can be revoked from the same screen, with immediate effect and no restart.
3. **An export the application can read.** CSV, XML or JSON, with enough columns for the checks to mean something: at least who, when and what, ideally old value, new value and reason. Use the *Preview* function with a sample before connecting automation, so you know the column mapping is right.
4. **A route to the API.** The API is a separate service (port 8081 in the standard Docker Compose setup). Put it behind HTTPS and, ideally, restrict it to the addresses of the known senders.

## Security and control

The API is designed so that a connected system can *deliver* data and nothing more.

- **Authenticated.** Every request needs a valid key in the `X-Api-Key` header. Missing, empty, unknown and revoked keys are all refused.
- **One key per caller.** Issue a separate key for each integrating system. If one is compromised or retired, revoke that one and nothing else breaks. This is also how you keep the access list honest during a periodic access review.
- **Separate from MCP.** The upload keys and the MCP keys are different pools: a key for one never opens the other. A system that only needs to deliver files cannot read review data.
- **Rate limited.** By default each key may make 60 requests per minute. Beyond that the API answers `429 Too Many Requests` with a `Retry-After` header. A caller without a valid key is limited by IP address, which also slows down key guessing.
- **Validated at the door.** Wrong file type, empty file, oversized file and unknown system are rejected immediately, rather than failing silently later.
- **Write-only in effect.** The API cannot read scans, modify rules or change settings. It can only add a scan to the queue.
- **No built-in browsable documentation in production.** The interactive API reference is available only in development environments, by design. The contract is the two calls above and the developer article.

What the API does **not** do is also worth knowing:

- A key identifies a *caller*, not an individual, and any holder of a valid key can send files for any system. Treat keys as secrets with an owner.
- The endpoint does not check whether you already sent the same file. If your sender retries after a timeout, keep track of what has been delivered, or you will get two scans.

## Using it in a regulated environment

- **Describe the interface in your validation documentation.** The intended use is simple to state: automated delivery of audit trail exports to the review system. Record which systems are connected, which key belongs to which, and who owns it.
- **Control the export, not just the delivery.** The review is only as good as what was exported. Document how each source system's export is produced (filters, date range, columns) and put changes to it under change control. A changed export format is a changed input to the review.
- **Test the whole chain with a known file.** Send a sample with known findings and confirm the scan and findings appear as expected. Repeat after upgrades of either side.
- **Monitor the delivery.** A silent failure (a revoked key, a stopped Worker, an expired certificate) means audit trails stop arriving without anyone noticing. Check job status in your sender, alert on `Failed`, and alert when a system has produced no scan for longer than its review period.
- **Keep the human step.** Automated ingestion means the data arrives on time. It does not mean the review has happened. The findings are still assessed, and the conclusion signed off, by a person.

## Frequently asked questions

**What is the GxPAuditTrailReview Integration Hub API?**
An API-key-protected HTTP endpoint that accepts audit trail files (CSV, XML, JSON) from other systems, queues them, and has them reviewed with the same checks as a manual upload.

**Which systems can integrate with it?**
Any system, script or workflow tool that can send an HTTPS request with a file. There is no vendor-specific connector; the common audit trail model and an administrator-maintained column vocabulary handle the differences between systems.

**Does the API return findings?**
No. It returns the outcome of the upload (status, the scan ID, or an error message). Findings are read in the web application, or through the read-only MCP server.

**Is the processing immediate?**
The file is accepted immediately. Processing happens in the Worker Service, in order, one file at a time, so the wait depends on the queue and the file size.

**What if the same file is sent twice?**
It creates two scans. The sender should track what it has delivered.

**Can one key be shared by several systems?**
It can, but should not be. One key per caller keeps revocation and attribution simple.

**API or FTP?**
Use the API when the source can call out and you want per-file confirmation. Use FTP when the source can only drop a file in a folder, or for very large exports.

## Summary

The Integration Hub API turns audit trail delivery from a manual task into a dependable, automatable step: a small authenticated endpoint, immediate validation, safe queuing, and a status call to confirm the result. It adds no vendor-specific connectors and no new place for data to leak, and it keeps the part that matters in a GxP setting, a person reviewing the findings, exactly where it was. To build the integration, continue with *Integration Hub API for developers: upload, poll and handle errors*.
