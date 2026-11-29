# Backend — Project Overview

.NET 9 backend of the Academic Task Management and Collaboration Platform.
Rules: [AGENTS.md](../AGENTS.md), [coding standards](coding-standards.md).

| Project | Responsibility |
|---|---|
| `api-layer` | controllers, DI, auth pipeline |
| `Business-Layer` | token issuing/rotation, validators, settings |
| `DataAccess-Layer` | entities, `DbContext`, configurations, repositories |
| `Test-Layer` | xUnit + NSubstitute, referenced by no production project |

## Identity

- `IdentityUser<long>` / `IdentityRole<long>` on
  `IdentityDbContext<..., long>`; bigint `IDENTITY` keys.
- Password: 10+ chars, upper + lower + digit + special.
- Unique email and confirmed email required; lockout after 5 attempts for 3 minutes.
- `clsUserNameValidator` enforces a capital and a small letter in `UserName`.
- A doctor (role `Doctor`) must **never** be soft-deleted: an `isDeleted = true` row blocks authentication, and the `[authorize]` middleware explicitly requires `isDeleted = false` for the `/api/doctor` controller endpoints. Any soft delete attempt must fail before a token can be issued.

## JWT authentication

- `AddAuthentication().AddJwtBearer()` validates issuer, audience, lifetime and
  signing key (`ClockSkew` zero); `AddAuthorization()` follows.
- Settings in the `JwtSettings` section, supplied via user secrets:
  `SigningKey`, `Issuer`, `Audience`, `ExpiryMinutes`, `RefreshTokenExpirationDays`.
- `ITokenSettings` is implemented by `clsJwtSettings`; `Program.cs` binds the
  concrete class and exposes it as `ITokenSettings`.
- `clsTokenService` (`ITokenService`):
  - access token — HS256, claims `sub`, `jti`, `email`, `nameidentifier`, `name`,
    roles plus caller claims.
  - `GenerateTokensAsync` — rejects null/empty/unknown users, returns the token
    pair and upserts the refresh-token row.
  - `RefreshAsync` — rejects blank/unknown/expired tokens, deletes the row when
    the user is gone, otherwise rotates.
  - refresh token — 32 random bytes Base64Url, only the SHA-256 hash is stored,
    one row per user.

## Auth Endpoints & Rate Limiting

- **Controllers**: `AdminController`, `DoctorController`, and `StudentController` provide role-specific authentication under `/api/admin`, `/api/doctor`, and `/api/student`.
- **Endpoints**: `POST /login` and `POST /refresh` implemented across all three controllers, returning `TokenResponse`.
- **Rate Limiting**:
  - Global limiter: 1000 requests per minute per user/IP.
  - Auth limiter (`AuthPolicy`): 5 requests per minute per IP address on login and refresh endpoints (returning 429 Too Many Requests when exceeded).

## Tests

`clsTokenServiceTests` builds all substitutes in its constructor; 7 tests cover
null/empty/unknown users, a valid token pair (stored hash matches), and null,
valid and expired refresh tokens.

## Build status

`dotnet build Backend\api-layer\api-layer.sln`: all four projects, 0 warnings,
0 errors. Tests written, not yet executed.

## Not built yet

Registration endpoints, logout flow, role seeding,
authorization policies, email-confirmation flow.
