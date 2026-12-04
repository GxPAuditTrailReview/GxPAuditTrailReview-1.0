# TC-785 – WebApp Scan Management: Scan Reviewers and the Dashboard Review Queue

## Objective
Verify the scan reviewers feature (FR-045): `ScanReviewerExtensions.EnsureScanReviewerAsync` (the shared "make this user a reviewer of this scan" step used by every assignment path), `DetailsModel`'s `OnPostAddReviewerAsync` / `OnPostRemoveReviewerAsync` handlers (`Pages/Scan/Details.cshtml.cs`), reviewers counting as scan activity in `UserScanActivityService`, and the Dashboard `IndexModel` (`Pages/Dashboard/Index.cshtml.cs`): the paged **My scans to review / approval** tab and the **Overdue reviews** count (FR-005).

## Preconditions
- Every test uses its own EF Core InMemory `ApplicationDbContext`; `PageModelTestHelpers.InitializePageContext` wires up a signed-in user, and `PageModelTestHelpers.CreateUserManager` creates the users.

## Test Steps
| Step | Action | Expected Result |
|------|--------|-----------------|
| 1 | `EnsureScanReviewerAsync` for a new (scan, user) pair | Returns `true`; exactly one `ScanReviewer` row exists for that pair |
| 2 | `EnsureScanReviewerAsync` for a pair that already exists, and with a null user | Returns `false`; no second row, and nothing is staged for a null user |
| 3 | `OnPostAddReviewerAsync` for an unknown scan | Returns `NotFound` |
| 4 | `OnPostAddReviewerAsync` with a valid user on an open scan | One `ScanReviewer` row with that scan, user and `AddedByUserId` = the signed-in user; an audit-trail entry for the scan is written |
| 5 | `OnPostAddReviewerAsync` for a user who is already a reviewer | Still one row (no duplicate) |
| 6 | `OnPostAddReviewerAsync` on a closed scan | No row is added; an error message is set |
| 7 | `OnPostRemoveReviewerAsync` for an existing reviewer | The row is removed and an audit-trail entry for the scan is written |
| 8 | `UserScanActivityService` for a user who is only a reviewer | Counts as having scan activity (so the user cannot be deleted); another user does not |
| 9 | Dashboard `OnGetAsync` with more than 5 open scans the user reviews | First page has the 5 newest; the total count is the full number |
| 10 | Dashboard `OnGetAsync` for the second page, the last page, and a page number below 1 or beyond the last | Returns the next 5, the remainder, and a clamped page respectively |
| 11 | Dashboard `OnGetAsync` with 5 or fewer scans, and with none | A single page (empty when there are none) |
| 12 | Dashboard `OnGetAsync` with closed scans and scans reviewed by other users | Neither is listed or counted on the user's tab |
| 13 | Dashboard `OnGetAsync` with open scans whose review period end has passed, and with no scans | The overdue scans are counted in **Overdue reviews**; zero when there are no scans |

## Assertions
- A (scan, user) reviewer pair is stored at most once, whichever path adds it.
- Reviewer changes are audited and are rejected once the scan's review is closed.
- A user's Dashboard review queue shows only open scans that user reviews, newest first, 5 per page, with a correct total and clamped paging.

## Related Code
- Test classes: `AuditTrailReview.UnitTest.WebApp.Scan.ScanReviewersTests`, `AuditTrailReview.UnitTest.WebApp.Dashboard.IndexModelTests`
- Methods: all methods in `WebApp/Scan/ScanReviewersTests.cs`, `WebApp/Dashboard/IndexModelTests.cs`
- Production code: `AuditTrailReview.Engine.Services.ScanReviewerExtensions`, `AuditTrailReview.Engine.Services.UserScanActivityService`, `AuditTrailReview.WebApp.Pages.Scan.DetailsModel`, `AuditTrailReview.WebApp.Pages.Dashboard.IndexModel`

## Notes
- The tests run on EF Core InMemory only. The `ScanReviewer` table itself and the back-fill of existing scans' reviewers come from database script `ATR 0.41` and are checked by IQOQ IT-02 and FT-41, not here.
- The "Add reviewers" pop-up's candidate list (users who are not locked out) is built in `LoadReviewersAsync` and is not unit-tested; FT-41 step 2 covers it manually.

## Status
Active
