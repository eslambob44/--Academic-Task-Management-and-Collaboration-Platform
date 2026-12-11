# AI Grading Feature — Complete Implementation Plan

## Overview

A doctor can configure AI grading preferences for an assignment, upload a model answer file, start AI grading, and receive a PDF report with all graded submissions. Grading runs in the background via Hangfire.

---

## Doctor Workflow (End-to-End)

1. **Create assignment** — existing `POST /api/doctor/assignments`
2. **Upload model answer file** — `POST /api/doctor/files` → returns `fileId`
3. **Set AI grading preferences** — `POST /api/doctor/assignments/{assignmentId}/ai-grading` with `doctorInstructions` + `modelAnswerFileId`
4. **Start grading** — `POST /api/doctor/assignments/{assignmentId}/ai-grading/start` → returns `jobId`
5. **Poll status** — `GET /api/doctor/ai-grading/jobs/{jobId}`
6. **Receive email** with PDF report when grading completes (or fails)

---

## New API Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/doctor/assignments/{assignmentId}/ai-grading` | Doctor | Create/update AI grading preferences |
| `POST` | `/api/doctor/assignments/{assignmentId}/ai-grading/start` | Doctor | Create job + enqueue Hangfire; returns `{ jobId }` |
| `GET` | `/api/doctor/ai-grading/jobs/{jobId}` | Doctor | Get job status (`Created`, `Pending`, `Completed`, `Failed`) |

> No `POST` to start grading from the job class itself — jobs start only via the `/start` endpoint.

---

## Business Rule — No Concurrent Incomplete Jobs

Before creating a new job:
- Query `HasIncompleteJobAsync(assignmentId)` returns **true** if any job exists with status `Created` or `Pending`.
- If true → `409 Conflict: "A grading job is already in progress for this assignment."`
- If false → proceed to create job with status `Created`.

---

## Job Class: `clsGradingAiGradingJob` (Business Layer)

Triggered by Hangfire. Receives `(assignmentId, doctorId)`.

### Execution Steps

**1. Authorization check**
- `CanDoctorCreateAsync(enrolledSubjectId, doctorId)` → if false, mark job **Failed**, send failure email, **return** (no throw).

**2. Find pending job**
- `GetPendingJobAsync(assignmentId)` → job with status `Created`.
- If none → mark **Failed**, email doctor, **return**.

**3. Concurrency check**
- `HasIncompleteJobAsync(assignmentId)` → if another job is `Created`/`Pending`, mark **Failed**, email doctor, **return**.

**4. Claim job**
- Set status `Pending`, save.

**5. Load grading context (once)**
- Assignment name, description, attached files.
- AI grading preferences: doctor instructions, model answer file ID.
- Download model answer file to stream via `IFileService`.

**6. Build ungraded queue**
- Single query: all submissions where `Grade IS NULL` for this assignment.
- Capture: SubmissionId, StudentId, **StudentName**, FolderId.
- This is the master queue; no re-query for names.

**7. Batch processing loop**
- While queue not empty **and** AI services remain **and** 1-hour timeout not reached:
  - Take first 50 submissions as batch.
  - Try first `IAiService` in list. If it throws, discard it, try next service.
  - Process batch (see below).
  - If service succeeds fully, keep it for next batch.
  - If service fails mid-batch, push unprocessed submissions to front of queue, remove failed service, try next service.

**8. Process one batch with one AI service**
- Start AI session. Send **first message**: assignment info + doctor instructions + model answer file.
- For each submission (one message per student):
  - Download submission files from FolderId via `IFileService`.
  - Send message with student name + files via `SendMessageUntilSuccessAsync`.
  - Parse AI response → grade + feedback.
  - **Idempotency check**: re-query submission; if `Grade != null`, skip.
  - Call `clsAssignmentService.GradeSubmissionAsync` → saves grade, emails student.
  - Add to `gradedInThisRun` list for PDF.
  - Increment job `SubmissionGradesCount`, save job.
- End AI session.

**9. Mid-batch failure recovery**
- Submissions already graded are saved (emails sent).
- Remaining submissions in batch pushed to front of master queue.
- Current AI service removed from available list.
- Loop continues with next service.

**10. Timeout after 1 hour**
- `CancellationTokenSource(TimeSpan.FromHours(1))` linked with Hangfire token.
- On timeout: stop immediately, mark job **Failed** with reason *"Job timed out after 1 hour"*.

