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

## Assignments & Attachment Uploads

Two-step flow: **upload the files first, then create the assignment**. The client generates one `uploadId` (GUID) per
assignment attempt and sends it with every file, then sends the same `uploadId` when creating the assignment.

- `enrolledSubjectId` is the **enrolled-subject id**, not the subject id. For a doctor it is `subjectOwnerId` from
  `GET /api/doctor/subjects/enrolled` (or `enrolledSubjectId` from `GET /api/doctor/subjects/with-assignment-counts`).
- Every file is a separate request. Maximum **10 files** and **25 MB per file**.
- The folder is deleted **15 minutes after the first file** unless the assignment is created, so upload and create must
  happen inside that window.

---

### Upload one attachment file (added)

**API Endpoint:**
`POST /api/doctor/files`

- Requires a Doctor token with the `NotDeleted` policy (`Authorization: Bearer <accessToken>`).
- `multipart/form-data`.

**Form fields:**

| Field | Type | Required | Notes |
|---|---|---|---|
| `uploadId` | string (GUID) | yes | Same value for every file of one assignment. |
| `enrolledSubjectId` | number | yes | Enrolled-subject id, `>= 1`. |
| `file` | file | yes | One file, max 26,214,400 bytes (25 MB). |

Allowed extensions: `jpg`, `jpeg`, `png`, `gif`, `webp`, `pdf`, `doc`, `docx`, `xls`, `xlsx`, `ppt`, `pptx`, `txt`, `zip`.

**Response Body Example (200 OK):**
```json
{
  "uploadId": "8f14e45f-ceea-467f-a8f1-3c1b0e6b2a71",
  "driveFolderId": "1AbCdEfGhIjKlMnOpQrStUvWxYz012345",
  "fileId": 501,
  "fileName": "chapter-3.pdf",
  "sizeInBytes": 1048576,
  "webViewLink": "https://drive.google.com/file/d/1XyZaBcDeFgHiJkLmNoP/view",
  "fileCount": 1
}
```

- `driveFolderId` is the Google Drive folder id (a string), not a database id.
- `fileCount` is the number of files in the folder after this upload (1 to 10).
- The response is `200 OK`, not `201`.

**Valid input:**
- `uploadId` parses as a GUID.
- `enrolledSubjectId` belongs to a subject the caller owns or is a doctor/TA of.
- File is non-empty, seekable, at most 25 MB, with an allowed extension.
- The same `uploadId` was not already used for a created assignment, and the folder holds fewer than 10 files.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A file is required.` (no file part or zero-length file)
- 400 `FileTooLarge` — `The file exceeds the 25 MB limit.`
- 400 `InvalidRequest` — `A valid subject and user profile are required.` (`enrolledSubjectId` missing or `< 1`)
- 400 `InvalidRequest` — `A valid upload ID is required.` (blank or not a GUID)
- 400 `InvalidRequest` — `A valid file is required.` (blank file name or unreadable content)
- 400 `InvalidRequest` — `The file size could not be determined.` (non-seekable upload stream)
- 400 `UnsupportedFileType` — `This file type is not allowed.`
- 403 `NotAllowed` — `You are not allowed to upload files for this subject.`
- 404 `SubjectNotFound` — `The subject could not be found.`
- 400 `UploadSubjectMismatch` — `This upload belongs to another subject.`
- 400 `InvalidRequest` — `This upload is not for assignment attachments.`
- 400 `UploadAlreadyUsed` — `This upload has already been used.`
- 400 `TooManyFiles` — `An upload can contain at most 10 files.`
- 400 `UploadFailed` — `The upload folder could not be created.`
- 400 `UploadFailed` — `The file could not be uploaded.`

A missing `uploadId` is rejected by model binding with the standard ASP.NET Core validation body (`errors`), not with
`errorCode`. Handle both 400 shapes.

**Explanation:**
- Sends one file into a Google Drive folder owned by the server; nothing is attached to an assignment yet.
- The first file of an `uploadId` creates the folder; later files reuse it. Use the same `uploadId` for all files.
- If the upload fails, show the error and let the user retry — the retry can reuse the same `uploadId`.

---

### Create an assignment (added)

**API Endpoint:**
`POST /api/doctor/assignments`

- Requires a Doctor token with the `NotDeleted` policy.
- `Content-Type: application/json`.

**Request Body Example:**
```json
{
  "enrolledSubjectId": 4,
  "uploadId": "8f14e45f-ceea-467f-a8f1-3c1b0e6b2a71",
  "name": "Chapter 3 exercise",
  "description": "Solve problems 1 to 10.",
  "submissionType": "File",
  "maxGrade": 20,
  "deadlineUtc": "2026-12-20T22:00:00Z"
}
```

- `uploadId`: string, **optional**. Omit it (or send `null`) to create an assignment with no attachment.
- `submissionType`: `"File"` or `"Image"` (string enum).
- `deadlineUtc`: ISO-8601 **with `Z`** (`2026-12-20T22:00:00Z`). A value with a numeric offset such as `+02:00` is
  rejected; a value with no offset is treated as UTC.
- `maxGrade`: number, greater than 0 and at most 999.99.

**Response Body Example (201 Created):**
```json
{
  "id": 12,
  "enrolledSubjectId": 4,
  "name": "Chapter 3 exercise",
  "description": "Solve problems 1 to 10.",
  "submissionType": "File",
  "maxGrade": 20,
  "deadlineUtc": "2026-12-20T22:00:00Z",
  "driveFolderId": "1AbCdEfGhIjKlMnOpQrStUvWxYz012345",
  "addedDoctorId": 7,
  "addedLeaderId": null,
  "createdAtUtc": "2026-12-02T10:15:00Z",
  "files": [
    {
      "fileId": 501,
      "fileName": "chapter-3.pdf",
      "sizeInBytes": 1048576,
      "webViewLink": "https://drive.google.com/file/d/1XyZaBcDeFgHiJkLmNoP/view"
    }
  ]
}
```

- `driveFolderId` is `null` when no `uploadId` was sent; `files` is then an empty array.
- `addedDoctorId` is set for doctor-created assignments, `addedLeaderId` for leader-created ones — never both.
- The success status is **201 Created**.

**Valid input:**
- Caller owns the subject or is an added doctor/TA on it.
- `name` trimmed, 1 to 200 characters; `description` at most 2000 (blank becomes `null`).
- `submissionType` is `File` or `Image`; `maxGrade` in `(0, 999.99]`; `deadlineUtc` in the future.
- When `uploadId` is sent: it belongs to the same `enrolledSubjectId`, was never used, and its files were uploaded.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid subject and user profile are required.`
- 400 `InvalidRequest` — `The assignment name is required and must be at most 200 characters.`
- 400 `InvalidRequest` — `The description must be at most 2000 characters.`
- 400 `InvalidRequest` — `The submission type must be File or Image.`
- 400 `InvalidMaxGrade` — `The maximum grade must be greater than 0 and at most 999.99.`
- 400 `InvalidRequest` — `The deadline must be expressed in UTC.` (a value with a numeric offset)
- 400 `DeadlineInPast` — `The deadline must be in the future.`
- 403 `NotAllowed` — `You are not allowed to create assignments for this subject.`
- 404 `SubjectNotFound` — `The subject could not be found.`
- 400 `InvalidRequest` — `A valid upload ID is required.` (not a GUID)
- 404 `UploadNotFound` — `The upload could not be found.`
- 400 `UploadSubjectMismatch` — `This upload belongs to another subject.`
- 400 `InvalidRequest` — `This upload is not for assignment attachments.`
- 400 `UploadAlreadyUsed` — `This upload has already been used.`
- 404 `UploadNotFound` — `The upload folder could not be found.` (the Drive folder disappeared)

