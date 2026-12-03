# Backend Feature Status — Assignments, Attachments and Files

## Database model (migration generated and applied)

- Migration `20261202172206_AddDriveFolders` was generated and applied.
- Migration `20261203140724_AddAssignmentSubmissionAssignmentIdIndex` was generated and applied: adds the
  nonclustered index `IX_AssignmentSubmissions_AssignmentId` on `AssignmentSubmissions.AssignmentId`.
  - It duplicates the leading column of the existing unique `(AssignmentId, StudentId)` index; it was added on
    request and adds write/space cost without a query benefit.
- `Files` (`FileRecord`): `Id`, `DriveFileId` (unique, max 256), `FileName` (max 255), `MimeType` (max 150),
  `SizeInBytes` (bigint), `WebViewLink` (max 2048), `UploadedAtUtc` (default `SYSUTCDATETIME()`),
  `Used` (bit, default 0), `DriveFolderId` (required) -> `DriveFolders`.
  - The `Files` -> `DriveFolders` foreign key is `ON DELETE CASCADE`: a file cannot outlive its folder.
  - `Used = false` means the file has been uploaded but not confirmed by assignment creation or assignment edit.
- `DriveFolders` (`DriveFolder`): `Id`, `UploadId` (unique, max 64), `DriveFolderId` (unique, max 256),
  `EnrolledSubjectId` -> `EnrolledSubjects`, `Purpose` (`FolderPurpose`), `Name` (max 255, nullable),
  `IsUsed` (bit, default 0), `CreatedAtUtc` (default `SYSUTCDATETIME()`).
  - Indexes: unique `UploadId`, unique `DriveFolderId`, `EnrolledSubjectId`, `(IsUsed, CreatedAtUtc)`.
  - `FolderPurpose`: `AssignmentAttachment` (used now), `AssignmentSubmission` (reserved for the submission feature).
  - A folder is the unit of grouping for the create flow: it is created on the first file of an `uploadId`, claimed
    (`IsUsed = 1`, `Name` = assignment name) when the assignment is created. Unclaimed folders are removed by the
    recurring cleanup job.
- `Assignments` (`Assignment`): `Id`, `Name` (max 200), `Description` (max 2000, nullable),
  `SubjectOwnerId` -> `EnrolledSubjects.Id` (legacy column name), `DriveFolderId` (nullable) -> `DriveFolders`,
  `SubmissionType` (`File` | `Image`), `MaxGrade` decimal(5,2), `DeadlineUtc`,
  `AddedDoctorId` (nullable) -> `Doctors`, `AddedLeaderId` (nullable) -> `Students`,
  `CreatedAtUtc` (default `SYSUTCDATETIME()`), `IsDeleted` (bit, default 0).
  - `CK_Assignments_AddedBy`: exactly one of `AddedDoctorId` / `AddedLeaderId` is set.
  - Indexes on `SubjectOwnerId`, `DriveFolderId`, `AddedDoctorId`, `AddedLeaderId`; filtered unique index
    `(SubjectOwnerId, Name) WHERE IsDeleted = 0`.
  - `FileId` is **gone**: an assignment points at a folder, and the folder holds files.
- `AssignmentSubmissions` (`AssignmentSubmission`): `FolderId` is now linked to `DriveFolders` and max length 256.
  - Migration `20261203143513_AddAssignmentSubmissionDriveFolderForeignKey` was generated and applied: shrinks
    `FolderId` from `nvarchar(500)` to `nvarchar(256)`, adds unique `IX_AssignmentSubmissions_FolderId`, and adds
    `AK_DriveFolders_DriveFolderId` (needed as the FK principal key; redundant with the existing unique index on the
    same column, harmless).
- Migration `20261203154817_AddAssignmentSoftDeleteAndNameUniqueness` was generated and applied: adds
  `Assignments.IsDeleted` (bit, not null, default 0) and the filtered unique index
  `IX_Assignments_SubjectOwnerId_Name` on `(SubjectOwnerId, Name)` with `WHERE [IsDeleted] = 0`.
  - Relationship: one submission <-> one folder (`WithOne`, `FK AssignmentSubmissions.FolderId -> DriveFolders.DriveFolderId`,
    `ON DELETE RESTRICT`).
  - `Grade` values are still clamped by query when an assignment max grade is lowered.
  - Indexes: unique `(AssignmentId, StudentId)`, `AssignmentId`, `StudentId`, `DoctorId`, unique `FolderId`.
