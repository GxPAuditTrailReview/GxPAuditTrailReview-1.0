# 0007. ASP.NET Core Identity with a three-role model (Admin / Super User / User)

Status: Accepted
Date: 2026-09-01 - v1.0

## Context
The product needs authenticated access with some privilege separation: routine reviewers shouldn't need the same access as someone configuring the rule engine or administering accounts, per typical GxP segregation-of-duties expectations. ASP.NET Core Identity was added to `AuditTrailReview.WebApp` through Visual Studio's Identity scaffolder, which is why the Identity Razor Pages under `Areas/Identity` follow the standard template layout. No external or social login providers are configured; only local email and password accounts exist.

## Decision
Use ASP.NET Core Identity (`AddDefaultIdentity<ApplicationUser>()` with roles; `ApplicationUser` extends `IdentityUser` in `AuditTrailReview.Database`), backed by the shared database. Three roles are seeded on startup: **Admin**, **Super User** and **User**. A seed Admin account is created from `SeedAccount:Email` and `SeedAccount:Password` the first time the app starts against an empty user table.

### Role scope
Enforcement is by `[Authorize(Roles = ...)]` on pages, plus explicit `IsInRole` checks inside a handler where one page serves many handlers.

| Area | Admin | Super User | User |
|---|---|---|---|
| Dashboard, Help, user manual, scan list, scan details, review findings, add or remove reviewers, change the review period end, close review & approve, review report, scan upload and preview, notifications | yes | yes | yes |
| System create, edit, view and list | yes | yes | yes |
| **Reopen a signed scan** (checked inside `Scan/Details` `OnPostReopenAsync`, because that page also serves handlers open to every role) | yes | yes | no |
| **Delete a scan** (`Scan/Delete`) | yes | yes | no |
| **Delete a system** (`System/Delete`) | yes | yes | no |
| Config Panel: `RuleBasedReviewEngine`, `SystemType/*` | yes | yes | no |
| Log pages (`Log/AuditTrail`, `Log/UserLogin`) | yes | yes | no |
| Admin Panel: `User/*`, `Role/*`, `Settings` (general, security, email, AI, API, MCP, FTP, audit trail tabs) | yes | no | no |

The navigation mirrors this: the Admin Panel menu is shown only to Admin, and the Config Panel and log entries to Admin and Super User. `Product/User manual.md` carries the same per-action matrix for users.

### Authentication policy is database-backed
Password and lockout rules and session timeouts are not hard-coded. They live in `dbo.SecuritySettings` and are edited by an Admin on the Settings page, Security tab, with a seed matching the earlier hard-coded values: minimum length 8 (digit, lowercase, uppercase and non-alphanumeric required), lockout after 5 failed attempts for 5 minutes, idle timeout 15 minutes, absolute session length 8 hours, and a 2-minute warning before expiry. `Login.cshtml.cs` passes `lockoutOnFailure: true`, and lockouts are recorded through `IUserActivityLogService` (`AccountLockedOut`). `/Session/KeepAlive` lets the page extend an active session. Login, logout and failed-login events are logged automatically.

MFA is out of scope by decision (2026-09-02); it may be introduced later if the organization needs it.

## Consequences

**Positive:**
- Standard, well-understood cookie authentication with hashed passwords and no custom authentication code to audit.
- Segregation of duties is enforced where it matters most: irreversible or configuration-changing actions (delete, reopen, rule and system-type configuration, all security and integration settings) are not available to a plain `User`.
- The security policy can be tightened by an Admin without a deployment, and its changes are audited.

**Negative / known gaps:**
- **Role names are repeated as strings** (`"Admin,Super User"`) across pages and views, and one page uses an in-handler check, so adding a role or changing a tier means touching many places. Policy-based authorization would centralize this.
- **Attribute-based restrictions are enforced by the authorization middleware**, so the unit tests, which call page handlers directly, do not cover them; the only handler-level check (`OnPostReopenAsync`) has its own tests.
- Scan review and close review & approve are open to every authenticated role by design, so the model does not distinguish who may sign. The per-scan reviewer list added in v1.0 is informational: it records who is expected to review but does not restrict who may approve.
- No MFA, and no external identity provider.

## Alternatives considered
- **Policy-based authorization** (named policies such as "RequireAdminOrSuperUser") instead of inline role attributes. Would centralize the role list at the cost of an extra layer for a model this small. Revisit if a third role-gated tier appears.
- **Claims-based fine-grained permissions** instead of three fixed roles. Rejected as more flexible than needed; revisit only if requirements become more granular than Admin, Super User and User.