**Explanation:**
- Claims the uploaded folder, renames it to the assignment name, and stores the assignment with its file list.
- The `uploadId` becomes unusable after this call (`UploadAlreadyUsed`).
- The response is the full assignment, so the client does not need a follow-up read call (a read endpoint exists; see Assignment Reading below).

---

### Upload one attachment file as the subject leader (added)

**API Endpoint:**
`POST /api/student/files`

- Requires a Student token. Same form fields, limits, response body and error codes as `POST /api/doctor/files`.
- The caller must be a leader (`SubjectLeaders` row) of the given `enrolledSubjectId`; otherwise 403 `NotAllowed` with
  `You are not allowed to upload files for this subject.`
- 401 body: `{ "errorCode": "InvalidProfile", "description": "No valid student profile is linked to this token." }`

**Explanation:** identical upload flow, but authorized as the subject leader instead of a doctor.

---

### Create an assignment as the subject leader (added)

**API Endpoint:**
`POST /api/student/assignments`

- Requires a Student token. Same request body, response body and error codes as `POST /api/doctor/assignments`.
- The caller must be a leader of `enrolledSubjectId`; otherwise 403 `NotAllowed` with
  `You are not allowed to create assignments for this subject.`
- In the response, `addedLeaderId` holds the student's profile id and `addedDoctorId` is `null`.

**Explanation:** same create flow, but the leader is recorded as the author (`CK_Assignments_AddedBy` requires exactly
one author).

---

### Removed endpoints

None. `Assignments` previously had no endpoints, so nothing is being replaced.

---

### Breaking changes and integration order

- **No breaking changes to existing endpoints.** All four routes above are new.
- `POST /api/doctor/files` and `POST /api/student/files` return **200**, `POST .../assignments` returns **201**.
- Client order: generate `uploadId` → upload each file (max 10, 25 MB each) → create the assignment with the same
  `uploadId` **within 15 minutes of the first file**.
- `enrolledSubjectId` is not the subject id. Read it from `GET /api/doctor/subjects/enrolled` (`subjectOwnerId`) or
  `GET /api/doctor/subjects/with-assignment-counts` (`enrolledSubjectId`).
- There is no endpoint yet to delete assignments or for students to submit work; read and list endpoints were added later (see Assignment Reading below).
- If `Files` already contains rows, the pending database migration needs a backfill decision before it can be applied.

---

---

## Assignment Editing

The owner doctor, an added doctor/TA, or a subject leader can edit an existing assignment and add or remove attachment files. Read and list endpoints were added later (see Assignment Reading below); the update and remove responses still return the full assignment.

### Edit an assignment (added)

**API Endpoint:**
`PUT /api/doctor/assignments/{assignmentId}`

- Requires a Doctor token with the `NotDeleted` policy (`Authorization: Bearer <accessToken>`).
- `Content-Type: application/json`.
- `{assignmentId}` is the assignment id, `>= 1`.

**Request Body Example:**
```json
{
  "description": "Solve problems 1 to 10. Show your work.",
  "submissionType": "File",
  "maxGrade": 15,
  "deadlineUtc": "2026-12-25T22:00:00Z"
}
```

- `description`: string, optional. Blank becomes `null`. Maximum 2000 characters.
- `submissionType`: `"File"` or `"Image"` (string enum).
- `maxGrade`: number, greater than 0 and at most 999.99.
- `deadlineUtc`: ISO-8601. A value with `Local` kind is rejected; a value with no offset is treated as UTC. It must be in the future and cannot be earlier than the current stored deadline. An equal deadline is accepted.
- `Name`, file ids, folder and author fields are not accepted; the assignment name and folder are unchanged.

