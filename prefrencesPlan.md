# AI Grading Preferences — Implementation Plan

## Goal
Add an `AssignmentAiGradingPreference` entity/table attached to `Assignment` with:
- `Id` (PK)
- `AssignmentId` (FK, unique — one preference per assignment)
- `DoctorInstructions` (string, optional)
- `ModelAnswerFileId` (FK to FileRecord, optional)

Managed by doctors only. API endpoints under `/api/doctor/assignments/{assignmentId}/ai-grading`.

---

## Files to ADD

| Path | Purpose |
|------|---------|
| `Backend/DataAccess-Layer/Entities/AssignmentAiGradingPreference.cs` | Entity class (no `cls` prefix) |
| `Backend/DataAccess-Layer/Configurations/clsAssignmentAiGradingPreferenceConfiguration.cs` | EF Core config with unique index on `AssignmentId` |
| `Backend/DataAccess-Layer/Models/AssignmentAiGradingPreferenceResponseDTO.cs` | API response DTO |
| `Backend/DataAccess-Layer/Models/CreateAiGradingPreferenceRequest.cs` | Create request DTO |
| `Backend/DataAccess-Layer/Models/UpdateAiGradingPreferenceRequest.cs` | Update request DTO |
| `Backend/api-layer/Controllers/Doctor/DoctorAiGradingController.cs` | Controller with GET, POST, DELETE |

---

## Files to EDIT

| Path | Changes |
|------|---------|
| `Backend/DataAccess-Layer/Data/ApplicationDbContext.cs` | Add `DbSet<AssignmentAiGradingPreference>` and `ApplyConfiguration` |
| `Backend/DataAccess-Layer/Interfaces/IAssignmentRepository.cs` | Add 4 repository methods |
| `Backend/DataAccess-Layer/Data/clsAssignmentRepository.cs` | Implement the 4 repository methods |
| `Backend/Business-Layer/Interfaces/IAssignmentService.cs` | Add 3 service methods |
| `Backend/Business-Layer/Services/clsAssignmentService.cs` | Implement service methods with `CanDoctorCreateAsync` auth |

---

## Repository Methods (IAssignmentRepository)

```csharp
Task<AssignmentAiGradingPreference?> GetByAssignmentIdAsync(long assignmentId);
Task<AssignmentAiGradingPreference> CreateAsync(AssignmentAiGradingPreference preference);
Task<AssignmentAiGradingPreference?> UpdateAsync(AssignmentAiGradingPreference preference);
Task<bool> DeleteAsync(long assignmentId);
```

---

## Service Methods (IAssignmentService)

```csharp
Task<(OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference)> GetAiGradingPreferenceAsync(long assignmentId, long doctorId);
Task<(OperationResult Result, AssignmentAiGradingPreferenceResponseDTO? Preference)> CreateOrUpdateAiGradingPreferenceAsync(long assignmentId, long doctorId, CreateAiGradingPreferenceRequest request);
Task<OperationResult> DeleteAiGradingPreferenceAsync(long assignmentId, long doctorId);
```

All methods verify: `await _assignmentRepository.CanDoctorCreateAsync(assignment.SubjectOwnerId, doctorId)`

---

## API Endpoints (DoctorAiGradingController)

| Method | Route | Description |
|--------|-------|-------------|
| GET | `/api/doctor/assignments/{assignmentId}/ai-grading` | Get preference |
| POST | `/api/doctor/assignments/{assignmentId}/ai-grading` | Create or update (upsert) |
| DELETE | `/api/doctor/assignments/{assignmentId}/ai-grading` | Delete preference |

All endpoints require `Doctor` role + `isDeleted = false` (existing middleware).

---

## Validation Rules

- `ModelAnswerFileId` must reference an existing `FileRecord`
- `FileRecord` must belong to the same enrolled subject as the assignment
- `DoctorInstructions` max length: 5000 characters (configurable)

---

## Risks / Impact

- **DB migration required** — new table with FKs to `Assignments` and `FileRecords`
- **Layer discipline** — api-layer → Business-Layer → DataAccess-Layer only
- **Authorization** — reuses existing `CanDoctorCreateAsync` pattern
- **Doctor soft-delete** — enforced by existing `[Authorize]` middleware requiring `isDeleted = false`