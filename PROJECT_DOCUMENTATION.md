# Academic Task Management and Collaboration Platform

**Complete Technical Documentation**

Generated from the project's interactive floorplan map. Last updated: 2026-12-08.

---

## Table of Contents

1. [Project Overview](#project-overview)
2. [Architecture](#architecture)
3. [Front-End (Browser Pages)](#front-end-browser-pages)
4. [Back-End (.NET 9 Server)](#back-end-net-9-server)
5. [Business Rules Layer](#business-rules-layer)
6. [Data Access Layer](#data-access-layer)
7. [External Services](#external-services)
8. [Automated Checks](#automated-checks)
9. [Background Jobs](#background-jobs)
10. [Key User Flows](#key-user-flows)
11. [Recent Work](#recent-work)
12. [Health Check Summary](#health-check-summary)

---

## Project Overview

**Academic Task Management and Collaboration Platform** is a university course workspace where students, teaching staff (doctors), and administrators manage subjects, assignments, submissions, and grades.

| Aspect | Detail |
|--------|--------|
| **Front-End** | Plain HTML, CSS, and JavaScript — no framework, no build step. 28 screens, one script per page, shared CSS and HTTP layer. |
| **Back-End** | .NET 9 (ASP.NET Core) — controllers, JWT authentication, Entity Framework Core, SQL Server. |
| **File Storage** | Google Drive (assignment attachments and student submissions). |
| **Email** | SMTP via MailKit (confirmation, password reset, notifications). |
| **Reports** | QuestPDF (A4 grade reports for subjects and assignments). |
| **Background Jobs** | Hangfire with SQL Server storage (one recurring cleanup job). |
| **Authentication** | ASP.NET Identity with bigint keys; short-lived JWT access tokens + rotating refresh tokens (SHA-256 stored). |
| **Roles** | `Student`, `Doctor`, `Admin` — enforced on both front-end (role guard) and back-end (`[Authorize]`). |
| **Rate Limiting** | 5 requests/minute on all sign-in, refresh, and password-reset endpoints (per IP). |

**Entry Points**
- Front-end: `front-end/index.html` (sign-in page)
- Back-end: `Backend/api-layer/Program.cs`

---

## Architecture

The system is organised into six top-level parts, connected by HTTP calls (front-end → back-end) and internal dependencies (controller → business → data).

```
┌─────────────────────┐     HTTPS (REST)     ┌─────────────────────┐
│   Browser Pages     │ ────────────────────▶│    Main Server      │
│   (front-end/)      │                       │   (api-layer/)      │
└─────────────────────┘                       └──────────┬──────────┘
                                                         │
                                                         ▼
┌─────────────────────┐                       ┌─────────────────────┐
│  External Services  │ ◀─────────────────────│  Business Rules     │
│  • SQL Server       │                       │  (Business-Layer/)  │
│  • Google Drive     │                       └──────────┬──────────┘
│  • Mail Server      │                                │
└─────────────────────┘                                ▼
                                              ┌─────────────────────┐
                                              │  Data Access Layer  │
                                              │  (DataAccess-Layer/)│
                                              └─────────────────────┘
```

### Top-Level Parts

| Part | Kind | Responsibility |
|------|------|----------------|
| **Browser Pages** | `ui` | The website people use — 28 screens, shared plumbing, design system. |
| **Main Server** | `service` | .NET 9 controllers; checks who is calling, hands work to Business Rules. |
| **Business Rules** | `service` | All platform decisions: accounts, tokens, subjects, assignments, files, PDFs. |
| **Data Access** | `data` | Database session, table setup, repositories, migrations, entities. |
| **Automated Checks** | `test` | xUnit + NSubstitute; no production code references them. |
| **Background Cleaner** | `worker` | Hangfire job that deletes unused uploaded files every minute. |
| **SQL Server** | `external` | Single database for all tables + Hangfire job storage. |
| **Google Drive** | `external` | Stores assignment attachments and student submissions. |
| **Mail Server** | `external` | Sends confirmation, reset, and notification emails. |

---

## Front-End (Browser Pages)

Located in `front-end/`. No framework, no build. Every page is a standalone `.html` that loads its own CSS and JS. The sidebar/profile shell is fetched at runtime by `layout.js`, so pages must be served over HTTP (e.g., VS Code Live Server), not opened as `file://`.

### Shared Plumbing (`web.core`)

| File | Purpose |
|------|---------|
| `js/api-core.js` | **Server connection** — the single way every page talks to the server. Base URL `https://localhost:7062`. Attaches the stored sign-in pass, retries once with a fresh pass if expired, and normalises every failure into `{ status, errorCode, description }`. |
| `js/token-store.js` | **Sign-in pass storage** — keeps the short-lived access token and the longer refresh token in browser storage, attaches the access token to every request, clears both on sign-out. |
| `js/role-guard.js` | **Who may open this page** — runs on every protected page, reads the stored role, compares it to the page's required role (`data-role="student|doctor|admin"`), redirects to sign-in if it doesn't match. |
| `js/layout.js` | **Page frame loader** — fetches the correct sidebar and profile shell into every page, marks the active menu item, initialises the mobile drawer. |
| `js/theme.js` | **Theme switch** — runs first on every page, reads the saved light/dark choice from `localStorage`, applies it to the document, updates the toggle button. |
| `js/modal.js` | **Delete modal controller** — opens the shared delete confirmation dialog, runs the given callback on confirm. |
| `js/confirm-modal.js` | **Confirmation dialog** — reusable pop-up that asks the user to confirm a destructive action. |
| `js/assignment-modal.js` | **Assignment dialog** — shared pop-up for creating/editing an assignment (name, description, hand-in type, max grade, deadline, optional attachments). |
| `js/assignment-success.js` | **Assignment success overlay** — brief success message after create/edit/submit, then fades. |
| `js/file-viewer-modal.js` | **File viewer dialog** — full-screen PDF/image viewer with download and close. |
| `js/departments-api.js` | **Department requests** — single call that fetches the full department list for dropdowns. |
| `js/subject-owners-api.js` | **Subject team requests** — fetches the members of a subject for any signed-in account. |
| `js/subject-demo-data.js` | **Demo subject data** — hard-coded list used while building the admin subject pages; not used by real pages. |
| `components/sidebar.html` | **Admin sidebar** — navigation for administrator pages (overview, doctors, subjects, settings). |
| `components/doctor-sidebar.html` | **Doctor sidebar** — navigation for doctor pages (dashboard, subjects, students, assignments, settings). |
| `components/student-sidebar.html` | **Student sidebar** — navigation for student pages (dashboard, subjects, assignments, settings). |
| `components/delete-modal.html` | **Delete confirmation dialog** — reusable pop-up asking to confirm before deletion. |

### Design System (`web.styles`)

| File | Purpose |
|------|---------|
| `css/variables.css` | **Design tokens** — every colour, spacing, radius, and surface token for both light and dark themes, taken from the Figma design system. |
| `css/global.css` | **Global styles** — shared layout and component styles: buttons, forms, cards, tables, icons, using tokens from `variables.css`. |
| `css/layout.css` | **Page shell** — fixed 248 px sidebar column, content area, mobile drawer and overlay shared by all authenticated pages. |
| `css/admin.css` | **Admin shared styles** — stat cards, tables, filter chips, page header layout used by every admin page. |
| `css/doctor.css` | **Doctor shared styles** — stat cards, subject grid, request list, dashboard layout. |
| Plus **one stylesheet per screen** (22 total), e.g. `css/doctor-dashboard.css`, `css/student-assignment-detail.css`, etc. |

### Screens by Role

#### Sign-In & Account (`web.auth`)

| Page | Script | What It Does |
|------|--------|--------------|
| `index.html` | `js/login.js` | **Sign in** — single front door: choose Student/Doctor/Admin, enter email & password, stores the two sign-in passes, routes each role to its dashboard. |
| `register.html` | `js/register.js` | **Student registration** — collects full name, email, password (≥10 chars), 9-digit university card number, department; creates account, emails confirmation link. |
| `forgot-password.html` | `js/forgot-password.js` | **Forgot password** — asks for email, sends 6-digit reset code, verifies code, sets new password (≥10 chars). |
| `forbidden.html` | — | **Not allowed** — shown when a signed-in user reaches a page their role cannot use. |

#### Administrator Screens (`web.admin`)

| Page | Script | What It Does |
|------|--------|--------------|
| `admin-overview.html` | `js/admin-overview.js` | **Admin overview** — summary cards: total doctors, total subjects, pending activations, newest subjects preview. |
| `admin-doctors.html` | `js/admin-doctors.js` | **Doctors list** — searchable, filterable, paginated table of all teaching staff with email, department, role, active status. |
| `admin-add-doctor.html` | `js/admin-add-doctor.js` | **Add a doctor** — collects full name, email, starting password, department; creates account, queues confirmation email. |
| `admin-edit-doctor.html` | `js/admin-edit-doctor.js` | **Edit a doctor** — change full name, email, department, password, or mark account as deleted. |
| `admin-subjects.html` | `js/admin-subjects.js` | **Subjects list** — searchable, filterable grid of every subject with departments, status, assignment count. |
| `admin-add-subject.html` | `js/admin-add-subject.js` | **Add a subject** — collects name, open/closed status, departments; creates subject. |
| `admin-edit-subject.html` | `js/admin-edit-subject.js` | **Edit a subject** — change name, departments, open/closed status. |
| `admin-settings.html` | `js/admin-settings.js` | **Admin settings** — read-only identity, working change-password form (checks current password first). |

#### Doctor Screens (`web.doctor`)

| Page | Script | What It Does |
|------|--------|--------------|
| `doctor-dashboard.html` | `js/doctor-dashboard.js` | **Doctor dashboard** — subject count, pending request count, subject cards with team & student numbers, "Review all requests" button. |
| `doctor-subjects.html` | `js/doctor-subjects.js` | **Subjects to take** — open subjects the doctor can take, searchable by name and department. |
| `doctor-my-subjects.html` | `js/doctor-my-subjects.js` | **My subjects** — subjects the doctor has taken, with quick links to students, assignments, pending requests. |
| `doctor-students.html` | `js/doctor-students.js` | **Subject students** — enrolled students for a chosen subject, with card numbers and leader flag. |
| `doctor-assignments.html` | `js/doctor-assignments.js` | **All assignments** — every assignment across the doctor's subjects. |
| `doctor-assignments-subject.html` | `js/doctor-assignments-subject.js` | **Subject assignments** — assignments in one subject, create new assignment button, subject grade report download. |
| `doctor-assignment-detail.html` | `js/doctor-assignment-detail.js` | **Assignment detail** — full assignment details, attachments, student hand-ins list, assignment grade report download. |
| `doctor-assignment-review.html` | `js/doctor-assignment-review.js` | **Review hand-in** — one student's submission with files, previous grade, mark & feedback form, assignment report download. |
| `doctor-settings.html` | `js/doctor-settings.js` | **Doctor settings** — read-only email & department, change display name & password, theme switch, sign-out. |
| `doctor-overview.html` | — | **Doctor overview** — minimal landing page that redirects to the dashboard. |

#### Student Screens (`web.student`)

| Page | Script | What It Does |
|------|--------|--------------|
| `student-dashboard.html` | `js/student-dashboard.js` | **Student dashboard** — enrolled subjects, quick view of assignments, highlights what needs attention. |
| `student-subjects.html` | `js/student-subjects.js` | **Subjects list** — enrolled subjects + searchable open subjects to request to join. |
| `student-assignments.html` | `js/student-assignments.js` | **Assignments list** — assignments grouped by subject, state badges (to do / submitted / graded), opens detail. |
| `student-assignment-detail.html` | `js/student-assignment-detail.js` | **Assignment detail** — assignment details & attachments, upload & submit work, shows grade & feedback when ready. |
| `student-settings.html` | `js/student-settings.js` | **Student settings** — change password (must give current password first), theme switch, sign-out. |
| `student-overview.html` | — | **Student overview** — minimal landing page that redirects to the dashboard. |

---

## Back-End (.NET 9 Server)

Located in `Backend/api-layer/`. Controllers only — no business logic, no EF queries. All work delegated to `Business-Layer` services.

### Startup & Wiring (`api.startup`)

| File | Purpose |
|------|---------|
| `Program.cs` | **Server assembly** — dependency registration, JWT setup, CORS, rate limits, role/admin seeding, Hangfire schedule, middleware order. |
| `Models/` | Response DTOs and the leftover `WeatherForecast` from the project template (unused). |
| `Authorization/` | Custom authorisation helpers (e.g., deleted-doctor check). |
| `WeatherForecastController.cs` | **Leftover demo** — returns 5 random weather readings; no sign-in check; not used by the platform. |

### Sign-In & Account Endpoints (`api.auth`)

All three role controllers (`StudentController`, `DoctorController`, `AdminController`) plus `AuthController` and `AdminAccountController`.

| Endpoint | Role | What It Does |
|----------|------|--------------|
| `POST /api/student/login` | public | Checks email/password, returns access + refresh tokens. Rate-limited (5/min). |
| `POST /api/student/refresh` | public | Rotates refresh token, returns new pair. Rate-limited. |
| `POST /api/student/logout` | public | Invalidates the given refresh token. Rate-limited. |
| `POST /api/student/register` | public | Creates student account (checks 9-digit card number unique), emails confirmation, schedules auto-delete if unconfirmed. |
| `POST /api/student/resend-confirmation` | public | Resends the email confirmation link. |
| `GET /api/student/confirm-email` | public | Confirms email via link (userId + token). |
| `PUT /api/student/settings/password` | Student | Changes password (requires current password). |
| `GET /api/student/current` | Student | Returns the signed-in student's profile. |
| `POST /api/doctor/login` | public | Doctor sign-in; same token flow. Rate-limited. |
| `POST /api/doctor/refresh` | public | Doctor token refresh. Rate-limited. |
| `POST /api/doctor/logout` | public | Doctor logout. Rate-limited. |
| `PUT /api/doctor/settings/name` | Doctor | Changes the doctor's display name. |
| `PUT /api/doctor/settings/password` | Doctor | Changes the doctor's password (requires current password). |
| `GET /api/doctor/current` | Doctor | Returns the signed-in doctor's profile. |
| `POST /api/admin/login` | public | Admin sign-in. Rate-limited. |
| `POST /api/admin/refresh` | public | Admin token refresh. Rate-limited. |
| `POST /api/admin/logout` | public | Admin logout. Rate-limited. |
| `GET /api/admin/current` | Admin | Returns the signed-in admin's profile. |
| `PUT /api/admin/settings/password` | Admin | Changes admin's password (requires current password). |
| `POST /api/admin/doctors` | Admin | Creates a doctor account (queues confirmation email). |
| `PUT /api/admin/doctors/{id}` | Admin | Updates a doctor's name, email, department. |
| `PUT /api/admin/doctors/{id}/password` | Admin | Changes a doctor's password (admin override). |
| `DELETE /api/admin/doctors/{id}` | Admin | Soft-deletes a doctor account (sets `IsDeleted = true`). |
| `POST /api/auth/forgot-password` | public | Sends a 6-digit reset code to the given email. Rate-limited. |
| `POST /api/auth/verify-code` | public | Checks the reset code. |
| `POST /api/auth/reset-password` | public | Sets the new password after a valid code. Rate-limited. |

**Rate limiting**: All login, refresh, logout, forgot-password, verify-code, reset-password, and resend-confirmation endpoints use `AuthPolicy` (5 requests/minute per IP).

### Subject & Enrolment Endpoints (`api.subjects`)

| Controller | Endpoints | What They Do |
|------------|-----------|--------------|
| `SubjectController` (Admin) | `GET /api/subjects`, `POST /api/subjects`, `PUT /api/subjects/{id}`, `DELETE /api/subjects/{id}`, `GET /api/subjects/{id}` | Admin-only CRUD for subjects. |
| `DoctorSubjectController` (Doctor) | `GET /api/doctor/subjects`, `POST /api/doctor/subjects/{id}/take`, `POST /api/doctor/subjects/{id}/doctors`, `POST /api/doctor/subjects/{id}/leaders`, `GET /api/doctor/subjects/enrolled`, `GET /api/doctor/subjects/requests/pending`, `POST /api/doctor/subjects/requests/{id}/accept`, `POST /api/doctor/subjects/requests/{id}/reject`, `POST /api/doctor/subjects/requests/accept-bulk`, `POST /api/doctor/subjects/requests/accept-all`, `GET /api/doctor/subjects/students/accepted`, `GET /api/doctor/subjects/{ownerId}/students/accepted` | Doctor manages their subjects: take, add doctors/leaders, accept/reject/bulk-accept student join requests, view accepted students. |
| `EnrolledSubjectMembersController` | `GET /api/subject-owners/{ownerId}/members` | Lists all members (doctors, TAs, leaders, accepted students) for a subject offering — any signed-in user. |
| `DepartementsController` | `GET /api/departements/departments` | **Public** — lists all departments (used for dropdowns). No sign-in required. |

### Assignment & Submission Endpoints (`api.assignments`)

| Controller | Endpoints | What They Do |
|------------|-----------|--------------|
| `DoctorAssignmentController` (Doctor) | `POST /api/doctor/files`, `POST /api/doctor/assignments`, `GET /api/doctor/assignments/{id}`, `GET /api/doctor/subjects/{enrolledId}/assignments`, `GET /api/doctor/assignments/{id}/submissions`, `GET /api/doctor/assignments/{id}/submissions/keyset`, `GET /api/doctor/assignments/{id}/submissions/{submissionId}`, `GET /api/doctor/assignments/{id}/students/{studentId}`, `POST /api/doctor/assignments/{id}/files`, `GET /api/doctor/subjects/{enrolledId}/files/{fileId}/download`, `GET /api/doctor/submissions/{submissionId}/files/{fileId}/download`, `GET /api/doctor/assignments/{id}/pdf`, `GET /api/doctor/subjects/{enrolledId}/pdf` | Create/edit assignments, upload attachments, list/paginate/grade submissions, download files, **download PDF grade reports** (per assignment and per subject). |
| `StudentAssignmentController` (Student) | `POST /api/student/files`, `POST /api/student/assignments/{id}/upload`, `GET /api/student/assignments/{id}`, `GET /api/student/assignments`, `GET /api/student/assignments/{id}/submission`, `POST /api/student/assignments/{id}/submit`, `POST /api/student/assignments/{id}/files`, `GET /api/student/subjects/{enrolledId}/files/{fileId}/download`, `GET /api/student/submissions/{submissionId}/files/{fileId}/download` | View assignments, upload/submit work, download attachments. |

---

## Business Rules Layer

Located in `Backend/Business-Layer/`. No EF, no HTTP. Pure C# rules. Controllers depend on interfaces from here.

### Accounts & Access (`business.accounts`)

| Service | Responsibility |
|---------|----------------|
| `clsAuthService` | Checks a password for the chosen role, returns sign-in result (tokens or error). |
| `clsTokenService` | Issues short-lived JWT access token + rotating refresh token; stores only SHA-256 of refresh token; one row per user. |
| `clsPasswordResetService` | Emails 6-digit reset code, enforces 1-minute resend cooldown, counts wrong attempts (max 5), sets new password on valid code. |
| `clsEmailConfirmationService` | Sends and resends confirmation emails; marks email confirmed when link is used. |
| `clsEmailConfirmationLinkFactory` | Builds the confirmation link (base URL + path + user token). |
| `clsStudentRegistrationService` | Registers student after checking 9-digit card number is free; emails confirmation; schedules auto-delete if unconfirmed after 20 min. |
| `clsDoctorRegistrationService` | Creates doctor account for an admin; queues confirmation email; warns if 5 sends all fail. |
| `clsAdminAccountService` | Lets a signed-in admin change their own password. |
| `clsDoctorManagementService` | Admin renames a doctor, moves department, changes password, or soft-deletes the account. |
| `clsStudent` / `clsDoctor` / `clsAdmin` | Profile lookups (by id, email, name, card number), create new accounts, check passwords at sign-in. |
| `clsAdminSeeder` | Creates the built-in `Admin` account with a fixed starter password on first run; keeps its email in sync with settings. |
| `clsRoleSeeder` | Adds any missing built-in roles (`Student`, `Doctor`, `Admin`) on startup. |

### Subjects & Enrolment (`business.subjects`)

| Service | Responsibility |
|---------|----------------|
| `clsSubject` | Creates, edits, withdraws subjects; enforces name ≤100 chars, unique within chosen departments. |
| `clsEnrolledSubject` | Doctor takes an open subject; adds doctors and student leaders; accepts, rejects, or bulk-accepts student join requests; triggers acceptance emails. |
| `clsDepartment` | Finds department by id or name; lists all departments. |

### Assignments & Notifications (`business.assignments`)

| Service | Responsibility |
|---------|----------------|
| `clsAssignmentService` | **Core assignment cycle**: create, edit, delete, list, grade, paginate submissions, gather data for grade reports. |
| `clsAssignmentNotificationService` | Emails every confirmed student when an assignment is posted; emails the one student whose submission was just graded. |
| `clsEnrollmentNotificationService` | Sends one combined email to students just accepted into a subject, listing the subjects they got into. |

### Files, Drive & PDF Reports (`business.files`)

| Service | Responsibility |
|---------|----------------|
| `clsFileService` | Uploads attachments & submissions after size (≤25 MB) and type checks; serves files on request; clears out uploads nobody used (15 min TTL, max 10 files/folder). |
| `clsGoogleDriveService` | Talks to Google Drive: create folders, upload, download, rename, move, list, delete. |
| `clsPdfGenerationService` | Draws two A4 grade reports as PDF using QuestPDF: (1) one assignment's grades per student, (2) each student's overall total in a subject. |

### Contracts & Helpers (`business.contracts`, `business.models`, `business.support`)

| Area | What It Holds |
|------|---------------|
| **Interfaces** (`business.contracts`) | 23 named promises (`IAuthService`, `IAssignmentService`, `IDriveService`, `IAdmin`, `IDoctor`, `IStudent`, `ISubject`, `IEnrolledSubject`, `IFileService`, `IPdfGenerationService`, `IEmailSender`, etc.) — so controllers and business layer depend on descriptions, not concrete classes. |
| **Message Shapes** (`business.models`) | 28 DTOs/requests/responses: `TokenResponse`, `LoginResult`, `CreateAssignmentRequest`, `GradeSubmissionRequest`, `BulkAcceptStudentsRequest`, `DriveUploadResult`, `OperationResult`, registration/reset/confirmation requests, etc. — the exact data passed between server, business layer, and front-end. |
| **Settings & Helpers** (`business.support`) | Configuration classes (`clsJwtSettings`, `clsEmailSettings`, `clsGoogleDriveSettings`, `clsPasswordResetSettings`, `clsFileSettings`, `clsAdminSeedSettings`, `clsEmailConfirmationSettings`), constants (`clsFileLimits.MaxFileSizeBytes = 25 MB`, `clsTokenClaims.IsDeleted`), validators (`clsUserNameValidator` requires both a capital and a small letter), `clsMailKitEmailSender` (actual SMTP sender), `clsHashUtility` (SHA-256 for refresh tokens), `clsSubmissionCursorCodec` (pagination cursor for keyset pagination). |

---

## Data Access Layer

Located in `Backend/DataAccess-Layer/`. Only code allowed to run database queries.

### Entities (`data.entities`) — 19 Records

| Entity | What It Stores |
|--------|----------------|
| `Admin` | Administrator account linked to ASP.NET Identity user; lists doctors they created. |
| `Doctor` | Teaching staff account: department, creator admin, creation time, `IsDeleted` flag (soft delete). |
| `Student` | Student account: 9-digit card number, department. |
| `Subject` | Subject name (≤100 chars), status (open/closed/taken), creator. |
| `EnrolledSubject` | A subject offering taught by a specific doctor (links Subject + Doctor). |
| `SubjectDepartment` | Many-to-many link: Subject ↔ Department. |
| `SubjectDoctorMember` | Doctor/TA assigned to an enrolled subject, with role (`Doctor` or `TeachingAssistant`). |
| `SubjectDoctorRole` | Enum: `Doctor` or `TeachingAssistant`. |
| `SubjectLeader` | Student made a leader for an enrolled subject. |
| `StudentSubjectEnrollment` | Student's request to join a subject + acceptance status. |
| `Assignment` | Assignment details: name, description, hand-in type (file/image), max grade, deadline, enrolled subject, optional upload folder. |
| `AssignmentSubmission` | Student's hand-in: files (Drive folder), submitted time, grade, feedback, grading doctor. |
| `DriveFolder` | Google Drive folder record: purpose (attachment/submission), folder ID, name, `IsUsed` flag, linked to enrolled subject. |
| `FileRecord` | Individual file in Drive: file ID, name, MIME type, size, web view link, upload time, `Used` flag. |
| `FolderPurpose` | Enum: `AssignmentAttachment` or `AssignmentSubmission`. |
| `RefreshToken` | Stored refresh token (SHA-256 hash), user id, expiry, revoked flag. |
| `PasswordResetCode` | 6-digit code (HMAC-SHA256 stored), email, expiry, attempts, used flag. |
| `SubmissionType` | Enum: `File` or `Image`. |
| `Department` | Department name; lists its doctors and students. |

### Table Configurations (`data.context`) — 17 Classes

Each `cls*Configuration.cs` defines EF Core table rules: primary keys, max lengths, required fields, relationships, indexes, cascades. Example: `clsStudentConfiguration` makes `StudentCardId` required, unique, max 9 digits; links to `Department`.

### Database Session

| File | Purpose |
|------|---------|
| `Data/ApplicationDbContext.cs` | **Database connection** — EF Core `DbContext` with all 19 `DbSet`s; `OnModelCreating` applies the 17 configurations. |

### Repositories (`data.repos`) — 10 Repositories + 10 Interfaces + 32 DTOs

| Repository | Purpose |
|------------|---------|
| `clsAdminRepository` | Admin account lookups and creation. |
| `clsDoctorRepository` | Doctor lookups, creation, updates, soft-delete. |
| `clsStudentRepository` | Student lookups, card number checks, creation. |
| `clsSubjectRepository` | Subject CRUD, enrolments, staff members, student requests. |
| `clsAssignmentRepository` | Assignment & submission lookups, creation, updates, deletion, pagination (keyset + offset). |
| `clsDepartmentRepository` | Department lookups by id/name, list all. |
| `clsDriveFolderRepository` | Upload folder tracking, find/remove unused. |
| `clsFileRecordRepository` | File tracking, find/remove unused. |
| `clsRefreshTokenRepository` | Save/find/update/remove refresh token hashes. |
| `clsPasswordResetRepository` | Save/find/update/cleanup reset codes. |

**Data-Transfer Models (DTOs)** — 32 classes in `Models/` carry data from repositories to business layer without exposing entities: `DoctorDto`, `StudentDto`, `AssignmentResponseDTO`, `AssignmentSubmissionDetailDTO`, `StudentGradeRowDTO`, `SubjectPdfDataDTO`, `BulkAcceptResponseDTO`, etc.

### Migrations (`data.migrations`) — 49 Generated Steps

Schema history from initial create to latest. Notable steps:
- Initial identity + platform tables
- Add `IsDeleted` to Doctor
- Add DriveFolder, FileRecord, FolderPurpose
- Add SubjectDoctorMember, SubjectLeader, SubjectDoctorRole
- Add Assignment, AssignmentSubmission, SubmissionType
- Add RefreshToken, PasswordResetCode
- Add grade report DTO support
- ...and 49 total. One migration (`20261118160449_AddProfileTriggersMetadata`) is empty (no Up/Down changes).

---

## External Services

| Service | How It's Used | Key Configuration |
|---------|---------------|-------------------|
| **SQL Server** | All persistent data (19 tables) + Hangfire job storage. | Connection string `DefaultConnection` in `appsettings.json`. Packages: `Microsoft.EntityFrameworkCore.SqlServer`, `Hangfire.SqlServer`. |
| **Google Drive** | Assignment attachments and student submissions. One folder per enrolled subject, subfolders per assignment. | `clsGoogleDriveSettings`: `ClientId`, `ClientSecret`, `RefreshToken`, `RootFolderId`, `ApplicationName`. Calls `drive.google.com`. Packages: `Google.Apis.Drive.v3`. |
| **Mail Server (SMTP)** | Confirmation emails, password reset codes, assignment notifications, acceptance emails. | `clsEmailSettings`: `Host`, `Port`, `Security` (StartTLS), `UserName`, `Password`, `FromAddress`, `FromName`. Sent via `clsMailKitEmailSender` (MailKit + MimeKit). |

---

## Automated Checks

Located in `Backend/Test-Layer/`. xUnit + NSubstitute. No production project references them.

| Test Class | What It Covers |
|------------|----------------|
| `clsTokenServiceTests` | Null/empty/unknown users, valid token pair (stored hash matches), null/valid/expired refresh tokens. |
| `clsAssignmentServiceTests` | Assignment create/edit/delete, grade submission, pagination, report data gathering. |
| `clsAuthServiceTests` | Sign-in success/failure, token refresh, logout. |
| `clsStudentRegistrationServiceTests` | Card number uniqueness, confirmation email, auto-delete scheduling. |
| `clsDoctorRegistrationServiceTests` | Doctor creation, confirmation email, resend. |
| `clsEnrolledSubjectTests` | Take subject, add staff/leaders, accept/reject/bulk-accept requests. |
| `clsSubjectTests` | Subject CRUD, name uniqueness, department links. |
| `clsDepartmentTests` | Department lookups. |
| `clsFileServiceTests` | Upload size/type checks, download, cleanup. |
| `clsEmailConfirmationServiceTests` | Send/resend/confirm flow. |
| `clsPasswordResetServiceTests` | Code generation, cooldown, attempts, reset. |
| `clsAdminSeederTests` / `clsRoleSeederTests` | Seeding runs once, idempotent. |
| `clsStudentTests` / `clsDoctorTests` / `clsAdminTests` | Profile lookups, password checks. |
| `clsEnrollmentNotificationServiceTests` | Bulk acceptance email. |
| `clsAssignmentNotificationServiceTests` | New-assignment and graded-submission emails. |

**Note**: `clsPasswordResetServiceTests.cs` contains a test-only secret (flagged by Health check — not a production secret).

---

## Background Jobs

| Job | Schedule | What It Does |
|-----|----------|--------------|
| **Cleanup unused files** | Every minute (`Cron.Minutely`) | `clsFileService.DeleteUnusedFilesAsync` — finds Drive folders and file records marked `IsUsed = false` older than 15 minutes, deletes them from Drive and the database. Registered in `Program.cs` via `IRecurringJobManager`. |

Hangfire uses the same SQL Server database for its job queue.

---

## Key User Flows

### 1. Doctor Posts an Assignment

1. **Doctor** fills the assignment dialog on a subject page (`doctor-assignments-subject.html`).
2. **Page script** hands the request to the shared HTTP layer (`api-core.js`) with the stored token.
3. **Server** (`api.assignments`) checks the caller is a doctor on that subject.
4. **Business Rules** (`business.assignments`) creates the assignment, decides who to notify.
5. **Files** (`business.files`) uploads attachments, prepares the Drive folder.
6. **Repositories** (`data.repos`) write the assignment, files, and notifications.
7. **Database** stores everything; students see it next page load.

### 2. Someone Signs In

1. **Sign-in page** posts email, password, and chosen role (via role tabs).
2. **Role controller** accepts attempt; rate limiter allows 5/min.
3. **Business Rules** (`business.accounts`) checks password, issues short-lived access token + stored refresh token (SHA-256).
4. **Browser** (`token-store.js`) keeps both tokens, attaches access token to every later request.
5. **Repository** stores refresh token hash (one row per person).
6. **Database** row makes the session survive page reload.

### 3. Doctor Exports a Grade Report

1. **Doctor** clicks the report button on an assignment or subject page.
2. **Request** reaches the assignment endpoints (`GET /api/doctor/assignments/{id}/pdf` or `GET /api/doctor/subjects/{enrolledId}/pdf`).
3. **Business Rules** (`business.files` → `clsPdfGenerationService`) draws the PDF from students and grades.
4. **Repositories** read grades and names.
5. **Database** reflects the data at that moment; PDF is returned for download.

---

## Recent Work (Highlighted on the Map)

| Task | Request | Key Changes |
|------|---------|-------------|
| **Grade reports as PDF** | "Make the doctor generate a PDF report about the assignment and the subject; the report has the student and his grades" | New `clsPdfGenerationService`, `IPdfGenerationService`, `AssignmentPdfDataDTO`, two new endpoints (`/pdf` for assignment & subject), doctor API & screens updated. |
| **Accept every request at once** | "Make the doctor bulk accept all students, and send an email to the accepted students" | New `accept-all` and `accept-bulk` endpoints, `clsEnrollmentNotificationService`, `BulkAcceptStudentsRequest/Response` DTOs, bulk logic in `clsEnrolledSubject`. |
| **Students change their password** | "Make the student change his password by giving his old password and providing a new one" | New `PUT /api/student/settings/password`, `ChangeStudentPasswordRequest`, logic in `clsStudent`, test coverage, student settings screen. |
| **Student screens & CSS polish** | "Implement the student pages, then make some CSS tweaks" | New `student-assignments.html`, `student-subjects.html`, `student-dashboard.html`, `student-assignment-detail.html`, `student-api.js`, `student-sidebar.html`, plus styling fixes across doctor/student screens in both themes. |

---

## Health Check Summary

The floorplan's automatic health scan found five high-severity items:

| Issue | Location | Notes |
|-------|----------|-------|
| **Password fields in HTML** | `admin-settings.html`, `doctor-settings.html`, `student-settings.html` | False positive — these are normal `<input type="password">` fields in the change-password forms. |
| **Test secret in code** | `clsPasswordResetServiceTests.cs` | A test-only HMAC key used by the password reset tests; not a production secret. |
| **Open Student endpoints** | `POST /api/student/login`, `/refresh`, `/logout`, `/register`, `/resend-confirmation`, `/confirm-email` | **Expected** — authentication endpoints must be publicly reachable. Rate-limited (5/min). |

No Supabase, Firebase, or Stripe code found. 83 of 84 endpoints checked for sign-in requirements (the 84th is the `WeatherForecast` demo leftover).

---

## Appendix: How to View the Interactive Map

The project includes a self-contained interactive map at:

- **Live server**: `http://127.0.0.1:4378` (run `node floorplan/serve.mjs` from the repo root)
- **Export file**: `Academic-Task-Platform-map.html` — open in any browser, no server needed. Includes flows, tour, notes, recent work, and health check. No Ask bar.

The map shows every part, file, and endpoint with plain-language names and descriptions, the real connections between them, and the three guided flows above. Toggle **Show technical detail** for developer terms.

---

*Documentation generated from the project's floorplan architecture.json, descriptions/*, flows, tour, and recent-work.json.*