**Response Body Example (200 OK):**
```json
{
  "id": 12,
  "enrolledSubjectId": 4,
  "name": "Chapter 3 exercise",
  "description": "Solve problems 1 to 10. Show your work.",
  "submissionType": "File",
  "maxGrade": 15,
  "deadlineUtc": "2026-12-25T22:00:00Z",
  "driveFolderId": "1AbCdEfGhIjKlMnOpQrStUvWxYz012345",
  "addedDoctorId": 7,
  "addedLeaderId": null,
  "createdAtUtc": "2026-12-02T10:15:00Z",
  "files": [
    {
      "fileId": 501,
      "fileName": "chapter-3.pdf",
      "sizeInBytes": 1048576,
      "webViewLink": "https://drive.google.com/file/d/1XyZaBcDeFgHiJkLmNoP/view"
    }
  ]
}
```

**Valid input:**
- Caller is the owner doctor, an added doctor/TA, or a subject leader of the assignment's enrolled subject.
- `description` is null/blank or at most 2000 characters.
- `submissionType` is `File` or `Image`.
- `maxGrade` is in `(0, 999.99]`.
- `deadlineUtc` is in the future and not earlier than the current deadline.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment and user profile are required.` (`assignmentId` or profile invalid, or request missing)
- 404 `AssignmentNotFound` — `The assignment could not be found.`
- 403 `NotAllowed` — `You are not allowed to edit this assignment.`
- 400 `InvalidRequest` — `The description must be at most 2000 characters.`
- 400 `InvalidRequest` — `The submission type must be File or Image.`
- 400 `InvalidMaxGrade` — `The maximum grade must be greater than 0 and at most 999.99.`
- 400 `InvalidRequest` — `The deadline must be expressed in UTC.` (a `Local` value)
- 400 `DeadlineInPast` — `The deadline must be in the future.`
- 400 `DeadlineBeforePrevious` — `The deadline cannot be earlier than the current deadline.`

**Explanation:**
- Edits only description, submission type, max grade and deadline. The assignment name, folder, files and author are unchanged by this call.
- If the max grade is lowered, any existing submission grade above the new max is clamped down to the new max.
- The deadline can stay the same or move later, but never earlier than the currently stored deadline.

---

### Add a file to an assignment (added)

**API Endpoint:**
`POST /api/doctor/assignments/{assignmentId}/files`

- Requires a Doctor token with the `NotDeleted` policy.
- `multipart/form-data`.

**Form fields:**

| Field | Type | Required | Notes |
|---|---|---|---|
| `file` | file | yes | One file, max 26,214,400 bytes (25 MB). |

Allowed extensions: `jpg`, `jpeg`, `png`, `gif`, `webp`, `pdf`, `doc`, `docx`, `xls`, `xlsx`, `ppt`, `pptx`, `txt`, `zip`.

**Response Body Example (200 OK):**
```json
{
  "fileId": 502,
  "fileName": "chapter-3-answers.pdf",
  "sizeInBytes": 524288,
  "webViewLink": "https://drive.google.com/file/d/1AnotherDriveFileId/view"
}
```

**Valid input:**
- Caller is allowed to edit the assignment.
- File is non-empty, seekable, at most 25 MB, with an allowed extension.
- The assignment folder holds fewer than `FileSettings:MaxFilesPerFolder` files total (default 10).

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A file is required.` (no file part or zero-length file, controller guard)
- 400 `FileTooLarge` — `The file exceeds the 25 MB limit.` (controller guard)
- 400 `InvalidRequest` — `A valid assignment and user profile are required.`
- 400 `InvalidRequest` — `A valid file is required.`
- 400 `InvalidRequest` — `The file size could not be determined.`
- 400 `FileTooLarge` — `The file exceeds the 25 MB limit.` (service validation)
- 400 `UnsupportedFileType` — `This file type is not allowed.`
- 404 `AssignmentNotFound` — `The assignment could not be found.`
- 403 `NotAllowed` — `You are not allowed to edit this assignment.`
- 404 `SubjectNotFound` — `The subject could not be found.` (when creating a folder for an assignment that has none)
- 400 `TooManyFiles` — `An assignment can contain at most {MaxFilesPerFolder} files.`
- 400 `UploadFailed` — `The file could not be uploaded.`

**Explanation:**
- Adds one attachment to an existing assignment. If the assignment has no folder yet, the server creates one.
- A newly added file is stored with `Used = false`. It disappears after `FileSettings:UnusedLifetimeMinutes` (default 15 minutes) unless an assignment edit (`PUT .../assignments/{assignmentId}`) confirms it. Make the edit call after adding files you want to keep.
- The cleanup is handled by the recurring `cleanup-unused-files` Hangfire job; no per-file job is scheduled.

---

### Remove a file from an assignment (added)

**API Endpoint:**
`DELETE /api/doctor/assignments/{assignmentId}/files/{fileId}`

- Requires a Doctor token with the `NotDeleted` policy.
- No request body.

**Response Body Example (200 OK):**
```json
{
  "id": 12,
  "enrolledSubjectId": 4,
  "name": "Chapter 3 exercise",
  "description": "Solve problems 1 to 10. Show your work.",
  "submissionType": "File",
  "maxGrade": 15,
  "deadlineUtc": "2026-12-25T22:00:00Z",
  "driveFolderId": "1AbCdEfGhIjKlMnOpQrStUvWxYz012345",
  "addedDoctorId": 7,
  "addedLeaderId": null,
  "createdAtUtc": "2026-12-02T10:15:00Z",
  "files": []
}
```

