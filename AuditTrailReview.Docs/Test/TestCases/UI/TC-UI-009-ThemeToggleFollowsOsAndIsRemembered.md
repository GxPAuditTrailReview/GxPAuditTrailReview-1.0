# TC-UI-009 – Light/Dark Theme Follows the OS and the Toggle Is Remembered

## Objective
Verify the light/dark display theme (NFR-045): with no saved choice the theme follows the operating system's colour scheme, the navbar toggle switches the theme immediately, and an explicit choice is saved in the browser and wins over the OS preference after a reload. Runs on the sign-in page, so it needs no login credentials.

## Preconditions
- `AuditTrailReview.WebApp` is running and reachable at `TestConfig.BaseUrl`.
- No credentials are needed (the sign-in page carries the same toggle as every other page).

## Test Steps
| Step | Action | Expected Result |
|------|--------|-----------------|
| 1 | In a new browser context with the OS colour scheme emulated as **dark** (empty localStorage), open `/Identity/Account/Login` | `<html data-bs-theme="dark">`; `#themeToggle` has `aria-label` "Switch to light mode" |
| 2 | In a new browser context with the OS colour scheme emulated as **light** (empty localStorage), open `/Identity/Account/Login` | `<html data-bs-theme="light">`; `#themeToggle` has `aria-label` "Switch to dark mode" |
| 3 | Click `#themeToggle` | `data-bs-theme` becomes `dark` at once; the button's `aria-label` becomes "Switch to light mode"; `localStorage['atr-theme']` is `dark` |
| 4 | Reload the page (OS scheme still light) | `data-bs-theme` is still `dark`: the saved choice overrides the OS preference |
| 5 | Click `#themeToggle` again | `data-bs-theme` becomes `light`; `localStorage['atr-theme']` is `light` |

## Assertions
- The initial theme matches the emulated OS colour scheme when nothing is saved (steps 1 and 2).
- The toggle changes `data-bs-theme` and the button's accessible label, and writes the choice to `localStorage` under `atr-theme` (steps 3 and 5).
- A saved choice survives a reload and takes precedence over the OS colour scheme (step 4).

## Related Code
- Location: `AuditTrailReview.UIPlaywrightTest/TestCase/TC-UI-009-ThemeToggleFollowsOsAndIsRemembered.cs`
- Test method: `ThemeFollowsOsPreferenceAndToggleIsRemembered`
- Config: `TestConfig.BaseUrl`
- Production code: inline theme script in `AuditTrailReview.WebApp/Pages/Shared/_Layout.cshtml` (`<head>`), toggle handler in `AuditTrailReview.WebApp/wwwroot/js/site.js`, dark-mode overrides in `AuditTrailReview.WebApp/wwwroot/css/site.css`

## Notes
- Readability of the individual pages in dark mode (IQOQ FT-40 step 5) is a visual check and is not automated; it stays a manual test.
- The test creates its own browser contexts instead of using the shared `_page`, because the OS preference is a per-context `ColorScheme` emulation and a new context starts with no saved choice.

## Status
Active
