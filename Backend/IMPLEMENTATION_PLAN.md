# AI Grading Job Implementation Plan

## Goal
Implement `clsGradingAiGradingJob` - a business-layer class that grades all ungraded submissions for one assignment using AI services, then emails the results to the doctor. Triggered by Hangfire.

---

## Files to ADD

### 1. `Backend/DataAccess-Layer/Models/UngradedSubmissionDTO.cs`
- Queue item DTO for ungraded submissions
- Fields: SubmissionId, StudentId, StudentName, FolderId

### 2. `Backend/Business-Layer/Models/GradedSubmissionRecord.cs`
- Data for PDF report
- Fields: StudentName, StudentId, Grade, Feedback, GradedAtUtc

### 3. `Backend/Business-Layer/Services/clsGradingAiGradingJob.cs`
- Main orchestrator class
- Implements the full execution flow from jobPlan.md
- Dependencies injected via constructor

---

## Files to EDIT

### 1. `Backend/DataAccess-Layer/Interfaces/IAssignmentRepository.cs`
Add methods:
- `Task<AssignmentAiGradingJob?> GetPendingJobAsync(long assignmentId)` - Get job with status Created
- `Task<IReadOnlyList<UngradedSubmissionDTO>> GetUngradedSubmissionsAsync(long assignmentId)` - Get all ungraded submissions with student names
- `Task<AssignmentSubmission?> GetSubmissionAsync(long submissionId)` - Re-query for idempotency check
- `Task<Assignment?> GetAssignmentWithDetailsAsync(long assignmentId)` - Get assignment with enrolled subject, AI preferences, attachments
- `Task<AssignmentAiGradingPreference?> GetAiGradingPreferenceWithModelAnswerAsync(long assignmentId)` - Get AI preferences including model answer file

### 2. `Backend/DataAccess-Layer/Data/clsAssignmentRepository.cs`
Implement the new repository methods above.

### 3. `Backend/Business-Layer/Interfaces/IAssignmentService.cs`
Add internal job wrapper methods:
- `Task<AssignmentAiGradingJob> CreateJobAsync(long assignmentId)` - Already exists
- `Task<bool> UpdateJobAsync(long jobId, int status, int submissionGradesCount, string? errorMessage)` - Already exists
- Add `Task<bool> ClaimJobAsync(long jobId)` - Set status to Pending
- Add `Task<bool> CompleteJobAsync(long jobId, int count)` - Set status to Completed
- Add `Task<bool> FailJobAsync(long jobId, string errorMessage)` - Set status to Failed

### 4. `Backend/Business-Layer/Services/clsAssignmentService.cs`
Implement the new service wrapper methods.

### 5. `Backend/api-layer/Program.cs`
- Register `clsGradingAiGradingJob` as scoped service
- Note: Hangfire enqueue will be done from DoctorAiGradingController or a separate endpoint

---

## Key Implementation Details

### AI Response Parsing
Expected AI response format (JSON):
```json
{
  "grade": 85.5,
  "feedback": "Good work but needs improvement on..."
}
```
Parse using `System.Text.Json`.

### Downloading Files
Use `IFileService.DownloadSubmissionFileAsync` which returns `DriveDownloadResult` with `byte[] Content`, `string FileName`, `string MimeType`.
Convert to `Stream` for AI service.

### PDF Report Generation
Extend `clsPdfGenerationService` with new method `GenerateAiGradingReportPdf` that takes:
- Assignment name
- Doctor instructions used
- List of `GradedSubmissionRecord`
- Summary stats (total, average, min, max)

### Timeout Handling
Use `CancellationTokenSource(TimeSpan.FromHours(1))` linked with Hangfire's token.

---

## Risks/Impact
- **DataAccess-Layer**: New repository methods, no DB migrations needed (entities already exist)
- **Business-Layer**: New service class, new DTOs, PDF generation extension
- **api-layer**: DI registration only
- No breaking API changes
- Layer discipline maintained: api-layer → Business-Layer → DataAccess-Layer