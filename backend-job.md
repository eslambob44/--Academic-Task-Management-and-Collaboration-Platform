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
    "enrolledSubjectId": 5,
    "subjectName": "Mathematics 101",
    "doctorNames": ["Dr. Smith", "Dr. Johnson"],
    "taNames": ["TA Wilson"],
    "departmentNames": ["Computer & Control"],
    "status": "joined"
  },
  {
    "enrolledSubjectId": 6,
    "subjectName": "Physics 101",
    "doctorNames": ["Dr. Brown"],
    "taNames": [],
    "departmentNames": ["Computer & Control", "Electronics"],
    "status": "requested"
  },
  {
    "enrolledSubjectId": 7,
    "subjectName": "Chemistry 101",
    "doctorNames": ["Dr. White"],
    "taNames": ["TA Green"],
    "departmentNames": ["Chemistry"],
    "status": "not joined yet"
  }
]
```

- `departmentNames` — list of names of departments this subject belongs to (sorted by name).
- `status` values:
  - `not joined yet` — the student has no enrollment row for this enrolled subject.
  - `requested` — enrollment exists but `IsAccepted = false` (pending approval).
  - `joined` — enrollment exists and `IsAccepted = true`.
- `doctorNames` includes the owner doctor plus any added doctor members (distinct, sorted).
- `taNames` includes any TA members (distinct, sorted).
- Ordered by `subjectName`, then `enrolledSubjectId`.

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

## Doctor Student Acceptance & Notifications

### List pending student requests (edited)

**API Endpoint:**
`GET /api/doctor/subjects/requests/pending`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).
- Optional query parameters:
  - `subjectOwnerId` (long) — filter by enrolled subject ID (exact match).
  - `studentCardId` (string) — filter by student card ID (partial, case-insensitive substring match).

**Request Body:** None.

**Response Body Example (200 OK):**
```json
[
  {
    "enrollmentId": 4,
    "subjectOwnerId": 8,
    "subjectId": 12,
    "studentId": 17,
    "studentCardId": "231600348",
    "name": "Sam Lee"
  },
  {
    "enrollmentId": 5,
    "subjectOwnerId": 8,
    "subjectId": 12,
    "studentId": 18,
    "studentCardId": "231600349",
    "name": "Nora Ali"
  }
]
```

- Returns pending (not yet accepted) enrollment requests for enrolled subjects the doctor manages (owned or member).
- If `subjectOwnerId` is provided, only requests for that specific enrolled subject are returned.
- If `studentCardId` is provided, only requests where the student's card ID contains the given string (case-insensitive) are returned.
- Both filters can be combined.
- Ordered by enrollment ID ascending.

**Valid input:**
- Valid Doctor token with `profileId` claim.
- `subjectOwnerId`: positive integer (optional).
- `studentCardId`: any string (optional, trimmed for matching).

**Invalid input:**
- 401 `InvalidProfile` — missing/invalid `profileId` claim in token.

**Explanation:**
- Allows doctors to filter the pending-requests list by enrolled subject and/or student card ID before bulk accepting.
- The existing single-accept and accept-all endpoints are unchanged.

---

### Accept single student request (edited — email notification added)

**API Endpoint:**
`POST /api/doctor/subjects/requests/{enrollmentId}/accept`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).
- Path parameter: `enrollmentId` (long).
- The doctor must manage the enrolled subject of the request (owner or member).

**Request Body:** None.

**Response Body Example (200 OK):**
```json
{
  "enrollmentId": 4,
  "subjectOwnerId": 8,
  "subjectId": 12,
  "studentId": 17,
  "studentCardId": "231600348",
  "name": "Sam Lee"
}
```

**Valid input:**
- Valid Doctor token with `profileId` claim.
- `enrollmentId`: positive integer referencing a pending (not yet accepted) request in a subject the doctor manages.

**Invalid input:**
- 400 `InvalidRequest` — `enrollmentId` ≤ 0.
- 401 `InvalidProfile` — missing/invalid `profileId` claim.
- 404 `RequestNotFound` — request not found, already accepted, or doctor cannot manage the subject.

**Explanation:**
- Accepts a single student's join request, setting `IsAccepted = true` and `DoctorAcceptedId`.
- **New**: An acceptance email is queued (non-blocking, via Hangfire) and sent as a single BCC email to all accepted students with confirmed emails. The email lists the subject name(s) and is not personalized. If no accepted student has a confirmed email, no email is sent.
- The acceptance response is returned immediately; email delivery happens asynchronously.

---

### Accept all pending requests (edited — email notification added)

**API Endpoint:**
`POST /api/doctor/subjects/requests/accept-all`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).

**Request Body:** None.

**Response Body Example (200 OK):**
```json
{
  "acceptedCount": 3
}
```

**Valid input:**
- Valid Doctor token with `profileId` claim.

**Invalid input:**
- 401 `InvalidProfile` — missing/invalid `profileId` claim.

**Explanation:**
- Accepts every pending request across all enrolled subjects the doctor manages (owned or member).
- Returns the count of accepted requests.
- **New**: An acceptance email is queued (non-blocking) for all newly accepted students with confirmed emails, sent as a single BCC email listing all distinct subject names. If no accepted student has a confirmed email, no email is sent.
- The response is returned immediately; email delivery happens asynchronously.

---

### Bulk accept student requests (added)

**API Endpoint:**
`POST /api/doctor/subjects/requests/accept-bulk`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).

**Request Body:**
```json
{
  "subjectOwnerId": 8,
  "studentCardIds": ["231600348", "231600349"]
}
```

Both fields are optional — an empty body accepts every pending request the doctor can manage:
```json
{}
```

- `subjectOwnerId` (optional, ≥ 1 when supplied) — restrict the operation to one enrolled subject. Omitted = every enrolled subject the doctor manages (owner or member).
- `studentCardIds` (optional array of strings) — specific student card IDs to accept. Empty or omitted = accept all pending requests in the resolved scope.

**Response Body Example (200 OK):**
```json
{
  "acceptedCount": 2,
  "skippedCount": 1,
  "results": [
    {
      "studentCardId": "231600348",
      "enrollmentId": 4,
      "status": "Accepted"
    },
    {
      "studentCardId": "231600348",
      "enrollmentId": 9,
      "status": "Accepted"
    },
    {
      "studentCardId": "231600350",
      "enrollmentId": null,
      "status": "NoPendingRequest"
    }
  ]
}
```

- `acceptedCount` — number of enrollments newly accepted.
- `skippedCount` — number of result entries that were not accepted (`AlreadyAccepted` or `NoPendingRequest`).
- `results` — one entry **per enrollment**, not per requested card ID. When `subjectOwnerId` is omitted a card ID with pending requests in several managed subjects produces several `"Accepted"` entries with the same `studentCardId` and different `enrollmentId`s.
  - `status`: `"Accepted"`, `"AlreadyAccepted"`, or `"NoPendingRequest"`.
  - `enrollmentId` — the enrollment ID (present when status is `"Accepted"` or `"AlreadyAccepted"`, null otherwise).

**Valid input:**
- Valid Doctor token with `profileId` claim.
- `subjectOwnerId`: omitted, or a positive integer for an enrolled subject the doctor manages (owner or member).
- `studentCardIds`: array of non-empty strings (optional). If empty/omitted, all pending requests in the resolved scope are accepted.
- Card IDs are trimmed and de-duplicated (case-insensitive) before processing.

**Invalid input:**
- 400 `InvalidRequest` — `subjectOwnerId` supplied with a value ≤ 0, or missing/blank body.
- 401 `InvalidProfile` — missing/invalid `profileId` claim.
- 404 `RequestNotFound` — a supplied `subjectOwnerId` does not exist or the doctor cannot manage it. (Never returned when the field is omitted.)

**Explanation:**
- Accepts pending students in a scope that the UI chooses at call time:
  - subject omitted → all enrolled subjects the doctor manages;
  - card IDs omitted → every pending request in that scope.
- Card IDs are matched case-insensitively against pending requests.
- If a requested card ID already has an accepted enrollment in the scope it is reported as `"AlreadyAccepted"`, not `"NoPendingRequest"`.
- Returns detailed results so the UI can show which were accepted and which were skipped.
- **New**: An acceptance email is queued (non-blocking) for newly accepted students with confirmed emails, sent as a single BCC email with the subject name(s). If no accepted student has a confirmed email, no email is sent.
- The response is returned immediately; email delivery happens asynchronously.

---

(Last updated: 2026-12-07)