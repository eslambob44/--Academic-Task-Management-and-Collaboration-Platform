# AI Grading Job Table — Implementation Plan

## Goal
Add `AssignmentAiGradingJob` entity/table for **internal tracking** of AI grading jobs. Jobs are started internally (not via API). Only expose a GET endpoint to check status.

---

## API Endpoint (DoctorAiGradingController) — Only One

| Method | Route | Description |
|--------|-------|-------------|
| GET | `/api/doctor/ai-grading/jobs/{jobId}` | Get job status |

> **No POST endpoint** — jobs created internally (Hangfire/background service)

---

## Business Rule — "No Concurrent Incomplete Jobs" (Enforced Internally)

**Before creating a job internally:**
```csharp
var hasIncompleteJob = await _assignmentRepository.HasIncompleteJobAsync(assignmentId);
// incomplete = Status == Created OR Status == Pending

if (hasIncompleteJob)
    throw new InvalidOperationException("A grading job is already in progress for this assignment.");
```

**Repository method:**
```csharp
Task<bool> HasIncompleteJobAsync(long assignmentId);
```

---

## Files to ADD

| Path | Purpose |
|------|---------|
| `Backend/DataAccess-Layer/Entities/AssignmentAiGradingJob.cs` | Entity |
| `Backend/DataAccess-Layer/Entities/AiGradingJobStatus.cs` | Enum: Created, Pending, Completed, Failed |
| `Backend/DataAccess-Layer/Configurations/clsAssignmentAiGradingJobConfiguration.cs` | EF config |
| `Backend/DataAccess-Layer/Models/AssignmentAiGradingJobResponseDTO.cs` | Response DTO for GET endpoint |

> No `CreateAiGradingJobRequest.cs` needed (no POST)

---

## Files to EDIT

| Path | Changes |
|------|---------|
| `Backend/DataAccess-Layer/Data/ApplicationDbContext.cs` | Add `DbSet<AssignmentAiGradingJob>` + config |
| `Backend/DataAccess-Layer/Interfaces/IAssignmentRepository.cs` | Add `HasIncompleteJobAsync`, `CreateJobAsync`, `GetJobAsync`, `UpdateJobAsync` |
| `Backend/DataAccess-Layer/Data/clsAssignmentRepository.cs` | Implement |
| `Backend/Business-Layer/Interfaces/IAssignmentService.cs` | Add `GetJobStatusAsync(jobId, doctorId)` + internal `CreateJobAsync`/`UpdateJobAsync` |
| `Backend/Business-Layer/Services/clsAssignmentService.cs` | Implement |
| `Backend/api-layer/Controllers/Doctor/DoctorAiGradingController.cs` | GET `/api/doctor/ai-grading/jobs/{jobId}` only |

---

## Internal Job Creation (Not in API)

The internal caller (Hangfire job, background service) will:
1. Call `IAssignmentService.CreateJobAsync(assignmentId)` → enforces `HasIncompleteJobAsync` rule
2. Process submissions, updating `SubmissionGradesCount` and status via `UpdateJobAsync`
3. Set final status `Completed` or `Failed`

---

## Entity Design

```csharp
// Entities/AiGradingJobStatus.cs
public enum AiGradingJobStatus
{
    Created = 0,
    Pending = 1,
    Completed = 2,
    Failed = 3
}

// Entities/AssignmentAiGradingJob.cs
public class AssignmentAiGradingJob
{
    public long Id { get; set; }
    public long AssignmentId { get; set; }
    public AiGradingJobStatus Status { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public int SubmissionGradesCount { get; set; }
    public string? ErrorMessage { get; set; }

    public Assignment? Assignment { get; set; }
}
```

**Configuration:**
- Index on `AssignmentId` (non-unique — multiple jobs per assignment over time)
- Index on `Status` for filtering
- `CreatedAtUtc` default `SYSUTCDATETIME()`
- `SubmissionGradesCount` default 0

---

## Summary

- **1 API endpoint**: `GET /api/doctor/ai-grading/jobs/{jobId}`
- **0 POST endpoints** — internal only
- **Rule enforced** at repository/service layer during internal job creation
- **Layer discipline** maintained