# Academic Task Management and Collaboration Platform

**Complete Technical Documentation for Academic Review**

---

## Document Information

| Field | Value |
|-------|-------|
| **Project** | Academic Task Management and Collaboration Platform |
| **Date** | December 2026 |
| **Version** | 1.0 |
| **Prepared For** | Academic Review |
| **Generated From** | Interactive Floorplan Map (architecture.json + 27 description modules + flows + health check) |

---

## Table of Contents

1. [Executive Summary](#1-executive-summary)
2. [System Architecture](#2-system-architecture)
3. [Front-End Detailed Specification](#3-front-end-detailed-specification)
4. [Back-End Detailed Specification](#4-back-end-detailed-specification)
5. [Business Logic Layer](#5-business-logic-layer)
6. [Data Access Layer](#6-data-access-layer)
7. [External Service Integrations](#7-external-service-integrations)
8. [Authentication & Security](#8-authentication--security)
9. [Key User Workflows](#9-key-user-workflows)
10. [Testing Strategy](#10-testing-strategy)
11. [Deployment & Operations](#11-deployment--operations)
12. [Health & Security Assessment](#12-health--security-assessment)
13. [Recent Development Activity](#13-recent-development-activity)
14. [Appendices](#14-appendices)

---

## 1. Executive Summary

### 1.1 Project Purpose

The **Academic Task Management and Collaboration Platform** is a university course workspace enabling three distinct user roles—**Students**, **Doctors (teaching staff)**, and **Administrators**—to manage subjects, assignments, submissions, and grades in a unified web application.

### 1.2 Technical Stack Overview

| Layer | Technology | Key Characteristics |
|-------|------------|---------------------|
| **Front-End** | Plain HTML5, CSS3, ES6 JavaScript | No framework, no build step, 28 screens, 43 JS modules, 22 stylesheets |
| **Back-End** | .NET 9 (ASP.NET Core) | REST API, JWT authentication, Entity Framework Core 9 |
| **Database** | SQL Server | Bigint identity keys, 19 tables, EF Core migrations |
| **File Storage** | Google Drive API v3 | Per-subject folders, assignment/submission separation |
| **Email** | MailKit (SMTP) | Confirmation, password reset, notifications |
| **PDF Reports** | QuestPDF | A4 grade reports for subjects & assignments |
| **Background Jobs** | Hangfire (SQL Server storage) | Recurring file cleanup (every minute) |
| **Testing** | xUnit + NSubstitute | 17 test classes, no production references |

### 1.3 Architectural Principles

- **Layer Separation**: Controllers → Business Logic → Data Access (strict, enforced by project references)
- **Interface-Based Dependencies**: All cross-layer communication via interfaces in `Business-Layer/Interfaces`
- **Plain-Language First**: Every module, file, and endpoint documented in business terms, not technical jargon
- **Security by Default**: Rate limiting on auth endpoints, soft-delete protection for doctors, token rotation

---

## 2. System Architecture

### 2.1 High-Level Component Diagram

```
┌─────────────────────────────────────────────────────────────────────────────┐
│                            CLIENT (Browser)                                 │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────┐  ┌─────────────────┐   │
│  │   Student   │  │   Doctor    │  │   Admin     │  │  Auth/Account   │   │
│  │   Screens   │  │   Screens   │  │   Screens   │  │   Screens       │   │
│  └──────┬──────┘  └──────┬──────┘  └──────┬──────┘  └────────┬────────┘   │
│         │                │                │                    │            │
│         └────────────────┼────────────────┼────────────────────┘            │
│                          ▼                                                │
│              ┌─────────────────────┐                                      │
│              │  Shared Plumbing    │                                      │
│              │  • api-core.js      │                                      │
│              │  • token-store.js   │                                      │
│              │  • role-guard.js    │                                      │
│              │  • layout.js        │                                      │
│              │  • theme.js         │                                      │
│              │  • modals/dialogs   │                                      │
│              └──────────┬──────────┘                                      │
└─────────────────────────│─────────────────────────────────────────────────┘
                          │ HTTPS (REST/JSON)
                          ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                          SERVER (.NET 9)                                    │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────┐  ┌─────────────────┐   │
│  │   Auth      │  │  Subjects   │  │ Assignments │  │  Admin/Doctor/  │   │
│  │  Endpoints  │  │  Endpoints  │  │  Endpoints  │  │  Student Ctrl   │   │
│  └──────┬──────┘  └──────┬──────┘  └──────┬──────┘  └────────┬────────┘   │
│         │                │                │                    │            │
│         └────────────────┼────────────────┼────────────────────┘            │
│                          ▼                                                │
│              ┌─────────────────────┐                                      │
│              │  Business Rules     │  (Business-Layer/)                   │
│              │  • Accounts/Tokens  │                                      │
│              │  • Subjects/Enrol   │                                      │
│              │  • Assignments/Notif│                                      │
│              │  • Files/Drive/PDF  │                                      │
│              │  • Contracts/Models │                                      │
│              └──────────┬──────────┘                                      │
└─────────────────────────│─────────────────────────────────────────────────┘
                          ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                       DATA ACCESS (DataAccess-Layer/)                       │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────┐  ┌─────────────────┐   │
│  │  Entities   │  │ Configura-  │  │ Repositories│  │  Migrations     │   │
│  │  (19)       │  │  tions (17) │  │  (10+10)    │  │  (49 steps)     │   │
│  └─────────────┘  └─────────────┘  └─────────────┘  └─────────────────┘   │
└─────────────────────────│─────────────────────────────────────────────────┘
                          ▼
┌─────────────────────────────────────────────────────────────────────────────┐
│                         EXTERNAL SERVICES                                   │
│  ┌─────────────┐  ┌─────────────┐  ┌─────────────┐                         │
│  │ SQL Server  │  │ Google Drive│  │  Mail (SMTP)│                         │
│  │ (DB + Hangfire)│  │  (Files)    │  │  (Email)    │                         │
│  └─────────────┘  └─────────────┘  └─────────────┘                         │
└─────────────────────────────────────────────────────────────────────────────┘
```

### 2.2 Top-Level Modules (from architecture.json)

| Module ID | Label | Kind | Files | Responsibility |
|-----------|-------|------|-------|----------------|
| `web` | Browser Pages | `ui` | 97 | The website people use — 28 screens, shared plumbing, design system |
| `api` | Main Server | `service` | 19 | .NET 9 controllers; checks identity, delegates to Business Rules |
| `business` | Business Rules | `service` | 87 | All platform decisions: accounts, tokens, subjects, assignments, files, PDFs |
| `data` | Data Access | `data` | 158 | Database session, table setup, repositories, migrations, entities |
| `tests` | Automated Checks | `test` | 17 | xUnit + NSubstitute; no production references |
| `jobs` | Background Cleaner | `worker` | 0 | Hangfire job deleting unused files every minute |
| `db` | SQL Server | `external` | 0 | Single database for all tables + Hangfire job storage |
| `gdrive` | Google Drive | `external` | 0 | Assignment attachments & student submissions |
| `mail` | Mail Server | `external` | 0 | Confirmation, reset, notification emails |

---

## 3. Front-End Detailed Specification

### 3.1 Shared Plumbing (17 files) — `web.core`

| File | Lines | Purpose | Used By |
|------|-------|---------|---------|
| `js/api-core.js` | 292 | **Server connection** — base URL `https://localhost:7062`, attaches access token, auto-refresh on 401, normalises all failures to `{ status, errorCode, description }` | All 28 screens |
| `js/token-store.js` | 95 | **Sign-in pass storage** — keeps access token (short-lived) + refresh token (longer) in `localStorage`, attaches to requests, clears on sign-out | All authenticated screens |
| `js/role-guard.js` | 167 | **Page protection** — reads `data-role` from `<body>`, compares to stored role, redirects to sign-in on mismatch | All 24 protected screens |
| `js/layout.js` | 199 | **Page frame loader** — fetches sidebar/profile shell, marks active menu, initialises mobile drawer | All authenticated screens |
| `js/theme.js` | 59 | **Theme controller** — runs first in `<head>`, reads saved choice, applies `.dark` class, updates toggle | Every page |
| `js/modal.js` | 169 | **Delete modal controller** — opens shared delete confirmation, runs callback on confirm | Admin/Doctor lists |
| `js/confirm-modal.js` | 83 | **Confirmation dialog** — reusable destructive-action pop-up | Assignment delete, etc. |
| `js/assignment-modal.js` | 779 | **Assignment dialog** — create/edit pop-up: name, description, hand-in type, max grade, deadline, attachments | Doctor assignment screens |
| `js/assignment-success.js` | 94 | **Success overlay** — brief message after create/edit/submit | Assignment actions |
| `js/file-viewer-modal.js` | 254 | **File viewer** — full-screen PDF/image with download/close | All file downloads |
| `js/departments-api.js` | 7 | **Department list** — single `GET /api/departements/departments` for dropdowns | Add/edit forms |
| `js/subject-owners-api.js` | 7 | **Subject members** — `GET /api/subject-owners/{id}/members` | Member management |
| `js/subject-demo-data.js` | 77 | **Demo data** — hard-coded subjects for admin page development | Admin subjects (dev only) |
| `components/sidebar.html` | 85 | **Admin sidebar** — overview, doctors, subjects, settings | Admin screens |
| `components/doctor-sidebar.html` | 115 | **Doctor sidebar** — dashboard, subjects, students, assignments, settings | Doctor screens |
| `components/student-sidebar.html` | 89 | **Student sidebar** — dashboard, subjects, assignments, settings | Student screens |
| `components/delete-modal.html` | 62 | **Delete confirmation** — reusable confirmation HTML | Modal controller |

### 3.2 Design System (22 files) — `web.styles`

| File | Lines | Scope |
|------|-------|-------|
| `css/variables.css` | 196 | **Design tokens** — all colours, spacing, radii, surfaces for light & dark (from Figma) |
| `css/global.css` | 307 | **Global components** — buttons, forms, cards, tables, icons using tokens |
| `css/layout.css` | 308 | **Page shell** — fixed 248px sidebar, content area, mobile drawer, overlay |
| `css/admin.css` | 1,800 | Admin shared: stat cards, tables, filter chips, page headers |
| `css/doctor.css` | 476 | Doctor shared: stat cards, subject grid, request list, dashboard |
| `css/doctor-dashboard.css` | — | Dashboard-specific layout & responsive |
| `css/doctor-subjects.css` | 453 | Open subjects list with search/filter |
| `css/doctor-my-subjects.css` | 844 | Taken subjects with quick-link cards |
| `css/doctor-students.css` | 599 | Enrolled students table |
| `css/doctor-assignments.css` | 457 | All-assignments list |
| `css/doctor-assignments-subject.css` | 421 | Subject assignments + create dialog |
| `css/doctor-assignment-detail.css` | 771 | Assignment detail with hand-ins list |
| `css/doctor-assignment-review.css` | 577 | Single submission grading + file viewer |
| `css/doctor-settings.css` | 408 | Settings page layout |
| `css/student-dashboard.css` | 645 | Student dashboard (mirrors doctor patterns) |
| `css/student-subjects.css` | 661 | Enrolled + open subjects |
| `css/student-assignments.css` | 641 | Assignments grouped by subject |
| `css/student-assignment-detail.css` | 662 | Detail with upload/submit/grade view |
| `css/student-settings.css` | 439 | Password change form |
| `css/assignment-modal.css` | 316 | Shared assignment dialog |
| `css/assignment-success.css` | 76 | Success overlay |
| `css/confirm-modal.css` | 100 | Confirmation dialog |
| `css/file-viewer-modal.css` | 183 | File viewer dialog |

### 3.3 Screens by Role

#### 3.3.1 Authentication Screens (4 pages) — `web.auth`

| Page | Script | Description |
|------|--------|-------------|
| `index.html` | `js/login.js` | **Sign In** — single entry point: role tabs (Student/Doctor/Admin), email, password, remember-me, links to register & forgot password |
| `register.html` | `js/register.js` | **Student Registration** — full name, email, password (≥10 chars), 9-digit card number, department; submits to `POST /api/student/register` |
| `forgot-password.html` | `js/forgot-password.js` | **Forgot Password** — 3-step: email → 6-digit code → new password (≥10 chars) |
| `forbidden.html` | — | **Access Denied** — shown when signed-in user lacks required role |

#### 3.3.2 Administrator Screens (8 pages) — `web.admin`

| Page | Script | Description |
|------|--------|-------------|
| `admin-overview.html` | `js/admin-overview.js` | **Overview** — stat cards: total doctors, total subjects, pending activations, newest subjects preview |
| `admin-doctors.html` | `js/admin-doctors.js` | **Doctors List** — searchable, filterable (all/active/inactive), paginated table with email, department, role, status; edit/delete actions |
| `admin-add-doctor.html` | `js/admin-add-doctor.js` | **Add Doctor** — form: full name, email, starting password, department; creates account, queues confirmation email |
| `admin-edit-doctor.html` | `js/admin-edit-doctor.js` | **Edit Doctor** — modify name, email, department, password, or soft-delete (sets `IsDeleted=true`) |
| `admin-subjects.html` | `js/admin-subjects.js` | **Subjects List** — searchable, filterable card grid: name, departments, status (open/closed/taken), assignment count |
| `admin-add-subject.html` | `js/admin-add-subject.js` | **Add Subject** — name (≤100 chars), open/closed toggle, multi-select departments |
| `admin-edit-subject.html` | `js/admin-edit-subject.js` | **Edit Subject** — modify name, departments, open/closed status |
| `admin-settings.html` | `js/admin-settings.js` | **Admin Settings** — read-only identity, working change-password (validates current password) |

#### 3.3.3 Doctor Screens (11 pages) — `web.doctor`

| Page | Script | Description |
|------|--------|-------------|
| `doctor-dashboard.html` | `js/doctor-dashboard.js` | **Dashboard** — 3 stat cards (my subjects, pending requests, subjects with requests); subject cards with team & student counts; "Review all requests" button |
| `doctor-subjects.html` | `js/doctor-subjects.js` | **Subjects to Take** — open subjects searchable by name & department; "Take" action |
| `doctor-my-subjects.html` | `js/doctor-my-subjects.js` | **My Subjects** — taken subjects with quick links to students, assignments, pending requests |
| `doctor-students.html` | `js/doctor-students.js` | **Subject Students** — enrolled students for selected subject: card numbers, leader flag |
| `doctor-assignments.html` | `js/doctor-assignments.js` | **All Assignments** — flat list across all doctor's subjects |
| `doctor-assignments-subject.html` | `js/doctor-assignments-subject.js` | **Subject Assignments** — assignments in one subject; create new; **subject grade report PDF download** |
| `doctor-assignment-detail.html` | `js/doctor-assignment-detail.js` | **Assignment Detail** — full details, attachments, student hand-ins list; **assignment grade report PDF** |
| `doctor-assignment-review.html` | `js/doctor-assignment-review.js` | **Review Hand-In** — one student's submission with files, previous grade, mark & feedback form; **report PDF** |
| `doctor-settings.html` | `js/doctor-settings.js` | **Doctor Settings** — read-only email & department; change display name & password; theme toggle; sign-out |
| `doctor-overview.html` | — | **Overview** — minimal redirect to dashboard |
| `doctor-projects.html` | — | **Projects** — placeholder (not yet implemented) |

#### 3.3.4 Student Screens (6 pages) — `web.student`

| Page | Script | Description |
|------|--------|-------------|
| `student-dashboard.html` | `js/student-dashboard.js` | **Dashboard** — enrolled subjects, assignment highlights, what needs attention |
| `student-subjects.html` | `js/student-subjects.js` | **Subjects List** — enrolled subjects + searchable open subjects with "Request to Join" |
| `student-assignments.html` | `js/student-assignments.js` | **Assignments List** — grouped by subject; state badges (To Do / Submitted / Graded); opens detail |
| `student-assignment-detail.html` | `js/student-assignment-detail.js` | **Assignment Detail** — details & attachments; upload & submit work; shows grade & feedback when ready |
| `student-settings.html` | `js/student-settings.js` | **Student Settings** — change password (requires current password); theme toggle; sign-out |
| `student-overview.html` | — | **Overview** — minimal redirect to dashboard |

### 3.4 Role-Specific API Modules

| Module | Endpoints Called | Screens Using |
|--------|------------------|---------------|
| `js/auth-api.js` | `/api/auth/*` (forgot/verify/reset password) | Forgot password |
| `js/student-api.js` | `/api/student/*` (register, login, profile, subjects, assignments) | All student screens |
| `js/doctor-api.js` | `/api/doctor/*` (login, profile, subjects, members, requests, assignments, settings) | All doctor screens |
| `js/admin-api.js` | `/api/admin/*` (login, profile, doctors, subjects, settings) | All admin screens |

---

## 4. Back-End Detailed Specification

### 4.1 Project Structure

```
Backend/
├── api-layer/                 # Controllers, DI, auth pipeline
│   ├── Controllers/           # 12 controllers
│   ├── Models/                # Response DTOs
│   ├── Authorization/         # Custom auth helpers
│   ├── Program.cs             # Startup & wiring
│   └── WeatherForecastController.cs (unused demo)
├── Business-Layer/            # Pure business rules
│   ├── Services/              # 24 service classes
│   ├── Interfaces/            # 23 interfaces
│   ├── Models/                # 28 DTOs/requests/responses
│   ├── Options/               # 7 settings classes
│   ├── Constants/             # 2 constants classes
│   └── Utilities/             # 2 helper classes
├── DataAccess-Layer/          # Database access
│   ├── Entities/              # 19 entity classes
│   ├── Configurations/        # 17 EF Core configs
│   ├── Data/                  # DbContext + 10 repositories
│   ├── Interfaces/            # 10 repository interfaces
│   ├── Models/                # 32 DTOs
│   └── Migrations/            # 49 migration files
└── Test-Layer/                # xUnit tests
    └── Services/              # 17 test classes
```

### 4.2 Startup & Configuration (`api.startup` — 8 files, 1 route)

| File | Purpose |
|------|---------|
| `Program.cs` | **Server assembly** — DI registration (all scoped), JWT bearer (HS256, zero clock skew), CORS (`AllowFrontend`), rate limiter (`AuthPolicy`: 5/min/IP), role seeding (`Student`, `Doctor`, `Admin`), admin seeding (fixed password), Hangfire (SQL Server storage, recurring cleanup job), middleware order (HTTPS → CORS → RateLimit → Auth → Authz → Controllers) |
| `Models/` | Response DTOs: `TokenResponse`, `StudentDto`, `DoctorDto`, `AdminDto`, `DepartmentDto`, etc. |
| `Authorization/` | Custom policies: deleted-doctor check, role requirements |
| `WeatherForecastController.cs` | **Unused demo leftover** — `GET /WeatherForecast` returns 5 random forecasts; no auth; not used by platform |

### 4.3 Authentication Endpoints (`api.auth` — 5 controllers, 30 routes)

#### StudentController (`/api/student`)

| Method | Path | Auth | Rate Limit | Description |
|--------|------|------|------------|-------------|
| POST | `/login` | Public | ✅ 5/min | Validates credentials, returns `TokenResponse` (access + refresh) |
| POST | `/refresh` | Public | ✅ 5/min | Rotates refresh token (SHA-256 stored), returns new pair |
| POST | `/logout` | Public | ✅ 5/min | Invalidates given refresh token |
| POST | `/register` | Public | — | Creates student (unique 9-digit card), emails confirmation, schedules auto-delete if unconfirmed (20 min) |
| POST | `/resend-confirmation` | Public | — | Resends email confirmation link |
| GET | `/confirm-email` | Public | — | Confirms email via `userId` + `token` query params |
| PUT | `/settings/password` | Student | — | Changes password (requires current password) |
| GET | `/current` | Student | — | Returns signed-in student's profile |
| POST | `/subjects/request-to-join` | Student | — | Requests enrolment in a subject |

#### DoctorController (`/api/doctor`)

| Method | Path | Auth | Rate Limit | Description |
|--------|------|------|------------|-------------|
| POST | `/login` | Public | ✅ 5/min | Doctor sign-in, returns tokens |
| POST | `/refresh` | Public | ✅ 5/min | Token rotation |
| POST | `/logout` | Public | ✅ 5/min | Invalidates refresh token |
| PUT | `/settings/name` | Doctor | — | Changes display name |
| PUT | `/settings/password` | Doctor | — | Changes password (requires current) |
| GET | `/current` | Doctor | — | Returns signed-in doctor's profile |

#### AdminController (`/api/admin`)

| Method | Path | Auth | Rate Limit | Description |
|--------|------|------|------------|-------------|
| POST | `/login` | Public | ✅ 5/min | Admin sign-in |
| POST | `/refresh` | Public | ✅ 5/min | Token rotation |
| POST | `/logout` | Public | ✅ 5/min | Invalidates refresh token |
| GET | `/current` | Admin | — | Returns signed-in admin's profile |
| POST | `/doctors` | Admin | — | Creates doctor account (queues confirmation email) |
| PUT | `/doctors/{id}` | Admin | — | Updates doctor name, email, department |
| PUT | `/doctors/{id}/password` | Admin | — | Admin-overrides doctor password |
| DELETE | `/doctors/{id}` | Admin | — | Soft-deletes doctor (`IsDeleted=true`) |

#### AdminAccountController (`/api/admin`)

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| PUT | `/settings/password` | Admin | Changes admin's own password (requires current) |

#### AuthController (`/api/auth` — public password reset flow)

| Method | Path | Rate Limit | Description |
|--------|------|------------|-------------|
| POST | `/forgot-password` | ✅ 5/min | Sends 6-digit reset code to email |
| POST | `/verify-code` | — | Validates reset code |
| POST | `/reset-password` | ✅ 5/min | Sets new password after valid code |

### 4.4 Subject & Enrolment Endpoints (`api.subjects` — 4 controllers, 23 routes)

#### SubjectController (`/api/subjects`) — Admin Only

| Method | Path | Description |
|--------|------|-------------|
| GET | `/` | List all subjects (with departments, status, assignment count) |
| POST | `/` | Create subject (name ≤100 chars, departments, open/closed) |
| PUT | `/{id}` | Update subject name, departments, status |
| DELETE | `/{id}` | Withdraw subject |
| GET | `/{id}` | Get subject details |

#### DoctorSubjectController (`/api/doctor/subjects`) — Doctor Only

| Method | Path | Description |
|--------|------|-------------|
| GET | `/` | List subjects (optional name/department filter) |
| POST | `/{subjectId}/take` | Doctor takes an open subject |
| POST | `/{subjectId}/doctors` | Add doctor/TA to subject (role: Doctor/TeachingAssistant) |
| POST | `/{subjectId}/leaders` | Add student leader (by card number) |
| GET | `/enrolled` | List subjects the doctor has taken |
| GET | `/requests/pending` | List pending student join requests |
| POST | `/requests/{enrollmentId}/accept` | Accept one request |
| POST | `/requests/{enrollmentId}/reject` | Reject one request |
| POST | `/requests/accept-bulk` | Accept selected requests (list of card IDs) |
| POST | `/requests/accept-all` | Accept all pending requests |
| GET | `/students/accepted` | All accepted students across doctor's subjects |
| GET | `/{subjectOwnerId}/students/accepted` | Accepted students for one subject |

#### EnrolledSubjectMembersController (`/api/subject-owners`)

| Method | Path | Auth | Description |
|--------|------|------|-------------|
| GET | `/{subjectOwnerId}/members` | Any signed-in | Lists all members (doctors, TAs, leaders, students) for a subject offering |

#### DepartementsController (`/api/departements`) — **Public**

| Method | Path | Description |
|--------|------|-------------|
| GET | `/departments` | Lists all departments (used for dropdowns on add/edit forms) |

### 4.5 Assignment & Submission Endpoints (`api.assignments` — 2 controllers, 30 routes)

#### DoctorAssignmentController (`/api/doctor/...`) — Doctor Only

| Method | Path | Description |
|--------|------|-------------|
| POST | `/files` | Upload assignment attachment (validates size ≤25MB, type) |
| POST | `/assignments` | Create assignment (name, description, hand-in type, max grade, deadline, optional upload) |
| GET | `/assignments/{assignmentId}` | Get assignment details |
| GET | `/subjects/{enrolledSubjectId}/assignments` | List assignments for a subject |
| GET | `/assignments/{assignmentId}/submissions` | Paginated submissions (offset) |
| GET | `/assignments/{assignmentId}/submissions/keyset` | Keyset-paginated submissions (cursor) |
| GET | `/assignments/{assignmentId}/submissions/{submissionId}` | Single submission detail with files & grade |
| GET | `/assignments/{assignmentId}/students/{studentId}` | Specific student's submission for assignment |
| POST | `/assignments/{assignmentId}/files` | Add attachment to existing assignment |
| GET | `/subjects/{enrolledSubjectId}/files/{fileId}/download` | Download assignment attachment |
| GET | `/submissions/{submissionId}/files/{fileId}/download` | Download student submission file |
| GET | `/assignments/{assignmentId}/pdf` | **Grade report PDF for one assignment** |
| GET | `/subjects/{enrolledSubjectId}/pdf` | **Grade report PDF for entire subject** |

#### StudentAssignmentController (`/api/student/...`) — Student Only

| Method | Path | Description |
|--------|------|-------------|
| POST | `/files` | Upload file for submission (validates size/type) |
| POST | `/assignments/{assignmentId}/upload` | Upload submission file |
| GET | `/assignments/{assignmentId}` | Assignment details with attachments |
| GET | `/assignments` | List student's assignments |
| GET | `/assignments/{assignmentId}/submission` | Student's submission state (files, grade, feedback) |
| POST | `/assignments/{assignmentId}/submit` | Submit assignment (links uploaded files) |
| POST | `/assignments/{assignmentId}/files` | Add file to existing submission |
| GET | `/subjects/{enrolledSubjectId}/files/{fileId}/download` | Download assignment attachment |
| GET | `/submissions/{submissionId}/files/{fileId}/download` | Download own submission file |

---

## 5. Business Logic Layer

Located in `Backend/Business-Layer/`. **No EF, no HTTP concerns.** Controllers depend only on interfaces from `Business-Layer/Interfaces`.

### 5.1 Accounts & Access (`business.accounts` — 14 services)

| Service | Key Methods | Responsibility |
|---------|-------------|----------------|
| `clsAuthService` | `LoginAsync`, `RefreshAsync`, `LogoutAsync` | Password verification per role; delegates token issuance to `clsTokenService` |
| `clsTokenService` | `GenerateTokensAsync`, `RefreshAsync` | Issues JWT (HS256, claims: sub, jti, email, name, roles) + refresh token (32 random bytes → Base64Url, stored as SHA-256); one row per user; rotation on refresh |
| `clsPasswordResetService` | `RequestResetAsync`, `VerifyCodeAsync`, `ResetPasswordAsync` | 6-digit code (HMAC-SHA256), 3-min lifetime, 60-sec resend cooldown, max 5 attempts |
| `clsEmailConfirmationService` | `SendConfirmationAsync`, `ConfirmAsync` | Sends link with token; marks confirmed on return; 20-min account lifetime if unconfirmed |
| `clsEmailConfirmationLinkFactory` | `CreateLinkAsync` | Builds confirmation URL: `{BaseUrl}/{ConfirmPath}?userId={id}&token={token}` |
| `clsStudentRegistrationService` | `RegisterAsync` | Validates 9-digit card uniqueness; creates student; emails confirmation; schedules auto-delete |
| `clsDoctorRegistrationService` | `AddDoctorAsync`, `ResendConfirmationAsync` | Creates doctor for admin; queues confirmation; warns after 5 failed sends |
| `clsAdminAccountService` | `ChangePasswordAsync` | Admin changes own password (validates current) |
| `clsDoctorManagementService` | `UpdateAsync`, `ChangeNameAsync`, `ChangePasswordAsync`, `SoftDeleteAsync` | Admin manages doctors: rename, move dept, change password, soft-delete |
| `clsStudent` | `FindById`, `FindByEmail`, `FindByCardNumber`, `FindByName`, `AddAsync`, `RemoveUnconfirmedAsync` | Student profile lookups & lifecycle |
| `clsDoctor` | `FindById`, `FindByEmail`, `FindByName`, `GetAll`, `AddAsync` | Doctor profile lookups & creation |
| `clsAdmin` | `FindById`, `FindByUserId`, `FindByEmail`, `FindByName`, `ChangeEmail`, `AddAsync` | Admin profile lookups & creation |
| `clsAdminSeeder` | `SeedAsync` | Creates built-in `Admin` account on first run; keeps email in sync with settings |
| `clsRoleSeeder` | `SeedAsync` | Ensures `Student`, `Doctor`, `Admin` roles exist |

### 5.2 Subjects & Enrolment (`business.subjects` — 3 services)

| Service | Key Methods | Responsibility |
|---------|-------------|----------------|
| `clsSubject` | `CreateAsync`, `UpdateAsync`, `WithdrawAsync`, `GetAllAsync`, `GetByIdAsync` | Subject CRUD; enforces name ≤100 chars, unique within departments |
| `clsEnrolledSubject` | `TakeSubjectAsync`, `AddDoctorAsync`, `AddLeaderAsync`, `AcceptRequestAsync`, `RejectRequestAsync`, `BulkAcceptAsync`, `AcceptAllAsync`, `GetAcceptedStudentsAsync` | Doctor takes subject; manages staff/leaders; accepts/rejects/bulk-accepts student requests; triggers acceptance emails |
| `clsDepartment` | `FindByIdAsync`, `FindByNameAsync`, `GetAllAsync` | Department lookups |

### 5.3 Assignments & Notifications (`business.assignments` — 3 services)

| Service | Key Methods | Responsibility |
|---------|-------------|----------------|
| `clsAssignmentService` | `CreateAsync`, `UpdateAsync`, `DeleteAsync`, `GetAssignmentsAsync`, `GetAssignmentInfoAsync`, `GetSubmissionsAsync`, `GradeSubmissionAsync`, `GetAssignmentPdfDataAsync`, `GetSubjectPdfDataAsync` | **Core cycle**: create/edit/delete, list, grade, paginate (keyset + offset), gather report data |
| `clsAssignmentNotificationService` | `SendNewAssignmentEmailsAsync`, `SendSubmissionGradedEmailAsync` | Emails all confirmed students on new assignment; emails single student on grade |
| `clsEnrollmentNotificationService` | `SendBulkAcceptanceEmailAsync` | One combined email to newly accepted students listing their subjects |

### 5.4 Files, Drive & PDF Reports (`business.files` — 3 services)

| Service | Key Methods | Responsibility |
|---------|-------------|----------------|
| `clsFileService` | `UploadAttachmentAsync`, `UploadSubmissionAsync`, `DownloadAsync`, `DeleteUnusedFilesAsync` | Uploads after size (≤25MB) & type checks; serves files; **recurring cleanup** (15-min TTL, max 10 files/folder) |
| `clsGoogleDriveService` | `UploadAsync`, `DownloadAsync`, `DeleteAsync`, `ListFilesAsync`, `EnsureFolderPathAsync`, `RenameAsync`, `MoveFolderAsync` | Google Drive API v3 wrapper: folders per enrolled subject, subfolders per assignment |
| `clsPdfGenerationService` | `GenerateAssignmentPdfAsync`, `GenerateSubjectPdfAsync` | **QuestPDF** A4 reports: (1) assignment grades per student, (2) student overall totals in subject |

### 5.5 Contracts, Models & Support

| Area | Count | Description |
|------|-------|-------------|
| **Interfaces** (`business.contracts`) | 23 | `IAuthService`, `IAssignmentService`, `IDriveService`, `IPdfGenerationService`, `IAdmin`, `IDoctor`, `IStudent`, `ISubject`, `IEnrolledSubject`, `IFileService`, `IEmailSender`, `ITokenService`, `IPasswordResetService`, `IEmailConfirmationService`, `IEmailConfirmationLinkFactory`, `IAdminAccountService`, `IDoctorManagementService`, `IDoctorRegistrationService`, `IStudentRegistrationService`, `IEnrollmentNotificationService`, `IAssignmentNotificationService`, `IDepartment`, `IProfile` |
| **Message Shapes** (`business.models`) | 28 | `TokenResponse`, `LoginResult`, `OperationResult`, `CreateAssignmentRequest`, `UpdateAssignmentRequest`, `GradeSubmissionRequest`, `BulkAcceptStudentsRequest`, `BulkAcceptResponseDTO`, `DriveUploadFile`, `DriveUploadResult`, `DriveDownloadResult`, `DriveFileMetadata`, `RegisterStudentRequest`, `RegistrationResult`, `ForgotPasswordRequest`, `VerifyCodeRequest`, `ResetPasswordRequest`, `ResetResult`, `ResendConfirmationRequest`, `ChangeDoctorNameRequest`, `ChangeDoctorPasswordRequest`, `ChangePasswordRequest`, `ChangeStudentPasswordRequest`, `SubjectRequest`, `SubjectDoctorMemberRequest`, `SubjectLeaderRequest`, `SubjectDto`, `DepartmentDto`, `AdminDto`, `DoctorDto`, `StudentDto` |
| **Settings** (`business.support`) | 7 | `clsJwtSettings` (signing key, issuer, audience, expiry), `clsEmailSettings` (SMTP), `clsGoogleDriveSettings`, `clsPasswordResetSettings` (code lifetime, cooldown, attempts, HMAC key), `clsFileSettings` (TTL, max/folder), `clsAdminSeedSettings`, `clsEmailConfirmationSettings` |
| **Constants** | 2 | `clsFileLimits.MaxFileSizeBytes = 26,214,400` (25 MB), `clsTokenClaims.IsDeleted = "isDeleted"` |
| **Utilities** | 2 | `clsHashUtility` (SHA-256 for refresh tokens), `clsSubmissionCursorCodec` (keyset pagination cursor) |
| **Email Sender** | 1 | `clsMailKitEmailSender` — SMTP via MailKit/MimeKit |

---

## 6. Data Access Layer

### 6.1 Entities (19) — `data.entities`

| Entity | Key Fields | Relationships |
|--------|------------|---------------|
| `Admin` | `Id`, `UserId`, `User` (IdentityUser<long>), `Doctors` (collection) | 1:M → Doctor |
| `Doctor` | `Id`, `UserId`, `AdminId`, `DepartmentId`, `CreatedAtUtc`, `IsDeleted`, `User`, `Admin`, `Department` | M:1 → Admin, Department; 1:M → EnrolledSubject, SubjectDoctorMember |
| `Student` | `Id`, `UserId`, `StudentCardId` (9-digit), `DepartmentId`, `User`, `Department` | M:1 → Department; 1:M → StudentSubjectEnrollment, AssignmentSubmission, SubjectLeader |
| `Subject` | `Id`, `Name` (≤100), `Status`, `CreatorId`, `Departments` (M:M), `EnrolledSubjects`, `SubjectDoctorMembers`, `SubjectLeaders` | M:M ↔ Department; 1:M → EnrolledSubject |
| `EnrolledSubject` | `Id`, `SubjectId`, `DoctorId`, `Subject`, `Doctor` | M:1 → Subject, Doctor; 1:M → DriveFolder, StudentSubjectEnrollment, Assignment |
| `SubjectDepartment` | `SubjectId`, `DepartmentId`, `Subject`, `Department` | M:M link table |
| `SubjectDoctorMember` | `Id`, `EnrolledSubjectId`, `DoctorId`, `Role` (Doctor/TA), `EnrolledSubject`, `Doctor` | M:1 → EnrolledSubject, Doctor |
| `SubjectDoctorRole` | Enum: `Doctor`, `TeachingAssistant` | — |
| `SubjectLeader` | `Id`, `EnrolledSubjectId`, `StudentId`, `EnrolledSubject`, `Student` | M:1 → EnrolledSubject, Student |
| `StudentSubjectEnrollment` | `Id`, `StudentId`, `EnrolledSubjectId`, `IsAccepted`, `Student`, `EnrolledSubject` | M:1 → Student, EnrolledSubject |
| `Assignment` | `Id`, `EnrolledSubjectId`, `Name`, `Description`, `SubmissionType`, `MaxGrade`, `DeadlineUtc`, `UploadId`, `EnrolledSubject`, `Attachments`, `Submissions` | M:1 → EnrolledSubject; 1:M → Attachments, Submissions |
| `AssignmentSubmission` | `Id`, `AssignmentId`, `StudentId`, `FolderId`, `SubmittedAtUtc`, `Grade`, `Feedback`, `DoctorId`, `Assignment`, `Student`, `Doctor`, `DriveFolder` | M:1 → Assignment, Student, Doctor, DriveFolder |
| `DriveFolder` | `Id`, `UploadId`, `DriveFolderId`, `EnrolledSubjectId`, `Purpose`, `Name`, `IsUsed`, `CreatedAtUtc`, `EnrolledSubject`, `Files` | M:1 → EnrolledSubject; 1:M → FileRecord |
| `FileRecord` | `Id`, `DriveFileId`, `FileName`, `MimeType`, `SizeInBytes`, `WebViewLink`, `UploadedAtUtc`, `Used`, `DriveFolderId`, `DriveFolder` | M:1 → DriveFolder |
| `FolderPurpose` | Enum: `AssignmentAttachment`, `AssignmentSubmission` | — |
| `RefreshToken` | `Id`, `UserId`, `TokenHash` (SHA-256), `ExpiresAtUtc`, `Revoked`, `User` | M:1 → IdentityUser |
| `PasswordResetCode` | `Id`, `Email`, `CodeHash` (HMAC-SHA256), `ExpiresAtUtc`, `Attempts`, `Used` | — |
| `SubmissionType` | Enum: `File`, `Image` | — |
| `Department` | `Id`, `Name`, `Doctors`, `Students` | 1:M → Doctor, Student |

### 6.2 Table Configurations (17) — `data.context`

Each `cls*Configuration.cs` implements `IEntityTypeConfiguration<T>` defining:
- Primary keys (all `long` identity)
- Required fields & max lengths (e.g., `Subject.Name` ≤100, `Student.StudentCardId` = 9 digits)
- Unique constraints (e.g., `Department.Name`, `Student.StudentCardId`)
- Relationships (foreign keys, cascade rules, delete behaviors)
- Indexes for query performance

### 6.3 Repositories (10 implementations + 10 interfaces) — `data.repos`

| Repository | Interface | Key Methods |
|------------|-----------|-------------|
| `clsAdminRepository` | `IAdminRepository` | `FindByIdAsync`, `FindByUserIdAsync`, `FindByEmailAsync`, `FindByNameAsync`, `AddAsync` |
| `clsDoctorRepository` | `IDoctorRepository` | `FindByIdAsync`, `FindByUserIdAsync`, `FindByEmailAsync`, `FindByNameAsync`, `GetAllAsync`, `AddAsync`, `UpdateAsync`, `SoftDeleteAsync` |
| `clsStudentRepository` | `IStudentRepository` | `FindByIdAsync`, `FindByUserIdAsync`, `FindByEmailAsync`, `FindByCardNumberAsync`, `FindByNameAsync`, `AddAsync`, `RemoveUnconfirmedAsync` |
| `clsSubjectRepository` | `ISubjectRepository` | `GetAllAsync`, `GetByIdAsync`, `CreateAsync`, `UpdateAsync`, `WithdrawAsync`, `GetEnrolledSubjectsAsync`, `GetDoctorsAsync`, `GetLeadersAsync`, `GetStudentRequestsAsync`, `AcceptRequestAsync`, `RejectRequestAsync` |
| `clsAssignmentRepository` | `IAssignmentRepository` | `CreateAsync`, `UpdateAsync`, `DeleteAsync`, `GetByIdAsync`, `GetAssignmentsAsync`, `GetSubmissionsAsync` (offset + keyset), `GetSubmissionDetailAsync`, `GradeSubmissionAsync`, `GetAssignmentPdfDataAsync`, `GetSubjectPdfDataAsync` |
| `clsDepartmentRepository` | `IDepartmentRepository` | `FindByIdAsync`, `FindByNameAsync`, `GetAllAsync` |
| `clsDriveFolderRepository` | `IDriveFolderRepository` | `CreateAsync`, `FindByIdAsync`, `FindUnusedAsync`, `MarkUsedAsync`, `DeleteAsync` |
| `clsFileRecordRepository` | `IFileRecordRepository` | `CreateAsync`, `FindByIdAsync`, `FindByDriveFileIdAsync`, `FindUnusedAsync`, `MarkUsedAsync`, `DeleteAsync` |
| `clsRefreshTokenRepository` | `IRefreshTokenRepository` | `SaveAsync`, `FindByTokenHashAsync`, `RevokeAsync`, `DeleteExpiredAsync` |
| `clsPasswordResetRepository` | `IPasswordResetRepository` | `SaveAsync`, `FindByEmailAsync`, `UpdateAttemptsAsync`, `MarkUsedAsync`, `DeleteExpiredAsync` |

### 6.4 Data-Transfer Models (32 DTOs) — `data.repos--2`

Carry data from repositories to business layer without exposing entities. Examples:
- `DoctorDto`, `DoctorResponseDTO` — doctor profile data
- `StudentDto`, `StudentEnrolledSubjectResponseDTO` — student views
- `AssignmentResponseDTO`, `AssignmentInfoResponseDTO`, `AssignmentSubmissionDetailDTO` — assignment views
- `StudentGradeRowDTO`, `StudentOverallGradeRowDTO` — grade report rows
- `SubjectPdfDataDTO`, `AssignmentPdfDataDTO` — report data bundles
- `BulkAcceptResponseDTO`, `BulkAcceptResultDTO` — bulk acceptance results

### 6.5 Migrations (49 steps) — `data.migrations`

Schema evolution from initial create to current. Notable milestones:
1. Initial identity + platform tables
2. Add `IsDeleted` to Doctor (soft-delete support)
3. Add DriveFolder, FileRecord, FolderPurpose (file storage)
4. Add SubjectDoctorMember, SubjectLeader, SubjectDoctorRole (subject staffing)
5. Add Assignment, AssignmentSubmission, SubmissionType (assignments)
6. Add RefreshToken, PasswordResetCode (auth)
7. Add grade report DTO support
8. ...through 49 total. One empty migration: `20261118160449_AddProfileTriggersMetadata` (no Up/Down changes).

---

## 7. External Service Integrations

### 7.1 SQL Server Database

| Aspect | Detail |
|--------|--------|
| **Purpose** | All persistent data (19 tables) + Hangfire job queue |
| **Connection** | `DefaultConnection` in `appsettings.json` |
| **ORM** | Entity Framework Core 9 (`Microsoft.EntityFrameworkCore.SqlServer`) |
| **Hangfire Storage** | `Hangfire.SqlServer` (same database, separate schema) |
| **Key Type** | `bigint` identity for all primary keys |

### 7.2 Google Drive API v3

| Aspect | Detail |
|--------|--------|
| **Purpose** | Assignment attachments & student submissions |
| **Structure** | Root folder → per enrolled subject → per assignment (attachments & submissions) |
| **Authentication** | OAuth 2.0 refresh token flow (offline access) |
| **Configuration** | `clsGoogleDriveSettings`: `ApplicationName`, `ClientId`, `ClientSecret`, `RefreshToken`, `RootFolderId` |
| **Host** | `drive.google.com` (4 call sites) |
| **Packages** | `Google.Apis.Drive.v3`, `Google.Apis.Auth` |

### 7.3 Mail Server (SMTP)

| Aspect | Detail |
|--------|--------|
| **Purpose** | Confirmation emails, password reset codes, assignment notifications, acceptance emails |
| **Library** | MailKit + MimeKit |
| **Configuration** | `clsEmailSettings`: `Host`, `Port`, `Security` (StartTLS), `UserName`, `Password`, `FromAddress`, `FromName` |
| **Sender** | `clsMailKitEmailSender` implements `IEmailSender` |
| **Rate Awareness** | Password reset enforces 60-sec cooldown via `clsPasswordResetSettings.ResendCooldownSeconds` |

---

## 8. Authentication & Security

### 8.1 Token System

| Token | Algorithm | Lifetime | Storage | Rotation |
|-------|-----------|----------|---------|----------|
| **Access Token** | JWT HS256 | Configurable (`ExpiryMinutes`) | Client memory (not localStorage) | N/A (short-lived) |
| **Refresh Token** | 32 random bytes → Base64Url | Configurable (`RefreshTokenExpirationDays`) | Server: SHA-256 hash only (one row/user) | Full rotation on each refresh; old hash deleted |

**Claims in Access Token**: `sub` (user id), `jti` (token id), `email`, `nameidentifier` (user id), `name` (user name), `role` (Student/Doctor/Admin), `isDeleted` (boolean, checked by middleware for Doctor endpoints).

### 8.2 Password Policy

- Minimum 10 characters
- At least one uppercase, one lowercase, one digit, one special character
- Enforced by ASP.NET Identity options + `clsUserNameValidator` (requires both capital and small letter in username)

### 8.3 Rate Limiting

| Policy | Limit | Scope | Endpoints |
|--------|-------|-------|-----------|
| Global | 1000 req/min | Per user/IP | All endpoints |
| `AuthPolicy` | 5 req/min | Per IP | `/login`, `/refresh`, `/logout`, `/forgot-password`, `/verify-code`, `/reset-password`, `/resend-confirmation`, `/register` |

### 8.4 Role Authorization

| Role | Controller Prefix | Middleware Check |
|------|-------------------|------------------|
| `Student` | `/api/student` | `[Authorize(Roles = "Student")]` |
| `Doctor` | `/api/doctor` | `[Authorize(Roles = "Doctor")]` + **deleted-doctor check** (`isDeleted` claim must be false) |
| `Admin` | `/api/admin` | `[Authorize(Roles = "Admin")]` |

**Front-end guard**: `role-guard.js` reads `data-role` attribute on `<body>` and redirects to sign-in if mismatch.

### 8.5 Soft-Delete Protection (Doctors)

- `Doctor.IsDeleted` flag (default `false`)
- Admin can soft-delete via `DELETE /api/admin/doctors/{id}`
- Middleware checks `isDeleted` claim on every Doctor request; if `true`, rejects with 401
- Token refresh fails for deleted doctors; forces re-login (which then fails)

---

## 9. Key User Workflows

### 9.1 Flow 1: Doctor Posts an Assignment

```
Doctor (browser)                          Server (.NET)                    Business Rules                  Data Layer              External
    │                                        │                                 │                            │                       │
    ├─ Fill assignment dialog ─────────────▶│                                 │                            │                       │
    │    (name, desc, type, grade, deadline)│                                 │                            │                       │
    ├─ POST /api/doctor/assignments ───────▶│                                 │                            │                       │
    │    (with access token)                │                                 │                            │                       │
    │                                        ├─ Validate: Doctor on subject ───▶│                            │                       │
    │                                        │                                 ├─ Create assignment ────────▶│                       │
    │                                        │                                 ├─ Upload attachments ────────▶│                       ├─ Google Drive
    │                                        │                                 ├─ Queue notifications ──────▶│                       │
    │                                        │                                 │                            ├─ Save assignment ────────▶│ SQL Server
    │                                        │                                 │                            ├─ Save files ─────────────▶│ SQL Server
    │                                        │                                 │                            └─ Save notifications ────▶│ SQL Server
    │◀──── 201 Created + Assignment ────────┤                                 │                            │                       │
    │                                        │                                 │                            │                       │
    └─ Students see assignment on next load │                                 │                            │                       │
```

### 9.2 Flow 2: User Signs In

```
User (browser)                            Server (.NET)                    Business Rules                  Data Layer
    │                                        │                                 │                            │
    ├─ Choose role (tabs)                   │                                 │                            │
    ├─ Enter email + password               │                                 │                            │
    ├─ POST /api/{role}/login ────────────▶│                                 │                            │
    │    (rate limited: 5/min/IP)           │                                 │                            │
    │                                        ├─ Check password ───────────────▶│                            │
    │                                        │                                 ├─ Generate access token ────▶│
    │                                        │                                 ├─ Generate refresh token ────▶│
    │                                        │                                 │    (32 bytes → Base64Url)     │
    │                                        │                                 └─ Store SHA-256(hash) ─────▶│ SQL Server
    │◀──── TokenResponse ───────────────────┤                                 │                            │
    │    { accessToken, refreshToken,       │                                 │                            │
    │      expiresIn, refreshExpiresIn }    │                                 │                            │
    │                                        │                                 │                            │
    ├─ Store both in localStorage           │                                 │                            │
    ├─ Attach accessToken to all requests   │                                 │                            │
    │                                        │                                 │                            │
    └─ Session survives reload via          │                                 │                            │
       refresh token in storage             │                                 │                            │
```

### 9.3 Flow 3: Doctor Exports Grade Report

```
Doctor (browser)                          Server (.NET)                    Business Rules                  Data Layer
    │                                        │                                 │                            │
    ├─ Click "Download PDF" ──────────────▶│                                 │                            │
    │    (assignment or subject)            │                                 │                            │
    ├─ GET /api/doctor/assignments/{id}/pdf │                                 │                            │
    │    or /subjects/{enrolledId}/pdf      │                                 │                            │
    │                                        ├─ Validate doctor owns subject ──▶│                            │
    │                                        │                                 ├─ Gather grades & students ──▶│
    │                                        │                                 │    (via repositories)        │
    │                                        │                                 ├─ Generate PDF (QuestPDF) ───▶│
    │                                        │                                 │    • Assignment: per student │
    │                                        │                                 │    • Subject: overall totals │
    │◀──── application/pdf ────────────────┤                                 │                            │
    │    (file download)                    │                                 │                            │
    └─ Browser saves report                 │                                 │                            │
```

---

## 10. Testing Strategy

### 10.1 Test Project Structure

`Backend/Test-Layer/` — xUnit + NSubstitute. **No production project references Test-Layer.**

### 10.2 Test Coverage Summary

| Test Class | Service Under Test | Key Scenarios |
|------------|-------------------|---------------|
| `clsTokenServiceTests` | `clsTokenService` | Null/empty/unknown user rejection; valid token pair (hash matches); null/valid/expired refresh tokens |
| `clsAssignmentServiceTests` | `clsAssignmentService` | Create/edit/delete; grade submission; pagination (offset + keyset); report data gathering |
| `clsAuthServiceTests` | `clsAuthService` | Sign-in success/failure; token refresh; logout |
| `clsStudentRegistrationServiceTests` | `clsStudentRegistrationService` | Card uniqueness; confirmation email; auto-delete scheduling |
| `clsDoctorRegistrationServiceTests` | `clsDoctorRegistrationService` | Doctor creation; confirmation email; resend |
| `clsEnrolledSubjectTests` | `clsEnrolledSubject` | Take subject; add staff/leaders; accept/reject/bulk-accept |
| `clsSubjectTests` | `clsSubject` | CRUD; name uniqueness; department links |
| `clsDepartmentTests` | `clsDepartment` | Lookups (thin — 4 checks) |
| `clsFileServiceTests` | `clsFileService` | Size/type checks; download; cleanup |
| `clsEmailConfirmationServiceTests` | `clsEmailConfirmationService` | Send/resend/confirm flow |
| `clsPasswordResetServiceTests` | `clsPasswordResetService` | Code generation; cooldown; attempts; reset |
| `clsAdminSeederTests` / `clsRoleSeederTests` | Seeders | Idempotent; runs once |
| `clsStudentTests` / `clsDoctorTests` / `clsAdminTests` | Profiles | Lookups; password checks |
| `clsEnrollmentNotificationServiceTests` | `clsEnrollmentNotificationService` | Bulk acceptance email |
| `clsAssignmentNotificationServiceTests` | `clsAssignmentNotificationService` | New assignment & graded submission emails |

**Note**: `clsPasswordResetServiceTests.cs` contains a test-only HMAC key (flagged by health check — not a production secret).

---

## 11. Deployment & Operations

### 11.1 Configuration (via User Secrets / appsettings)

| Section | Keys |
|---------|------|
| `JwtSettings` | `SigningKey`, `Issuer`, `Audience`, `ExpiryMinutes`, `RefreshTokenExpirationDays` |
| `EmailSettings` | `Host`, `Port`, `Security`, `UserName`, `Password`, `FromAddress`, `FromName` |
| `GoogleDriveSettings` | `ApplicationName`, `ClientId`, `ClientSecret`, `RefreshToken`, `RootFolderId` |
| `PasswordResetSettings` | `CodeLifetimeMinutes` (3), `ResendCooldownSeconds` (60), `MaxAttempts` (5), `CodeMin` (100000), `CodeMax` (1000000), `HmacKey` |
| `FileSettings` | `UnusedLifetimeMinutes` (15), `MaxFilesPerFolder` (10) |
| `AdminSeedSettings` | `AdminEmail` |
| `EmailConfirmationSettings` | `BaseUrl`, `ConfirmPath` (`/api/student/confirm-email`), `DoctorConfirmPath` (`/api/doctor/confirm-email`), `AccountLifetimeMinutes` (20) |
| `ConnectionStrings` | `DefaultConnection` (SQL Server) |

### 11.2 Background Job

| Job | Schedule | Method | Purpose |
|-----|----------|--------|---------|
| Cleanup unused files | `Cron.Minutely` (every minute) | `clsFileService.DeleteUnusedFilesAsync` | Deletes Drive folders & file records where `IsUsed=false` and age > 15 min |

Registered in `Program.cs` via `IRecurringJobManager.AddOrUpdate<IFileService>`.

### 11.3 Database Migrations

- `dotnet ef migrations add <Name>` — create new migration
- `dotnet ef database update` — apply pending migrations
- 49 migrations in history; apply in order to recreate schema

---

## 12. Health & Security Assessment

*Automated floorplan health scan (scripts/lib/health.mjs)*

### 12.1 High-Severity Findings (5)

| # | Issue | Location | Assessment |
|---|-------|----------|------------|
| 1 | **Password fields in HTML** | `admin-settings.html` (3), `doctor-settings.html` (3), `student-settings.html` (3) | **False positive** — normal `<input type="password">` in change-password forms |
| 2 | **Test secret in code** | `clsPasswordResetServiceTests.cs` | **Test-only** — HMAC key used by password reset tests; not in production config |
| 3 | **Open Student auth endpoints** | `POST /api/student/login`, `/refresh`, `/logout`, `/register`, `/resend-confirmation`, `/confirm-email` | **Expected** — authentication endpoints must be public; all rate-limited (5/min/IP) |
| 4 | **Open Doctor auth endpoints** | `POST /api/doctor/login`, `/refresh`, `/logout` | **Expected** — same rationale |
| 5 | **Open Admin auth endpoints** | `POST /api/admin/login`, `/refresh`, `/logout` | **Expected** — same rationale |

### 12.2 Checks Passed

- ✅ 83 of 84 endpoints checked for sign-in requirements (1 excluded: `WeatherForecast` demo)
- ✅ No Supabase tables found
- ✅ No Firebase rules found
- ✅ No Stripe webhooks found
- ✅ Secrets scan: 397 files read; only test secret found
- ✅ CORS configured for frontend origin only
- ✅ No hard-coded production secrets in committed code

### 12.3 Recommendations

1. **Remove `WeatherForecastController`** — unused demo endpoint
2. **Move test HMAC key** to a test-specific settings file (not in committed test code)
3. **Consider HTTPS enforcement** in production (currently `UseHttpsRedirection` middleware present)
4. **Audit Google Drive permissions** on the service account — ensure least privilege

---

## 13. Recent Development Activity

*From `floorplan/recent-work.json` (last 7 commits)*

### 13.1 Task 1: Grade Reports as PDF
**Request**: "Make the doctor generate a PDF report about the assignment and the subject; the report has the student and his grades"

| File / Endpoint | Change | Note |
|-----------------|--------|------|
| `clsPdfGenerationService.cs` | **New** | Draws both report types (assignment + subject) with QuestPDF |
| `IPdfGenerationService.cs` | **New** | Interface for report generation |
| `AssignmentPdfDataDTO.cs` | **New** | Data bundle for assignment report |
| `clsAssignmentService.cs` | **Changed** | Gathers grades/students for reports |
| `GET /api/doctor/assignments/{id}/pdf` | **New** | Assignment grade report download |
| `GET /api/doctor/subjects/{enrolledId}/pdf` | **New** | Subject grade report download |
| `doctor-api.js` | **Changed** | Added download calls |
| `doctor-assignment-detail.html` | **Changed** | Report button now functional |
| `doctor-assignments-subject.html` | **Changed** | Report button now functional |

### 13.2 Task 2: Bulk Accept Student Requests
**Request**: "Make the doctor bulk accept all students, and send an email to the accepted students"

| File / Endpoint | Change | Note |
|-----------------|--------|------|
| `POST /api/doctor/subjects/requests/accept-all` | **New** | Accept all pending requests |
| `POST /api/doctor/subjects/requests/accept-bulk` | **New** | Accept selected requests |
| `clsEnrollmentNotificationService.cs` | **New** | Sends combined acceptance email |
| `clsEnrolledSubject.cs` | **Changed** | Bulk acceptance logic |
| `BulkAcceptStudentsRequest.cs` | **New** | Request shape (subject + card IDs) |
| `BulkAcceptResponseDTO.cs` | **New** | Response with counts & per-student outcomes |

### 13.3 Task 3: Student Password Change
**Request**: "Make the student change his password by giving his old password and providing a new one"

| File / Endpoint | Change | Note |
|-----------------|--------|------|
| `PUT /api/student/settings/password` | **New** | Password change endpoint (requires current) |
| `ChangeStudentPasswordRequest.cs` | **New** | Request DTO (current + new password) |
| `clsStudent.cs` | **Changed** | Validates current password before update |
| `clsStudentTests.cs` | **Changed** | Covers wrong-old-password case |
| `student-settings.html` | **Changed** | Password change form added |

### 13.4 Task 4: Student Screens & CSS Polish
**Request**: "Implement the student pages, then make some CSS tweaks"

| File | Change | Note |
|------|--------|------|
| `student-assignments.html` | **New** | Assignments list grouped by subject |
| `student-subjects.html` | **New** | Enrolled + open subjects with join request |
| `student-dashboard.html` | **New** | Subject cards + assignment highlights |
| `student-assignment-detail.html` | **New** | Detail with upload/submit/grade view |
| `student-api.js` | **Changed** | All student assignment/submission calls |
| `student-sidebar.html` | **Changed** | Navigation updated |
| Multiple CSS files | **Changed** | Light/dark theme fixes across doctor/student |

---

## 14. Appendices

### Appendix A: Complete Endpoint Inventory (84 routes)

| Controller | Method | Path | Auth | Rate Limit |
|------------|--------|------|------|------------|
| StudentController | POST | /api/student/login | Public | 5/min |
| StudentController | POST | /api/student/refresh | Public | 5/min |
| StudentController | POST | /api/student/logout | Public | 5/min |
| StudentController | POST | /api/student/register | Public | — |
| StudentController | POST | /api/student/resend-confirmation | Public | — |
| StudentController | GET | /api/student/confirm-email | Public | — |
| StudentController | PUT | /api/student/settings/password | Student | — |
| StudentController | GET | /api/student/current | Student | — |
| StudentController | POST | /api/student/subjects/request-to-join | Student | — |
| DoctorController | POST | /api/doctor/login | Public | 5/min |
| DoctorController | POST | /api/doctor/refresh | Public | 5/min |
| DoctorController | POST | /api/doctor/logout | Public | 5/min |
| DoctorController | PUT | /api/doctor/settings/name | Doctor | — |
| DoctorController | PUT | /api/doctor/settings/password | Doctor | — |
| DoctorController | GET | /api/doctor/current | Doctor | — |
| AdminController | POST | /api/admin/login | Public | 5/min |
| AdminController | POST | /api/admin/refresh | Public | 5/min |
| AdminController | POST | /api/admin/logout | Public | 5/min |
| AdminController | GET | /api/admin/current | Admin | — |
| AdminController | POST | /api/admin/doctors | Admin | — |
| AdminController | PUT | /api/admin/doctors/{id} | Admin | — |
| AdminController | PUT | /api/admin/doctors/{id}/password | Admin | — |
| AdminController | DELETE | /api/admin/doctors/{id} | Admin | — |
| AdminAccountController | PUT | /api/admin/settings/password | Admin | — |
| AuthController | POST | /api/auth/forgot-password | Public | 5/min |
| AuthController | POST | /api/auth/verify-code | Public | — |
| AuthController | POST | /api/auth/reset-password | Public | 5/min |
| SubjectController | GET | /api/subjects | Admin | — |
| SubjectController | POST | /api/subjects | Admin | — |
| SubjectController | PUT | /api/subjects/{id} | Admin | — |
| SubjectController | DELETE | /api/subjects/{id} | Admin | — |
| SubjectController | GET | /api/subjects/{id} | Admin | — |
| DoctorSubjectController | GET | /api/doctor/subjects | Doctor | — |
| DoctorSubjectController | POST | /api/doctor/subjects/{subjectId}/take | Doctor | — |
| DoctorSubjectController | POST | /api/doctor/subjects/{subjectId}/doctors | Doctor | — |
| DoctorSubjectController | POST | /api/doctor/subjects/{subjectId}/leaders | Doctor | — |
| DoctorSubjectController | GET | /api/doctor/subjects/enrolled | Doctor | — |
| DoctorSubjectController | GET | /api/doctor/subjects/requests/pending | Doctor | — |
| DoctorSubjectController | POST | /api/doctor/subjects/requests/{enrollmentId}/accept | Doctor | — |
| DoctorSubjectController | POST | /api/doctor/subjects/requests/{enrollmentId}/reject | Doctor | — |
| DoctorSubjectController | POST | /api/doctor/subjects/requests/accept-bulk | Doctor | — |
| DoctorSubjectController | POST | /api/doctor/subjects/requests/accept-all | Doctor | — |
| DoctorSubjectController | GET | /api/doctor/subjects/students/accepted | Doctor | — |
| DoctorSubjectController | GET | /api/doctor/subjects/{subjectOwnerId}/students/accepted | Doctor | — |
| EnrolledSubjectMembersController | GET | /api/subject-owners/{subjectOwnerId}/members | Any signed-in | — |
| DepartementsController | GET | /api/departements/departments | Public | — |
| DoctorAssignmentController | POST | /api/doctor/files | Doctor | — |
| DoctorAssignmentController | POST | /api/doctor/assignments | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/assignments/{assignmentId} | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/subjects/{enrolledSubjectId}/assignments | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/assignments/{assignmentId}/submissions | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/assignments/{assignmentId}/submissions/keyset | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/assignments/{assignmentId}/submissions/{submissionId} | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/assignments/{assignmentId}/students/{studentId} | Doctor | — |
| DoctorAssignmentController | POST | /api/doctor/assignments/{assignmentId}/files | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/subjects/{enrolledSubjectId}/files/{fileId}/download | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/submissions/{submissionId}/files/{fileId}/download | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/assignments/{assignmentId}/pdf | Doctor | — |
| DoctorAssignmentController | GET | /api/doctor/subjects/{enrolledSubjectId}/pdf | Doctor | — |
| StudentAssignmentController | POST | /api/student/files | Student | — |
| StudentAssignmentController | POST | /api/student/assignments/{assignmentId}/upload | Student | — |
| StudentAssignmentController | GET | /api/student/assignments/{assignmentId} | Student | — |
| StudentAssignmentController | GET | /api/student/assignments | Student | — |
| StudentAssignmentController | GET | /api/student/assignments/{assignmentId}/submission | Student | — |
| StudentAssignmentController | POST | /api/student/assignments/{assignmentId}/submit | Student | — |
| StudentAssignmentController | POST | /api/student/assignments/{assignmentId}/files | Student | — |
| StudentAssignmentController | GET | /api/student/subjects/{enrolledSubjectId}/files/{fileId}/download | Student | — |
| StudentAssignmentController | GET | /api/student/submissions/{submissionId}/files/{fileId}/download | Student | — |
| WeatherForecastController | GET | /WeatherForecast | Public (none) | — |

### Appendix B: Entity Relationship Summary

```
Admin (1) ──────< Doctor (M)
Doctor (1) ──────< EnrolledSubject (M)
Subject (1) ──────< EnrolledSubject (M)
Subject (M) ──────< SubjectDepartment (M) >────── (1) Department
EnrolledSubject (1) ──────< DriveFolder (M)
DriveFolder (1) ──────< FileRecord (M)
EnrolledSubject (1) ──────< Assignment (M)
Assignment (1) ──────< AssignmentSubmission (M)
Student (1) ──────< AssignmentSubmission (M)
AssignmentSubmission (M) ──────> (1) DriveFolder
EnrolledSubject (1) ──────< StudentSubjectEnrollment (M)
Student (1) ──────< StudentSubjectEnrollment (M)
EnrolledSubject (1) ──────< SubjectDoctorMember (M)
Doctor (1) ──────< SubjectDoctorMember (M)
EnrolledSubject (1) ──────< SubjectLeader (M)
Student (1) ──────< SubjectLeader (M)
IdentityUser (1) ──────< RefreshToken (M)
```

### Appendix C: File Count Summary

| Layer | Files | Lines of Code |
|-------|-------|---------------|
| Front-End (HTML/JS/CSS) | 97 | ~28,000 |
| API Layer (Controllers) | 19 | ~2,300 |
| Business Layer | 87 | ~5,300 |
| Data Access Layer | 158 | ~20,000 |
| Test Layer | 17 | ~6,600 |
| **Total Code Files** | **379** | **~62,200** |

---

## Document Generation Notes

This documentation was generated from the project's **interactive floorplan map** (`floorplan/architecture.json` + 27 `descriptions/*.json` modules + `flows` + `tour` + `recent-work.json` + health check), which itself was built by static analysis of the entire codebase (379 code files, 84 endpoints, 905 import/HTTP links).

The floorplan map is viewable at:
- **Live**: `http://127.0.0.1:4378` (run `node floorplan/serve.mjs`)
- **Export**: `Academic-Task-Platform-map.html` (open in any browser)

---

*End of Documentation*