**11. Finalize job status**
| Condition | Job Status |
|-----------|------------|
| Queue empty | Completed |
| Queue has items, all AI services failed | Failed |
| Timeout hit | Failed |
| Zero submissions graded | Failed |

**12. Generate PDF + email doctor**
- **If ≥1 graded:** Generate PDF report (student name, ID, grade, feedback, table + summary). Email to doctor.
  - Completed → subject `AI Grading Complete: {Name}`
  - Partial/Failed → subject `AI Grading Partial: {Name}` + note *"Grading did not complete for all submissions."*
- **If 0 graded:** No PDF. Email subject `AI Grading Failed: {Name}`, body: *"AI grading for assignment '{Name}' could not be completed. No submissions were graded."*
- **No failure reason details** in any doctor email.

---

## Data Layer

### New Entity: `AssignmentAiGradingJob`
```csharp
public class AssignmentAiGradingJob
{
    public long Id { get; set; }
    public long AssignmentId { get; set; }
    public AiGradingJobStatus Status { get; set; }  // Created, Pending, Completed, Failed
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? CompletedAtUtc { get; set; }
    public int SubmissionGradesCount { get; set; }
    public string? ErrorMessage { get; set; }
    public Assignment? Assignment { get; set; }
}
```

### Configuration
- Table: `AssignmentAiGradingJobs`
- Index on `AssignmentId` (non-unique)
- Index on `Status`
- `CreatedAtUtc` default `SYSUTCDATETIME()`
- `SubmissionGradesCount` default 0

### New Repository Methods (`IAssignmentRepository`)
```csharp
Task<AssignmentAiGradingJob> CreateJobAsync(AssignmentAiGradingJob job);
Task<AssignmentAiGradingJob?> GetPendingJobAsync(long assignmentId);   // Status == Created
Task<AssignmentAiGradingJob?> GetJobAsync(long jobId);
Task<bool> HasIncompleteJobAsync(long assignmentId);                   // Status == Created or Pending
Task<bool> UpdateJobAsync(AssignmentAiGradingJob job);
Task<IReadOnlyList<UngradedSubmissionDTO>> GetUngradedSubmissionsAsync(long assignmentId);
Task<AssignmentSubmission?> GetSubmissionAsync(long submissionId);     // idempotency re-query
```

### New DTOs
| Path | Purpose |
|------|---------|
| `Backend/DataAccess-Layer/Models/UngradedSubmissionDTO.cs` | `{ SubmissionId, StudentId, StudentName, FolderId }` |
| `Backend/DataAccess-Layer/Models/AssignmentAiGradingPreferenceResponseDTO.cs` | AI preferences response |
| `Backend/DataAccess-Layer/Models/CreateAiGradingPreferenceRequest.cs` | `{ doctorInstructions, modelAnswerFileId }` |
| `Backend/DataAccess-Layer/Models/UpdateAiGradingPreferenceRequest.cs` | `{ doctorInstructions?, modelAnswerFileId? }` |

---

## Business Layer Interfaces (`IAssignmentService`)

```csharp
Task<(OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference)> GetAiGradingPreferenceAsync(long assignmentId, long doctorId);
Task<(OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference)> CreateOrUpdateAiGradingPreferenceAsync(long assignmentId, long doctorId, CreateAiGradingPreferenceRequest request);
Task<OperationResult> DeleteAiGradingPreferenceAsync(long assignmentId, long doctorId);
Task<(OperationResult Result, long? JobId)> StartAiGradingJobAsync(long assignmentId, long doctorId);
Task<bool> UpdateJobAsync(AssignmentAiGradingJob job);
```

---

## Files to Add

| Path | Purpose |
|------|---------|
| `Backend/DataAccess-Layer/Entities/AssignmentAiGradingJob.cs` | Entity |
| `Backend/DataAccess-Layer/Entities/AiGradingJobStatus.cs` | Enum |
| `Backend/DataAccess-Layer/Configurations/clsAssignmentAiGradingJobConfiguration.cs` | EF config |
| `Backend/DataAccess-Layer/Models/UngradedSubmissionDTO.cs` | Queue item DTO |
| `Backend/DataAccess-Layer/Models/AssignmentAiGradingPreferenceResponseDTO.cs` | Preferences response DTO |
| `Backend/DataAccess-Layer/Models/CreateAiGradingPreferenceRequest.cs` | Create preferences request DTO |
| `Backend/DataAccess-Layer/Models/UpdateAiGradingPreferenceRequest.cs` | Update preferences request DTO |
| `Backend/Business-Layer/Models/GradedSubmissionRecord.cs` | PDF report data DTO |
| `Backend/Business-Layer/Services/clsGradingAiGradingJob.cs` | Main job orchestrator |
| `Backend/api-layer/Controllers/Doctor/DoctorAiGradingController.cs` | Controller with POST preferences, POST start, GET job status |

