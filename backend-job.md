# Backend-only Features Pending Frontend Integration

---

## AI Auto-Grading

A doctor can hand an assignment to the AI: it grades every submission that has no grade yet, then emails the doctor a PDF report of that run. Grading runs in the background.

### Get AI grading draft (added)

**API Endpoint:**
`GET /api/doctor/assignments/{assignmentId}/ai-grade`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).
- Path parameter: `assignmentId` (long).
- Rate limit: only the global 1000 requests/minute per user/IP.

**Request Body:** None.

**Response Body Example (200 OK):**
```json
{
  "instructions": "Grade strictly against the rubric discussed in class.",
  "answerFile": {
    "fileId": 42,
    "fileName": "answer-key.pdf",
    "mimeType": "application/pdf",
    "sizeInBytes": 245760,
    "webViewLink": "https://drive.google.com/file/d/1AbCdEfGhIjKlMnOp/view",
    "contentBase64": "JVBERi0xLjQKJcfsj6IKNSAwIG9iago8PC9MZW5ndGg..."
  }
}
```

- `instructions` — the grading instructions currently stored for this assignment, or `null` when none were saved.
- `answerFile` — the answer key currently stored for this assignment, or `null` when none exists.
- `contentBase64` — the full file content, base64-encoded (files can be up to 25 MB, so the encoded payload can be roughly 33 MB).

**Valid input:**
- Valid Doctor token with a `profileId` claim.
- `assignmentId`: positive integer for an assignment the doctor manages (subject owner or member).

**Invalid input:**
- 400 `InvalidRequest` — `assignmentId` ≤ 0 or the `profileId` claim is not a positive number.
  ```json
  {
    "errorCode": "InvalidRequest",
    "description": "A valid assignment and user profile are required."
  }
  ```
- 401 `InvalidProfile` — missing/invalid `profileId` claim in token.
  ```json
  {
    "errorCode": "InvalidProfile",
    "description": "No valid doctor profile is linked to this token."
  }
  ```
- 403 `NotAllowed` — the doctor does not manage the assignment's subject.
  ```json
  {
    "errorCode": "NotAllowed",
    "description": "You are not allowed to view this draft."
  }
  ```
- 404 `AssignmentNotFound` — assignment does not exist.
  ```json
  {
    "errorCode": "AssignmentNotFound",
    "description": "The assignment could not be found."
  }
  ```
- 400 `DownloadFailed` — the stored answer key exists but could not be downloaded from Drive.
  ```json
  {
    "errorCode": "DownloadFailed",
    "description": "Failed to download the answer file."
  }
  ```

**Frontend integration notes:**
- Use this to pre-fill the AI grading form: the textarea with `instructions` and the currently stored answer key name.
- To let the doctor download the stored key, use `webViewLink` or turn `contentBase64` into a blob download; do not render the base64 string.

---

### Start AI grading (added)

**API Endpoint:**
`POST /api/doctor/assignments/{assignmentId}/ai-grade`

- Requires a Doctor token (`Authorization: Bearer <accessToken>`, roles: `Doctor`, policy: `NotDeleted`).
- Path parameter: `assignmentId` (long).
- Content type: `multipart/form-data`.
- Rate limit: only the global 1000 requests/minute per user/IP.

**Request Body:**
```
instructions: "Grade strictly against the rubric discussed in class."
answerFile: (binary file, optional)
```

- `instructions` (optional string) — grading instructions for the AI, trimmed, at most 2000 characters. When omitted or blank, any previously stored instructions are cleared.
- `answerFile` (optional file) — answer key, at most 25 MB, extension must be one of `.jpg .jpeg .png .gif .webp .pdf .doc .docx .xls .xlsx .ppt .pptx .txt .zip`.
- When `answerFile` is omitted, the stored answer key (if any) is kept unchanged.

**Response Body Example (200 OK):**
```json
{
  "message": "When grading finish , we will send you an email"
}
```

The message text is returned verbatim by the backend; display it as-is.

**Valid input:**
- Valid Doctor token with a `profileId` claim.
- `assignmentId`: positive integer for an assignment the doctor manages.
- `instructions`: optional, ≤ 2000 characters after trimming.
- `answerFile`: optional, non-empty, ≤ 25 MB, allowed extension.
- At least one submission on the assignment must still have no grade.

