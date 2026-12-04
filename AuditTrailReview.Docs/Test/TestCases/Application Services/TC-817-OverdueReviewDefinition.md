# TC-817 – Application Services: Definition of an Overdue Review

## Objective
Verify `ScanOverdueExtensions.WhereOverdue` (`AuditTrailReview.Engine/Services/ScanOverdueExtensions.cs`), the single definition of an "overdue review" that the Dashboard's **Overdue reviews** count, the Scans list's overdue filter and the **Show overdue scans** button all use (FR-005, FR-046).

## Preconditions
- Each test uses its own EF Core InMemory `ApplicationDbContext` and a fixed "now" (2026-11-17 12:00 UTC) passed in explicitly.

## Test Steps
| Step | Action | Expected Result |
|------|--------|-----------------|
| 1 | `WhereOverdue` over four scans: an open scan whose review period end is one second in the past, a closed scan past its end, an open scan with a future end, and an open scan with no end date | Only the open scan past its end is returned |
| 2 | `WhereOverdue` over an open scan whose review period end is exactly "now" | Nothing is returned: the scan is not yet overdue until the end has passed |

## Assertions
- A scan is overdue only when it is open, has a recorded review period end, and that end is strictly earlier than the given time.
- Closed scans and scans without a recorded end date (scans from before v1.0) are never overdue.

## Related Code
- Test class: `AuditTrailReview.UnitTest.Engine.ScanOverdueExtensionsTests`
- Methods: all methods in `Engine/ScanOverdueExtensionsTests.cs`
- Production code: `AuditTrailReview.Engine.Services.ScanOverdueExtensions`

## Notes
- The Dashboard count and the Scans list filter that call `WhereOverdue` are covered by TC-785 and TC-781; the end-to-end behaviour is checked by FT-43 and UAT-16.

## Status
Active
