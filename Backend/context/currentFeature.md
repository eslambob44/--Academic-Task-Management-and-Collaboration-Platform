# Backend Feature Status — Student Assignment Listing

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

## Data Access Layer

- **Interface**: `IAssignmentRepository.GetStudentAssignmentsAsync(studentId, assignmentName, enrolledSubjectId, status)`
- **Implementation**: `clsAssignmentRepository.GetStudentAssignmentsAsync` using EF Core LINQ:
  - Joins: `StudentSubjectEnrollments` → `Assignments` → `Subjects` → `EnrolledSubjects`
  - Filters: studentId, IsAccepted, !IsDeleted on all joined entities
  - Applies assignmentName, enrolledSubjectId filters at DB level
  - Fetches submissions for the student in a single query, maps to dictionary
  - Fetches submission attachments per submission (lazy-loaded per item)
  - Status filtering applied in-memory after status computation

## Business Layer

- **Interface**: `IAssignmentService.GetStudentAssignmentsAsync(studentId, assignmentName, enrolledSubjectId, status, cancellationToken)`
- **Implementation**: `clsAssignmentService.GetStudentAssignmentsAsync` — validates `studentId > 0`, delegates to repository.

## API Layer

- **Controller**: `StudentAssignmentController.GetAssignments`
- **Route**: `GET /api/student/assignments`
- **Auth**: `[Authorize(Roles = clsSystemRoles.Student)]`
- **Query binding**: `assignmentName` (string), `enrolledSubjectId` (long?), `status` (StudentAssignmentStatus?)
- **Response**: `200 OK` with `IReadOnlyList<StudentAssignmentListItemDTO>`
- **Errors**: `401 InvalidProfile` if `profileId` claim missing/invalid.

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
```

## Tests

- `clsAssignmentServiceTests` — 9 new tests covering:
  1. Invalid student ID (≤ 0) returns `InvalidRequest`.
  2. Returns assignments with all three statuses, verifying attachments, grade, feedback.
  3. Filters by assignmentName.
  4. Filters by enrolledSubjectId.
  4. Filters by status (3 theory cases: ToDo, Submitted, Graded).
  5. Returns empty list when no matches.
  6. Passes all filters combined to repository.

## Verification

- `dotnet build Backend/DataAccess-Layer/DataAccess-Layer.csproj`: **0 errors, 0 warnings**.
- `dotnet build Backend/Business-Layer/Business-Layer.csproj`: **0 errors, 0 warnings**.
- `dotnet build Backend/api-layer/api-layer.csproj`: **0 errors, 0 warnings**.
- `dotnet test Backend/Test-Layer/Test-Layer.csproj --filter "FullyQualifiedName~clsAssignmentServiceTests.GetStudentAssignmentsAsync"`: **9 passed**.
- `dotnet test Backend/Test-Layer/Test-Layer.csproj --filter "FullyQualifiedName~clsAssignmentServiceTests"`: **88 passed**.

## Notes for the frontend

- Endpoint moved to **`StudentAssignmentController`** (previously was in `StudentController`).
- Only assignments from **accepted** enrollments (`IsAccepted = true`) are included.
- `status` filter values match the enum: `ToDo`, `Submitted`, `Graded` (case-insensitive).
- Response `status` field is a string enum (JSON-serialized as string due to `JsonStringEnumConverter`).
- `submissionAttachments` is `null` for `ToDo` status; populated array for `Submitted`/`Graded`.
- `grade` and `feedback` are `null` unless status is `Graded`.
- No pagination — full list returned.
- Combine filters: `?assignmentName=lab&enrolledSubjectId=5&status=Submitted`

---

(Last updated: 2026-12-05)