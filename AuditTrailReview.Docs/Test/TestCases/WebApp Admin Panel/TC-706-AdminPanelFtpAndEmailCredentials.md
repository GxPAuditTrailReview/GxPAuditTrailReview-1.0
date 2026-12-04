# TC-706 – Admin Panel Settings: FTP and Email Tabs

## Objective
Verify the "FTP" and "Email" tabs on the consolidated Application Settings page (`Pages/AdminPanel/Settings/Index.cshtml.cs`'s `IndexModel`): the FTP master switch is off by default and cannot be switched on without a host; the FTP and SMTP passwords are stored encrypted, kept when the field is left blank, cleared on request, and never written to the audit trail in clear text; and changes to the switch or user name are audit-logged.

## Preconditions
- `IndexModel` is built over an EF Core InMemory `ApplicationDbContext` with a base64 32-byte `Security:EncryptionKey` in configuration (`ApiKeyProtector`, TC-806) and a signed-in user from `PageModelTestHelpers.InitializePageContext`.

## Test Steps
| Step | Action | Expected Result |
|------|--------|-----------------|
| 1 | `OnGetAsync` with no `FtpConfiguration` row | FTP ingestion is shown as off |
| 2 | `OnPostSaveFtpAsync` with the switch on and no host | Rejected with a validation error; nothing is saved |
| 3 | `OnPostSaveFtpAsync` with the switch off and empty fields | Saved |
| 4 | `OnPostSaveFtpAsync` with a password | Stored in `PasswordEncrypted`, not as plaintext; the audit-trail entry does not contain it |
| 5 | `OnPostSaveFtpAsync` with a blank password field on an existing row | The stored encrypted password is kept |
| 6 | `OnPostSaveFtpAsync` toggling the switch | An audit entry records the `Enabled` change |
| 6a | `OnPostSaveFtpAsync` with **Host name** `" ftp.example.com:2121 "`, and with `ftp.example.com:abc` | Host saved as `ftp.example.com`, port 2121; an invalid port is rejected and nothing is saved |
| 6b | `FtpHostAndPort` for a saved row with host `ftp.example.com` and port 990 | The field shows `ftp.example.com:990` |
| 6c | `OnPostSaveFtpAsync` on an existing row, posting only the fields shown on the tab | Settings not on the tab keep their stored values (asserted for the polling interval and certificate validation) |
| 6d | `OnPostSaveFtpAsync` with an FTPS encryption mode posted (stale form or crafted request) on a row stored as explicit FTPS | Saved as plain FTP (`EncryptionMode = None`): the SSL/TLS option is removed from the tab in v1.0 |
| 6e | `OnPostSaveFtpAsync` with remote folder `/`, processed subfolder `Done` and a blank failed subfolder; `NormalizeFtpFolders` with a blank remote folder and with `incoming/atr/` | Folders saved as entered (blank failed subfolder stored as `null`); a blank remote folder becomes `/GxPAuditTrailReview`; a relative folder gets a leading slash and loses the trailing one (`/incoming/atr`) |
| 6f | `OnPostTestFtpConnectionAsync` with no host, and with a host but no password (none typed, none stored) | Returns `success = false` with "FTP host is not configured" and "FTP username/password is not configured" respectively, without connecting |
| 7 | `OnPostSaveEmailAsync` with an SMTP password | Stored encrypted, not plaintext |
| 8 | `OnPostSaveEmailAsync` with a blank password field | The stored encrypted password is kept |
| 9 | `OnPostSaveEmailAsync` with "clear SMTP password" checked | The stored password is removed |
| 10 | `OnPostSaveEmailAsync` changing the user name | An audit entry records the change |
| 11 | `OnPostSaveEmailAsync` changing only the password | Still produces an audit entry (without the password value) |

## Assertions
- FTP ingestion cannot be enabled without a host, and defaults to off.
- The FTP tab only changes the fields it shows; every save and every Test connection uses plain FTP.
- Neither password reaches `dbo.AuditTrail` in clear text, and a blank field never wipes a stored password by accident.

## Related Code
- Test classes: `AuditTrailReview.UnitTest.WebApp.AdminPanel.Settings.IndexModelTests`
- Methods: `OnGetAsync_NoFtpRow_FtpIngestionIsOffByDefault`, `OnPostSaveFtpAsync_EnabledWithoutHost_RejectedAndNothingSaved`, `OnPostSaveFtpAsync_DisabledWithEmptyFields_Saved`, `OnPostSaveFtpAsync_PasswordProvided_StoresEncryptedAndKeepsItOutOfAuditTrail`, `OnPostSaveFtpAsync_PasswordBlank_PreservesExistingPassword`, `OnPostSaveFtpAsync_EnabledToggled_AppearsInAuditEntry`, `OnPostSaveFtpAsync_HostWithPort_SplitsIntoHostAndPort`, `OnPostSaveFtpAsync_HostWithInvalidPort_RejectedAndNothingSaved`, `FtpHostAndPort_PortSaved_ShowsHostColonPort`, `OnPostSaveFtpAsync_FieldsNotOnTab_KeepStoredValues`, `OnPostSaveFtpAsync_FtpsModePosted_SavedAsPlainFtp`, `OnPostSaveFtpAsync_FolderFields_SavedFromForm`, `NormalizeFtpFolders_BlankRemoteFolder_UsesDefault`, `NormalizeFtpFolders_RelativeRemoteFolder_GetsLeadingSlashAndNoTrailingSlash`, `OnPostTestFtpConnectionAsync_NoHost_ReturnsThatErrorMessage`, `OnPostTestFtpConnectionAsync_HostButNoPassword_ReturnsThatErrorMessage`, `OnPostSaveEmailAsync_PasswordProvided_StoresEncryptedNotPlaintext`, `OnPostSaveEmailAsync_PasswordInputBlank_PreservesExistingEncryptedPassword`, `OnPostSaveEmailAsync_ClearSmtpPasswordChecked_RemovesStoredPassword`, `OnPostSaveEmailAsync_UserNameChanged_AppearsInAuditEntry`, `OnPostSaveEmailAsync_PasswordChangedOnlyNothingElseChanged_StillProducesAuditEntry`
- Production code: `AuditTrailReview.WebApp.Pages.AdminPanel.Settings.IndexModel` (`OnPostSaveFtpAsync`, `OnPostTestFtpConnectionAsync`, `NormalizeFtpFolders`, `FtpHostAndPort`, `OnPostSaveEmailAsync`), `AuditTrailReview.Model.FtpConfiguration`
- Related: TC-703 (audit-trail sub-tabs and the AI tab on the same page), TC-813 (how the Worker Service reads the FTP settings), TC-806

## Notes
- Not covered by an automated test: the Email tab's **Test connection** button (it needs an SMTP server), and a successful FTP **Test connection** (it needs an FTP server; only the two early failures in step 6f are tested). The diagnostics appended to a failed connection (port, encryption, user name, password source) are not asserted.

## Status
Active