- `DbSet`s and configurations registered in `ApplicationDbContext`, including `DriveFolders`.

## Already enforced by the database

- Exactly one assignment author (XOR check constraint).
- Assignment names are unique per enrolled subject among non-deleted assignments: filtered unique index
  `(SubjectOwnerId, Name) WHERE IsDeleted = 0`.
- A file always belongs to a folder; deleting a folder cascades to its files.
- An assignment can reference a folder, and that folder cannot be hard-deleted while the assignment exists (FK `Restrict`).
- Grade cannot exist without `DoctorId`; one submission per student per assignment.
- `Files.DriveFileId` and `DriveFolders.UploadId` / `DriveFolderId` are unique; lengths and precision are fixed.

## Implemented

### Upload an attachment file — `POST /api/doctor/files`, `POST /api/student/files`

1. Actor comes from the token (`profileId`); never from the body.
2. Actor must be allowed on the enrolled subject: owner doctor, a `SubjectDoctorMember`, or a `SubjectLeader`
   (doctor route uses the doctor rule, student route the leader rule).
3. `uploadId` is a client-generated GUID and groups the files of one assignment attempt; every file of the
   same assignment must reuse it.
4. One file per request. Rules: <= 25 MB (26,214,400 bytes), extension whitelist
   (`jpg jpeg png gif webp pdf doc docx xls xlsx ppt pptx txt zip`), stream must be seekable.
5. A folder cannot hold more than `FileSettings:MaxFilesPerFolder` files total (used or not; default 10,
   `TooManyFiles` on the next file), cannot be reused after it was claimed (`UploadAlreadyUsed`), and must belong to
   the same enrolled subject (`UploadSubjectMismatch`).
6. First file of an `uploadId`: creates the Drive folder `Root/<subject name>/Assignments/pending-<uploadId>`,
   inserts the `DriveFolders` row (`IsUsed = 0`).
7. Every file: uploads to Drive, then inserts the `Files` row with `Used = false`. A failure removes the Drive file;
   a failure on the first file also removes the folder row and the Drive folder.
8. No per-folder Hangfire cleanup job is scheduled. The recurring `cleanup-unused-files` job owns expiry.
9. Returns `uploadId`, `driveFolderId` (Drive string id), `fileId`, `fileName`, `sizeInBytes`, `webViewLink`, `fileCount`.

### Create an assignment — `POST /api/doctor/assignments`, `POST /api/student/assignments`

1. Same actor/permission rules; the author column is set from the token (`AddedDoctorId` or `AddedLeaderId`).
2. The enrolled subject must exist and not be soft-deleted; otherwise `SubjectNotFound`.
3. `Name` trimmed, 1..200, and unique per enrolled subject among non-deleted assignments (case-insensitive under the
   default SQL Server collation). A duplicate returns `400 DuplicateAssignmentName`; the database has the filtered unique
   index as a final guard.
4. `Description` <= 2000 (blank becomes `null`); `SubmissionType` must be `File` or `Image`.
5. `MaxGrade` > 0 and <= 999.99; `DeadlineUtc` must be UTC (a `Local` value is rejected) and in the future.
6. `uploadId` is optional: without it the assignment has no folder; with it the folder must exist, be unused, be
   `AssignmentAttachment`, and belong to the same enrolled subject.
7. The Drive folder is renamed to the assignment name, then one transaction claims the folder
   (`UPDATE ... WHERE IsUsed = 0`), sets `Files.Used = 1` for that folder, and inserts the assignment. Losing the claim
   returns `UploadAlreadyUsed`; a duplicate-name race returns `DuplicateAssignmentName`.
8. Returns the assignment plus its file list.

### Edit an assignment — `PUT /api/doctor/assignments/{assignmentId}`, `PUT /api/student/assignments/{assignmentId}`

