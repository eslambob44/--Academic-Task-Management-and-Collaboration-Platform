# Backend-only Features Pending Frontend Integration

---

## Student Department (Registration)

The student profile now carries a department. Registration requires it, and the profile response returns it.

### Register a student with a department (edited)

**API Endpoint:**
`POST /api/student/register`

- Anonymous. Rate limited by `AuthPolicy`: 5 requests per minute per IP.

**Request Body Example:**
```json
{
  "userName": "samlee",
  "email": "samlee@example.com",
  "password": "StrongPass!123",
  "studentCardId": "231600348",
  "departmentId": 1
}
```

- `userName`: string (required, max 256 characters, must contain a capital and a small letter).
- `email`: string (required, valid address, max 256 characters, must be unique).
- `password`: string (required, 10+ characters with upper, lower, digit and special).
- `studentCardId`: string (required, exactly 9 digits, must be unique).
- `departmentId`: number (required, `>= 1`, must be an existing department ID).

`departmentId` is sent as a number, not a string. Load the selectable values from `GET /api/departements/departments` below.

**Response Body Example (200 OK):**
```json
{
  "message": "If the details are valid, a confirmation link has been sent."
}
```

The response never returns the created student. The account starts unconfirmed and is activated through the emailed confirmation link.

**Valid input:**
- All five fields present and non-blank.
- `studentCardId` is exactly 9 digits and not used by another student.
- `departmentId` is an existing department.

**Invalid input:**

| Case | Status | `errorCode` | `description` |
|---|---|---|---|
| any field missing/blank, or `departmentId` `< 1` | 400 | `InvalidRequest` | `User name, email, password, student card ID and department are required.` |
| `studentCardId` is not exactly 9 digits | 400 | `InvalidRequest` | `Student card ID must be exactly 9 digits.` |
| `studentCardId` already used | 400 | `StudentIdTaken` | `This student card ID is already in use.` |
| `departmentId` does not exist | 400 | `DepartmentNotFound` | `The department could not be found.` |
| identity rejects the account (e.g. email/user name taken, weak password) | 400 | `RegistrationFailed` | joined identity error messages |
| confirmation email could not be sent | 400 | `RegistrationFailed` | `The account could not be created.` |
| too many requests from one IP | 429 | — | rate limiter message |

Error body shape:
```json
{
  "errorCode": "DepartmentNotFound",
  "description": "The department could not be found."
}
```

Data-annotation failures (blank `userName`, malformed `email`, wrong `studentCardId` format, `departmentId` missing) are also rejected by model binding before the action runs, and use the standard ASP.NET Core validation body instead of `errorCode`:
```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "DepartmentId": ["Department is required."] }
}
```
Handle both 400 shapes in the client: `errors` (field-keyed messages) or `errorCode`/`description`.

**Explanation:**
- Registration now needs a department, so the register form must show a department selector and send `departmentId`.
- The department list is available anonymously (see below), so it can be loaded before the student has a token.
- Sending a request without `departmentId` fails with 400.

---

### Read the current student profile (edited)

**API Endpoint:**
`GET /api/student/current`

- Requires a valid Student token (`Authorization: Bearer <accessToken>`).

**Request Body:** None.

**Response Body Example (200 OK):**
```json
{
  "id": 17,
  "userId": 42,
  "studentCardId": "231600348",
  "name": "samlee",
  "email": "samlee@example.com",
  "isDeleted": false,
  "departmentId": 1
}
```

**Valid input:** none beyond a valid token.

**Invalid input:**
- 401 `InvalidProfile` — the token has no valid student profile linked to it: `{ "errorCode": "InvalidProfile", "description": "No valid student profile is linked to this token." }`
- 404 `ProfileNotFound` — the student row no longer exists: `{ "errorCode": "ProfileNotFound", "description": "The student profile could not be found." }`

**Explanation:**
- `departmentId` is the only new field; the rest of the profile shape is unchanged.
- The response does not include a department name — resolve it client-side from the department list if a label is needed.
- Existing token payloads are unaffected; no re-login is required for this field.

---

### List departments (edited — now anonymous)

**API Endpoint:**
`GET /api/departements/departments`

- Previously restricted to the `AdminOrNotDeletedDoctor` policy; it is now open to **anonymous** callers so the registration page can populate the department selector.

**Request Body:** None. No query parameters.

**Response Body Example (200 OK):**
```json
[
  { "id": 1, "name": "Computer Engineering" },
  { "id": 3, "name": "Electrical Engineering" }
]
```

- The list is ordered by `name` and contains every department, each with `id` and `name` only.

**Valid input:** none.

**Invalid input:** none for anonymous callers. A malformed or missing token is ignored because the endpoint is anonymous.

**Explanation:**
- Use this endpoint to fill the department dropdown on the register form.
- `id` is what `POST /api/student/register` expects as `departmentId`.
- Do not request it with an expired token expecting a 401 — the endpoint no longer enforces authentication.

---

### Removed endpoints

None.

---

## Notes for the frontend

- **Breaking:** `POST /api/student/register` now requires `departmentId`. Existing clients that omit it will receive HTTP 400.
- **Breaking (if you already consume it):** the student profile response gained `departmentId`; no fields were removed.
- **Changed auth:** `GET /api/departements/departments` no longer needs an admin/doctor token.
- Department `1`, `2`, ... are ordinary IDs from the departments table; the client must never hardcode them, always read them from the list endpoint.

---

(Last updated: 2026-12-01)
