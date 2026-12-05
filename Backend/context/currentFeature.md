# Backend Feature Status — Student Assignment Listing, Info & Submission

## Database model

No new migrations or schema changes. This feature uses existing tables:
- `Assignments` — assignment definitions
- `EnrolledSubjects` — subject offerings
- `Subjects` — base subject metadata
- `StudentSubjectEnrollments` — student enrollment status (must be `IsAccepted = true`)
- `AssignmentSubmissions` — student submissions per assignment
- `FileRecords` + `DriveFolders` — submission attachments

## Implemented

### List student assignments — `GET /api/student/assignments`

1. **Actor** comes from the token (`profileId` claim); must be a Student role.
2. **Returns assignments** from enrolled subjects where the student has an **accepted** enrollment (`StudentSubjectEnrollments.IsAccepted = true`).
3. **Assignment status** computed from `AssignmentSubmissions` for that student:
   - `ToDo` — no submission row exists for this assignment.
   - `Submitted` — submission row exists with `Grade = null`.
   - `Graded` — submission row exists with `Grade` having a value.
4. **Filters** (all optional, applied at DB level):
   - `assignmentName` — case-insensitive substring match on `Assignments.Name`.
   - `enrolledSubjectId` — exact match on the enrolled subject ID.
   - `status` — one of `ToDo`, `Submitted`, `Graded` (case-insensitive, matches enum values).
