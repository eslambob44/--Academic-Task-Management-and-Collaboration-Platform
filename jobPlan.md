# AI Grading Job — Implementation Plan

## Overview

`clsGradingAiGradingJob` is a business-layer class that grades all ungraded submissions for one assignment using AI services, then emails the results to the doctor. It is triggered by Hangfire, not by an API endpoint.

---

## Inputs

- **Assignment ID** — which assignment to grade
- **Doctor ID** — the doctor who requested grading

---

## Execution Flow

### 1. Authorization Check
- Verify doctor is a member of the assignment's enrolled subject via `CanDoctorCreateAsync(subjectId, doctorId)`.
- If not authorized: log, mark job **Failed**, send failure email to doctor, **return** (no throw).

### 2. Find Grading Job
- Look up existing `AssignmentAiGradingJob` with status **Created** for this assignment.
- If none: mark Failed, email doctor, return.
- If another job has status **Created** or **Pending** (incomplete): mark Failed, email doctor, return.
- Claim job: set status **Pending**, save.

### 3. Load Grading Context (once)
- Fetch assignment details (name, description, attached files).
- Fetch AI grading preferences (doctor instructions, model answer file ID).
- Download model answer file to stream.
- Build **first message** for AI sessions: assignment info + doctor instructions + model answer file + grading prompt.

### 4. Build Ungraded Queue
- Single DB query: all submissions where `Grade IS NULL` for this assignment.
- For each: SubmissionId, StudentId, **StudentName**, FolderId.
- This list is the master queue; built once, no re-queries for names.

### 5. Batch Processing Loop
While queue not empty **and** AI services remain **and** 1-hour timeout not reached:
1. Take first 50 submissions as batch.
2. Remove from queue.
3. Try first AI service in list.
4. If service throws, discard it, try next service.
5. Continue until one succeeds or list exhausted.

### 6. Process One Batch with One AI Service
For each submission in batch:
1. Download submission files from folder ID via `IFileService`.
2. Build message: student name + attached files.
3. Send via `SendMessageUntilSuccessAsync` (internal retries).
4. Parse AI response → grade + feedback.
5. **Idempotency check**: re-query submission; if `Grade != null`, skip.
6. Call `clsAssignmentService.GradeSubmissionAsync` → saves grade, emails student.
7. Add to `gradedInThisRun` list for PDF.
8. Increment job `SubmissionGradesCount`, save job.
9. End AI session.

### 7. Mid-Batch Failure Recovery
If AI service fails mid-batch (e.g., 20 of 30):
- First 19 already saved (student emails sent).
- Remaining 10 pushed back to **front of master queue**.
- Current AI service removed from available list.
- Loop continues with next service and updated queue.

### 8. Timeout (1 Hour)
- Wrap execution in `CancellationTokenSource(TimeSpan.FromHours(1))` linked with Hangfire token.
- On timeout: stop immediately, mark job **Failed** with *"Job timed out after 1 hour"*.

### 9. Finalize Job Status
| Condition | Job Status |
|-----------|------------|
| Queue empty | Completed |
| Queue has items, all AI services failed | Failed |
| Timeout hit | Failed |
| Zero submissions graded | Failed |

Save final status, count, completion time.

### 10. Generate PDF & Email Doctor
**If ≥1 submission graded:**
- Generate PDF report with:
  - Assignment name, doctor instructions used
  - Table: Student Name | Student ID | Grade | Feedback | Graded At
  - Summary: total, average, min, max
- **Completed** → Email: `AI Grading Complete: {Name}`, PDF attached
- **Partial (Failed/Timeout)** → Email: `AI Grading Partial: {Name}`, PDF + note *"Grading did not complete for all submissions."*

**If 0 submissions graded:**
- No PDF.
- Email: `AI Grading Failed: {Name}`, body: *"AI grading for assignment '{Name}' could not be completed. No submissions were graded."*
- **No failure reason details** in any email.

---

## Files to Add

| Path | Purpose |
|------|---------|
| `Backend/Business-Layer/Services/clsGradingAiGradingJob.cs` | Main orchestrator |
| `Backend/DataAccess-Layer/Models/UngradedSubmissionDTO.cs` | Queue item with student name |
| `Backend/Business-Layer/Models/GradedSubmissionRecord.cs` | Data for PDF report |

---

## Files to Edit

| Path | Changes |
|------|---------|
| `Backend/DataAccess-Layer/Interfaces/IAssignmentRepository.cs` | Add: `GetPendingJobAsync`, `HasIncompleteJobAsync`, `CreateJobAsync`, `UpdateJobAsync`, `GetUngradedSubmissionsAsync`, `GetSubmissionAsync` |
| `Backend/DataAccess-Layer/Data/clsAssignmentRepository.cs` | Implement new repository methods |
| `Backend/DataAccess-Layer/Data/ApplicationDbContext.cs` | Add `DbSet<AssignmentAiGradingJob>` + EF config (entity/enum from prior plan) |
| `Backend/Business-Layer/Interfaces/IAssignmentService.cs` | Add internal job CRUD wrappers if needed |
| `Backend/Business-Layer/Services/clsAssignmentService.cs` | Expose `GradeSubmissionAsync` (exists) + job wrappers |
| `Backend/api-layer/Program.cs` (DI) | Register `clsGradingAiGradingJob` |
| Hangfire enqueue site | Enqueue `ExecuteAsync(assignmentId, doctorId)` |

---

## Dependencies Injected

```csharp
public sealed class clsGradingAiGradingJob
{
    public clsGradingAiGradingJob(
        IAssignmentRepository assignmentRepo,
        IFileService fileService,
        IAssignmentService assignmentService,   // GradeSubmissionAsync (emails student)
        IPdfGenerationService pdfService,       // Generate PDF report
        IEmailSender emailService,              // Email PDF or failure to doctor
        IEnumerable<IAiService> aiServices,     // Fallback list
        ILogger<clsGradingAiGradingJob> logger);
}
```

---

## Key Rules Enforced

- **No throwing** on preconditions — graceful return with doctor email.
- **No concurrent incomplete jobs** — one Created/Pending job per assignment.
- **Idempotent saves** — re-query before writing grade.
- **One session per batch** — first message = context/preferences/model answer; then one message per student.
- **Batch size**: 50 submissions per AI session.
- **AI fallback** — if one `IAiService` throws, try next in list.
- **Timeout**: 1 hour max, then stop and email partial results.
- **Doctor always notified** — success = PDF; partial = PDF + generic note; zero = plain failure email (no reason details).