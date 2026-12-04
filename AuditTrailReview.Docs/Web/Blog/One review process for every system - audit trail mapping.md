# One review process for every system: how GxPAuditTrailReview reads audit trails from LIMS, MES, SCADA, QMS and beyond

A regulated site rarely runs one system. A typical plant has a LIMS in the lab, an MES on the shop floor, a SCADA layer on the equipment, a document system, a QMS, perhaps a building management system, and a handful of smaller applications that nobody planned to be GxP-relevant until an inspector asked.

Every one of them keeps an audit trail. And every one of them describes it differently. One calls the person "Operator", another "Performed By", a third "UserName". The date is "Timestamp", "Date/Time", "EventTime" or "Created At". The reason for a change is "Reason for Change", "Justification" or just "Comment".

Periodic audit trail review is a regulatory expectation, not a convenience. The practical result of that variety is that reviewing audit trails often becomes a different job for every system: different export, different spreadsheet, different reviewer habits, different depth. This article is about how GxPAuditTrailReview removes that variety, and what to do when a system speaks a dialect we have not seen before.

## The idea: one common language, many dialects

GxPAuditTrailReview does not review each vendor's file layout. It first translates every file into one **common audit trail record**:

| Common field | What it answers |
|---|---|
| Date / time | When did it happen? |
| User | Who did it? |
| Operation | What kind of action was it? |
| Object type, object, field | What was changed? |
| Old value, new value | From what, to what? |
| Reason | Why? |
| Source | From which workstation, terminal or station? |
| Unique identifier | Which record is this? |

Everything after that step is identical for every system. The same 19 review checks (data integrity, action consistency, temporal checks, user validation and anomaly detection) run on every record, whether it came from the lab, the line or a document system. So a reviewer learns one screen, a QA lead can compare findings across systems, and the review standard does not depend on which vendor happened to export the file.

## How the translation works

The translation is driven by **column headers**. The application looks at each column name in the uploaded file and decides which common field it belongs to, using a built-in vocabulary that already covers the terminology of the different system families. Matching is case-insensitive and based on the header *containing* a known word, so `Operator`, `OPERATOR` and `Operator Name` are all understood as the user.

We ran headers typical of several system families through the real mapper to see what it does. These header sets are **illustrative examples we made up for the test, not exports from specific products**:

| System family (example headers) | Recognised out of the box |
|---|---|
| **LIMS-style**: Audit ID, Timestamp, Operator, Action, Object Type, Field Name, Old Value, New Value, Reason for Change, Workstation | All of them except the object name |
| **QMS / document system-style**: Record ID, Date/Time, Performed By, Action Type, Record Type, Change Reason, Previous Value, Current Value | Identifier, time, user, operation, record type, old and new value, reason |
| **SCADA-style**: EventTime, UserName, Event, Tag Name, Previous Value, Current Value, Station | Time, user, event, old and new value, station. *Tag Name was not recognised.* |
| **MES-style**: Event ID, Created At, Username, Activity, Parameter Name, Before, After, Comment, Terminal ID | Time, user, activity, parameter, before and after, comment, terminal |

Two things are worth taking from that table. The built-in vocabulary covers a lot of everyday terminology, and it is not perfect. The SCADA example shows the realistic case: a file where almost everything is understood and one column is not.

## When a system speaks its own dialect

That is the second half of the feature, and the one that matters for custom systems. An administrator can add **extra column names per field** under the Engine Settings, in a section called *Upload Header Mapping*. There is one box per common field. Type the column name your system uses, save, and from the next file onwards it is understood.

For the SCADA example, you add `Tag Name` to the *Object* box. For a bespoke, in-house or foreign-language system, you do the same for each column. We tested a file with German headers:

| Without extra names | With extra names added |
|---|---|
| Zeitpunkt, Bearbeiter, Aktion, Objekt, Alter Wert, Neuer Wert, Grund: **nothing recognised** | Zeitpunkt, Bearbeiter, Aktion, Objekt, Alter Wert, Neuer Wert, Grund: **all seven recognised** |

Added names are checked **before** the built-in ones, so a name you add always wins, even when it also happens to contain a built-in word. There is no code change, no release and no vendor involved: a custom system is onboarded by an administrator adding a few words.

This is what "we support any system" honestly means. It is not a fixed list of vendors with certified connectors. It is a common model, a broad built-in vocabulary, and a way to teach the application a new dialect in minutes.

## What a system needs to provide

The mapping solves the *vocabulary* problem. It does not solve the *export* problem, so be clear about the prerequisites:

- The system (or a script around it) must be able to produce an audit trail export as **CSV, XML or JSON**. CSV files with comma or semicolon delimiters are detected automatically.
- The export must contain enough columns for the checks to mean something: at least who, when and what, and ideally old value, new value and reason.
- Timestamps come in many forms: ISO format, regional date formats, legacy database formats, even Unix timestamps. They are read automatically. A timestamp with no time zone information is treated as local plant time in the time zone an administrator configures (until one is set, the time checks work in UTC), rather than guessed from wherever the server happens to be hosted.

Files can reach the application three ways (manual upload, FTP drop folder, or the API for scripted or scheduled delivery), and **all three use the same mapping**, including any names you add. A system that exports to a folder every night can therefore be reviewed without anyone touching a file.

## How it fits the business process

**Onboarding a new system takes an afternoon, not a project.** Export a sample, use the *Preview* function to see which columns were recognised (nothing is saved at this stage), add names for whatever was missed, and preview again. When every field that matters is filled, run the first scan.

**Look before you trust.** A column that is not recognised simply leaves that field empty. Checks that depend on it cannot do their job, and an empty field can look like a finding. The preview step exists so that the reviewer notices a gap in the mapping before relying on the results. Make it part of your procedure whenever a new system or a new export format is introduced.

**Be specific with the names you add.** The mapping is global: it applies to every file from every system, not per vendor. A very general word added for one system can capture the wrong column in another. Very short words are refused for exactly that reason. Prefer `Tag Name` over `Tag`.

**Changes are controlled and traceable.** Every change to the mapping is recorded in the settings audit trail. Run changes through your normal change control: mapping determines what the review sees, so it is a configuration worth documenting. New mapping applies to files processed after you save it; earlier scans are not re-mapped, so upload the file again if you need it re-read.

**Validation remains yours.** As with any computerised system in a GxP environment, validating the installation and your configuration is the customer's responsibility under your own quality system. Treat the set of mapped column names for each of your systems as part of that configuration.

## What this gives you

- **Consistency**: the same checks and the same screen for every system, so review quality does not depend on the vendor.
- **Speed of onboarding**: adding a system or a changed export format is an administrator task measured in minutes.
- **Coverage of the long tail**: the in-house tool, the old instrument PC, the foreign-language application. Anything that can export a table can be reviewed.
- **No vendor dependency**: you do not wait for a connector to be built or certified.

## Where it does not help

Be honest with your stakeholders about the limits. The mapping reads a table the system already exports. If a system keeps no usable audit trail, or only shows it on screen, there is nothing to map. If an export omits the old and new value or the reason, the application cannot invent them. And a system whose audit trail is incomplete at source is a finding about that system, not about the review tool.

## Try it

Take one export from the system you worry about most, a system outside the usual LIMS and MES circle, and run it through the *Preview*. If most columns light up, you have your answer. If a few do not, add their names and preview again. That, rather than a vendor list, is the test of whether one review process can really cover your whole landscape.