---

## Files to Edit

| Path | Changes |
|------|---------|
| `Backend/DataAccess-Layer/Data/ApplicationDbContext.cs` | Add `DbSet<AssignmentAiGradingJob>` + configuration |
| `Backend/DataAccess-Layer/Interfaces/IAssignmentRepository.cs` | Add new repository methods |
| `Backend/DataAccess-Layer/Data/clsAssignmentRepository.cs` | Implement new repository methods |
| `Backend/Business-Layer/Interfaces/IAssignmentService.cs` | Add preference + job service methods |
| `Backend/Business-Layer/Services/clsAssignmentService.cs` | Implement preference + job methods |
| `Backend/api-layer/Program.cs` (DI) | Register `clsGradingAiGradingJob` (transient/scoped) |
| `Backend/api-layer/Controllers/Doctor/DoctorAssignmentController.cs` | No changes needed (new controller handles AI grading routes) |

---

## Existing Dependencies Reused

- `IAiService` — `StartSessionAsync`, `SendMessageUntilSuccessAsync`, `EndSessionAsync`, `UploadFileAsync`
- `clsAssignmentService.GradeSubmissionAsync` — saves grade + emails student
- `IFileService` — downloads submission files from folder IDs
- `IPdfGenerationService` / `clsPdfGenerationService` — builds PDF report
- `IEmailSender` — emails PDF or failure notice to doctor
- `IBackgroundJobClient` — enqueues Hangfire job (already injected in `clsAssignmentService`)

---

## Edge Cases & Handling

| Scenario | Handling |
|----------|----------|
| Doctor not authorized for subject | `403 Forbidden` on start endpoint |
| Assignment missing / soft-deleted | `404 Not Found` |
| No AI preferences configured | `400 Bad Request` on start |
| Another job already running | `409 Conflict` on start |
| No ungraded submissions | Job runs, queue empty → **Failed**, doctor email *"No submissions were graded"* |
| All AI services fail before any grade | Job **Failed**, doctor email *"No submissions were graded"* (no PDF) |
| All AI services fail after partial grades | Job **Failed**, doctor gets PDF with graded submissions + generic note |
| Timeout (1 hour) before any grade | Job **Failed**, doctor email *"No submissions were graded"* |
| Timeout after partial grades | Job **Failed**, doctor gets PDF + generic note |
| Student already graded (race condition) | Idempotency check → skip silently |
| Missing submission files on Drive | Treated as AI service error → fallback to next service |
| Mid-batch AI failure | Graded items saved, remainder re-queued, next service tried |

---

## Doctor Email Templates

**Success:**
- Subject: `AI Grading Complete: {AssignmentName}`
- Body: `Graded {count} submissions. Report attached.` + PDF

**Partial (Failed/Timeout with grades):**
- Subject: `AI Grading Partial: {AssignmentName}`
- Body: `Graded {count} submissions before the job stopped. Report attached. Grading did not complete for all submissions.` + PDF

**Failed (0 graded):**
- Subject: `AI Grading Failed: {AssignmentName}`
- Body: `AI grading for assignment '{AssignmentName}' could not be completed. No submissions were graded.` (no PDF, no failure reason details)

---

## Hangfire Trigger

```csharp
// In DoctorAiGradingController POST .../start endpoint:
_backgroundJobClient.Enqueue<clsGradingAiGradingJob>(x => 
    x.ExecuteAsync(assignmentId, doctorId, CancellationToken.None));
```

---

## Implementation Order

1. Add entity + configuration + DbSet (DataAccess)
2. Add repository methods + implementation (DataAccess)
3. Add service interface + implementation (Business)
4. Add `clsGradingAiGradingJob` class (Business)
5. Add API controller (api-layer)
6. Register DI + Hangfire enqueue
7. Create DB migration