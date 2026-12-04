# GxPAuditTrailReview v1.0: production ready, and ready for the world

Today we are proud to announce **GxPAuditTrailReview v1.0**, the first production-ready release of our application for periodic audit trail review in regulated (GxP) environments.

Version 1.0 is more than a version number. It is the release we have been building towards through nine earlier versions: deployed and tested on **Microsoft Azure** and on a **self-hosted VPS**, documented, validated and ready to run your real audit trail reviews in production. It is also the first version we are taking to market **worldwide**, as, to our knowledge, the first solution that automates audit trail review end to end, combining **algorithmic review rules** with **AI analysis** of audit trail entries.

---

## The problem every regulated company knows

Regulators expect audit trails of GxP systems to be reviewed regularly. In practice, a busy LIMS, MES or SCADA system can write hundreds of thousands of audit trail entries a month, and a reviewer with a spreadsheet can read a few hundred rows an hour. So the review becomes a sample, and the inspector's natural follow-up question is always the same: *and the rest?*

GxPAuditTrailReview answers that question. It reads the audit trail export, checks **every single record**, and gives the reviewer a short list of findings that actually need a human decision.

---

## To our knowledge, the first automated audit trail review, now production ready

Audit trail review has traditionally been manual work. With v1.0, GxPAuditTrailReview brings full automation to it, using two complementary approaches:

**1. Algorithmic rules: repeatable and explainable.**
19 review rules run on every record, grouped into data integrity, action consistency, temporal checks, user validation and anomaly detection. Is the record chain continuous? Is a change missing its old value, new value or reason? Did someone approve their own change? Did it happen at 3 a.m. on a Sunday, or were there ten edits in one second? The same rules apply to every system, so your QA team compares systems on equal terms, and every finding can be traced back to the rule that raised it.

**2. AI analysis: a second opinion on the entries.**
On top of the rules, AI can analyse the audit trail entries and highlight patterns that a fixed rule would not describe. The AI runs in the background after the rule-based scan is safely saved, so it never delays or endangers a review, and administrators decide whether to switch it on.

Rules give you the defensible, repeatable result an inspector expects. AI gives your reviewers a broader view. Together, they turn a manual, sampled task into a complete, automated and documented process.

---

## Built for scale: up to 5 million records per file

Volume is no longer the obstacle. GxPAuditTrailReview analyses files of up to **about 5 million records (~714 MB)** in a single upload, running all 19 rules on every row:

| Records | Time to a finished scan |
|---|---|
| 50,000 | about 10 seconds |
| 1 million | about 4.5 minutes |
| 5 million | about 21 minutes |

*Benchmark figures from our documented test series, measured on a standard developer laptop. Your figures depend on your hardware and database.*

Five million records read by hand would take a reviewer more than 16,000 hours. GxPAuditTrailReview does the first pass in the time of a long meeting, and opening a finished scan stays fast whatever its size. Large files are processed in the background by a dedicated Worker Service, so nobody waits in front of a progress bar, and an overnight export can simply be ready for the reviewer in the morning.

---

## Tested where you will run it: Azure and VPS

Production readiness means proving the application in real environments, not only on a developer machine. For v1.0 we deployed and tested GxPAuditTrailReview on both of the hosting models our customers choose:

- **Managed cloud on Microsoft Azure**, where Microsoft looks after servers, backups, patching and availability.
- **Your own server (VPS)**, with an automated deployment pipeline that sets up or updates a complete environment from SSH access alone: it installs Docker if needed, generates the secrets once and protects an existing database from being overwritten.

The application supports both **SQL Server** and **PostgreSQL**, and it is also published as ready-made images on Docker Hub, so evaluating it on your own computer takes minutes. Whichever option you pick, the application and your data stay the same, so you can start in one place and move later.

---

## What's new in v1.0

Version 1.0 completes the review workflow with the features regulated teams asked for most:

- **Several reviewers per scan.** Assign additional reviewers to any scan; every change is written to the audit trail, and the Dashboard shows each user their own **scans to review / approval**.
- **Risk class and GxP impact per system.** Record your own risk assessment (High / Medium / Low, Direct / Indirect / None) on every system. It is shown across the application and captured on every review signature.
- **Review period and review conclusion.** Each scan gets a review period end date, and closing a review now requires a written **review conclusion**, signed with the reviewer's password.
- **Overdue reviews at a glance.** A Dashboard card and a one-click filter show every open review that has passed its deadline.
- **Review report.** Once a review is approved, generate a protected, print-ready Excel report with the scan data, findings, signatures, AI analysis and the scan's own audit trail. It is the evidence package for your inspector.
- **Your own column names.** Administrators can teach the application new column names (for example `Modifier` or `Zeitpunkt`) without a release or a vendor, so onboarding a new system takes an afternoon.
- **Error codes and a System log.** Every warning and error carries a stable `ATR-nnnn` code that is easy to quote in a support request or link to a deviation or CAPA, and administrators can browse technical logs directly in the application.
- **Dark mode**, a more compact Dashboard, a Scan ID column with search, a simpler FTP setup with **Test connection**, and safer defaults for new installations.
- **Quality fixes** that remove false positives in the record-chain and value-change rules, so reviewers spend their time on real findings.

The full list is in the v1.0 release notes.

---

## Why it matters for your business

- **From sample to full coverage.** "We reviewed every record in the period" is a far stronger statement in an inspection than "we reviewed a sample".
- **Reviewer time goes to judgement.** Hours of scrolling become minutes of deciding on findings that are already isolated.
- **A predictable review cadence.** When a million-record review takes minutes of machine time, monthly or even weekly review becomes realistic.
- **One standard across sites and vendors.** Every system, whoever built it, is reviewed against the same rules.
- **Inspection-ready evidence.** Findings, decisions, electronic signatures, review conclusions and reports are kept together as a controlled record.
- **A validated starting point.** v1.0 ships with a validation package of requirements, test cases and traceability. You still validate it for your intended use, but you don't start from a blank page.

---

## Ready for production, ready for you

GxPAuditTrailReview v1.0 is stable, tested on Azure and on VPS, and ready for production deployment. It brings automated, rule-based and AI-assisted audit trail review to regulated companies around the world, at a scale of millions of records per file.

Take one real export from your busiest system, upload it, and watch the clock. The question is no longer *can we review all of it?* It is *what will we do with the time we get back?*

**Contact us** to arrange a demo, discuss hosting on Azure or your own server, or plan your move to v1.0.