1. The actor must be allowed on the assignment's enrolled subject: owner doctor, a `SubjectDoctorMember`, or a
   `SubjectLeader`. Any such member may edit, not only the original author. The enrolled subject must not be
   soft-deleted; otherwise `SubjectNotFound`.
2. Request body (`UpdateAssignmentRequest`): `Description`, `SubmissionType`, `MaxGrade`, `DeadlineUtc`. No `Name`,
   no file ids, no folder, no author columns.
3. `Description` trimmed, blank becomes `null`, max 2000. `SubmissionType` must be `File` or `Image`. `MaxGrade` > 0
   and <= 999.99.
4. `DeadlineUtc`: `Local` is rejected; `Unspecified` is treated as UTC. It must be in the future (`DeadlineInPast`)
   and it cannot be earlier than the current stored deadline (`DeadlineBeforePrevious`). Equal is accepted. Past is
   checked before earlier.
5. Lowering `MaxGrade` clamps any existing `AssignmentSubmissions.Grade` above the new max down to it. The update runs
   in one transaction: clamp grades, update the assignment, set `Files.Used = 1` for the assignment folder (if any),
   commit.
6. Returns `200 OK` with `AssignmentResponseDTO`.

### Add a file to an assignment — `POST /api/doctor/assignments/{assignmentId}/files`, `POST /api/student/assignments/{assignmentId}/files`

1. Same permission rule as edit. The enrolled subject must not be soft-deleted; otherwise `SubjectNotFound`. Multipart
   form with one `file`.
2. Same file validation as upload: non-empty, readable, seekable, <= 25 MB, allowed extension.
3. If the assignment has no folder, the service creates a Drive folder at `Root/<subject>/Assignments/<assignment.Name>`,
   inserts a `DriveFolders` row (`IsUsed = true`, `Purpose = AssignmentAttachment`), and sets the assignment folder.
   If the assignment already has a folder, it must exist and be `AssignmentAttachment`.
4. Total file count in the folder (used or not) must be below `FileSettings:MaxFilesPerFolder` (`TooManyFiles`).
5. The file is uploaded to Drive, then a `Files` row is inserted with `Used = false`. No Hangfire job is scheduled;
   the recurring sweep owns expiry.
6. On Drive/DB failure after creating a new folder for this request, the service best-effort clears the assignment folder,
   deletes the folder row, and deletes the Drive folder.
7. Returns `200 OK` with `AssignmentFileResponseDTO`.

### Remove a file from an assignment — `DELETE /api/doctor/assignments/{assignmentId}/files/{fileId}`, `DELETE /api/student/assignments/{assignmentId}/files/{fileId}`

1. Same permission rule as edit.
2. The file must belong to the given assignment's folder (`FileNotFound` otherwise).
3. The Drive file is deleted first; `false` (already gone) continues, an exception returns `UploadFailed` and keeps the row.
4. The `Files` row is deleted. The folder is never deleted, even when it becomes empty.
5. The enrolled subject must not be soft-deleted; otherwise the response is `SubjectNotFound`.
6. Returns `200 OK` with `AssignmentResponseDTO`.

### Delete an assignment — `DELETE /api/doctor/assignments/{assignmentId}`

1. Doctor only (owner doctor or `SubjectDoctorMember`, Doctor or TA).
2. Soft delete only: sets `Assignments.IsDeleted = true`. The assignment folder, files, submissions and grades are kept.
3. A soft-deleted assignment is excluded from all reads/lists/grading/submission queries and file-download contexts; it
   returns `AssignmentNotFound`/`SubmissionNotFound` as a missing resource.
4. A missing or already-deleted assignment returns `AssignmentNotFound`; a non-member returns `NotAllowed`
   (`You are not allowed to delete this assignment.`).
5. Returns `204 No Content`. No Drive call and no email.

### Recurring cleanup job (`clsFileService.DeleteUnusedFilesAsync`, Hangfire, minutely)

- Registered as recurring job `cleanup-unused-files` with `Cron.Minutely`.
- Uses `FileSettings:UnusedLifetimeMinutes` (default/fallback 15).
- Pass 1: unused folders (`DriveFolders.IsUsed = 0 && CreatedAtUtc < cutoff`), ordered by `CreatedAtUtc`. For each,
  conditional delete `WHERE Id = @id AND !IsUsed`; if a row was deleted, delete the Drive folder (Drive errors swallowed
  so the sweep continues). Folder delete cascades `Files` rows.
