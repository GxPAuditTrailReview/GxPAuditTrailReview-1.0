# TC-707 – Admin Panel System Log Viewer

## Objective
Verify the read-only System log viewer for `dbo.ApplicationLog` (`Pages/AdminPanel/SystemLog/Index.cshtml.cs`'s `IndexModel` and `Details.cshtml.cs`'s `DetailsModel`). The list is paginated newest first, its filters work, the list rows never carry the exception or properties text, the page does not query the table on non-SQL Server providers, the details page loads one full entry, and both pages are restricted to the Admin role.

## Preconditions
- Each page model is built over an EF Core InMemory `ApplicationDbContext` and an in-memory `IConfiguration` (with or without `Database:Provider`), with a signed-in Admin from `PageModelTestHelpers.InitializePageContext`.

## Test Steps
| Step | Action | Expected Result |
|------|--------|-----------------|
| 1 | `OnGetAsync` with `PageSize + 5` entries and no filter | 2 pages; first page holds `PageSize` rows, newest first |
| 2 | `OnGetAsync` with `PageNumber = 99` | Page number clamped to the last page |
| 3 | `OnGetAsync` on an empty table | One page, no rows |
| 4 | `OnGetAsync` with a message longer than `MessagePreviewLength` and an exception | Row message cut to the preview length plus an ellipsis; `HasException` true; `SystemLogRow` has no Exception/Properties members |
| 5 | `OnGetAsync` with entries from two applications and one with no application | Application filter list holds the two distinct names, sorted |
| 6 | Filter by `Level` = Warning | Only Warning rows |
| 7 | Filter by `Application` | Only that application's rows |
| 8 | Filter by `ErrorCode` = `" ATR-4 "` | Codes starting with `ATR-4` only (value trimmed; null codes excluded) |
| 9 | Filter by `CorrelationId` | Exact matches only |
| 10 | Filter by `From`/`To` dates | Rows from the start of `From` to the end of `To` (whole day included) |
| 11 | Filter by `SearchTerm` | Rows whose message or source context contains the text |
| 12 | `FilterRouteValues` with some filters set and a blank search term | Only the set values, dates as `yyyy-MM-dd`; `HasFilters` true |
| 13 | `OnGetAsync` with provider `Postgres` and `Sqlite` | `IsAvailable` false; no rows loaded even though the table has data |
| 14 | `IsSystemLogAvailable` for no provider, `SqlServer`, `Postgres`, `Sqlite` | True, true, false, false |
| 15 | `DetailsModel.OnGetAsync` with an existing id | Page result with the full exception, properties and correlation ID |
| 16 | `DetailsModel.OnGetAsync` with an unknown id and with no id | NotFound |
| 17 | `DetailsModel.OnGetAsync` with provider `Postgres` | NotFound |
| 18 | Read `[Authorize]` on `IndexModel` and `DetailsModel` | Roles are exactly `Admin` |

## Assertions
- The list is paged server-side, newest first, and never loads `Exception` or `Properties`.
- Every filter narrows the result as described and survives paging through `FilterRouteValues`.
- The table is never queried when the provider is not SQL Server.
- Only the Admin role can open either page.

## Related Code
- Test classes: `AuditTrailReview.UnitTest.WebApp.AdminPanel.SystemLogModelTests`
- Methods: `OnGetAsync_NoFilters_ReturnsNewestFirstPaged`, `OnGetAsync_PageNumberOutOfRange_ClampsToLastPage`, `OnGetAsync_EmptyTable_ReturnsSinglePageWithNoEntries`, `OnGetAsync_ListRows_DoNotIncludeExceptionTextAndTruncateLongMessages`, `OnGetAsync_Always_ListsDistinctApplicationsForFilter`, `OnGetAsync_LevelFilter_ReturnsOnlyThatLevel`, `OnGetAsync_ApplicationFilter_ReturnsOnlyThatApplication`, `OnGetAsync_ErrorCodePrefix_ReturnsMatchingCodes`, `OnGetAsync_CorrelationIdFilter_ReturnsExactMatchesOnly`, `OnGetAsync_DateRange_IncludesWholeToDay`, `OnGetAsync_SearchTerm_MatchesMessageOrSourceContext`, `FilterRouteValues_WithFilters_ContainsOnlySetValues`, `OnGetAsync_NonSqlServerProvider_SkipsQueryAndFlagsUnavailable` (`Postgres`, `Sqlite`), `IsSystemLogAvailable_Provider_MatchesSqlServerOnly` (null, `SqlServer`, `Postgres`, `Sqlite`), `Details_OnGetAsync_ExistingId_LoadsFullEntry`, `Details_OnGetAsync_UnknownId_ReturnsNotFound`, `Details_OnGetAsync_PostgresProvider_ReturnsNotFound`, `SystemLogPages_Authorize_RequireAdminOnly` (`IndexModel`, `DetailsModel`)
- Production code: `AuditTrailReview.WebApp.Pages.AdminPanel.SystemLog.IndexModel`, `AuditTrailReview.WebApp.Pages.AdminPanel.SystemLog.DetailsModel`, `AuditTrailReview.Model.ApplicationLog`
- Requirement: FR-049, NFR-030
- Related: TC-809 (error page Reference = `CorrelationId`)

## Notes
- InMemory `Contains`/`StartsWith` are case-sensitive; SQL Server's default collation is not, so the text and error code filters are case-insensitive in production. This difference is not tested.
- Not covered by an automated test: the rendered page (menu item visibility for Super User, the Level badges, the "not available" message), and the SQL translation of the list projection against a real SQL Server. FT-49 steps 7-9 cover these manually.

## Status
Active