**Invalid input:**
- 400 `InvalidRequest` — `assignmentId` ≤ 0 or invalid `profileId` claim.
  ```json
  {
    "errorCode": "InvalidRequest",
    "description": "A valid assignment and user profile are required."
  }
  ```
- 400 `InvalidRequest` — instructions longer than 2000 characters.
  ```json
  {
    "errorCode": "InvalidRequest",
    "description": "The instructions must be at most 2000 characters."
  }
  ```
- 400 `InvalidRequest` — uploaded file is empty.
  ```json
  {
    "errorCode": "InvalidRequest",
    "description": "The file is empty."
  }
  ```
- 400 `FileTooLarge` — uploaded file exceeds 25 MB.
  ```json
  {
    "errorCode": "FileTooLarge",
    "description": "The file exceeds the 25 MB limit."
  }
  ```
- 400 `UnsupportedFileType` — extension not in the allowed list.
  ```json
  {
    "errorCode": "UnsupportedFileType",
    "description": "This file type is not allowed."
  }
  ```
- 400 `NothingToGrade` — every submission already has a grade.
  ```json
  {
    "errorCode": "NothingToGrade",
    "description": "There are no ungraded submissions for this assignment."
  }
  ```
- 400 `UploadFailed` — failed to save the instructions, or to read/save/delete the answer key.
  ```json
  {
    "errorCode": "UploadFailed",
    "description": "Failed to save instructions."
  }
  ```
  Other descriptions on this code: `"Failed to download existing answer key for comparison."`, `"The file could not be uploaded."`, `"The file could not be removed."`.
- 401 `InvalidProfile` — missing/invalid `profileId` claim in token.
  ```json
  {
    "errorCode": "InvalidProfile",
    "description": "No valid doctor profile is linked to this token."
  }
  ```
- 403 `NotAllowed` — the doctor does not manage the assignment's subject.
  ```json
  {
    "errorCode": "NotAllowed",
    "description": "You are not allowed to grade this assignment."
  }
  ```
- 404 `AssignmentNotFound` — assignment does not exist, is deleted, or its enrolled subject is deleted.
  ```json
  {
    "errorCode": "AssignmentNotFound",
    "description": "The assignment could not be found."
  }
  ```
- 409 `AiGradingInProgress` — an AI grading session for this assignment is already pending or running.
  ```json
  {
    "errorCode": "AiGradingInProgress",
    "description": "An AI grading session is already in progress for this assignment."
  }
  ```
- 500 `GradingStartFailed` — the background job could not be queued.
  ```json
  {
    "errorCode": "GradingStartFailed",
    "description": "Failed to start the grading job."
  }
  ```

**Explanation:**
- Accepts the request, stores instructions and answer key, and queues a background grading run. The response is returned immediately; grades appear later.
- Only submissions with no grade are touched. Grades already given by a doctor are never overwritten. AI grades are written to the existing `grade` and `feedback` submission fields with the requesting doctor as the grader.
- Each run grades at most 100 submissions within a 1-hour deadline; the run stops at the deadline and reports what it graded. Posting again later continues with the remaining ungraded submissions.
- The AI grade is kept only when it is between 0 and the assignment's max grade with at most 2 decimals; otherwise that submission is skipped.
- Instructions and answer key handling: omitted instructions clear the stored instructions; re-uploading the identical answer key (same SHA-256) changes nothing; a different answer key replaces the stored one.
- When the run ends, the doctor receives an email with a PDF report listing only the grades produced by that run. Each graded student also receives the existing "submission graded" email.
- If the AI provider's daily quota is reached, the run stops early, reports partial results, and the next request resumes the remaining students.

**Frontend integration notes:**
- Send a real `multipart/form-data` request with the field names exactly `instructions` and `answerFile`; omit `answerFile` when the doctor keeps the existing key.
- Disable the button after success and show the returned `message`; there is no progress or status endpoint — refresh the assignment's submissions to see grades as they arrive.
- Treat 409 `AiGradingInProgress` as "a run is already active for this assignment", not as a validation error.
- A run that stops on the 1-hour deadline or the provider quota only means "not finished yet"; the doctor can start it again to continue.

---

(Last updated: 2026-12-09)