- Pass 2: unused files (`Files.Used = 0 && UploadedAtUtc < cutoff`) inside claimed folders, ordered by `UploadedAtUtc`.
  For each, conditional delete `WHERE Id = @id AND !Used`; if a row was deleted, delete the Drive file.

### Read one assignment — `GET /api/doctor/assignments/{assignmentId}`, `GET /api/student/assignments/{assignmentId}`

1. Actor comes from the token (`profileId`). Doctor route uses the doctor rule (owner doctor or `SubjectDoctorMember`);
   student route uses the leader rule (`SubjectLeader`).
2. The assignment is loaded only when it is not soft-deleted and its enrolled subject is not soft-deleted; otherwise the
   response is `AssignmentNotFound`, the same as a missing assignment.
3. Response (`AssignmentInfoResponseDTO`): `id`, `enrolledSubjectId`, `name`, `description`, `submissionType`,
   `maxGrade`, `deadlineUtc`, `gradingStatus`, `attachments`.
4. `gradingStatus` (`AssignmentGradingStatus`): `NoSubmissions` when the assignment has no submission rows,
   `Graded` when every submission has a grade, `InGrade` when at least one submission is ungraded.
5. `attachments` (`AssignmentAttachmentResponseDTO`): `fileId`, `fileName`, `sizeInBytes`, `mimeType`,
   `uploadedAtUtc`, `webViewLink`; ordered by `fileId`. Empty when the assignment has no folder.
6. Errors: `InvalidRequest` (bad ids), `AssignmentNotFound` (missing or soft-deleted subject), `NotAllowed`
   (`You are not allowed to view this assignment.`).

### List a subject's assignments — `GET /api/doctor/subjects/{enrolledSubjectId}/assignments`

1. Doctor only (owner doctor or `SubjectDoctorMember`). Enrolled-subject id, not subject id.
2. A missing or soft-deleted enrolled subject returns `SubjectNotFound`.
3. Returns every assignment of the enrolled subject, ordered by `CreatedAtUtc` descending then `Id` descending.
   No paging.
4. Rows (`DoctorAssignmentListItemDTO`): `assignmentId`, `name`, `submissionType`, `deadlineUtc`, `maxGrade`,
   `submittedStudentsCount` (submission rows), `acceptedStudentsCount` (accepted enrollments of the subject),
   `gradingStatus` (same three values as the detail endpoint).
5. Errors: `InvalidRequest` (bad ids), `SubjectNotFound`, `NotAllowed`
   (`You are not allowed to list assignments for this subject.`).

### New-assignment email — Hangfire job

1. `clsAssignmentService.CreateAsync` enqueues `IAssignmentNotificationService.SendNewAssignmentEmailsAsync`
   after the assignment is committed; doctor- and leader-created assignments both trigger it. Edits do not.
2. A queueing failure is caught and swallowed: the request still succeeds, the email is just missing.
3. Recipients: `StudentSubjectEnrollments` with `IsAccepted = true` for the assignment's enrolled subject, whose
   `IdentityUser` email is confirmed and non-empty; addresses are distinct.
4. One email, every recipient in `Bcc`; the visible `To` is the configured `Email:FromAddress`. No recipient sees another.
5. Subject: `New assignment: {Name} - {SubjectName}`. Body: subject name, assignment name, description
   (`No description` when blank), submission type, max grade, deadline as `yyyy-MM-dd HH:mm 'UTC'`; values HTML-encoded.
6. A send failure propagates so Hangfire retries the whole batch; recipients already reached before a partial failure
   can receive a duplicate. No email is sent when the assignment is gone, the subject is soft-deleted, or no recipient
   matches.
7. No schema change and no new endpoint.

### List an assignment's submissions — offset and keyset

1. Doctor only (owner doctor or `SubjectDoctorMember`). Two routes:
   `GET /api/doctor/assignments/{assignmentId}/submissions?page=1&pageSize=20` (offset) and
   `GET /api/doctor/assignments/{assignmentId}/submissions/keyset?pageSize=20&cursor=...` (keyset).
