# User Manual: GxPAuditTrailReview v1.0

## Who this manual is for
This manual explains how to use GxPAuditTrailReview day to day: signing in, managing systems, uploading and reviewing audit trail scans, signing off, and using the administration and configuration screens. It's written for everyone who uses the application, including reviewers, system owners, and administrators, not just developers.

### What's new in version 1.0
- **More than one reviewer per scan**, and a Dashboard tab **My scans to review / approval** (§4).
- **Review period end** for every new scan, and an **Overdue reviews** box on the Dashboard with a matching filter on the Scans list (§1, §5, §6).
- A required **Review conclusion** when you close and approve a review; the button is now called **Close review & approve** (§5).
- A printable **Review report** for closed reviews (§6).
- **Risk class** and **GxP impact** per system, recorded on every signature (§2).
- **Upload Header Mapping**: administrators can teach the application your own column names (§8).
- **Scan ID** column and search on the Scans list (§6), and **Export to Excel** on the Preview page (§3).
- **Light and dark mode** (§1).
- A simpler **FTP** tab with **Test connection**; FTP is plain FTP only in this version (§9).
- On a new installation, AI analysis starts **off**, you are signed out after 15 minutes without activity, and the default review period is 7 days (§9).
- **System log** for administrators: look up the warnings and errors behind an error page by its Reference (§13).

---

## 1. Getting Started

### Signing in
Open the application URL in your browser and sign in with the email and password your administrator gave you. If you're setting up the application for the first time, use the account configured as the `SeedAccount` during installation; it's created automatically with the **Admin** role the first time the app starts.

After signing in you land on the **Dashboard**, which shows:
- Four boxes, each showing its label and number on one line: **Total scans**, **Systems**, **Overdue reviews** (open scans whose Review period end has passed) and **Scans to review**. **Total scans** opens the Scans list and **Systems** opens the Systems list. Click the Overdue reviews box to open the Scans list filtered to those scans, most overdue first; the list keeps its search, paging and Excel export. On the Scans list, the **Show overdue scans** button next to Search switches the same filter on, and **Show all scans** switches it off.
- Two tabs of scans: **My latest 5 scans** (your 5 most recently created scans) and **My scans to review / approval** (every open scan you are a reviewer of, newest first, 5 per page with page links under the table; the total number of scans is shown on the tab).
- **Quick actions**, one compact row each: **Add new system**, **Scan audit trail** and **Preview file**. The full Scans list is in the top menu (**Scans**).

> **Tip:** most list pages (the Dashboard's latest-scans table, **Scans → All Scans**, a scan's **Scan Results** and **Potential Findings** tabs, and the **Logs** pages) let you sort by clicking a column header, filter with a free-text search box, and page through results instead of scrolling one long table.

### User roles
The application has three roles: **Admin**, **Super User**, and **User**.

| Role | Intended for |
|---|---|
| **Admin** | Full platform administration: everything in Admin Panel, plus everything Super User and User can do. |
| **Super User** | Configuring the rule engine and system types, plus everything User can do. |
| **User** | Day-to-day operational work: uploading files, reviewing findings, signing scans, managing systems. |

> **What each role can reach today:** **Admin Panel is Admin-only, full stop** -- user and role administration and Application settings (General, Security, Email, AI Analysis, API, MCP, FTP and the settings Audit trail tabs) and the System log are reachable by Admin alone; Super User cannot open any of them, from the menu or by URL. **Config Panel's remaining two pages -- Rule-based review engine and System type --** require Admin or Super User, and so do the two **Logs** pages (User login log and Audit trail log); a plain User sees no Logs menu and is sent to the Access denied page if they open a log URL. Most day-to-day work (uploading files, reviewing findings, closing/signing a scan, and creating/editing systems) is deliberately open to any signed-in user, whichever of the three roles they hold -- Super User has no extra review/sign privilege over User there. **Reopening or deleting a scan, and deleting a system, are the exceptions:** all three require Admin or Super User. If your organization needs stricter separation of duties for the remaining operational actions, enforce it through your own SOPs and account provisioning.

### Permissions matrix

The table below lists every action in the application and which roles can perform it, based on the actual access checks in the code (a page with no role restriction is reachable by any signed-in user, regardless of role).