**Valid input:**
- Caller is allowed to edit the assignment.
- `fileId` belongs to the given assignment's folder.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment and user profile are required.`
- 404 `AssignmentNotFound` — `The assignment could not be found.`
- 403 `NotAllowed` — `You are not allowed to edit this assignment.`
- 404 `FileNotFound` — `The file could not be found.`
- 400 `UploadFailed` — `The file could not be removed.` (Drive delete failed; the file row is kept)

**Explanation:**
- Deletes the file from Google Drive and removes its `Files` row. If the Drive file is already gone, removal continues.
- The assignment folder is never deleted, even if it becomes empty.
- The response is the full updated assignment, so the client can refresh its local state without a GET call.

---

### Student routes (added)

The same three endpoints exist under `/api/student`:

- `PUT /api/student/assignments/{assignmentId}`
- `POST /api/student/assignments/{assignmentId}/files`
- `DELETE /api/student/assignments/{assignmentId}/files/{fileId}`

They require a Student token and the caller must be a subject leader on the assignment's enrolled subject. Request/response bodies and error codes are the same, except 401 uses:

```json
{
  "errorCode": "InvalidProfile",
  "description": "No valid student profile is linked to this token."
}
```

---

### Notes

- **No breaking changes** to existing endpoints. The six routes above are new.
- A GET endpoint for reading and listing assignments was added later; see Assignment Reading below.
- A file added through `POST .../files` is provisional (`Used = false`) until confirmed by `PUT .../assignments/{assignmentId}`. If no edit confirms it within `FileSettings:UnusedLifetimeMinutes` (default 15 minutes), the recurring cleanup job deletes it from the database and Google Drive.
- Lowering `MaxGrade` clamps existing submission grades above the new max down to the new value.
- The deadline may stay the same or move later; it cannot move earlier than the currently stored deadline.

## Assignment Reading

Both routes are read-only. They return `404 AssignmentNotFound` when the assignment is missing **or** its enrolled
subject is soft-deleted. `gradingStatus` is one of `NoSubmissions` (no submission rows), `InGrade` (at least one
submission has no grade) or `Graded` (every submission has a grade).

### Read one assignment (added)

**API Endpoint:**
`GET /api/doctor/assignments/{assignmentId}`

- Requires a Doctor token with the `NotDeleted` policy (`Authorization: Bearer <accessToken>`).
- `{assignmentId}` is the assignment id, `>= 1`.

**Request Body:** None. No query parameters.

**Response Body Example (200 OK):**
```json
{
  "id": 12,
  "enrolledSubjectId": 4,
  "name": "Chapter 3 exercise",
  "description": "Solve problems 1 to 10.",
  "submissionType": "File",
  "maxGrade": 20,
  "deadlineUtc": "2026-12-20T22:00:00Z",
  "gradingStatus": "InGrade",
  "attachments": [
    {
      "fileId": 501,
      "fileName": "chapter-3.pdf",
      "sizeInBytes": 1048576,
      "mimeType": "application/pdf",
      "uploadedAtUtc": "2026-12-02T10:15:00Z",
      "webViewLink": "https://drive.google.com/file/d/1XyZaBcDeFgHiJkLmNoP/view"
    }
  ]
}
```

- `submissionType` is `"File"` or `"Image"`.
- `deadlineUtc` is UTC ISO-8601.
- `gradingStatus` is `"NoSubmissions"`, `"InGrade"` or `"Graded"`.
- `attachments` is `[]` when the assignment has no attachment folder, otherwise ordered by `fileId`.
- `enrolledSubjectId` is the enrolled-subject id, not the subject id.

**Valid input:**
- Caller is the owner doctor or an added doctor/TA of the assignment's enrolled subject.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment and user profile are required.` (`assignmentId` `< 1` or profile claim missing)
- 404 `AssignmentNotFound` — `The assignment could not be found.`
- 403 `NotAllowed` — `You are not allowed to view this assignment.`

**Student route (added):** `GET /api/student/assignments/{assignmentId}` requires a Student token and a `SubjectLeader` row on the subject. Body, status codes and error codes are the same, except the 401 body is
`{ "errorCode": "InvalidProfile", "description": "No valid student profile is linked to this token." }`.

**Explanation:**
- Returns everything needed to render the assignment screen: name, description, submission type, max grade, deadline, grading state and the attachment list.
- `gradingStatus` is computed per request from the assignment's submission rows.
- Open `webViewLink` directly; the server stores the Google Drive link.

---

### List a subject's assignments (added)

**API Endpoint:**
`GET /api/doctor/subjects/{enrolledSubjectId}/assignments`

- Requires a Doctor token with the `NotDeleted` policy.
- `{enrolledSubjectId}` is the enrolled-subject id, `>= 1` — not the subject id.

**Request Body:** None. No query parameters; the list is not paged.

**Response Body Example (200 OK):**
```json
[
  {
    "assignmentId": 12,
    "name": "Chapter 3 exercise",
    "submissionType": "File",
    "deadlineUtc": "2026-12-20T22:00:00Z",
    "maxGrade": 20,
    "submittedStudentsCount": 18,
    "acceptedStudentsCount": 25,
    "gradingStatus": "InGrade"
  },
  {
    "assignmentId": 9,
    "name": "Quiz 1",
    "submissionType": "Image",
    "deadlineUtc": "2026-12-10T18:00:00Z",
    "maxGrade": 10,
    "submittedStudentsCount": 0,
    "acceptedStudentsCount": 25,
    "gradingStatus": "NoSubmissions"
  }
]
```

- Ordered by creation time, newest first (`createdAtUtc` descending, then id descending); `createdAtUtc` itself is not returned.
- `submittedStudentsCount` is the number of submission rows for that assignment.
- `acceptedStudentsCount` is the number of accepted enrollments of the subject.
- `gradingStatus` uses the same three values as the read endpoint.

