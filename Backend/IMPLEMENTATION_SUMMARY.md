# AI Grading Job - Implementation Summary

## Overview
Successfully implemented `clsGradingAiGradingJob` - a business-layer class that grades all ungraded submissions for one assignment using AI services, then emails the results to the doctor. Triggered by Hangfire.

---

## Files Added

### 1. `Backend/DataAccess-Layer/Models/UngradedSubmissionDTO.cs`
Queue item DTO for ungraded submissions with:
- `SubmissionId`, `StudentId`, `StudentName`, `FolderId`

### 2. `Backend/Business-Layer/Models/GradedSubmissionRecord.cs`
Data for PDF report with:
- `StudentName`, `StudentId`, `Grade`, `Feedback`, `GradedAtUtc`

### 3. `Backend/Business-Layer/Services/clsGradingAiGradingJob.cs`
Main orchestrator implementing the full execution flow:
- Authorization check (doctor must be member of assignment's subject)
- Job lookup and claiming (prevents concurrent jobs)
- Loading grading context (assignment details, AI preferences, model answer file)
- Building ungraded queue (single DB query with student names)
- Batch processing loop (50 submissions per AI session)
- AI service fallback (tries next service if one fails)
- Idempotent grade saving (re-queries before writing)
- 1-hour timeout with CancellationToken
- Final status determination (Completed/Failed/Partial)
- PDF report generation and email to doctor

---

## Files Modified

### 1. `Backend/DataAccess-Layer/Interfaces/IAssignmentRepository.cs`
Added methods:
- `GetPendingJobAsync(long assignmentId)` - Get job with status Created
- `GetUngradedSubmissionsAsync(long assignmentId)` - Get all ungraded submissions with student names
- `GetSubmissionAsync(long submissionId)` - Re-query for idempotency check
- `GetAssignmentWithDetailsAsync(long assignmentId)` - Get assignment with enrolled subject
- `GetAiGradingPreferenceWithModelAnswerAsync(long assignmentId)` - Get AI preferences including model answer file
- `HasOtherIncompleteJobAsync(long assignmentId, long excludeJobId)` - Check for other incomplete jobs

### 2. `Backend/DataAccess-Layer/Data/clsAssignmentRepository.cs`
Implemented all new repository methods.

### 3. `Backend/DataAccess-Layer/Interfaces/IDoctorRepository.cs`
Added `GetEntityByIdAsync(long id)` method to fetch Doctor entity with User for email.

### 4. `Backend/DataAccess-Layer/Data/clsDoctorRepository.cs`
Implemented `GetEntityByIdAsync`.

### 5. `Backend/Business-Layer/Interfaces/IAssignmentService.cs`
Added internal job wrapper methods:
- `ClaimJobAsync(long jobId)`
- `CompleteJobAsync(long jobId, int count)`
- `FailJobAsync(long jobId, string errorMessage)`

### 6. `Backend/Business-Layer/Services/clsAssignmentService.cs`
Implemented the new service wrapper methods.

### 7. `Backend/Business-Layer/Interfaces/IPdfGenerationService.cs`
Added `GenerateAiGradingReportPdf` method signature.

### 8. `Backend/Business-Layer/Services/clsPdfGenerationService.cs`
Implemented `GenerateAiGradingReportPdf` with:
- Assignment name and doctor instructions
- Table: Student Name | Student ID | Grade | Feedback | Graded At
- Summary: total, average, min, max

### 9. `Backend/api-layer/Program.cs`
Registered `clsGradingAiGradingJob` as scoped service.

### 10. `Backend/api-layer/Controllers/Doctor/DoctorAiGradingController.cs`
Added `StartAiGradingJob` endpoint:
- `POST /api/doctor/assignments/{assignmentId}/ai-grading/start`
- Creates job and enqueues Hangfire background job
- Returns 202 Accepted with JobId

---

## Key Implementation Details

### AI Response Parsing
Expected JSON format:
```json
{"grade": 85.5, "feedback": "Good work but needs improvement on..."}
```
Parses with `System.Text.Json`, clamps grade to 0-maxGrade, rounds to 2 decimals.

### File Downloads
Uses `IFileService.DownloadSubmissionFileAsync` to get submission files as `DriveDownloadResult`, converts to `MemoryStream` for AI service.

### Timeout Handling
Uses `CancellationTokenSource(TimeSpan.FromHours(1))` linked with Hangfire's token.

### Email Notifications
- **Completed**: "AI Grading Complete: {Name}" with PDF
- **Partial**: "AI Grading Partial: {Name}" with PDF + note
- **Failed (0 graded)**: "AI Grading Failed: {Name}" plain email, no failure details

### Concurrency Control
- Only one job per assignment (Created or Pending status)
- Job claimed atomically via `ClaimJobAsync`
- Idempotent grade saving prevents duplicates

---

## Build Status
✅ `dotnet build Backend/api-layer/api-layer.sln` - **Build succeeded** (0 errors, 22 warnings - all pre-existing)

---

## Next Steps (Not Implemented)
- Unit tests for `clsGradingAiGradingJob`
- Integration tests with Hangfire
- Doctor email notification verification in tests