2. Both return the summary `totalStudents`, `submittedCount`, `gradedCount` on every page:
   - `totalStudents` — accepted enrollments of the assignment's enrolled subject.
   - `submittedCount` — those students with an `AssignmentSubmissions` row.
   - `gradedCount` — those submissions whose `Grade` is not null.
   - A submission whose student is not an accepted enrollment is excluded from rows and counts.
3. One row per accepted student, including students who did not submit:
   `studentId`, `studentName` (`IdentityUser.UserName`), `studentCardId`, `submissionId` (null when not submitted),
   `submittedAtUtc` (null when not submitted), `grade` (null when ungraded), `gradingState`.
4. `gradingState` (`AssignmentSubmissionGradingState`): `Graded` (submitted, grade set), `ToGrade` (submitted, no
   grade), `NotSubmitted` (no submission).
5. Order: submitted rows first by `SubmittedAtUtc` descending then `SubmissionId` descending, then unsubmitted rows by
   `studentName` ascending then `studentId` ascending.
6. Offset: `page` >= 1 (default 1), `pageSize` 1..100 (default 20); `totalCount` equals `summary.totalStudents`. A skip
   beyond `int.MaxValue` returns an empty page instead of an error.
7. Keyset: no cursor = first page; the response carries `hasMore` and `nextCursor`. The cursor is an unsigned base64url
   token holding the assignment id and the last sort key; it is opaque and not signed or expiring. A malformed cursor,
   or one issued for another assignment, returns `InvalidRequest`.
8. Errors: `InvalidRequest` (ids, page, page size, cursor), `AssignmentNotFound` (missing or soft-deleted subject),
   `NotAllowed` (`You are not allowed to view the submissions of this assignment.`).

### Read one submission detail — by submission or by student

1. Doctor only (owner doctor or `SubjectDoctorMember`, i.e. Doctor or TA). Both routes require the assignment to exist
   with a non-soft-deleted subject and the caller to be allowed; otherwise `AssignmentNotFound` / `NotAllowed`.
2. Routes:
   - `GET /api/doctor/assignments/{assignmentId}/submissions/{submissionId}` — the submission must exist, belong to the
     assignment, belong to an accepted student, and the subject must not be soft-deleted; otherwise `SubmissionNotFound`.
   - `GET /api/doctor/assignments/{assignmentId}/students/{studentId}` — returns the same body whether the student
     submitted or not; a student with no accepted enrollment yields `StudentNotFound`.
3. Response (`AssignmentSubmissionDetailDTO`): `studentId`, `studentName` (`IdentityUser.UserName`), `studentCardId`,
   `subjectName`, `assignmentName`, `submissionId`, `submittedAtUtc`, `grade`, `feedback`, `gradingState`, `files`.
4. `gradingState` (`AssignmentSubmissionGradingState`): `Graded` / `ToGrade` / `NotSubmitted`. For `NotSubmitted`,
   `submissionId`, `submittedAtUtc`, `grade`, `feedback` are `null` and `files` is empty.
5. `files` (`AssignmentAttachmentResponseDTO`): `fileId`, `fileName`, `sizeInBytes`, `mimeType`, `uploadedAtUtc`,
   `webViewLink`; resolved through the new FK (`FolderId -> DriveFolders.DriveFolderId -> Files`), ordered by `fileId`.
   Empty until a student submission-upload endpoint exists.
6. Internal-only fields are `[JsonIgnore]` and never serialized: `enrolledSubjectId`, `maxGrade`, `driveFolderId`.
   The client reads `maxGrade`, `submissionType` and `deadlineUtc` from `GET /api/doctor/assignments/{assignmentId}`.
7. Errors: `InvalidRequest` 400, `AssignmentNotFound` 404, `SubmissionNotFound` 404, `StudentNotFound` 404,
   `NotAllowed` 403, `InvalidProfile` 401.

### Grade a submission — `PUT /api/doctor/assignments/{assignmentId}/submissions/{submissionId}/grade`