5. **Response includes**:
   - Assignment details: `assignmentId`, `assignmentName`, `subjectName`, `deadlineUtc`, `maxGrade`
   - Computed `status` (enum string)
   - `submissionAttachments` — list of files when status is `Submitted` or `Graded` (from `FileRecords` via submission's `FolderId`)
   - `grade` and `feedback` — only when status is `Graded`
6. **Ordering**: by `deadlineUtc` descending, then `assignmentId` descending.
7. **Only non-deleted** assignments, subjects, and enrolled subjects are returned.

### Get student assignment info — `GET /api/student/assignments/{assignmentId}`

1. **Actor** comes from the token (`profileId` claim); must be a Student role.
2. **Returns detailed assignment info** for a specific assignment the student has access to via accepted enrollment.
3. **Authorization**: Student must have `IsAccepted = true` enrollment in the assignment's enrolled subject.
4. **Response includes**:
   - Assignment details: `assignmentId`, `assignmentName`, `subjectName`, `createdBy` (doctor or student leader UserName), `description`, `submissionType`, `maxGrade`, `deadlineUtc`
   - `attachments` — assignment files from the assignment's drive folder (empty array if none)
5. **Only non-deleted** assignments, subjects, and enrolled subjects are returned.

### Submit assignment — `POST /api/student/assignments/{assignmentId}/submit`

1. **Actor** comes from the token (`profileId` claim); must be a Student role.
2. **Creates a new submission** for the student on the given assignment.
3. **Authorization**: Student must have `IsAccepted = true` enrollment in the assignment's enrolled subject.
4. **Preconditions**:
   - Assignment exists, not deleted
   - Deadline not passed (`DateTime.UtcNow < DeadlineUtc`)
   - No existing submission for this student/assignment
   - Valid `uploadId` from a previous file upload session (`POST /api/student/files`)
   - Upload session belongs to the same enrolled subject, purpose `AssignmentAttachment`, and is used (has files)
5. **Process**:
   - Creates submission folder in Google Drive at: `rootFolder/subjectName/assignment/assignmentName/submissions/studentCardId/uploadId/`
   - Moves files from upload folder to submission folder (marks `Used = true`)
   - Creates `AssignmentSubmission` row with `FolderId` pointing to submission folder
   - Marks upload session as used
6. **Response includes**: `submissionId`, `assignmentId`, `submittedAtUtc`, `status` (Submitted), `files` list

### Edit submission — `PATCH /api/student/assignments/{assignmentId}/submission`

1. **Actor** comes from the token (`profileId` claim); must be a Student role.
2. **Modifies existing submission** — add files and/or remove files.
3. **Authorization**: Student must have `IsAccepted = true` enrollment in the assignment's enrolled subject.
4. **Preconditions**:
   - Assignment exists, not deleted
   - Deadline not passed (`DateTime.UtcNow < DeadlineUtc`)
   - Existing submission found for this student/assignment
   - At least one of `uploadId` or `fileIdsToRemove` provided
4. **Process**:
   - If `uploadId` provided: validates upload session, moves new files to existing submission folder
   - If `fileIdsToRemove` provided: deletes specified files from Google Drive and database
   - Updates `SubmittedAtUtc` to current time (last edit time)
   - **Grade and feedback are PRESERVED** (not cleared)
5. **Response includes**: `submissionId`, `assignmentId`, `submittedAtUtc` (updated), `status` (Submitted), `files` list (final set)

## Data Access Layer

- **Interface**: `IAssignmentRepository` with new methods:
  - `GetStudentSubmissionAsync(assignmentId, studentId)`
  - `GetSubmissionFolderAsync(assignmentId, studentId)`
  - `CreateSubmissionFolderAsync(assignmentId, studentId, uploadId, driveFolderId)`
  - `CreateSubmissionAsync(submission)`
  - `UpdateSubmissionFolderAsync(submissionId, newFolderId)`
  - `DeleteSubmissionFilesAsync(submissionId, fileIds)`
  - `GetSubmissionFilesAsync(submissionId)`
  - `UpdateSubmissionTimestampAsync(submissionId)`
  - `GetStudentCardIdAsync(studentId)`
- **Implementation**: `clsAssignmentRepository` — implements all new methods with proper folder path structure

## Business Layer

- **Interface**: `IAssignmentService` with new methods:
  - `SubmitAssignmentAsync(assignmentId, studentId, request, cancellationToken)`
  - `EditSubmissionAsync(assignmentId, studentId, request, cancellationToken)`
- **Implementation**: `clsAssignmentService` — validates all preconditions, coordinates Drive folder creation, file moves, and DB operations

## API Layer

- **Controller**: `StudentAssignmentController`
- **Routes**:
  - `GET /api/student/assignments` → `GetAssignments`
  - `GET /api/student/assignments/{assignmentId}` → `GetAssignmentInfo`
  - `POST /api/student/assignments/{assignmentId}/upload` → `UploadForAssignment`
  - `POST /api/student/assignments/{assignmentId}/submit` → `SubmitAssignment`
  - `PATCH /api/student/assignments/{assignmentId}/submission` → `EditSubmission`
- **Auth**: `[Authorize(Roles = clsSystemRoles.Student)]`
- **Response**: `200 OK` with DTOs
- **Errors**: `401 InvalidProfile`, `400 InvalidRequest`, `403 NotAllowed`, `404 AssignmentNotFound`, `404 SubmissionNotFound`, `404 UploadNotFound`, `404 FileNotFound`, `409 DeadlinePassed`, `409 AlreadySubmitted`, `409 UploadNotUsed`, `409 UploadSubjectMismatch`, `409 UploadAlreadyUsed`, `409 TooManyFiles`, `415 UnsupportedMediaType`

## DTOs

```csharp
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StudentAssignmentStatus
{
    ToDo,
    Submitted,
    Graded
}

public class StudentAssignmentListItemDTO
{
    public long AssignmentId { get; set; }
    public string AssignmentName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public DateTime DeadlineUtc { get; set; }
    public decimal MaxGrade { get; set; }
    public StudentAssignmentStatus Status { get; set; }
    public List<AssignmentAttachmentResponseDTO>? SubmissionAttachments { get; set; }
    public decimal? Grade { get; set; }
    public string? Feedback { get; set; }
}

public class StudentAssignmentInfoDTO
{
    public long AssignmentId { get; set; }
    public string AssignmentName { get; set; } = string.Empty;
    public string SubjectName { get; set; } = string.Empty;
    public string CreatedBy { get; set; } = string.Empty;
    public string? Description { get; set; }
    public SubmissionType SubmissionType { get; set; }
    public decimal MaxGrade { get; set; }
    public DateTime DeadlineUtc { get; set; }
    public List<AssignmentAttachmentResponseDTO> Attachments { get; set; } = new();
}

public class StudentSubmitAssignmentRequest
{
    public string UploadId { get; set; } = string.Empty;
}

public class StudentSubmitAssignmentResponseDTO
{
    public long SubmissionId { get; set; }
    public long AssignmentId { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public StudentAssignmentStatus Status { get; set; }
    public List<AssignmentAttachmentResponseDTO> Files { get; set; } = new();
}

public class StudentEditSubmissionRequest
{
    public string? UploadId { get; set; }
    public List<long>? FileIdsToRemove { get; set; }
}

public class FileUploadResponseDTO
{
    public string UploadId { get; set; } = string.Empty;
    public string DriveFolderId { get; set; } = string.Empty;
    public long FileId { get; set; }
    public string FileName { get; set; } = string.Empty;
    public long SizeInBytes { get; set; }
    public string WebViewLink { get; set; } = string.Empty;
    public int FileCount { get; set; }
}
```

## Tests

- `clsAssignmentServiceTests` — 125 tests total (29 new tests for submit/edit):
  - **Submit tests (13)**: Invalid IDs, empty uploadId, assignment not found, not enrolled, deadline passed, already submitted, upload not found, upload subject mismatch, wrong purpose, upload not used, no files in upload, happy path
  - **Edit tests (16)**: Invalid IDs, no uploadId/filesToRemove, assignment not found, not enrolled, deadline passed, submission not found, upload not found, adds files, removes files, preserves grade/feedback, creates folder if not exists
- `clsFileServiceTests` — 38 tests (existing file upload tests)

Note: Tests for the new `UploadForAssignmentAsync` endpoint should be added to `clsFileServiceTests` to cover the assignment-specific upload flow.

## Verification

- `dotnet build Backend/DataAccess-Layer/DataAccess-Layer.csproj`: **0 errors, 3 warnings** (pre-existing).
- `dotnet build Backend/Business-Layer/Business-Layer.csproj`: **0 errors, 6 warnings** (pre-existing).
- `dotnet build Backend/api-layer/api-layer.csproj`: **0 errors, 0 warnings**.
- `dotnet test Backend/Test-Layer/Test-Layer.csproj --filter "FullyQualifiedName~clsAssignmentServiceTests"`: **125 passed**.

## Notes for the frontend

- Endpoints are in **`StudentAssignmentController`** under `/api/student/`.
- Only assignments from **accepted** enrollments (`IsAccepted = true`) are included.
- `status` filter values: `ToDo`, `Submitted`, `Graded` (case-insensitive).
- Response `status` field is a string enum (JSON-serialized as string due to `JsonStringEnumConverter`).

### List endpoint (`GET /api/student/assignments`):
- `submissionAttachments` is `null` for `ToDo`; populated for `Submitted`/`Graded`.
- `grade` and `feedback` are `null` unless status is `Graded`.

### Info endpoint (`GET /api/student/assignments/{assignmentId}`):
- `createdBy` is the `UserName` of the doctor or student leader who created the assignment.
- `attachments` are the assignment's own files (from drive folder), not student submission files.
- Returns 404 if assignment doesn't exist, is deleted, or student isn't accepted in that subject.

### Upload files for assignment (`POST /api/student/assignments/{assignmentId}/upload`):
- Student uploads files directly for a specific assignment using `assignmentId` (not `enrolledSubjectId`).
- Client generates the `uploadId` (GUID string).
- Creates a temporary upload folder at: `rootFolder/subjectName/Assignments/assignmentName/pending-uploadId/`
- Call multiple times with the same `uploadId` to add multiple files (max 10).
- After uploading all files, use the same `uploadId` with the submit endpoint.

### Submit endpoint (`POST /api/student/assignments/{assignmentId}/submit`):
- Student must first upload files via `POST /api/student/assignments/{assignmentId}/upload` with an `uploadId`.
- Then call submit with that `uploadId`.
- One submission per student per assignment — returns 409 `AlreadySubmitted` if duplicate.
- Files stored at: `rootFolder/subjectName/assignment/assignmentName/submissions/studentCardId/uploadId/`

### Edit endpoint (`PATCH /api/student/assignments/{assignmentId}/submission`):
- Allows adding files (via new `uploadId`) and/or removing files (via `fileIdsToRemove`).
- **Grade and feedback are PRESERVED** — this is an edit, not a resubmission.
- `submittedAtUtc` is updated to the edit time.
- Returns 404 `SubmissionNotFound` if no submission exists yet.
- Returns 409 `DeadlinePassed` if deadline has passed.

- No pagination — full lists returned.
- Combine list filters: `?assignmentName=lab&enrolledSubjectId=5&status=Submitted`

---

(Last updated: 2026-12-05)