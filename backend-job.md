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
    "status": "joined"
  },
  {
    "enrolledSubjectId": 6,
    "subjectName": "Physics 101",
    "doctorNames": ["Dr. Brown"],
    "taNames": [],
    "status": "requested"
  },
  {
    "enrolledSubjectId": 7,
    "subjectName": "Chemistry 101",
    "doctorNames": ["Dr. White"],
    "taNames": ["TA Green"],
    "status": "not joined yet"
  }
]
```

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

(Last updated: 2026-12-05)