**Valid input:**
- Caller is the owner doctor or an added doctor/TA of the enrolled subject.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid subject and user profile are required.` (`enrolledSubjectId` `< 1`)
- 404 `SubjectNotFound` — `The subject could not be found.` (also when the subject is soft-deleted)
- 403 `NotAllowed` — `You are not allowed to list assignments for this subject.`

**Explanation:**
- Drives the assignments table of one subject; no paging, every assignment is returned.
- The student role has no equivalent list route; only the read-by-id route exists for students.
- `enrolledSubjectId` can be read from `GET /api/doctor/subjects/enrolled` (`subjectOwnerId`) or `GET /api/doctor/subjects/with-assignment-counts` (`enrolledSubjectId`).

---

### Notes for the frontend

- **No breaking changes.** Both routes are new and no existing response shape changed.
- `gradingStatus` is a string enum in every assignment response: `NoSubmissions`, `InGrade`, `Graded`.
- Do not confuse `enrolledSubjectId` with `subjectId`; every route in this section takes the enrolled-subject id.

---

## Assignment Submissions (Doctor)

Every accepted student of the subject produces a row, including students who never submitted. A submission row whose
student is not an accepted enrollment is ignored (not listed, not counted). Both endpoints return the same `summary`
and the same row shape; only the paging differs.

### List submissions with offset pagination (added)

**API Endpoint:**
`GET /api/doctor/assignments/{assignmentId}/submissions`

- Requires a Doctor token with the `NotDeleted` policy.
- Query parameters (both optional): `page` (default `1`, must be `>= 1`), `pageSize` (default `20`, must be `1..100`).

**Request Body:** None.

**Response Body Example (200 OK):**
```json
{
  "summary": {
    "totalStudents": 25,
    "submittedCount": 18,
    "gradedCount": 11
  },
  "page": 1,
  "pageSize": 20,
  "totalCount": 25,
  "items": [
    {
      "studentId": 44,
      "studentName": "adam",
      "studentCardId": "231600341",
      "submissionId": 503,
      "submittedAtUtc": "2026-12-19T21:40:00Z",
      "grade": 18.5,
      "gradingState": "Graded"
    },
    {
      "studentId": 43,
      "studentName": "mona",
      "studentCardId": "231600348",
      "submissionId": 502,
      "submittedAtUtc": "2026-12-18T09:05:00Z",
      "grade": null,
      "gradingState": "ToGrade"
    },
    {
      "studentId": 42,
      "studentName": "samlee",
      "studentCardId": "231600355",
      "submissionId": null,
      "submittedAtUtc": null,
      "grade": null,
      "gradingState": "NotSubmitted"
    }
  ]
}
```

- `summary.totalStudents` — accepted students of the subject.
- `summary.submittedCount` — those students who have a submission row.
- `summary.gradedCount` — those submissions whose grade is set.
- `totalCount` equals `summary.totalStudents` (every student is one row).
- `gradingState`: `"Graded"` (submitted and graded), `"ToGrade"` (submitted, no grade), `"NotSubmitted"` (no submission).
- `submissionId`, `submittedAtUtc` and `grade` are `null` for `NotSubmitted` rows.
- Order: submitted rows first, newest submission first (`submittedAtUtc` descending, then `submissionId` descending); then unsubmitted rows by `studentName` ascending, then `studentId` ascending.

**Valid input:**
- Caller is the owner doctor or an added doctor/TA of the assignment's enrolled subject.
- `page >= 1` and `pageSize` in `1..100`.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment and user profile are required.`
- 400 `InvalidRequest` — `The page number must be at least 1.`
- 400 `InvalidRequest` — `The page size must be between 1 and 100.`
- 404 `AssignmentNotFound` — `The assignment could not be found.` (also when the subject is soft-deleted)
- 403 `NotAllowed` — `You are not allowed to view the submissions of this assignment.`

**Explanation:**
- Use this when the UI needs page numbers or a total row count.
- A page beyond the end returns an empty `items` array, not an error.
- Because it is offset-based, rows can shift between pages if a submission is created while the user is paging.

---

### List submissions with keyset pagination (added)

**API Endpoint:**
`GET /api/doctor/assignments/{assignmentId}/submissions/keyset`

- Requires a Doctor token with the `NotDeleted` policy.
- Query parameters (both optional): `pageSize` (default `20`, must be `1..100`), `cursor` (omit for the first page; otherwise the exact `nextCursor` from the previous response).

**Request Body:** None.

**Response Body Example (200 OK):**
```json
{
  "summary": {
    "totalStudents": 25,
    "submittedCount": 18,
    "gradedCount": 11
  },
  "pageSize": 20,
  "hasMore": true,
  "nextCursor": "eyJhIjoxMiwiYiI6MCwidCI6IjIwMjYtMTItMTlUMjE6NDA6MDAiLCJpIjo1MDN9",
  "items": [
    {
      "studentId": 44,
      "studentName": "adam",
      "studentCardId": "231600341",
      "submissionId": 503,
      "submittedAtUtc": "2026-12-19T21:40:00Z",
      "grade": 18.5,
      "gradingState": "Graded"
    }
  ]
}
```

- Same `summary`, row shape, order and `gradingState` values as the offset endpoint.
- `hasMore` is `true` when another page exists; `nextCursor` is `null` on the last page.
- `nextCursor` is opaque: send it back unchanged as `cursor`. It carries the assignment id and the last sort position; it is not signed or expiring.

