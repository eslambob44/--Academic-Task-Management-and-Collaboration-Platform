# Backend Feature Status — Student Assignment Listing & Info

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

## Data Access Layer

- **Interface**: `IAssignmentRepository.GetStudentAssignmentsAsync(studentId, assignmentName, enrolledSubjectId, status)` and `IAssignmentRepository.GetStudentAssignmentInfoAsync(assignmentId, studentId)`
- **Implementation**: `clsAssignmentRepository`:
  - `GetStudentAssignmentsAsync`: Joins `StudentSubjectEnrollments` → `Assignments` → `Subjects` → `EnrolledSubjects`, filters by studentId, IsAccepted, !IsDeleted, applies filters at DB level, fetches submissions and attachments
  - `GetStudentAssignmentInfoAsync`: Loads assignment with `Include(AddedDoctor).ThenInclude(User)` and `Include(AddedLeader).ThenInclude(User)`, verifies student is accepted, builds DTO with creator UserName and assignment attachments

## Business Layer

- **Interface**: `IAssignmentService.GetStudentAssignmentsAsync(...)` and `IAssignmentService.GetStudentAssignmentInfoAsync(assignmentId, studentId, cancellationToken)`
- **Implementation**: `clsAssignmentService` — validates inputs, delegates to repository.

## API Layer

- **Controller**: `StudentAssignmentController`
- **Routes**:
  - `GET /api/student/assignments` → `GetAssignments`
  - `GET /api/student/assignments/{assignmentId}` → `GetAssignmentInfo`
- **Auth**: `[Authorize(Roles = clsSystemRoles.Student)]`
- **Response**: `200 OK` with DTOs
- **Errors**: `401 InvalidProfile`, `400 InvalidRequest`, `404 AssignmentNotFound`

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
```

## Tests

- `clsAssignmentServiceTests` — 9 tests for list + 8 tests for info = 17 new tests covering:
  - List: Invalid student ID, all statuses, filters by name/subject/status, empty results, combined filters
  - Info: Invalid IDs, not found, not enrolled, happy path (doctor creator + attachments), happy path (leader creator)

## Verification

- `dotnet build Backend/DataAccess-Layer/DataAccess-Layer.csproj`: **0 errors, 0 warnings**.
- `dotnet build Backend/Business-Layer/Business-Layer.csproj`: **0 errors, 0 warnings**.
- `dotnet build Backend/api-layer/api-layer.csproj`: **0 errors, 0 warnings**.
- `dotnet test Backend/Test-Layer/Test-Layer.csproj --filter "FullyQualifiedName~clsAssignmentServiceTests.GetStudentAssignmentsAsync"`: **9 passed**.
- `dotnet test Backend/Test-Layer/Test-Layer.csproj --filter "FullyQualifiedName~clsAssignmentServiceTests.GetStudentAssignmentInfoAsync"`: **8 passed**.
- `dotnet test Backend/Test-Layer/Test-Layer.csproj --filter "FullyQualifiedName~clsAssignmentServiceTests"`: **96 passed**.

## Notes for the frontend

- Endpoints are in **`StudentAssignmentController`** under `/api/student/`.
- Only assignments from **accepted** enrollments (`IsAccepted = true`) are included.
- `status` filter values: `ToDo`, `Submitted`, `Graded` (case-insensitive).
- Response `status` field is a string enum (JSON-serialized as string due to `JsonStringEnumConverter`).
- **List endpoint** (`GET /api/student/assignments`):
  - `submissionAttachments` is `null` for `ToDo`; populated for `Submitted`/`Graded`.
  - `grade` and `feedback` are `null` unless status is `Graded`.
- **Info endpoint** (`GET /api/student/assignments/{assignmentId}`):
  - `createdBy` is the `UserName` of the doctor or student leader who created the assignment.
  - `attachments` are the assignment's own files (from drive folder), not student submission files.
  - Returns 404 if assignment doesn't exist, is deleted, or student isn't accepted in that subject.
- No pagination — full lists returned.
- Combine list filters: `?assignmentName=lab&enrolledSubjectId=5&status=Submitted`

---

(Last updated: 2026-12-05)