1. Same permission rule as the read endpoints. Request body (`GradeSubmissionRequest`): `grade` (required) and
   `feedback` (optional).
2. Validation: `0 < grade <= maxGrade` of the assignment, at most 2 decimals; `feedback` trimmed, blank becomes `null`,
   at most 2000 characters.
3. Writes `Grade`, `Feedback` and `DoctorId = profileId` in one `ExecuteUpdate`. `DoctorId` is required by
   `CK_AssignmentSubmissions_GradedBy`; re-grading overwrites grade, feedback and `DoctorId`.
4. After the write, a Hangfire job `IAssignmentNotificationService.SendSubmissionGradedEmailAsync` is enqueued. A
   queueing failure is swallowed: the grading result is unaffected, only the email is missing.
5. Returns `200 OK` with the updated `AssignmentSubmissionDetailDTO` (`gradingState = Graded`) so the client needs no
   follow-up read.
6. Errors: `InvalidRequest` 400, `InvalidGrade` 400, `AssignmentNotFound` 404, `SubmissionNotFound` 404,
   `NotAllowed` 403, `InvalidProfile` 401. Grading a not-submitted student returns `SubmissionNotFound` (the grade
   route is keyed by submission id).

### Submission-graded email — Hangfire job

1. `clsAssignmentNotificationService.SendSubmissionGradedEmailAsync` loads one row
   (`SubmissionGradedNotificationDTO`) only when the subject is not soft-deleted and the student's identity email is
   confirmed and non-empty; otherwise it returns without sending.
2. One email to that one student (`To`, not BCC). Subject: `Submission graded: {AssignmentName} - {SubjectName}`.
3. Body: greeting with the student name, subject, assignment, `grade / maxGrade` (invariant culture), and feedback
   (`No feedback` when blank); values are HTML-encoded.
4. A send failure propagates so Hangfire retries.

### Download an assignment attachment

1. Two routes, same service flow:
   - `GET /api/student/subjects/{enrolledSubjectId}/files/{fileId}/download` — the caller must have an accepted
     enrollment (`StudentSubjectEnrollments.IsAccepted = true`) on that enrolled subject.
   - `GET /api/doctor/subjects/{enrolledSubjectId}/files/{fileId}/download` — the caller must be the owner doctor or a
     `SubjectDoctorMember` (Doctor or TA) of that enrolled subject.
2. The file must belong to the folder of an assignment of that enrolled subject, and the folder must be
   `FolderPurpose.AssignmentAttachment`; the subject must not be soft-deleted. Otherwise `FileNotFound`.
3. Success: `200 OK` with the raw bytes, `Content-Type` = `FileRecord.MimeType` (fallback `application/octet-stream`)
   and `Content-Disposition: attachment; filename=<FileRecord.FileName>`. Bytes come from
   `IDriveService.DownloadAsync` using the server credential.
4. Errors: `InvalidRequest` 400, `DownloadFailed` 400 (Drive threw), `NotAllowed` 403, `FileNotFound` 404
   (row, folder, assignment or Drive file missing), `InvalidProfile` 401.
5. `Used` is not checked: a pending (`Used = false`) file in the assignment folder is downloadable until the cleanup job
   removes it.

### Download a submission file

1. Two routes, same service flow:
   - `GET /api/doctor/submissions/{submissionId}/files/{fileId}/download` — owner doctor or `SubjectDoctorMember`
     (Doctor or TA).
   - `GET /api/student/submissions/{submissionId}/files/{fileId}/download` — only the student whose `StudentId` owns
     that submission.
2. Order: resolve the submission (soft-deleted subject counts as missing) → `SubmissionNotFound`; authorize →
   `NotAllowed`; resolve the file inside that submission's folder (`FolderId = DriveFolders.DriveFolderId`) →
   `FileNotFound`. A non-member never learns whether the file exists.
3. Success and error shapes match the assignment-attachment route, including `DownloadFailed` for a Drive failure.

## Not implemented yet

- Submission create/update (student side); `FolderPurpose.AssignmentSubmission` is still unused (no upload sets it yet).
  - **Deadline is hard**: reject late submissions.
  - **No resubmission as a separate action**: a student can edit their submission while the deadline has not been reached; editing/resubmitting clears the existing grade.
  - Reading and grading by a doctor/TA are implemented.