**Valid input:**
- Caller is the owner doctor or an added doctor/TA of the assignment's enrolled subject.
- `pageSize` in `1..100`; `cursor` omitted or the exact token returned by the previous call.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment and user profile are required.`
- 400 `InvalidRequest` — `The page size must be between 1 and 100.`
- 400 `InvalidRequest` — `A valid cursor is required.` (malformed cursor, or a cursor issued for another assignment)
- 404 `AssignmentNotFound` — `The assignment could not be found.`
- 403 `NotAllowed` — `You are not allowed to view the submissions of this assignment.`

**Explanation:**
- Use this for long lists and infinite scroll: rows stay stable while new submissions arrive.
- Keep the returned `nextCursor` client-side per list; do not reconstruct or decode it.
- Stop when `hasMore` is `false`.

---

### Notes for the frontend

- **No breaking changes.** Both submissions routes are new.
- `summary` is repeated on every page of both endpoints, so the header counters need no extra call.
- Counts only include accepted students of the subject; a student removed from the enrollment disappears from the list and the counts.
- Maximum `pageSize` is 100; larger values are rejected with 400 rather than clamped.
- Creating an assignment now also queues a background email to accepted students. There is no API change for it: `POST .../assignments` still returns `201` and the same body, and a failed email never fails the request.

---

## Assignment Submission Grading (Doctor)

Doctor/TA routes to open one student's submission and grade it. The client needs three ids: `assignmentId`, plus
either `submissionId` (from the submissions list) or `studentId`. Read the assignment's `maxGrade` from
`GET /api/doctor/assignments/{assignmentId}` — it is **not** returned here.

All three routes require a Doctor token with the `NotDeleted` policy. An added TA on the subject may call them too.

### Read one submission by submission id (added)

**API Endpoint:**
`GET /api/doctor/assignments/{assignmentId}/submissions/{submissionId}`

- `{assignmentId}` and `{submissionId}` are numbers, `>= 1`.
- No request body, no query parameters.

**Response Body Example (200 OK):**
```json
{
  "studentId": 42,
  "studentName": "samlee",
  "studentCardId": "231600348",
  "subjectName": "Embedded Systems",
  "assignmentName": "Chapter 3 exercise",
  "submissionId": 501,
  "submittedAtUtc": "2026-12-19T21:40:00Z",
  "grade": 18.5,
  "feedback": "Good work, fix question 4.",
  "gradingState": "Graded",
  "files": [
    {
      "fileId": 601,
      "fileName": "answers.pdf",
      "sizeInBytes": 524288,
      "mimeType": "application/pdf",
      "uploadedAtUtc": "2026-12-19T21:39:00Z",
      "webViewLink": "https://drive.google.com/file/d/1XyZaBcDeFgHiJkLmNoP/view"
    }
  ]
}
```

- `gradingState`: `"Graded"`, `"ToGrade"` or `"NotSubmitted"`.
- `grade` and `feedback` are `null` when the submission is not graded yet.
- `files` is `[]` until the student submission-upload feature exists.
- `enrolledSubjectId`, `maxGrade` and the Drive folder id are **not** returned.
- The route is submission-keyed: a student who did not submit has no `submissionId` here (use the student route below).

**Valid input:**
- Caller is the owner doctor or an added doctor/TA of the assignment's enrolled subject.
- The submission exists, belongs to `assignmentId`, and belongs to an accepted student.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment, submission and user profile are required.`
- 404 `AssignmentNotFound` — `The assignment could not be found.` (also when the subject is soft-deleted)
- 403 `NotAllowed` — `You are not allowed to view the submissions of this assignment.`
- 404 `SubmissionNotFound` — `The submission could not be found.` (missing, another assignment, not an accepted student)

**Explanation:**
- Use after the student clicks a submitted row in the submissions list.
- `webViewLink` opens the student's file directly.

---

### Read one student's submission detail — works for “not submitted” too (added)

**API Endpoint:**
`GET /api/doctor/assignments/{assignmentId}/students/{studentId}`

- `{studentId}` is the student profile id (`studentId` from the submissions list), `>= 1`.
- No request body, no query parameters.

**Response Body Example — student did not submit (200 OK):**
```json
{
  "studentId": 42,
  "studentName": "samlee",
  "studentCardId": "231600355",
  "subjectName": "Embedded Systems",
  "assignmentName": "Chapter 3 exercise",
  "submissionId": null,
  "submittedAtUtc": null,
  "grade": null,
  "feedback": null,
  "gradingState": "NotSubmitted",
  "files": []
}
```

The body shape is identical to the submission route; a submitted student returns exactly the same fields as above.

- `submissionId`, `submittedAtUtc`, `grade`, `feedback` are `null` and `files` is `[]` for `NotSubmitted`.
- A student who is not an accepted enrollment of the subject is not found.

