# Backend-only Features Pending Frontend Integration

---

## Student Change Password

A logged-in student can change their password by providing their current password and a new password.

### Change student password (added)

**API Endpoint:**
`PUT /api/student/settings/password`

- Requires a Student token (`Authorization: Bearer <accessToken>`).
- The student's `profileId` is extracted from the token claims.
- **Request Body:**
```json
{
  "currentPassword": "OldPass1!",
  "newPassword": "NewPass1!"
}
```

- `currentPassword` — required, the student's current password.
- `newPassword` — required, minimum 10 characters (validated by data annotation).

**Response:**
- `204 No Content` — password changed successfully.
- `400 Bad Request` — validation failed or current password is incorrect.
  ```json
  {
    "errorCode": "PasswordMismatch",
    "description": "Incorrect password."
  }
  ```
  or
  ```json
  {
    "errorCode": "InvalidRequest",
    "description": "Current password and new password are required."
  }
  ```
- `401 Unauthorized` — invalid or missing `profileId` claim in token.
  ```json
  {
    "errorCode": "InvalidProfile",
    "description": "No valid student profile is linked to this token."
  }
  ```
- `404 Not Found` — student profile not found.
  ```json
  {
    "errorCode": "StudentNotFound",
    "description": "The student could not be found."
  }
  ```

**Valid input:**
- Valid Student token with `profileId` claim.
- `currentPassword`: non-empty string (must match the student's current password).
- `newPassword`: string, at least 10 characters.

**Invalid input:**
- 400 `InvalidRequest` — either password is blank/whitespace or `studentId` ≤ 0.
- 400 `PasswordMismatch` — current password does not match.
- 401 `InvalidProfile` — missing/invalid `profileId` claim.
- 404 `StudentNotFound` — no student linked to the `profileId`.

**Explanation:**
- Mirrors the existing Doctor endpoint `PUT /api/doctor/settings/password`.
- The student stays logged in after the change — existing access/refresh tokens remain valid until they expire.
- Password policy (10+ chars, upper+lower+digit+special) is enforced by ASP.NET Core Identity at the `UserManager.ChangePasswordAsync` level.
- No additional rate limiting beyond the global 1000 req/min per user/IP.
- The endpoint requires the `Student` role and uses the standard authorization pipeline.

---

(Last updated: 2026-12-07)