| Action / page | Admin | Super User | User |
|---|:---:|:---:|:---:|
| Sign in; Dashboard; Help | Yes | Yes | Yes |
| View notifications | Yes | Yes | Yes |
| **Logs:** User login log; Audit trail log | Yes | Yes | No |
| **Systems:** create, edit, view (including risk class and GxP impact) | Yes | Yes | Yes |
| **Delete a system** | Yes | Yes | No |
| **Scans:** upload, preview, view | Yes | Yes | Yes |
| Review findings; assign a system to a scan | Yes | Yes | Yes |
| Add or remove reviewers of an open scan | Yes | Yes | Yes |
| Change the review period end of an open scan (with a reason) | Yes | Yes | Yes |
| Close review & approve a scan | Yes | Yes | Yes |
| Generate the review report of a closed scan | Yes | Yes | Yes |
| **Reopen a signed scan** | Yes | Yes | No |
| **Delete a scan** (only available before it's signed) | Yes | Yes | No |
| Download a scan's source file; export results to Excel | Yes | Yes | Yes |
| **Config Panel → Rule-based review engine** (toggle/configure the 19 rules) | Yes | Yes | No |
| **Config Panel → System type** (create, edit, delete, view) | Yes | Yes | No |
| **Admin Panel → Users** (create, edit, delete, view accounts; assign roles) | Yes | No | No |
| **Admin Panel → Roles** (create, edit, delete, view roles) | Yes | No | No |
| **Admin Panel → Application settings** -- General, Security, Email, AI Analysis (including turning AI-assisted review on or off), API, MCP and FTP tabs | Yes | No | No |
| **Admin Panel → System log** (technical warnings and errors, read-only) | Yes | No | No |

Note: a **User** account simply won't see the **Reopen review** button on a signed scan, or the delete (🗑) icon next to an unsigned scan or a system in the Systems list -- a direct attempt to call any of these is also rejected by the server. Nothing in the application currently restricts **Close review & approve** of a scan, or system creation/editing, to a specific role -- if your organization's SOPs call for stricter segregation of duties on those remaining actions, enforce it procedurally (account provisioning, review of the audit trail log) rather than relying on the application to block it. The **Admin panel** menu itself is visible to Admin only -- a Super User sees no Admin Panel menu at all, only the **Config panel** menu with its two remaining items.

### Getting help
The **Help** item in the main menu opens a page with three things:
- **Try it now**: sample audit trail files (CSV, XML and JSON, each with the same 37 example records) built so that every one of the 19 review rules fires at least once. Upload one through **Scans → Upload** to see a full scan and the review workflow without using real data.
- **User manual**: this manual, shown in the application.
- **Video tutorials**: training walkthroughs from both the user and technical point of view, hosted on the [GxPAuditTrailReview YouTube channel](https://www.youtube.com/@GXPAuditTrailReview).

### Light and dark mode
The application can be shown with a light or a dark background. To switch, click the **moon** icon at the right end of the top menu (it changes to a **sun** icon in dark mode; click it again to go back to light). The button is also on the sign-in page.

Until you choose, the application follows your operating system's light/dark setting. Once you click the button, your choice is remembered **in that browser only**: it is not saved on your user account, so another browser or computer starts from its own system setting again, and clearing your browser's site data resets it. The theme changes only how pages look; it has no effect on scans, findings or the audit trail.

---

## 2. Managing Systems

A **system** represents the source application whose audit trail you review (e.g. a LIMS, MES, or QMS instance).

### Create a system
1. Go to **Systems → Create** (or use **Add new system** under the Dashboard's Quick actions).
2. Enter a system ID/prefix and a system name.
3. Optionally choose a **system type** (see §7 for managing the type list; LIMS, MES, CDS, ERP, QMS, SCADA, DMS, and ELN are available by default).
4. Optionally set the system's **risk class** (High / Medium / Low) and **GxP impact** (Direct / Indirect / None) from your own risk assessment. Leave them empty if the system has not been assessed: it then shows as "Not assessed" and is never given a default class.
5. Save.

### View and edit a system
Open a system from the **Systems** list to see its details, its assigned type, its risk class and GxP impact, and every scan linked to it (most recent first). Use **Edit** to update its name, ID, type, risk class, or GxP impact, and **Delete** to remove it -- the delete icon requires an **Admin** or **Super User** account; a **User** account does not see it, and the server rejects the request even if it's called directly. Every create, edit, and delete of a system is written to the internal **Audit Trail Log** (see §11) so changes stay traceable.

### Start a scan from a system
From a system's details page, use the **Scan** action to open the upload page with that system already selected, so the resulting scan is linked to it automatically.

### Where the risk class is shown
The risk class appears as a colour badge (red High, amber Medium, green Low, grey Not assessed) in the Systems list, on both Dashboard scan tabs, and on the scan details page next to the GxP impact. When a review is closed or reopened, the values that applied at that moment are stored on the signature and shown in the **Reviewed & approved** tab and in the Excel export, so editing the system later does not change an earlier signature. In this version the risk class is for information only: it does not change which rules run, how often a system is reviewed, or who reviews.



---

## 3. Uploading and Scanning an Audit Trail File

### Supported file types
`.csv`, `.xml`, and `.json`. The file picker only offers these three extensions.

### Run a scan
1. Go to **Scans → Upload** (or start from a system, per §2).
2. Choose your file and submit.
3. The application reads the file, automatically detects the CSV delimiter (comma or semicolon) if applicable, and maps the columns into a common set of fields (timestamp, user, operation, old/new value, reason, etc.) using built-in header-name recognition that covers common vendor terminology. If your file uses column names the application does not know, an administrator can add them (see "Upload Header Mapping" in §8).
4. The 19 built-in review rules are evaluated against every row (see §8 for the full list and how to configure them).
5. Results are saved as a new scan. For a file up to about 10 MB this happens while you wait and you're taken to the scan's details page; for a larger file the scan runs in the background (see "Large files" below).
6. If AI analysis is switched on for your installation and an AI-service key is configured, the saved results are also sent for a supplementary AI review in the background (see §10). A missing or invalid key does **not** stop your scan from being created; the AI Analysis tab is simply empty.

### Large files
The maximum upload size is 750 MB. Up to about 10 MB the scan runs while you wait. Larger files are queued and scanned in the background so your browser is not tied up for minutes:
- **Roughly 10 MB to 50 MB:** the web application scans the file in the background. The file is held in memory only, so if the web application restarts while it's still running, that scan is marked **Failed** and you need to upload it again.
- **Above 50 MB (up to the 750 MB upload limit):** the file is stored and scanned by the Integration Hub **Worker Service**, one file at a time. If other large files are ahead of yours, yours waits its turn. If the Worker Service is not running, the scan stays queued; tell your administrator.

While this happens you can keep working. When a background scan finishes (or fails) a **bell icon** in the top menu shows a count; open it to see which file finished, then click it to open the new scan, or dismiss it ("Mark all read" clears the list). The bell refreshes about every 30 seconds. A failed scan shows the reason; ask your administrator if it is not obvious.

Times shown for scan results use the working-day time zone configured by your administrator (**Config panel → Rule-based review engine → Engine Settings**), not raw UTC.

### Preview a file without creating a scan
Use **Scans → Preview** to inspect a file's structure before committing to a full scan: it shows the file's rows and columns exactly as they were read, with the file's own column names. This is a lightweight check only; it does not run the rule engine, and nothing is saved to the database. **Export to Excel** (next to **Preview**, enabled once a file is chosen) downloads the file's rows mapped to the application's fields (date/time, user, old value, new value, reason), the same way a scan would map them, including Upload Header Mapping keywords, and flags user names that look like a person's name rather than a login. After a preview the file box is empty again, so choose the file again before exporting. If a column of your file is not recognized in a scan (for example every record shows an empty user), ask an administrator or Super User to add its name under "Upload Header Mapping" (§8).

---

## 4. Reviewing Scan Findings

Open any scan from the **Scans** list or the Dashboard to reach its details page. Near the top, the original file name is a download link back to the exact bytes the scan was created from, unless the scan predates this feature, in which case it's shown as plain text with "(original file not available)". A collapsible **Engine Settings** panel shows the working-hours/weekend and minimum-username-length thresholds that were actually in effect when this scan was processed, which can differ from today's configuration if an administrator has changed it since.

The **Reviewers** line shows who is expected to review the scan. The user assigned to the scan (the uploader, or whoever assigned its system from the Scans list) is a reviewer by default. Click **👥 Add reviewers** to open a pop-up where you can add more users or remove existing ones; each change is written to the audit trail, and reviewers can no longer be changed once the review is closed. A scan appears under **My scans to review / approval** on each reviewer's Dashboard until it is closed.

- The pop-up lists the current reviewers, each with a **Remove** button, and an **Add reviewer** list of every other user whose account is not locked out.
- Any signed-in user can add or remove reviewers; no role is needed.
- A scan with no reviewer shows "None assigned". This is normal for scans that arrived by FTP or the API (see §12).
- The reviewer list records who is expected to review. In this version it does not restrict who may review findings or close and approve the scan.

The details page itself has four tabs:

- **Scan results**: every record in the file, exactly as parsed, whether or not it triggered a rule.
- **⚠ Potential findings**: the same records, pre-filtered to just the ones needing your attention: anything carrying a persisted **Finding** from the rule engine, plus a small number of checks (for example rule D2's minimum-username-length check) that are instead re-evaluated live against the *current* Engine Settings, so an old scan still reflects today's threshold even though nothing was re-saved.
- **AI analysis**: see §10.
- **✅ Reviewed & approved**: the scan's sign/reopen history (see §5).

Both **Scan results** and **Potential findings** are independently searchable and paginated. Each flagged row's **Finding** is prefixed with the rule code that caught it (e.g. `[A1] Missing mandatory fields: Timestamp`); a live D2 check, if any, is shown underneath it. From either tab, for each flagged row:

1. Choose a review outcome:
   - **False Positive**: the rule fired but there's no real issue.
   - **Investigation Required**: needs follow-up before you're confident in the outcome.
   - **Deviation**: a genuine issue that should be tracked.
2. Add an optional comment explaining your decision.
3. Save. The system records your username and a timestamp automatically.

Findings without a review are shown as unreviewed until you act on them. Once the scan is closed and signed, the review controls disappear and both tabs become read-only.

### Reviewing findings in bulk

When a scan has many findings that call for the same decision (for example hundreds of `[E3]` findings caused by one service account), you can review them together. The **Potential findings** tab has two sub-tabs: **Potential findings** (the list of findings described above) and **Bulk review**, whose badge shows how many findings are still unreviewed. When many findings are unreviewed, the list also offers an **Open Bulk review** shortcut. The **Bulk review** sub-tab is not shown once the scan is closed and signed.

On the **Bulk review** sub-tab:

- **By rule** lists every rule that still has unreviewed findings in this scan, with how many there are and how many of them have that rule as the row's **only** finding. Click **Review all…** next to a rule.
- **By search** (next to **By rule** on a wide screen) lets you search the findings, for example by user ID, and shows how many match. It uses the same search as the Potential findings list, so you can click **Check the matches in the list**, then come back and click **Review all unreviewed…**.

In the pop-up:

1. Check the selection and the number of findings it covers. For a rule, **Only rows where this rule is the only finding** is ticked by default: a row that also has a finding from another rule is left out, so your decision on one rule doesn't quietly cover a different finding. Untick it to include those rows as well.
2. Choose the review outcome and enter a comment. The comment is **required** for a bulk review.
3. Tick the confirmation and click **Apply to N findings**.

A bulk review only changes findings that have **no review yet**; decisions already recorded are never overwritten. If the number of matching findings changes before you apply (for example because a colleague reviewed some of them), nothing is saved and you are asked to open the bulk review again. One bulk review can change at most 10,000 findings; narrow the selection with a search if there are more. Each changed finding gets its own entry in the scan's audit trail, with a reason naming the bulk selection, plus one summary entry for the whole action.

---

## 5. Closing and Signing a Scan

Once you're done reviewing, use **Close review & approve** on the scan's details page.

- The button is disabled while any finding on the scan still has no review outcome; review everything first.
- This is also enforced on the server, not just by the disabled button: a request to close a scan with unreviewed findings is rejected with an error, so there's no way around it from the interface.
- Clicking the button opens a signing pop-up. First write your **Review conclusion** (required, up to 4,000 characters): your overall conclusion of the review, for example the findings assessed, follow-up actions and whether the data is acceptable. It is stored with the scan, shown on the scan's details page and included in the Excel export. Your **Login** is already filled in with the account you are signed in with and can't be changed: you can only sign as yourself. Enter your **Password** and click **Approve and close**. Re-entering your password is what makes this an electronic signature.
- A close request without a conclusion is rejected on the server too. If the password is wrong, nothing is signed and the pop-up opens again with an error (the conclusion you typed is kept). Wrong passwords here count toward account lockout exactly like failed logins: after too many (5 by default) your account is deactivated, you are signed out, and an administrator has to reactivate it. Each attempt, failed or successful, appears in **Logs → User login**.
- Signing records who signed, their role(s), and when, on the **Reviewed & approved** tab, and marks the scan **Reviewed & Approved**.

### Review period end
Every scan has a **Review period end** shown on its details page and in the Excel export. For a new scan it defaults to the upload date plus the **Default review period (days)** an administrator sets under **Admin Panel → Settings → General** (7 days unless changed). Existing scans are not changed; scans created before this feature show "Not recorded". While the review is open, use **Change** next to it to enter a new end date and a **reason**; the old and new values and your reason are written to the scan's audit trail. A closed review's period cannot be changed: reopen it first.

### Reopening a scan
A signed scan can be reopened from its details page using **Reopen review** -- visible, and usable, only to an **Admin** or **Super User** account; a **User** account does not see the button, and the server rejects the request even if it's called directly. Reopening is itself a signature, so it opens the same signing pop-up as closing: your login is prefilled, you enter your password and click **Sign and reopen**, and the same lockout rule applies to wrong passwords. This returns the scan to the active review state and adds a "Reopen review" entry to the **Reviewed & approved** tab, so the scan's full sign/reopen history stays visible. Use this only when there's a legitimate reason to revisit a closed scan; your organization's SOPs should still define when reopening is appropriate.

---

## 6. Working with the Scan List

**Scans** in the top menu shows every scan, newest first, with its **Scan ID**, system, date, file name and type, **Review period end** and sign-off status.

- The **Scan ID** column (for example "Scan #28095", the same label used on the scan details page and in the audit trail) opens the scan. The search box finds a scan by its ID: `28095`, `#28095` and `Scan #28095` all work.
- The red **Show overdue scans** button shows how many open scans are past their Review period end and switches the list to just those, most overdue first; **Show all scans** switches back. Your search is kept when you switch. The Dashboard's **Overdue reviews** box opens the same view.
- **Export to Excel** downloads the list as shown (all matching scans, not just the current page), with **Scan ID** as its first column.

### Assign or reassign a system
If a scan wasn't linked to a system at upload time (or was linked to the wrong one), use the **Assign system** action (available both from the scan list and from a scan's details page) to pick the correct system. Assigning a system from the scan list also records you as the scan's user (the same user shown for scans you upload yourself), replacing any user previously recorded on that scan, and adds you as a reviewer of the scan (§4). Reviewers already on the scan stay.

### Export results
From a scan's details page, use **Export to Excel** to download a workbook with these sheets:

- **Scan Results**: all rows, findings, and review decisions.
- **Potential Findings**: the flagged records.
- **AI Analysis**: insights and recommendations, if AI analysis ran for that scan.
- **Signatures**: every close and reopen, including the **Risk class at signing** and **GxP impact at signing**.
- **Audit Trail**: the scan's audit-trail entries.

The top of each of the first three sheets also shows the system's current risk class and GxP impact ("Not assessed" if not set), the review period end and the review conclusion.

### Review report
Once a review is closed and approved, use **Generate report** (the last button at the top of a scan's details page, also at the top of the **Reviewed & approved** tab) to download a printable summary of the review in one Excel sheet. The button is not shown while the review is open. Top to bottom the report shows:

- **Scan & system**: a clickable **Link to scan** (the same address as **Copy link**, so a reader can open the scan in the application), status, system, risk class, GxP impact, file, scan date, review period end and the review conclusion.
- **Summary**: the number of records scanned, potential findings, and potential findings by review decision (False positive, Investigation required, Deviation, Not reviewed yet).
- **Signatures**: every close and reopen with user, role, reason, date, and the risk class and GxP impact at signing.
- **Potential findings**, with their review decisions and comments.
- **AI analysis**, only if it ran for that scan.
- **Audit trail of this scan**.

The sheet prints on A4 landscape, one page wide, with page numbers in the footer. It is locked against editing. Excel sheet protection prevents accidental changes, but it is not tamper-proof: the signed record in the application is always the authoritative one. Each download is recorded in the scan's audit trail.

### Deleting a scan
A scan that hasn't been signed yet can be permanently deleted -- along with its scan results and any AI analysis -- using the delete (🗑) icon in the scan list or on a system's details page. Unlike reopening, this cannot be undone. It requires an **Admin** or **Super User** account; a **User** account does not see the icon, and the server rejects the request even if it's called directly. A signed/closed scan cannot be deleted at all, by any role -- reopen it first if it genuinely needs to go.

---

## 7. Managing System Types

**Config panel → System type** lets you create, edit, view, and delete the classification types available when creating or editing a system (LIMS, MES, CDS, ERP, QMS, SCADA, DMS, ELN by default). Add your own types here if your organization uses different classifications.

---

## 8. Configuring the Rule-Based Review Engine

**Config panel → Rule-based review engine** has two tabs:

### Rules
Enable or disable any of the 19 rules, grouped into 5 categories:

| Category | Covers |
|---|---|
| **A: Data Integrity** | Mandatory fields, record-chain continuity, duplicate records. |
| **B: Action Consistency** | Create/Update/Delete records having the right combination of old value, new value, and reason; the same person not both making and approving/reviewing a change. |
| **C: Temporal Checks** | Chronological order, no future-dated entries, changes outside normal working hours or on weekends. |
| **D: User Validation** | Minimum username length, usernames matching a known shared/generic/system account name or naming convention. |
| **E: Anomaly Detection** | Bursts of 10+ changes within one second; a value that keeps flipping back and forth between the same two states; a real value wiped out to blank or zero. |

Each rule also shows what backs it, in one of three states:

- A **grey badge** is a **binding regulatory clause** the rule directly enforces, from 21 CFR Part 11, Part 211
  (cGMP), Part 58 (GLP), Part 312 / Part 812 (GCP and investigational devices), or EudraLex Vol. 4 Annex 11.
  These are context-specific (211.x binds GMP finished pharmaceuticals, 58.130(e) nonclinical (GLP) studies,
  Annex 11 EU GMP computerised systems), so read each against the framework governing the system you are auditing.
- A **light badge under "Best practice"** means no binding clause requires the check, but internationally
  harmonized guidance expects it: PIC/S PI 041-1, WHO TRS 996 Annex 5, ICH E6(R3), or OECD GLP Advisory Document
  No. 17. A finding from one of these means "contrary to good practice", not "violates a regulation".
- **"Neither cited nor guidance-backed"** means no source of either kind was found. The rule is a local design
  choice: possibly sound internal policy, but it should not be presented to an auditor as an external requirement.

Changes take effect for scans processed **after** you save; scans already on file are not re-evaluated (though a handful of checks, like D2's username length, are re-applied live when you view an old scan; see §4).

### Engine Settings
Adjust the thresholds the rules use:
- Working-day time zone (blank means UTC). Working-hours checks evaluate against this zone, and scan results are displayed in it.
- Working-hours start/end time and whether weekends should be treated as normal working days.
- Minimum username length.
- Additional system-account name patterns to recognize (comma- or newline-separated), on top of the built-in list.
- The mass-change rule's thresholds: how many changes, within how many seconds, count as a mass change.
- **Upload Header Mapping**: extra column names for files whose columns the application does not recognize (see the next section).

### Upload Header Mapping (columns the application does not recognize)
When a file is uploaded, each column header is matched to one of the audit trail fields. The application knows many common names (for example `User ID`, `Operator`, `Timestamp`, `Action`, `Old Value`, `Reason for change`). If your system's export uses other names, the matching field stays empty and the rules that need it can flag every row (for example A1, "mandatory fields", when the user column is not recognized). Use **Upload Header Mapping**, the last card of **Config panel → Rule-based review engine → Engine Settings**, to teach the application your column names.

1. Find out which columns are not recognized: look at a scan whose user, date or other field is empty, or use **Export to Excel** on **Scans → Preview** (§3) and see which mapped columns stay empty. The Preview table itself shows the file's own column names, not the mapping.
2. Open **Config panel → Rule-based review engine → Engine Settings** and scroll to **Upload Header Mapping**. There is one box per field: date/time, user, operation, object type, field, object, old value, new value, reason, source and unique identifier. Next to each box the **built-in keywords** are listed (read-only), so you can see what is already covered before adding anything.
3. In the box for the right field, type your column name (or part of it). Use one keyword per line or separate them with commas. Example: `Modifier` in the **User** box, `Zeitpunkt` in the **Date / time** box.
4. Click **Save Settings**.
5. Upload the file again (or let the next file arrive). The columns are now recognized.

How matching works:
- A column is recognized when its header **contains** a keyword. The keyword `modifier` therefore also matches `Modifier Name` and `MODIFIER`. Upper and lower case do not matter.
- Your keywords are checked **before** the built-in ones, so a keyword you add always takes effect, even if the column name also contains a built-in word for another field (for example `Date Before` as an **Old value** keyword is not mistaken for a date).
- Each keyword must be 3 to 100 characters. Very short words (such as `id`) would match almost every column and are rejected: nothing is saved, and a red message at the top of the Engine Settings tab names the field and the keyword(s) to fix (for example `Unique identifier: "id"`). Correct them and save again; the boxes are reset to the saved values, so re-enter your other changes too.
- A keyword that is too general (for example `name`) can match columns you did not mean. If a field fills with the wrong column, make the keyword more specific.
- Duplicates and blank lines are ignored. Clearing a box removes your keywords for that field; the built-in ones always stay.
- It applies to every way of ingesting files (manual upload, FTP and API) and to files processed **after** you save. Scans already on file are not re-mapped; upload the file again if you need the new mapping.
- Every change is recorded in the **Audit Trail** tab of this page (Engine Settings sub-tab) and the keywords are included in the page's Excel export.

---

## 9. Application Settings

**Admin panel → Application settings** (Admin only) is one page with a tab per area. Each tab has its own **Save** button; saving takes effect straight away, with no restart, and every change is written to the audit trail (the page's own **Audit trail** tab shows them per area). Stored passwords and API keys are kept encrypted and are never shown again; a tab only says whether one is saved, and offers a box to remove it.

- **General**: the date/time display format and display time zone, and the **Default review period (days)** used for each new scan's Review period end (7 days unless an administrator changes it; see §5).
- **Security**: the password policy (minimum length, required character classes, minimum unique characters) and account lockout and sign-in rules (failed attempts before lockout, 5 by default; lockout duration; whether lockout applies to new users; whether an account must be confirmed to sign in). It also sets the **session timeout**: the idle timeout (minutes without activity before a user is signed out, 15 by default), the maximum session length (hours, 8 by default, after which a user must sign in again even while active) and how many minutes before the idle timeout a "You'll be signed out in …" warning appears (2 by default). The warning offers "Stay signed in"; otherwise the user is signed out automatically and taken to the Login page. There is no "Remember me" option, and a password change, role change or account deactivation ends the user's other open sessions within about a minute.
- **Email**: the outgoing SMTP server used for things like **Send Credentials** (§13): **SMTP username / Email** and password, host, port, SSL, and the sender address and **From name** (GxPAuditTrailReview on a new installation). **Test connection** checks the values on the form without saving them.
- **AI Analysis**: the on/off switch for AI-assisted review (off on a new installation; the tab shows an **ON** badge while it is switched on), the AI provider (OpenAI, or Azure OpenAI / Microsoft Foundry), model, API key and endpoint, and the call parameters: temperature, maximum output tokens, request timeout, the full-scan row threshold, the maximum number of findings sent per analysis, and the system message that sets the AI's persona. The full prompt template is shown read-only. **Test connection** checks the provider with the values on the form. See §10.
- **API**: generate and revoke the keys external systems and the command-line client use to send files to the Integration Hub API (§12). A new key is shown once, when it is generated.
- **MCP**: generate and revoke the separate keys used by an AI assistant connecting to the read-only MCP server, optionally recording which user a key is issued to.
- **FTP**: automatic pick-up of files from an FTP folder (§12), with an **ON** badge while it is switched on. The tab has the **Enabled** switch (off by default), **Host name** (for example `ftp.example.com` or `ftp.example.com:2121`; without a port, 21 is used), user name and password, the **System** the files belong to (optional when saving, but nothing is picked up until one is chosen), the **Remote folder** polled for new files (`/GxPAuditTrailReview` by default; it must already exist on the server; enter `/` for the FTP account's root folder) and the **Processed** and **Failed** subfolders files are moved to afterwards (blank = files are not moved). **Test connection** signs in with the values on the form and checks that the remote folder exists; when it fails, the message gives the port, encryption, user name and where the password came from. In this version the connection is always plain FTP (the SSL/TLS option is removed for now), so the user name, password and files travel unencrypted: ask IT to limit the FTP account to the upload folder and to use a private network or VPN.

---

## 10. AI-Assisted Analysis

After a scan is saved, however the file arrived (manual upload, FTP or API), the application automatically sends the rule-evaluation results to an AI service for a supplementary GxP/21 CFR Part 11-focused review, once the rule-based scan has already been saved. The result appears in the **AI Analysis** tab on the scan's details page (which updates itself automatically once the result is ready, with no need to refresh the page) and in the Excel export.

Things to know:
- This requires your administrator to have switched AI analysis on and configured an AI provider and API key (**Admin panel → Application settings → AI Analysis**, Admin only). On a new installation it is off. The AI step runs in the background after the core scan is already saved, so a missing key, an invalid key or an AI outage never stops a scan from being created; the AI Analysis tab just stays empty.
- The provider, model, call parameters, the on/off switch and the read-only prompt template are all on the **AI Analysis** tab of **Application settings** (§9).
- Treat AI output as a supplementary aid, not a substitute for your own review judgment.

---

## 11. Viewing Logs

**Logs** in the main menu (shown to Admin and Super User only; a plain User doesn't see it and can't open the pages) offers two views, both searchable, paginated, and exportable to Excel (the export always includes every matching entry, not just the current page):

- **User Login Log**: every sign-in and sign-out, with the user, IP address, browser/user agent, timestamp, and whether it succeeded.
- **Audit Trail Log**: the application's own internal change history, field-by-field (old value → new value) where the action has one. It covers: System and System type creates/edits/deletes; User and Role creates/edits/deletes; Rule enable/disable and Engine Settings changes; the AI analysis on/off toggle; Security, Email, FTP, General, and AI settings changes under Application Settings; and, per scan, finding reviews, reviewer changes, review period end changes, system reassignment, original-file downloads, and sign/reopen actions. Use the search box to filter by user, operation, object, field, value, or reason.

---

## 12. Automated Ingestion (Integration Hub)

Besides manual upload, files can reach the system two other ways, both landing in the same database you see in the web app:

- **FTP polling (Worker Service):** an external system drops a file onto a monitored FTP folder; a background service checks it periodically and processes any new file automatically.
- **API / console client:** external systems (or the bundled command-line tool) can submit a file directly to a secured HTTP endpoint. The endpoint accepts and stores the file straight away and answers with a job number; the Worker Service then scans it, and the caller checks the job's status (the command-line tool does this by itself and prints the scan number or the error). The Worker Service must be running for these scans to complete.

Both paths get the same AI analysis as a manual upload when it is switched on (§10). After the Worker Service has handled an FTP file it moves it into a `Processed` folder (or a `Failed` folder if it gave up after three attempts) on the FTP server, so the drop folder only shows files still waiting. Setting these up is an administrator/IT task. As a reviewer, you'll simply see these scans appear in your **Scans** list like any other, ready to review. They have no reviewer at first ("None assigned"), so they do not appear on anyone's **My scans to review / approval** tab until someone assigns their system from the Scans list (which makes that person a reviewer) or adds reviewers on the scan's details page (§4).

Files from FTP and the API are mapped with the same column recognition as manual uploads, including any extra column names added under **Upload Header Mapping** (§8), read fresh for each file.

> **Duplicates:** the Worker Service records every FTP file it picks up in the database before processing it, so a restart does not scan the same file twice. If you still see what looks like a duplicate scan from an automated source (for example the same file dropped twice under different names), check with your administrator before assuming it's a data error.

---

## 13. Administering Users and Roles (Admin only)

**AdminPanel → Users**
- Create a new user with an email, password, and one role (Admin, Super User, or User).
- Use **Send Credentials** on an existing user to email them a password-reset link (requires your administrator to have configured outgoing email for the installation; see the **Email** tab of **Application settings**, §9).
- A user who has uploaded or been assigned a scan, or who is a reviewer of any scan, cannot be deleted, so the scan history stays complete. Their delete icon is disabled, with the message "This user has uploaded scans and cannot be deleted."

**AdminPanel → Roles**
- Create, view, edit, or delete roles.

**AdminPanel → System log**
- A read-only list of the technical warnings and errors written by the web application, the Integration Hub API and the Worker Service, newest first. It is a troubleshooting aid for administrators and support, **not** part of the GxP audit trail; for who changed what, use **Logs → Audit trail log** (§11).
- Filter by **Level**, **Application**, **Error code** (for example `ATR-4002`, or `ATR-4` for the whole group), **Correlation ID**, a date range (UTC) and text in the message.
- When a user reports an error page, enter the **Reference** they saw as the **Correlation ID** to find the entries for that request. **Details** shows one entry in full, including the technical exception text.
- Entries cannot be edited or deleted here. The log is only kept when the application runs on SQL Server; otherwise the page says the log goes to the console output.

These two areas, and the rest of Admin Panel (Application settings), require the Admin role -- Super User cannot reach any of them. Super User's own configuration access is limited to Config Panel's Rule-based review engine and System type. Reopening a signed scan (§5), deleting a scan (§6), and deleting a system (§2) require Admin or Super User (see the note in §1).

---

## 14. Scan and Finding Status Reference

**Scan status**
- **Open / Under review**: not yet closed.
- **Reviewed & Approved**: closed, with a signature entry recorded.
- A scan can move between these states any number of times via **Close review & approve** and **Reopen review**; the Reviewed & approved tab keeps the full history.
- **Overdue** is not a separate status: it is an open scan whose Review period end has passed. Overdue scans are counted in the Dashboard's **Overdue reviews** box and listed by **Show overdue scans**. Scans with no recorded review period end ("Not recorded") are never overdue.

**Finding review status**
- **Unreviewed**: no decision recorded yet.
- **False Positive**
- **Investigation Required**
- **Deviation**

---

## 15. Glossary

| Term | Meaning |
|---|---|
| **Scan** | One processing run of an uploaded or ingested audit trail file, with its own results, findings, and sign-off history. |
| **Finding** | An issue flagged by one of the 19 rules on a specific record within a scan. |
| **Potential finding** | A scan's flagged records view: persisted Findings plus any live-reevaluated checks (e.g. rule D2) that reflect the current Engine Settings rather than what was stored at scan time. |
| **System** | A registered source application whose audit trail is being reviewed. |
| **System type** | A classification tag for a system (LIMS, MES, QMS, etc.). |
| **Risk class** | High, Medium or Low, set on a system from your own risk assessment; "Not assessed" if not set. Shown for information only (§2). |
| **GxP impact** | Direct, Indirect or None, set on a system from your own risk assessment; "Not assessed" if not set. |
| **Reviewer** | A user expected to review a scan. The scan's assigned user is a reviewer by default, and more can be added on the scan's details page (§4). |
| **Rule** | One of 19 built-in checks (codes A1–A3, B1–B8, C1–C3, D1–D2, E1–E3) applied to every record. |
| **Engine settings** | The configurable thresholds the rules use (working hours, username length, mass-change burst, etc.) and the extra column names used to read uploaded files. |
| **Upload Header Mapping** | Extra column-name keywords, per audit trail field, that an administrator or Super User adds under Engine Settings so files with unusual column names are read correctly (§8). |
| **Application settings** | The installation's General (display, default review period), Security, Email (SMTP), AI Analysis, API, MCP and FTP settings, separate from the rule engine's own settings (§9). |
| **Integration Hub** | The collective name for the FTP-polling Worker Service and the HTTP API used for automated/scripted ingestion. |
| **Review period end** | The date by which a scan's review should be closed: the upload date plus the default review period, changeable with a reason while the review is open (§5). |
| **Overdue review** | An open scan whose review period end has passed (§14). |
| **Review conclusion** | The reviewer's overall conclusion, required when closing and approving a review (§5). |
| **Review report** | A one-sheet, printable Excel summary of a closed review (§6). |
| **Sign-off / Close review & approve** | Marking a scan as reviewed and recording a signature entry, after entering a review conclusion and your password. |
| **Reopen** | Returning a signed scan to active review. |
