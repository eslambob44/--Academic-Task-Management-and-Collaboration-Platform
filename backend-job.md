# Backend-only Features Pending Frontend Integration

---

## AI Grading for Assignments (added)

Doctors can upload a model answer, set grading preferences, start an AI grading job, poll its status, and receive a PDF report with grades via email when it completes.

### Upload model answer file (added)

**API Endpoint:**
`POST /api/doctor/assignments/{assignmentId}/ai-grading/upload`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).
- Subject to the global rate limiter (1000 req/min per user/IP) and the `AuthPolicy` auth limiter (5 req/min per IP on auth-sensitive endpoints).
- Path parameter: `assignmentId` (long).
- **Request Body:** multipart/form-data with a single file field named `file`.

- The doctor must be a member/owner of the assignment's subject.
- The uploaded file is stored on Google Drive via the file service; a `FileRecord` row is created linking the file to the assignment's drive folder.
- Returns the uploaded file metadata including `fileId`, which the frontend must pass in the preferences step.

**Response Body Example (200 OK):**
```json
{
  "uploadId": "drv_xyz123",
  "driveFolderId": "folder_abc",
  "fileId": 42,
  "fileName": "Model Answer - Sheet 9.pdf",
  "sizeInBytes": 1048576,
  "webViewLink": "https://drive.google.com/file/d/...",
  "fileCount": 1
}
```

**Valid input:**
- Valid Doctor token with `profileId` claim.
- `assignmentId`: positive long referencing an existing assignment.
- `file`: non-empty file (PDF or document).

**Invalid input:**
- 400 `InvalidRequest` — file is missing or empty.
- 401 `InvalidProfile` — missing/invalid `profileId` claim.
- 403 `Forbidden` — doctor is not a member/owner of the assignment's subject.
- 404 `NotFound` — assignment not found.

**Explanation:**
- First step of the doctor workflow: upload → set preferences → start job → poll → receive email with PDF.
- The frontend receives `fileId` and must include it in the preferences request body.

### Set AI grading preferences (added)

**API Endpoint:**
`POST /api/doctor/assignments/{assignmentId}/ai-grading`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).
- Path parameter: `assignmentId` (long).
- **Request Body:**
```json
{
  "doctorInstructions": "Grade strictly on correctness; partial credit for attempted steps.",
  "modelAnswerFileId": 42
}
```

- `doctorInstructions` (optional) — free-text grading rubric/instructions passed to the AI model.
- `modelAnswerFileId` (optional) — the `fileId` returned from the upload step; references a `FileRecord` row whose `DriveFileId` is used to download the model answer directly from Google Drive during grading.

**Response Body Example (200 OK):**
```json
{
  "id": 7,
  "assignmentId": 15,
  "doctorInstructions": "Grade strictly on correctness; partial credit for attempted steps.",
  "modelAnswerFileId": 42
}
```

**Valid input:**
- Valid Doctor token with `profileId` claim.
- `assignmentId`: positive long referencing an existing assignment the doctor manages.
- `doctorInstructions`: optional string.
- `modelAnswerFileId`: optional positive long referencing an existing `FileRecord` (validated by a simple ID-exists check, no folder ownership check).

**Invalid input:**
- 400 `InvalidRequest` — invalid assignment or doctor ID.
- 401 `InvalidProfile` — missing/invalid `profileId` claim.
- 403 `Forbidden` — doctor is not allowed to manage AI grading preferences for this assignment.
- 404 `NotFound` — assignment not found.

**Explanation:**
- Creates or updates the `AssignmentAiGradingPreference` row (one per assignment).
- The stored `modelAnswerFileId` is used later by the grading job to download the model answer from Drive.

### Start AI grading job (added)

**API Endpoint:**
`POST /api/doctor/assignments/{assignmentId}/ai-grading/start`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).
- Path parameter: `assignmentId` (long).
- **Request Body:** None.

- Creates a grading job (`AssignmentAiGradingJob`) with status `Created` and enqueues it via Hangfire for background processing.
- Fails with 409 if another incomplete grading job already exists for this assignment (no concurrent incomplete jobs per assignment).

**Response Body Example (202 Accepted):**
```json
{
  "jobId": 104
}
```

**Valid input:**
- Valid Doctor token with `profileId` claim.
- `assignmentId`: positive long referencing an existing assignment with preferences configured.

**Invalid input:**
- 401 `InvalidProfile` — missing/invalid `profileId` claim.
- 403 `Forbidden` — doctor is not allowed to manage this assignment.
- 404 `NotFound` — assignment not found or no grading preferences configured.
- 409 `JobAlreadyExists` — a grading job is already in progress for this assignment.

**Explanation:**
- Returns immediately with a `jobId`; the frontend polls status using the job endpoint.
- Actual grading runs asynchronously in the background (batch of 50 submissions per AI session, AI service fallback on failure, 1-hour timeout).
- On completion, a PDF report is emailed to the doctor.

### Get job status (added)

**API Endpoint:**
`GET /api/doctor/ai-grading/jobs/{jobId}`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).
- Path parameter: `jobId` (long).
- **Request Body:** None.

**Response Body Example (200 OK):**
```json
{
  "id": 104,
  "assignmentId": 15,
  "status": 2,
  "createdAtUtc": "2026-12-11T14:30:00Z",
  "submissionGradesCount": 25,
  "errorMessage": null
}
```

- `status` is an integer matching `AiGradingJobStatus`: `Created = 0`, `Pending = 1`, `Completed = 2`, `Failed = 3`.
- `submissionGradesCount` is the number of submissions graded so far.
- `errorMessage` is populated only when status is `Failed`.

**Valid input:**
- Valid Doctor token with `profileId` claim.
- `jobId`: positive long referencing a job the doctor owns (via its assignment).

**Invalid input:**
- 400 `InvalidRequest` — `jobId` ≤ 0.
- 401 `InvalidProfile` — missing/invalid `profileId` claim.
- 403 `Forbidden` — doctor does not own the job's assignment.
- 404 `NotFound` — job or assignment not found.

**Explanation:**
- Poll this endpoint until `status` is `Completed` or `Failed`.
- When `Completed`, the doctor will receive an email with the PDF report attached (subject line includes the subject name).

---

### Backend implementation details (for reference)

- **Model:** `gemini-3-flash-preview` (resolved via the `"flash"` alias mapping to `FlashModel` in `clsGeminiService`).
- **Batch:** 50 submissions per AI session.
- **Timeout:** 1 hour per job.
- **Fallback:** AI service fallback on failure with mid-batch recovery.
- **File download:** model answer downloaded directly from Google Drive using `DriveFileId` from the `FileRecord` row (no folder ownership check).
- **PDF:** single-page report with a table of `#`, `Student Name`, `Grade`, plus a summary section (Total Graded, Average, Minimum, Maximum).
- **Email:** PDF attached; body includes the subject name and submission count; sender uses `IEmailSender.SendAsync` with attachment overload.

---

(Last updated: 2026-12-11)
