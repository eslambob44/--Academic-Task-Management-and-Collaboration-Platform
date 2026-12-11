# AI Grading Preferences — File Upload Endpoint Plan

## Goal
Add a dedicated file upload endpoint for AI grading preferences that stores the model answer file in a structured Drive path and returns the `fileId` for use in the preferences.

---

## New API Endpoint

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/doctor/assignments/{assignmentId}/ai-grading/upload` | Doctor + NotDeleted | Upload model answer file for AI grading |

**Request:** `multipart/form-data`
- `file` (IFormFile) — the model answer file (PDF, DOCX, TXT, etc.)

**Success Response:** `200 OK`
```json
{
  "fileId": 42,
  "fileName": "model-answer.pdf",
  "sizeInBytes": 102400,
  "mimeType": "application/pdf",
  "webViewLink": "https://drive.google.com/file/d/.../view"
}
```

---

## Drive Folder Structure

```
RootFolder
└── {SubjectName}
    └── Assignments
        └── {AssignmentName}
            └── Preferences
                └── {uploaded-file.pdf}
```

- Path: `SubjectName/Assignments/AssignmentName/Preferences/`
- Folder purpose: `FolderPurpose.AssignmentAttachment` (reuse existing) or new `FolderPurpose.AiGradingPreference`
- File goes directly in `Preferences/` folder

---

## Implementation Steps

### 1. Add FileService Method
```csharp
// IFileService
Task<(OperationResult Result, FileUploadResponseDTO? File)> UploadAiGradingPreferenceFileAsync(
    long assignmentId,
    long actorProfileId,
    bool isDoctor,
    DriveUploadFile file,
    CancellationToken cancellationToken = default);
```

**Logic:**
- Get assignment → verify doctor owns subject
- Get subject name + assignment name
- Ensure Drive folder path: `SubjectName/Assignments/AssignmentName/Preferences/`
  - Create folder if missing (reuse `EnsureFolderPathAsync`)
  - Track folder in `DriveFolder` table with `Purpose = FolderPurpose.AssignmentAttachment` (or new purpose)
- Upload file to that folder via `UploadToFolderAsync`
- Create `FileRecord` with metadata (DriveFileId, FileName, MimeType, SizeInBytes, WebViewLink, DriveFolderId, UploadedAtUtc, Used = false)
- Return `FileUploadResponseDTO` with `FileId` (the `FileRecord.Id`)

### 2. Add Controller Endpoint
```csharp
// DoctorAiGradingController
[HttpPost("assignments/{assignmentId:long}/ai-grading/upload")]
[ProducesResponseType(typeof(FileUploadResponseDTO), StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
[ProducesResponseType(StatusCodes.Status403Forbidden)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
public async Task<IActionResult> UploadAiGradingPreferenceFile(
    long assignmentId,
    IFormFile file)
{
    // Validate file (size, type)
    // Get profileId from token
    // Call fileService.UploadAiGradingPreferenceFileAsync
    // Return result
}
```

### 3. Validation Rules
| Rule | Limit |
|------|-------|
| Max file size | 25 MB (reuse `clsFileLimits.MaxFileSizeBytes`) |
| Allowed extensions | `.pdf`, `.doc`, `.docx`, `.txt`, `.md` (subset of existing `AllowedExtensions`) |
| File required | Yes |

---

## Files to Add

| Path | Purpose |
|------|---------|
| None — uses existing `FileUploadResponseDTO`, `DriveUploadFile`, `FileRecord` |

---

## Files to Edit

| Path | Changes |
|------|---------|
| `Backend/Business-Layer/Interfaces/IFileService.cs` | Add `UploadAiGradingPreferenceFileAsync` method signature |
| `Backend/Business-Layer/Services/clsFileService.cs` | Implement `UploadAiGradingPreferenceFileAsync` |
| `Backend/api-layer/Controllers/Doctor/DoctorAiGradingController.cs` | Add `POST .../ai-grading/upload` endpoint |

---

## Integration with Preferences Flow

1. Doctor calls `POST /api/doctor/assignments/{assignmentId}/ai-grading/upload` with model answer file
2. Gets back `{ "fileId": 42, ... }`
3. Doctor calls `POST /api/doctor/assignments/{assignmentId}/ai-grading` with:
   ```json
   {
     "doctorInstructions": "Grade on correctness...",
     "modelAnswerFileId": 42
   }
   ```
4. Later clicks "Start AI Grading" → `POST .../ai-grading/start`

---

## Edge Cases Handled

| Scenario | Handling |
|----------|----------|
| Assignment not found / not owned by doctor | `404` / `403` |
| File too large / wrong type | `400` with error code |
| Drive folder creation fails | `500` / `400` "UploadFailed" |
| FileRecord creation fails | Rollback Drive upload (best effort), return error |

---

## Reused Components

- `clsFileService.UploadToFolderAsync` — uploads to Drive
- `clsFileService.EnsureFolderPathAsync` — creates Drive folder path
- `DriveFolderRepository` — tracks folder metadata
- `FileRecordRepository` — stores file metadata
- `clsFileLimits.MaxFileSizeBytes` — 25 MB limit
- `AllowedExtensions` — validation

---

## No Database Migration Needed

Uses existing tables:
- `DriveFolders` — tracks the `Preferences` folder
- `FileRecords` — stores uploaded file metadata

---

## Summary

**One new endpoint** in `DoctorAiGradingController` that:
1. Validates doctor owns assignment
2. Ensures Drive folder `SubjectName/Assignments/AssignmentName/Preferences/`
3. Uploads file there
4. Creates `FileRecord` with metadata
5. Returns `fileId` for use in AI grading preferences

**Minimal code, maximal reuse.** Ready to implement.