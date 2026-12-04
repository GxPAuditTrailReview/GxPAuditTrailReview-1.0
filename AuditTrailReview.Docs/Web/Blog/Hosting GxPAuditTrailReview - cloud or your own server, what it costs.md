# Where to run GxPAuditTrailReview: managed cloud or your own server, and what each costs

**GxPAuditTrailReview** is an application for periodic audit trail review in regulated (GxP) environments. It reads audit trail exports from LIMS, MES, SCADA, QMS and other systems, runs review checks on every record, and keeps the scans, findings and original files as evidence.

One of the first questions customers ask is: **where should we run it?** This article answers that from a business point of view: what each option costs per month, what you get for the money, and what your own team has to take on. No technical background is needed.

*All prices are list-price estimates in USD per month for EU regions, November 2026. They are a guide for planning, not a quote.*

---

## The two options

**Option 1: Managed cloud (Microsoft Azure).**
The application runs on Azure's managed services. Microsoft looks after the servers, the database, backups, security updates and keeping it online. Your team uses the application and manages its settings, not the infrastructure.

**Option 2: Your own server.**
The application runs on a server you rent, for example a dedicated server from a European provider such as Hetzner, or a virtual private server (VPS). It's packaged so it can be installed with a few commands. The rent is low, but your IT team or IT partner looks after the server: updates, backups, monitoring and fixing it when something goes wrong.

Both options run the same application with the same features. The difference is **who does the operational work, and who carries the risk**.

---

## What drives the cost: how much data you keep

For GxP evidence, GxPAuditTrailReview keeps every uploaded audit trail file for good, together with the review results. The amount of data you keep is therefore what drives the hosting cost, far more than the number of users.

We used three typical customer profiles:

| Profile | Audit trail exports uploaded per month | Stored data after 1 year | Stored data after 3 years |
|---|---|---|---|
| **Small** (1 site, a few systems) | 5 GB | 180 GB | 540 GB |
| **Medium** (several sites or systems) | 25 GB | 900 GB | 2.7 TB |
| **Large** (many sites, big exports) | 100 GB | 3.6 TB | 10.8 TB |

The stored data is roughly three times the uploaded volume, because the original file is kept along with the processed records and review results. If you know your own monthly export volume, find the closest profile.

---

## Cost comparison 1: the monthly bill

This is what each option costs in hosting fees alone.

| Monthly cost (USD) | Small, year 1 | Small, year 3 | Medium, year 1 | Medium, year 3 | Large, year 1 | Large, year 3 |
|---|---|---|---|---|---|---|
| Managed cloud (Azure) | 219 | 594 | 654 | 951 | 1,099 | 3,775 |
| Your own server | 92 | 94 | 95 | 301 | 305 | 728 |
| Difference | 127 | 500 | 558 | 649 | 794 | 3,047 |

On the bill alone, your own server is **2 to 7 times cheaper**. A rented server comes with a lot of storage included, while cloud database storage gets expensive as your data grows. That's why the gap widens over the years.

But this table leaves out the most important cost.

---

## Cost comparison 2: including your team's time

A server you run yourself needs regular care: installing security updates, checking that backups worked, testing that they can be restored, watching for problems and fixing them. In the cloud, most of this is done for you.

We assumed:

- **Managed cloud:** about **1 hour a month** of your IT team's time
- **Your own server:** about **6 hours a month**
- An internal or contractor cost of **$70 per hour**

| Monthly cost incl. staff time (USD) | Small, year 1 | Small, year 3 | Medium, year 1 | Medium, year 3 | Large, year 1 | Large, year 3 |
|---|---|---|---|---|---|---|
| Managed cloud (Azure) | 289 | 664 | 724 | 1,021 | 1,169 | 3,845 |
| Your own server | 512 | 514 | 515 | 721 | 725 | 1,148 |
| Cheaper option | **Cloud, by 223** | Own server, by 150 | Own server, by 208 | Own server, by 299 | Own server, by 444 | **Own server, by 2,697** |

Once staff time is counted, the picture changes:

- **Small customer, first year:** the managed cloud is cheaper. The staff time to run a server costs more than the entire cloud bill.
- **Most other cases:** your own server is still cheaper, but by about 30%, not several times over.
- **Large customer, over time:** your own server saves a lot, roughly $2,700 a month by year 3.

The 6-hour assumption matters a lot. If your IT team already runs servers like this, the extra effort may be smaller and your own server becomes cheaper sooner. If you'd have to hire outside help, it may be higher.

---

## What the lower price doesn't include

With your own server, your organisation takes on work and risk that a managed cloud covers:

| Area | Managed cloud | Your own server |
|---|---|---|
| **Staying online** | Built in. If something fails, the service recovers on its own | One server means a fault or reboot causes downtime until someone fixes it or restores it |
| **Backups** | Automatic, and you can restore to any point in time | Your team sets them up and must test restores regularly |
| **Security updates** | Done by the provider | Your team's job, every month |
| **Hardware failure** | Handled by the provider | The provider replaces parts within hours, then your team restores the application and data |
| **Uptime guarantee** | Contractual service level (SLA) | No guarantee for the application |
| **Growing data** | Storage grows as needed | When the disk fills up, you move to a bigger server |
| **GxP and audit evidence** | Microsoft provides compliance reports and GxP guidance you can reference | You write and follow your own procedures for backup, disaster recovery, patching and change control, and qualify the server yourself |

For a GxP system, the last row often decides it. Your auditors will ask how the system is backed up, recovered, patched and controlled. In the cloud, much of that evidence comes from the provider. On your own server, your organisation produces it, keeps it up to date and defends it in audits. That work goes beyond the 6 hours a month assumed above.

You can close the availability gap by renting a second server as a standby. That roughly doubles the server cost, though for medium and large customers it is still cheaper than the cloud.

---

## Ways to bring the cloud cost down

If you prefer the managed cloud, two options reduce the bill noticeably:

- **Use the PostgreSQL database option.** GxPAuditTrailReview supports both Microsoft SQL Server and PostgreSQL. On Azure, PostgreSQL avoids SQL Server licence costs. For a small customer it was the **cheapest option overall once staff time is counted**: about $268/month in year 1 and $452/month in year 3.
- **Use reserved capacity or existing licences.** Committing to one or three years, or reusing SQL Server licences you already own (Azure Hybrid Benefit), can cut database costs by 30–55%. These discounts are not included in the tables above.

---

## Our recommendation

| If you are... | We recommend |
|---|---|
| A **small** organisation, or just starting with GxPAuditTrailReview | **Managed cloud with PostgreSQL.** Lowest total cost, least work for your team, and the strongest audit evidence |
| A **medium** organisation **with** an IT team that already runs servers | **Your own server** saves about 30%. Make sure backup, restore and patching procedures are written and tested |
| A **medium** organisation **without** in-house server skills | **Managed cloud.** The saving won't cover the risk and outside support |
| A **large** organisation with a lot of audit trail data | **Your own server, ideally with a standby server.** The saving is large enough to pay for proper operations and qualification |
| Any organisation where **downtime or audit findings are costly** | **Managed cloud**, whatever the size |

Whichever option you pick, the application and your data stay the same, so you can start in one place and move later if your data volume or priorities change.

If you'd like an estimate based on your own export volumes and IT setup, contact us and we'll work it out with you.

---

*Prices are list-price estimates from November 2026 and are not quotes. Check the Azure Pricing Calculator and your server provider's current prices before deciding. Upload volumes per profile are illustrative.*