**Valid input:**
- Caller is the owner doctor or an added doctor/TA of the assignment's enrolled subject.
- The student is an accepted enrollment of the subject.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment, student and user profile are required.`
- 404 `AssignmentNotFound` — `The assignment could not be found.`
- 403 `NotAllowed` — `You are not allowed to view the submissions of this assignment.`
- 404 `StudentNotFound` — `The student could not be found.`

**Explanation:**
- Use for every row of the submissions list, including `NotSubmitted` rows, so one GET works for the whole screen.
- Grading is impossible on a `NotSubmitted` row (there is no submission id); hide the grade form in that state.

---

### Grade a submission and email the student (added)

**API Endpoint:**
`PUT /api/doctor/assignments/{assignmentId}/submissions/{submissionId}/grade`

- `Content-Type: application/json`.
- `{submissionId}` must be a real submission id from the read route/list.

**Request Body Example:**
```json
{
  "grade": 18.5,
  "feedback": "Good work, fix question 4."
}
```

- `grade`: number, **required**. Must be greater than `0`, at most the assignment's `maxGrade`, and have at most **2 decimals**.
- `feedback`: string, **optional**. Trimmed; blank becomes `null`. Maximum 2000 characters.
- Re-grading is allowed; it overwrites the previous grade and feedback.

**Response Body Example (200 OK):**
```json
{
  "studentId": 42,
  "studentName": "samlee",
  "studentCardId": "231600348",
  "subjectName": "Embedded Systems",
  "assignmentName": "Chapter 3 exercise",
  "submissionId": 501,
  "submittedAtUtc": "2026-12-19T21:40:00Z",
  "grade": 18.5,
  "feedback": "Good work, fix question 4.",
  "gradingState": "Graded",
  "files": [
    {
      "fileId": 601,
      "fileName": "answers.pdf",
      "sizeInBytes": 524288,
      "mimeType": "application/pdf",
      "uploadedAtUtc": "2026-12-19T21:39:00Z",
      "webViewLink": "https://drive.google.com/file/d/1XyZaBcDeFgHiJkLmNoP/view"
    }
  ]
}
```

- The response is the updated detail, so the client can refresh its row/state without a follow-up GET.
- `gradingState` becomes `"Graded"`.

**Valid input:**
- Caller is the owner doctor or an added doctor/TA of the assignment's enrolled subject.
- Submission exists and belongs to the assignment.
- `0 < grade <= maxGrade`, at most 2 decimals; `feedback` at most 2000 characters.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment, submission and user profile are required.`
- 404 `AssignmentNotFound` — `The assignment could not be found.`
- 403 `NotAllowed` — `You are not allowed to view the submissions of this assignment.`
- 404 `SubmissionNotFound` — `The submission could not be found.` (also returned when grading a `NotSubmitted` student)
- 400 `InvalidGrade` — `The grade must be greater than 0, at most the maximum grade, and have at most two decimals.`
- 400 `InvalidRequest` — `The feedback must be at most 2000 characters.`

**Explanation:**
- Send `grade` as a number; `18.50` and `18.5` are accepted, `18.555` is rejected.
- The student receives an email: subject `Submission graded: {AssignmentName} - {SubjectName}`, containing the grade,
  the max grade and the feedback. The email is queued in the background; a mail failure never fails this request.
- No email is sent when the student's email is unconfirmed or the subject is soft-deleted.
- Validate `grade <= maxGrade` client-side too (load `maxGrade` from `GET /api/doctor/assignments/{assignmentId}`) to
  avoid a 400.

---

### Notes for the frontend

- **No breaking changes.** All three routes are new.
- **Do not expect `maxGrade` in these responses** — call `GET /api/doctor/assignments/{assignmentId}` for it.
- `gradingState` uses the same strings as the submissions list: `Graded`, `ToGrade`, `NotSubmitted`.
- Error body shape is always `{ "errorCode": "...", "description": "..." }` on these routes.
- Grade is a decimal with at most 2 places; re-grading replaces the stored value with no history kept.

---

## File Downloads (Doctor & Student)

The API now streams the file bytes itself. The client no longer needs to rely on the Google Drive `webViewLink`
(which was never shared), and does not need a Google account.

All four routes return the **raw file** on success, not JSON:

- `200 OK`
- `Content-Type` = the stored file MIME type (`application/octet-stream` when unknown)
- `Content-Disposition: attachment; filename="<original file name>"`
- Body = the file bytes

Fetch them with `responseType: "blob"` (axios) or `res.blob()` (fetch), then trigger the browser download with the
`filename` from the header.

### Download an assignment attachment (added)

**API Endpoint (student):**
`GET /api/student/subjects/{enrolledSubjectId}/files/{fileId}/download`

- Requires a Student token.
- `{enrolledSubjectId}` is the enrolled-subject id (not the subject id), `>= 1`.
- `{fileId}` is the `fileId` returned in the assignment `attachments` list, `>= 1`.

**API Endpoint (doctor / TA):**
`GET /api/doctor/subjects/{enrolledSubjectId}/files/{fileId}/download`

- Requires a Doctor token with the `NotDeleted` policy. Owner doctor or added doctor/TA on the subject.

**Request Body:** None. No query parameters.

**Response (200 OK):** binary, not JSON:
```http
HTTP/1.1 200 OK
Content-Type: application/pdf
Content-Disposition: attachment; filename="chapter-3.pdf"
Content-Length: 1048576
```

The body is the file bytes; there is no JSON example.

**Valid input:**
- Student route: the caller has an **accepted** enrollment on that enrolled subject.
- Doctor route: the caller is the subject owner or an added doctor/TA.
- The file belongs to the folder of an assignment of that enrolled subject.

**Invalid input (same error body `{ "errorCode", "description" }` as the other routes):**
- 401 `InvalidProfile` — `No valid student profile is linked to this token.` / `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid subject, file and user profile are required.` (an id `< 1`)
- 404 `FileNotFound` — `The file could not be found.` (wrong file, another subject, no longer attached, deleted on Drive)
- 403 `NotAllowed` — `You are not allowed to download this file.`
- 400 `DownloadFailed` — `The file could not be downloaded.` (Drive failure)

**Explanation:**
- Use the `fileId` from `GET /api/doctor/assignments/{assignmentId}` → `attachments[].fileId` (the student read route
  returns the same `attachments` shape).
- The id belongs to the enrollment, so a file from another subject returns `FileNotFound`.

---

### Download a submission file (added)

**API Endpoint (doctor / TA):**
`GET /api/doctor/submissions/{submissionId}/files/{fileId}/download`

- Requires a Doctor token with the `NotDeleted` policy. Owner doctor or added doctor/TA on the assignment's subject.