- A student-side assignment list; the student detail route exists but there is no student list route.

## Decided rules (pending implementation)

1. **Deadline** — hard; reject late submissions.
2. **Re-grading / submission edits** — a doctor/TA can re-grade a submission (implemented). There is no separate resubmission action; a student can edit their submission only before the deadline is reached. If the student edits/resubmits, the existing grade is cleared.
3. **Enrolled-subject state** — the enrolled subject must not be soft-deleted for create/edit/add/remove-file operations; it does not need to be open (implemented).
4. **Feedback** — feedback without a grade is not allowed (implemented: a grade is required, feedback is optional and belongs to the grade).
5. **Assignment name uniqueness** — assignment names must be unique per subject among non-deleted assignments (implemented; filtered unique index).
6. **Zero-submission grading state** — `NoSubmissions` (implemented).

## Verification status

- `dotnet ef migrations add AddDriveFolders` and `dotnet ef database update` ran successfully (`20261202172206_AddDriveFolders`).
- `dotnet ef migrations add AddAssignmentSubmissionAssignmentIdIndex` and `dotnet ef database update` ran successfully
  (`20261203140724_AddAssignmentSubmissionAssignmentIdIndex`).
- `dotnet ef migrations add AddAssignmentSubmissionDriveFolderForeignKey` and `dotnet ef database update` ran successfully
  (`20261203143513_AddAssignmentSubmissionDriveFolderForeignKey`); `AssignmentSubmissions` was empty before it.
- `dotnet ef migrations add AddAssignmentSoftDeleteAndNameUniqueness` and `dotnet ef database update` ran successfully
  (`20261203154817_AddAssignmentSoftDeleteAndNameUniqueness`).
- `dotnet build Backend/api-layer/api-layer.sln`: **0 errors, 0 warnings**.
- `dotnet test Backend/Test-Layer/Test-Layer.csproj`: **386 passed, 0 failed, 0 skipped**.
- Not verified: Hangfire email jobs against a live SMTP server (new-assignment and submission-graded), the keyset SQL
  translation for the unsubmitted-row cursor, the SQL translation of the submission-detail/files/soft-delete queries, and
  the live Google Drive download against a real file (the unit tests substitute both the repository and `IDriveService`).
  Live HTTP calls for the new endpoints were not exercised.

## Google Drive Service (implemented)

### Service layer (Business-Layer)

- `IDriveService` in `Business_Layer.Interfaces`:
  - `UploadAsync(IEnumerable<DriveUploadFile> files, string folderName, CancellationToken)` — creates a new folder
    (under `RootFolderId` if configured) and uploads into it; returns `FolderId` + metadata.
  - `UploadToFolderAsync(IEnumerable<DriveUploadFile> files, string folderId, CancellationToken)` — uploads into an
    existing folder; returns `FolderId` + metadata.
  - `DownloadAsync(string driveFileId, CancellationToken)` — returns `null` when the file is missing.
  - `DeleteAsync(string driveFileId, CancellationToken)` — `true` on success, `false` on 404.
  - `ListFilesInFolderAsync(string folderId, CancellationToken)` — paginated listing.
  - `EnsureFolderPathAsync(IReadOnlyList<string> folderPath, CancellationToken)` — find-or-create each segment from
    `RootFolderId`; returns the deepest folder id.
  - `RenameAsync(string driveFileId, string newName, CancellationToken)` — `true` on success, `false` on 404.
- `clsGoogleDriveService` authenticates with an OAuth2 refresh token (full Drive scope) and is configured through the
  `GoogleDrive` user-secrets section: `ClientId`, `ClientSecret`, `RefreshToken` (required),
  `RootFolderId`, `ApplicationName` (optional). Registered scoped in `Program.cs`.
- DTOs in `Business_Layer.Models`: `DriveFileMetadata`, `DriveUploadFile`, `DriveUploadResult`, `DriveDownloadResult`.
- Options: `clsGoogleDriveSettings`, `clsFileSettings`. Package: `Google.Apis.Drive.v3`.
