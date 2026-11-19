# Current Feature — Student registration + email confirmation

## What exists now
`POST /api/student/register` — `{ userName, email, password }`
- creates the Identity user (`EmailConfirmed = false`), the `Student` role link and the
  `Students` profile row in one transaction (`clsStudentRepository.AddAsync`);
- returns the new user id from `AddAsync` so the caller can build a link and schedule a job;
- sends a confirmation email through Hangfire + MailKit;
- schedules a Hangfire delayed job (`IStudentRegistrationService.DeleteIfUnconfirmedAsync`)
  for `EmailConfirmation:AccountLifetimeMinutes` (20) minutes later;
- answers `200 {"message":"If the details are valid, a confirmation link has been sent."}`,
  `400 {errorCode, description}` on failure.

`GET /api/student/confirm-email?userId={id}&token={token}`
- `UserManager.ConfirmEmailAsync`; answers `200 {"message":"Email confirmed."}` or
  `400 InvalidToken`. Idempotent for an already-confirmed account.

`POST /api/auth/forgot-password` for an unconfirmed account now sends the **real** confirmation
link (`IEmailConfirmationLinkFactory`) instead of the old `[confirmation link pending]` stub.

## Link
`{EmailConfirmation:BaseUrl}{EmailConfirmation:ConfirmPath}?userId={id}&token={urlencodedToken}`
- token: `UserManager.GenerateEmailConfirmationTokenAsync`, URL-encoded with `Uri.EscapeDataString`;
- `BaseUrl` is `https://localhost:7062` in `appsettings.json` — a placeholder that only works on
  this machine (self-signed certificate). Replace it before deploying.

## Account reaper
- No `CreatedAt` column: the delayed job carries the user id and re-checks `EmailConfirmed`
  at run time, so a confirmed account survives.
- Deletion order matters: `Students.UserId` is `DeleteBehavior.Restrict`, so the profile row is
  removed first, then `UserManager.DeleteAsync` (roles/claims/logins). `RefreshTokens` cascades.
- If the app is down when the job is due, Hangfire runs it after restart (SQL Server storage).

## Still open
- Only students register; admin/doctor creation is still manual/seeded.
- No resend-confirmation endpoint, and the 20-minute timer never resets.
- Confirmation link is GET-only and returns JSON; a browser shows raw JSON after clicking.
