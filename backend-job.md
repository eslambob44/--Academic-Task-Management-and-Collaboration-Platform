# Backend-only Features Pending Frontend Integration

---

## Student Enrolled Subjects Listing

The student can now list all enrolled subjects (subject offerings) with filters by subject name, department, and enrollment status.

### List enrolled subjects (added)

**API Endpoint:**
`GET /api/student/enrolled-subjects`

- Requires a Student token (`Authorization: Bearer <accessToken>`).
- Query parameters (all optional):
  - `name` — filter by subject name (substring match, case-insensitive).
  - `departmentIds` — comma-separated department IDs (e.g., `1,3,5`).
  - `status` — one of `not-joined-yet`, `requested`, `joined`.

**Request Body:** None.

**Response Body Example (200 OK):**
```json
[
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
- `name`: any string (trimmed).
- `departmentIds`: comma-separated list of positive integers; invalid/non-numeric entries are ignored.
- `status`: exactly `not-joined-yet`, `requested`, or `joined` (case-insensitive).

**Invalid input:**
- 401 `InvalidProfile` — `No valid student profile is linked to this token.` (missing/invalid `profileId` claim).

**Explanation:**
- Returns **all** enrolled subjects (subject offerings), not only those the student has joined. The status tells the UI which ones the student has requested, joined, or not yet joined.
- Department filter matches subjects that belong to any of the given department IDs.
- The student's own enrollment status is computed from `StudentSubjectEnrollments` for that student.
- Use this to build the student's "my subjects" dashboard with tabs for each status.
- No pagination — the full list is returned. If the list grows large, pagination may be added later.

---

## Student Assignment Listing

Students can now list assignments from their accepted enrolled subjects with filtering by assignment name, enrolled subject, and submission status.

### List student assignments (added)

**API Endpoint:**
`GET /api/student/assignments`

- Requires a Student token (`Authorization: Bearer <accessToken>`).
- Query parameters (all optional):
  - `assignmentName` — filter by assignment name (substring match, case-insensitive).
  - `enrolledSubjectId` — filter by specific enrolled subject ID.
  - `status` — one of `ToDo`, `Submitted`, `Graded` (case-insensitive, corresponds to the enum values).

**Request Body:** None.

**Response Body Example (200 OK):**
```json
[
  {
    "assignmentId": 10,
    "assignmentName": "Homework 1",
    "subjectName": "Mathematics 101",
    "deadlineUtc": "2026-12-15T23:59:00Z",
    "maxGrade": 100.0,
    "status": "ToDo",
    "submissionAttachments": null,
    "grade": null,
    "feedback": null
  },
  {
    "assignmentId": 11,
    "assignmentName": "Lab Report",
    "subjectName": "Physics 101",
    "deadlineUtc": "2026-12-10T23:59:00Z",
    "maxGrade": 50.0,
    "status": "Submitted",
    "submissionAttachments": [
      {
        "fileId": 100,
        "fileName": "lab_report.pdf",
        "sizeInBytes": 102400,
        "mimeType": "application/pdf",
        "uploadedAtUtc": "2026-12-05T10:30:00Z",
        "webViewLink": "https://drive.google.com/file/100"
      }
    ],
    "grade": null,
    "feedback": null
  },
  {
    "assignmentId": 12,
    "assignmentName": "Final Project",
    "subjectName": "Chemistry 101",
    "deadlineUtc": "2026-12-20T23:59:00Z",
    "maxGrade": 200.0,
    "status": "Graded",
    "submissionAttachments": [
      {
        "fileId": 101,
        "fileName": "project.zip",
        "sizeInBytes": 512000,
        "mimeType": "application/zip",
        "uploadedAtUtc": "2026-12-04T15:00:00Z",
        "webViewLink": "https://drive.google.com/file/101"
      }
    ],
    "grade": 185.5,
    "feedback": "Excellent work!"
  }
]
```

- `status` values (from the student's perspective):
  - `ToDo` — no submission exists for this assignment.
  - `Submitted` — submission exists but no grade yet.
  - `Graded` — submission has been graded (grade and feedback present).
- Only assignments from **accepted** enrollments (`IsAccepted = true`) are returned.
- Non-deleted assignments, subjects, and enrolled subjects only.
- `submissionAttachments` is populated when status is `Submitted` or `Graded`.
- `grade` and `feedback` are populated only when status is `Graded`.
- Ordered by `deadlineUtc` descending, then `assignmentId` descending.

**Valid input:**
- Valid Student token with `profileId` claim.
- `assignmentName`: any string (trimmed).
- `enrolledSubjectId`: positive integer.
- `status`: exactly `ToDo`, `Submitted`, or `Graded` (case-insensitive).

**Invalid input:**
- 401 `InvalidProfile` — `No valid student profile is linked to this token.` (missing/invalid `profileId` claim).

**Explanation:**
- Returns assignments only from enrolled subjects where the student has an **accepted** enrollment (`IsAccepted = true`).
- The `status` is computed from the student's submission state:
  - `ToDo` = no submission row exists.
  - `Submitted` = submission exists, `Grade` is null.
  - `Graded` = submission exists, `Grade` has a value.
- Filters can be combined (e.g., `?assignmentName=lab&enrolledSubjectId=5&status=Submitted`).
- No pagination — full list returned.

---

### Get assignment info (added)

**API Endpoint:**
`GET /api/student/assignments/{assignmentId}`

- Requires a Student token (`Authorization: Bearer <accessToken>`).
- Path parameter: `assignmentId` (long).
- The student must have an **accepted** enrollment (`IsAccepted = true`) in the subject this assignment belongs to.

**Request Body:** None.

**Response Body Example (200 OK):**
```json
{
  "assignmentId": 10,
  "assignmentName": "Homework 1",
  "subjectName": "Mathematics 101",
  "createdBy": "dr.smith",
  "description": "Complete exercises 1-10",
  "submissionType": "File",
  "maxGrade": 100.0,
  "deadlineUtc": "2026-12-15T23:59:00Z",
  "attachments": [
    {
      "fileId": 100,
      "fileName": "homework.pdf",
      "sizeInBytes": 51200,
      "mimeType": "application/pdf",
      "uploadedAtUtc": "2026-12-05T10:00:00Z",
      "webViewLink": "https://drive.google.com/file/100"
    }
  ]
}
```

- `createdBy` — the `UserName` of the doctor or student leader who created the assignment (from `AddedDoctor.User.UserName` or `AddedLeader.User.UserName`).
- `submissionType` — `File` or `Image` (enum, serialized as string).
- `attachments` — assignment files from the assignment's drive folder (empty array if none).

**Valid input:**
- Valid Student token with `profileId` claim.
- `assignmentId`: positive integer (path parameter).
- Student must be enrolled (`IsAccepted = true`) in the assignment's enrolled subject.

**Invalid input:**
- 401 `InvalidProfile` — `No valid student profile is linked to this token.` (missing/invalid `profileId` claim).
- 400 `InvalidRequest` — `A valid assignment and student ID are required.` (assignmentId ≤ 0).
- 404 `AssignmentNotFound` — `The assignment could not be found or you are not enrolled in this subject.` (assignment doesn't exist, is deleted, or student not accepted in that subject).

**Explanation:**
- Returns detailed assignment info for a specific assignment the student has access to (via accepted enrollment).
- The `createdBy` field shows who created the assignment (doctor or student leader).
- Attachments are the assignment files uploaded by the creator (from the assignment's drive folder), not the student's submission files.
- Use this endpoint when the student clicks on an assignment from the list to see full details before submitting.

---

### Upload files for assignment (added)

**API Endpoint:**
`POST /api/student/assignments/{assignmentId}/upload`

- Requires a Student token (`Authorization: Bearer <accessToken>`).
- Path parameter: `assignmentId` (long).
- The student must have an **accepted** enrollment (`IsAccepted = true`) in the subject this assignment belongs to.
- Creates a temporary upload session (folder) that can later be used with the submit endpoint.
- **You generate the `uploadId`** — it's a GUID string you create client-side.

**Request (multipart/form-data):**
- `uploadId` (string, required) — your generated GUID (e.g., `a1b2c3d4-e5f6-7890-abcd-ef1234567890`)
- `file` (IFormFile, required) — the file to upload

**Response Body Example (200 OK):**
```json
{
  "uploadId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
  "driveFolderId": "drive-folder-abc123",
  "fileId": 200,
  "fileName": "homework_solution.pdf",
  "sizeInBytes": 204800,
  "mimeType": "application/pdf",
  "webViewLink": "https://drive.google.com/file/200",
  "fileCount": 1
}
```

- Files are stored in Google Drive at: `rootFolder/subjectName/Assignments/assignmentName/pending-uploadId/`
- Call this endpoint multiple times with the same `uploadId` to add multiple files to the same upload session.
- Maximum 10 files per upload session.

**Valid input:**
- Valid Student token with `profileId` claim.
- `assignmentId`: positive integer (path parameter).
- `uploadId`: valid GUID string (generated client-side).
- `file`: valid file (max 25 MB, allowed extensions: .jpg, .jpeg, .png, .gif, .webp, .pdf, .doc, .docx, .xls, .xlsx, .ppt, .pptx, .txt, .zip).
- Student must be enrolled (`IsAccepted = true`) in the assignment's enrolled subject.
- Assignment must exist and not be deleted.

**Invalid input:**
- 401 `InvalidProfile` — `No valid student profile is linked to this token.` (missing/invalid `profileId` claim).
- 400 `InvalidRequest` — `A valid assignment and user profile are required.` / `A valid upload ID is required.` / `A valid file is required.` / `The file size could not be determined.`
- 400 `FileTooLarge` — `The file exceeds the 25 MB limit.`
- 400 `UnsupportedFileType` — `This file type is not allowed.`
- 403 `NotAllowed` — `You are not enrolled in this subject.`
- 404 `AssignmentNotFound` — `The assignment could not be found.` / `The subject could not be found.`
- 409 `UploadSubjectMismatch` — `This upload belongs to another subject.`
- 409 `UploadAlreadyUsed` — `This upload has already been used.`
- 409 `TooManyFiles` — `An upload can contain at most 10 files.`

**Explanation:**
- Creates a temporary upload folder specific to the assignment.
- The `uploadId` links multiple file uploads together into one session.
- After uploading all files, use the same `uploadId` with `POST /api/student/assignments/{assignmentId}/submit` to submit.
- The folder path follows: `rootFolder/subjectName/Assignments/assignmentName/pending-uploadId/`

---

## Student Assignment Submission & Edit

Students can now submit assignments and edit their submissions (add/remove files) before the deadline.

### Submit assignment (added)

**API Endpoint:**
`POST /api/student/assignments/{assignmentId}/submit`

- Requires a Student token (`Authorization: Bearer <accessToken>`).
- Path parameter: `assignmentId` (long).
- The student must have an **accepted** enrollment (`IsAccepted = true`) in the subject this assignment belongs to.
- Student must upload files first using `POST /api/student/files` with an `uploadId`, then reference that `uploadId` when submitting.

**Request Body:**
```json
{
  "uploadId": "a1b2c3d4-e5f6-7890-abcd-ef1234567890"
}
```

**Response Body Example (200 OK):**
```json
{
  "submissionId": 100,
  "assignmentId": 10,
  "submittedAtUtc": "2026-12-05T14:30:00Z",
  "status": "Submitted",
  "files": [
    {
      "fileId": 200,
      "fileName": "homework_solution.pdf",
      "sizeInBytes": 204800,
      "mimeType": "application/pdf",
      "uploadedAtUtc": "2026-12-05T14:25:00Z",
      "webViewLink": "https://drive.google.com/file/200"
    },
    {
      "fileId": 201,
      "fileName": "diagram.png",
      "sizeInBytes": 512000,
      "mimeType": "image/png",
      "uploadedAtUtc": "2026-12-05T14:28:00Z",
      "webViewLink": "https://drive.google.com/file/201"
    }
  ]
}
```

- `status` is always `Submitted` on successful submission.
- `files` contains all files from the upload session.
- Files are stored in Google Drive at: `rootFolder/subjectName/assignment/assignmentName/submissions/studentCardId/uploadId/`

**Valid input:**
- Valid Student token with `profileId` claim.
- `assignmentId`: positive integer (path parameter).
- `uploadId`: valid GUID string from a previous file upload session.
- Student must be enrolled (`IsAccepted = true`) in the assignment's enrolled subject.
- Assignment must exist and not be deleted.
- Deadline must not have passed (`DateTime.UtcNow < DeadlineUtc`).
- Student must not have already submitted this assignment.
- Upload session must belong to the same enrolled subject and be of purpose `AssignmentAttachment`.
- Upload session must have been used (files uploaded).

**Invalid input:**
- 401 `InvalidProfile` — `No valid student profile is linked to this token.` (missing/invalid `profileId` claim).
- 400 `InvalidRequest` — `A valid assignment and student ID are required.` / `A valid upload ID is required.` / `No files found in the upload session.`
- 403 `NotAllowed` — `You are not enrolled in this subject.`
- 404 `AssignmentNotFound` — `The assignment could not be found.` / `The subject could not be found.`
- 404 `UploadNotFound` — `The upload session could not be found or does not belong to this subject.`
- 409 `DeadlinePassed` — `The submission deadline has passed.`
- 409 `AlreadySubmitted` — `You have already submitted this assignment. Use edit submission to modify your files.`
- 409 `UploadNotUsed` — `The upload session has not been used for an assignment attachment.`

**Explanation:**
- Creates a new submission for the student on the given assignment.
- Moves files from the temporary upload folder to the permanent submission folder in Google Drive.
- The submission folder path follows: `rootFolder/subjectName/assignment/assignmentName/submissions/studentCardId/uploadId/`
- One submission per student per assignment (enforced by unique DB index).
- After submission, the upload session is marked as used.

---

### Edit submission (added)

**API Endpoint:**
`PATCH /api/student/assignments/{assignmentId}/submission`

- Requires a Student token (`Authorization: Bearer <accessToken>`).
- Path parameter: `assignmentId` (long).
- The student must have an **accepted** enrollment (`IsAccepted = true`) in the subject this assignment belongs to.
- Allows adding new files (via a new `uploadId`) and/or removing existing files (by `fileId`).
- **Grade and feedback are preserved** — this is an edit, not a resubmission.

**Request Body:**
```json
{
  "uploadId": "b2c3d4e5-f6a7-8901-bcde-f23456789012",
  "fileIdsToRemove": [200]
}
```

- Both `uploadId` and `fileIdsToRemove` are optional, but at least one must be provided.
- `uploadId` — new upload session ID to add more files.
- `fileIdsToRemove` — list of file IDs to remove from the existing submission.

**Response Body Example (200 OK):**
```json
{
  "submissionId": 100,
  "assignmentId": 10,
  "submittedAtUtc": "2026-12-05T15:45:00Z",
  "status": "Submitted",
  "files": [
    {
      "fileId": 201,
      "fileName": "diagram.png",
      "sizeInBytes": 512000,
      "mimeType": "image/png",
      "uploadedAtUtc": "2026-12-05T14:28:00Z",
      "webViewLink": "https://drive.google.com/file/201"
    },
    {
      "fileId": 202,
      "fileName": "updated_solution.pdf",
      "sizeInBytes": 307200,
      "mimeType": "application/pdf",
      "uploadedAtUtc": "2026-12-05T15:40:00Z",
      "webViewLink": "https://drive.google.com/file/202"
    }
  ]
}
```

- `submittedAtUtc` is updated to the edit time.
- `status` remains `Submitted` (grade/feedback unchanged).
- `files` shows the final set of files after additions/removals.

**Valid input:**
- Valid Student token with `profileId` claim.
- `assignmentId`: positive integer (path parameter).
- Student must be enrolled (`IsAccepted = true`) in the assignment's enrolled subject.
- Assignment must exist and not be deleted.
- Deadline must not have passed (`DateTime.UtcNow < DeadlineUtc`).
- Student must have an existing submission for this assignment.
- If `uploadId` provided: must be a valid upload session for the same enrolled subject, purpose `AssignmentAttachment`, and used.
- If `fileIdsToRemove` provided: file IDs must belong to the student's current submission.

**Invalid input:**
- 401 `InvalidProfile` — `No valid student profile is linked to this token.` (missing/invalid `profileId` claim).
- 400 `InvalidRequest` — `A valid assignment and student ID are required.` / `Either uploadId or fileIdsToRemove must be provided.`
- 403 `NotAllowed` — `You are not enrolled in this subject.`
- 404 `AssignmentNotFound` — `The assignment could not be found.` / `The subject could not be found.`
- 404 `SubmissionNotFound` — `No submission found for this assignment. Please submit first.`
- 404 `UploadNotFound` — `The upload session could not be found or does not belong to this subject.`
- 404 `FileNotFound` — One or more file IDs not found in the submission.
- 409 `DeadlinePassed` — `The submission deadline has passed.`
- 409 `UploadNotUsed` — `The upload session has not been used for an assignment attachment.`

**Explanation:**
- Allows students to modify their submission before the deadline.
- Adding files: upload new files via `POST /api/student/files`, then call edit with the new `uploadId`.
- Removing files: provide `fileIdsToRemove` — files are deleted from Google Drive and the database.
- **Important**: Grade and feedback from the doctor are **preserved** — this is an edit, not a resubmission.
- The submission timestamp (`submittedAtUtc`) is updated to reflect the last edit time.
- Files are stored in the same submission folder structure: `rootFolder/subjectName/assignment/assignmentName/submissions/studentCardId/{originalUploadId}/`

---

(Last updated: 2026-12-05)