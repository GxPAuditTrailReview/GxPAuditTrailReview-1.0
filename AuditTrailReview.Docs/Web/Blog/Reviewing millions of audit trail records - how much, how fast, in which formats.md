# Reviewing millions of audit trail records: how much, how fast, in which formats

Every regulated company agrees that audit trails should be reviewed. Fewer can say, honestly, how much of the audit trail they actually reviewed last year.

The reason is simple arithmetic. A busy LIMS, MES or SCADA system can write hundreds of thousands of audit trail entries a month. A reviewer with a spreadsheet and a good intention can read perhaps a few hundred rows an hour before attention drops. So the review becomes a sample: "we looked at the last two weeks", "we filtered on deletions", "we checked the batches that were released". It is better than nothing, but an inspector's natural next question is: *and the rest?*

This article is about what changes when software does the first pass on **every record**, how big a file GxPAuditTrailReview can take, how long it takes, and what formats it reads.

## The short version

| Question | Answer |
|---|---|
| How many records can be analysed in one file? | Up to about **5 million records (~714 MB)** per upload, tested. The upload ceiling is 750 MB. |
| How fast? | **50,000 records in about 10 seconds. One million in about 4.5 minutes. Five million in about 21 minutes.** |
| Which formats? | **CSV, XML and JSON.** Comma or semicolon CSV is detected automatically. |
| Which systems? | Anything that can export a table: LIMS, MES, SCADA, QMS, document systems, in-house tools. |
| How does the file arrive? | Manual upload, an FTP/FTPS drop folder, or the HTTP API for scripted delivery. |
| Does it check every record? | Yes. 19 review checks run on every row, not on a sample. |

## What "fast" looks like in practice

We measure the whole job: reading the file, understanding its columns, running all 19 checks on every record and saving the results so they can be reviewed. These are the benchmark figures from our test series, run on an ordinary developer laptop (not a server):

| File size | Records | Time to a finished scan |
|---|---|---|
| 6 KB | 37 | about 1 second |
| 7 MB | 50,000 | about 10 seconds |
| 14 MB | 100,000 | about 30 seconds |
| 42 MB | 300,000 | about 1 minute |
| 70 MB | 500,000 | about 1 min 30 s |
| 150 MB | 1 million | about 4 min 30 s |
| 714 MB | 5 million | about 21 minutes |

Put that next to the manual alternative. Five million records at, say, 300 rows an hour per reviewer is more than 16,000 hours of reading. The software does the same pass, on every row, in the time of a coffee break and a long meeting.

And the time that matters afterwards, opening the result, does not grow with the size of the scan. Opening a scan with 50,000 records takes about a second. Opening one with 5 million takes about 22 seconds. The reviewer works through pages of results and findings, not through a wall of rows, so a huge scan is as pleasant to work in as a small one.

Two honest notes. These are laptop figures from our own test files, and your numbers will depend on your hardware, your database and how wide your records are. And very large files are memory-hungry: for multi-million-record files we recommend a machine with plenty of RAM (32 GB for the 5-million-record case) and the database on a separate server. The installation manual has the sizing guidance.

## Big files do not block anyone

Speed is one thing; not being held up is another. GxPAuditTrailReview sorts uploads by size:

- **Small files (up to about 10 MB, tens of thousands of records)** are scanned while you wait. You upload, and a few seconds later you are on the finished scan.
- **Medium files (10 to 50 MB)** are scanned in the background by the web application. You carry on working.
- **Large files (50 to 750 MB)** are stored safely and picked up by a dedicated background service, one file at a time. If the service restarts in the middle of a job, the job goes back in the queue and finishes; it is not lost.

A bell icon tells you when your scan is done. Nobody has to sit in front of a progress bar, and an overnight export from a big system can simply be waiting for the reviewer in the morning.

## Formats: no special export required

You do not need a vendor connector or a custom export. The application reads three plain formats:

- **CSV** (comma or semicolon, detected automatically)
- **XML**
- **JSON**

Column names differ from system to system ("Operator", "Performed By", "UserName"), so the application maps each file into one common audit trail record. Common terminology is recognised out of the box, and an administrator can teach it a new column name in a minute, with no release and no vendor involved. Timestamps are read in ISO, regional and legacy formats. The details are in our article on [audit trail mapping across systems](One%20review%20process%20for%20every%20system%20-%20audit%20trail%20mapping.md).

## Why this works so well

Plenty of tools can load a big CSV. What makes GxPAuditTrailReview suited to this job is that it was designed around the review, not around the file.

**One review process for every system.** After the translation step, every record from every system is judged by the same 19 checks, grouped into data integrity, action consistency, temporal checks, user validation and anomaly detection. Is the record chain continuous? Is a duplicate hiding in the data? Does a change have an old value, a new value and a reason? Did someone approve their own change? Did it happen at 3 a.m. on a Sunday, or ten edits in one second? Your QA lead compares systems on equal terms.

**It turns millions of rows into a short list.** Reviewers do not read records; they read **findings**. The *Potential Findings* view contains only the records that need a human decision. For findings that share the same cause, a bulk review lets the reviewer record one justified decision against many findings at once, and every changed finding still gets its own entry in the application's audit trail.

**Rules you control.** Working hours, weekends, the time zone of the plant, minimum username length, the threshold for a "mass change": these are settings an administrator owns, applied to every scan, and changes to them are themselves audited.

**Review is a controlled record, not a spreadsheet.** Each scan has reviewers, a decision for every finding, and an electronic sign-off that stores who signed, in which role and when. A scan can be closed, signed and reopened, with the history kept. When the inspector asks for evidence, you open the scan and export the whole thing to Excel.

**Built for the way data really arrives.** Manual upload for the ad hoc case. An FTP drop folder for the system that exports every night. An API with API-key security for scripted and scheduled delivery. All three go through the same processing, so a system that exports to a folder gets reviewed without anyone touching a file.

**Optional AI second opinion.** For manual uploads, an AI analysis can run in the background after the rule-based scan is safely saved. It never delays or endangers the scan, and you can switch it off. The rules give you the repeatable, explainable result; the AI is a bonus view.

**A tested, documented product.** The performance figures in this article come from a documented test case series, part of a validation package with requirements, test cases and traceability. You still validate the system for your intended use, as with any GxP software, but you are not starting from a blank page.

## What it means for the business

- **From sample to full coverage.** "We reviewed all records in the period" is a stronger sentence in an inspection than "we reviewed a sample", and now it is achievable.
- **Reviewer time goes to judgement.** Hours of scrolling become minutes of deciding on findings that were already isolated.
- **Predictable cadence.** When a million-record review takes minutes of machine time, monthly or even weekly review becomes realistic instead of an annual scramble.
- **Lower cost of adding a system.** Onboarding a new system is an afternoon of mapping, not a project with a connector.
- **Consistency across sites and vendors.** One standard of review, regardless of who built the system.

## Where it does not help

If a system keeps no usable audit trail, or its export omits who, when or what, no tool can invent that data. A system whose audit trail is incomplete at source is a finding about the system. And a finding raised by a rule is a prompt for a human to look, not a verdict: the judgement stays with your people, which is where regulators expect it to be.

## Try it with your own data

The application ships with sample files (CSV, XML and JSON, 37 records each, built so that every one of the 19 checks fires at least once), so you can see a full scan and the review workflow in minutes. Then take one real export from your busiest system, upload it, and look at the clock. The question to ask is not "can it handle our volume?" but "what could we finally review, now that volume is no longer the obstacle?"