**API Endpoint (student):**
`GET /api/student/submissions/{submissionId}/files/{fileId}/download`

- Requires a Student token. Only the student who owns that submission may call it.

- `{submissionId}` is `submissionId` from the submissions list / detail response.
- `{fileId}` is `files[].fileId` from `GET /api/doctor/assignments/{assignmentId}/submissions/{submissionId}` (or the
  student detail route).

**Request Body:** None. No query parameters.

**Response (200 OK):** binary, not JSON:
```http
HTTP/1.1 200 OK
Content-Type: application/pdf
Content-Disposition: attachment; filename="answers.pdf"
Content-Length: 524288
```

The body is the file bytes; there is no JSON example.

**Valid input:**
- Doctor route: the caller is the subject owner or an added doctor/TA.
- Student route: `submission.studentId` equals the caller's profile id.
- The file belongs to that submission's folder.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.` / `No valid student profile is linked to this token.`
- 400 `InvalidRequest` — `A valid submission, file and user profile are required.`
- 404 `SubmissionNotFound` — `The submission could not be found.` (also when the subject is soft-deleted)
- 403 `NotAllowed` — `You are not allowed to download this file.`
- 404 `FileNotFound` — `The file could not be found.` (file not in that submission's folder, or gone on Drive)
- 400 `DownloadFailed` — `The file could not be downloaded.`

**Explanation:**
- The route is keyed by `submissionId` + `fileId`; the assignment id is not needed.
- Authorization runs before the file lookup, so a non-member gets `403`, never a hint about file existence.
- A submission currently has no uploaded files, so expect `files: []` and no `fileId` to pass until the student
  submission-upload feature ships.

---

### Notes for the frontend

- **No breaking changes.** All four routes are new.
- Success is not JSON — handle a binary response and read the file name from `Content-Disposition`.
- Errors are JSON, so branch on the response `Content-Type` (or the HTTP status) before parsing.
- Files are at most 25 MB (upload limit); the server buffers them, so downloads are bounded.
- No Drive sharing or Google login is involved; the server fetches with its own credential.

---

## Assignment Delete, Name Uniqueness & Soft-Deleted Subject Guard

### Delete an assignment (added)

**API Endpoint:**
`DELETE /api/doctor/assignments/{assignmentId}`

- Requires a Doctor token with the `NotDeleted` policy.
- `{assignmentId}` is a long `>= 1`.

**Request Body:** None. No query parameters.

**Response (204 No Content):** empty body.

**Valid input:**
- The caller is the subject owner doctor or an added doctor/TA (`SubjectDoctorMember`, Doctor or TA role) on the assignment's enrolled subject.
- The assignment exists and is not already deleted.

**Invalid input:**
- 401 `InvalidProfile` — `No valid doctor profile is linked to this token.`
- 400 `InvalidRequest` — `A valid assignment and user profile are required.` (an id `< 1`)
- 404 `AssignmentNotFound` — `The assignment could not be found.` (missing or already soft-deleted)
- 403 `NotAllowed` — `You are not allowed to delete this assignment.`

**Explanation:**
- This is a **soft delete**. The assignment folder, files, submissions and grades are kept in the database, but the assignment disappears from read/list/submission/grading/download routes and returns the same "not found" shape as a missing assignment.
- No Drive file/folder is deleted and no email is sent.
- After deletion, the same assignment name can be reused for a new assignment in the same subject.

---

### Assignment name uniqueness on create (edited behavior)

**Affects:** `POST /api/doctor/assignments` and `POST /api/student/assignments`.

**New invalid input:**
- 400 `DuplicateAssignmentName` — `An assignment with this name already exists in this subject.`

```json
{
  "errorCode": "DuplicateAssignmentName",
  "description": "An assignment with this name already exists in this subject."
}
```

**Explanation:**
- Assignment names must be unique per enrolled subject among non-deleted assignments. The comparison follows the database default collation (case-insensitive in the normal SQL Server setup, so `Math` and `math` collide).
- A soft-deleted assignment frees its name for reuse.

---

### Soft-deleted enrolled subject guard (edited behavior)

**Affects:**
- `POST /api/doctor/assignments`, `POST /api/student/assignments`
- `PUT /api/doctor/assignments/{assignmentId}`, `PUT /api/student/assignments/{assignmentId}`
- `POST /api/doctor/assignments/{assignmentId}/files`, `POST /api/student/assignments/{assignmentId}/files`
- `DELETE /api/doctor/assignments/{assignmentId}/files/{fileId}`, `DELETE /api/student/assignments/{assignmentId}/files/{fileId}`

**New invalid input (for these routes, when the enrolled subject is soft-deleted):**
- 404 `SubjectNotFound` — `The subject could not be found.`

**Explanation:**
- If the enrolled subject was soft-deleted, these create/edit/attachment-mutation routes now reject the request as `SubjectNotFound`, the same as a missing subject. The enrolled subject does not need to be "open", but it must not be soft-deleted.
- Pre-create attachment upload (`POST /api/doctor/files`, `POST /api/student/files`) is unchanged; a pending upload into a soft-deleted subject may still upload, but creating the assignment from it will be rejected and the pending folder will be cleaned up by the existing cleanup job.

---

### Notes for the frontend

- **No breaking route or field changes.** The delete route is new; `DuplicateAssignmentName` is a new possible 400 error on create; `SubjectNotFound` is a new possible 404 on edit/add-file/remove-file when the enrolled subject is soft-deleted.
- Handle `DuplicateAssignmentName` on the create-assignment form as a name conflict.
- After a successful delete (`204`), remove the assignment from the list/detail cache; its detail/download/grading routes will return `404 AssignmentNotFound`.

---

(Last updated: 2026-12-03)
