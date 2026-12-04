# GxP Audit Trail Review MCP server: ask Claude and other AI assistants about your audit trail review data in plain language

**GxPAuditTrailReview** is an application for periodic audit trail review in regulated (GxP) environments. It reads audit trail exports from LIMS, MES, SCADA, QMS and other systems, runs 19 review checks on every record, and stores the scans and findings. It now includes an **MCP server** (Model Context Protocol) that lets AI assistants such as **Claude** query that data directly: live, read-only, authenticated and attributable.

This article explains what the GxPAuditTrailReview MCP server does, what it means for a QA, validation or data integrity team, how it fits with reporting, presentations and automation tools such as **n8n**, and why it is designed the way it is.

## The problem it solves

Audit trail review produces a lot of structured data: which systems were reviewed, which scans ran, what each scan found, which records triggered which rule, who changed what and when. Today a reviewer gets at that data through screens and reports. That works for the planned review. It works badly for the questions that come up around it:

- "Which systems had uploads this week, and which of them produced findings?"
- "Show me the findings of the last scan of the lab system that are still not reviewed."
- "Which user made the most deletions in this scan, and what did they delete?"
- "What changed in the application itself (settings, users, rules) between these two dates?"
- "Summarise the state of audit trail review for the management review."

Answering them usually means asking someone who knows where to click, or someone with SQL access. Then the result is copied into a spreadsheet, a report or a slide, and is out of date by the time it is read.

## What the MCP server is

MCP is an open standard that lets an AI assistant call tools exposed by a system in a uniform way. **GxPAuditTrailReview MCP** is the component (`AuditTrailReview.McpServer`) that publishes a set of read-only tools on top of the same database the web application uses. Connect an MCP-capable assistant to it, and the assistant can look things up itself, in the middle of a conversation, instead of you pasting data into the chat.

In short: **the assistant asks GxPAuditTrailReview, and GxPAuditTrailReview answers with current data.**

## What the assistant can do: the tools

| Tool | What it returns |
|---|---|
| `list_systems` | Every system configured in GxPAuditTrailReview (the LIMS, MES, SCADA, QMS and so on whose audit trails you review) |
| `list_scans` | The most recent scans, optionally for one system |
| `get_scan_summary` | The summary of one scan: what was scanned and how it came out |
| `get_scan_findings` | The findings of one scan, optionally filtered by review status |
| `query_scan_records` | Individual audit trail records of a scan, filterable by user, operation (for example Create, Update, Delete), object type, date range, and "only records that triggered a finding" |
| `query_app_audit_trail` | The audit trail of GxPAuditTrailReview itself: who did what in the application, filterable by user, object type, scan and date range |

The last one deserves a comment. A tool that reviews audit trails should have an audit trail of its own, and the assistant can query it the same way. So "who changed the rule configuration last month?" is a question you can ask in one sentence.

Every tool returns at most 200 rows per call (50 by default), which keeps the assistant from being flooded and keeps each answer reviewable.

## What you can do with it

### Explore review data conversationally

A reviewer connects Claude to the server and simply asks. The assistant works out which tools to call, in which order (list systems, find the latest scan, pull the findings, drill into the records behind one finding) and explains the result in plain language. No SQL, no report builder, no waiting.

Typical questions:

- "List the systems and the date of the latest scan for each."
- "For the last scan of the SCADA system, show findings by rule and which are not yet reviewed."
- "Show all Delete operations by user X in that scan, with old and new values."
- "Were there any records with timestamps out of sequence?"
- "Which administrator actions were performed in the application in the last 30 days?"

### Prepare review summaries and reports

Because the assistant reads the data live and can also write, it can draft the periodic review summary: scans performed, findings by rule and by system, open items, notable users or time windows. The figures come from GxPAuditTrailReview, not from memory. The reviewer reads, corrects and signs off; the formal review conclusion and approval remain in the validated process.

### Build management review material

The same conversation can produce a deck or a document: "Prepare five slides on audit trail review status per system this quarter, with open findings and trends." Next quarter you repeat the request instead of rebuilding the deck.

### Compare across systems

Since GxPAuditTrailReview translates every system's audit trail into one common record and applies the same checks to all of them, the assistant can compare like with like: "Which system produced the most findings per thousand records?" is meaningful here precisely because every system was reviewed the same way.

### Prepare for audits and inspections

"Show me the review history of this system in the last 12 months" or "who reviewed and who changed review settings, and when" are the kind of questions asked in preparation for an inspection. The assistant can gather the facts from the scan data and the application's own audit trail in minutes.

## Connecting automation: n8n and similar tools

The MCP server speaks standard MCP over HTTP, so it is not limited to chat. Workflow platforms such as **n8n** can act as MCP clients, which means an automated workflow can call the same tools and pass the results to an AI step or into the next action.

Examples of what that makes possible:

| Trigger | Workflow | Result |
|---|---|---|
| Every Monday morning | Call `list_scans`, then `get_scan_findings` for new scans, have an AI step summarise, email the QA team | Weekly audit trail review digest with no manual assembly |
| A new scan finishes with findings | Fetch the summary and findings, have an AI step classify urgency, notify the system owner in your chat tool | Faster triage, consistent first look |
| End of month | Collect findings per system, draft commentary, send to a QA lead for approval, file the approved version | Monthly report prepared automatically, approved by a person |
| Before a management review | Assistant gathers data through MCP and triggers a workflow that creates and files the slide deck | A draft deck is waiting when the meeting is scheduled |

Because the tools are read-only, these automations can read and summarise but cannot alter review data. Anything that sends or publishes can be put behind an approval step in the workflow, so a person decides.

## Why it is safe to point an AI at a GxP system

AI access to regulated data raises obvious questions. The MCP server's design answers the main ones.

**Read-only by construction.** The MCP server contains no code that writes to the database. A confused assistant, a bad prompt or a malicious instruction hidden in a data field cannot change, delete or re-review anything through it. The worst case is reading data the connection is allowed to read.

**Authenticated.** Every request needs an API key. Administrators generate and revoke keys in the web application (Admin Panel, Settings, MCP tab). Keys are stored encrypted, a revoked key stops working immediately, and the MCP keys are a separate pool from the keys used to upload files to the Integration Hub API: a key for one does not open the other.

**Attributable.** A key can be issued to a specific user, so each request is logged against a person, or against a named shared key. "Who asked the assistant what" is answerable.

**Rate-limited.** Requests are throttled per caller, which also slows down key guessing.

**Capped.** Results are limited per call, so a single request cannot dump a whole table.

**Separate from ingestion.** The MCP server is its own component and does not share a surface with the endpoint that receives audit trail files. Reading and writing are different risks and are deliberately kept apart.

**Your data stays in your system.** The validated system of record, its audit trail and its access control are unchanged. The assistant sees only what the tools return, and what it returns is a convenience layer: it informs people, it does not replace the review record, the reviewer's decision or the signature.

## Using it in a regulated environment: practical points

- **Treat AI output as a draft.** MCP makes the inputs current and traceable; a person still reviews and owns anything that goes into a controlled document.
- **Check your data policy with the AI provider.** Tool results become part of the conversation. Make sure the data categories you expose (for example user names in audit trails) are acceptable under your agreement and your own policy.
- **Use a restricted database login.** Run the MCP server with a read-only database account as a second line of defence, so the read-only guarantee does not rest on code alone.
- **Use a proper certificate in production.** Some MCP clients refuse development certificates. Use a properly issued TLS certificate for any real deployment.
- **Document and validate your use.** Record the intended use (data exploration and drafting, not decisions) in your validation or risk documentation, and keep the human review step explicit.

## How to connect Claude to GxPAuditTrailReview

1. **Run the MCP server.** It is part of the solution and the Docker Compose setup, so it is deployed with the rest of GxPAuditTrailReview on the same database. Its endpoint is `/mcp`.
2. **Generate a key.** In the web application go to Admin Panel, Settings, MCP tab, create a key (optionally assigned to a user) and copy it.
3. **Register the server in your assistant.** For Claude Code, for example:

```bash
claude mcp add --transport http gxp-audit-trail https://your-server/mcp --header "X-Api-Key: <your-key>"
```

   The key can also be sent as `Authorization: Bearer <key>`. Other MCP-capable clients and workflow tools take the same URL and header.
4. **Ask a question.** Start with "List the systems and the latest scan for each", then drill down.

A note if you test it from a browser: opening the URL returns "405 Method Not Allowed". That is expected; MCP uses HTTP POST and is not meant to be browsed. Use an MCP client, or the MCP Inspector tool, to explore it.

## Frequently asked questions

**What is the GxPAuditTrailReview MCP server?**
A read-only component that exposes audit trail review data (systems, scans, findings, records and the application's own audit trail) to AI assistants through the Model Context Protocol.

**Can Claude read my audit trail review data with it?**
Yes. Claude, and any other MCP-capable assistant or workflow tool, can call its tools once it has a valid API key.

**Can the AI change or delete data through MCP?**
No. The MCP server has no write path to the database.

**Does it replace the audit trail review?**
No. GxPAuditTrailReview still performs the checks and stores the results; the MCP server only makes those results easy to explore and summarise. The review decision stays with a person.

**Can I use it with n8n or other automation tools?**
Yes, anything that can act as an MCP client over HTTP can use the tools, for example to build scheduled digests, triage flows and report generation, ideally with a human approval step before anything is sent or filed.

**Which systems does it cover?**
Every system you review in GxPAuditTrailReview. Because all audit trails are mapped to one common record, the same tools work for LIMS, MES, SCADA, QMS, document systems and others.

**How is access controlled?**
Per-key authentication managed by administrators, optional per-user keys for attribution, immediate revocation, rate limiting and capped result sizes.

## Summary

The GxPAuditTrailReview MCP server turns the review data you already collect into something you can talk to. It shortens the path from a question to a current, traceable answer, makes it practical to draft review summaries and management material from real numbers, and opens the way to scheduled, reviewable automation with tools such as n8n. It does this while staying read-only, authenticated and attributable, which is what a GxP environment needs before it lets any AI near its data.
