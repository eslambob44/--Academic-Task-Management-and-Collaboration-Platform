# Backend — Index

Approval rules: [`context/rules.md`](context/rules.md) — read it before doing anything under `Backend/` and follow it exactly.

Coding standards: [`context/coding-standards.md`](context/coding-standards.md) — read it before writing, renaming or adding class.

Project overview: [`context/project-overview.md`](context/project-overview.md) — what is built and what is not.

## Doctors — Listing, Enrolling & Managing (NEW)

### 1. Subject listing for doctors

- Doctors can list subjects they own / have chosen, grouped into **Opened**, **Closed**, and **Chosen**.
- Filterable by subject `Name` and `DepartmentId` (via `SubjectDepartment`).
- Source: `Business_Layer.Models.Subject` + `AdminId`.

### 2. Adding subjects

- Via the doctor's add-subject action.
- Eligibility:
  - May add an **opened** subject that has **not** been opened by another doctor (no other active `IsOpen=true` for it).
  - Must never add a **closed** (`IsOpen=false`) subject or a **chosen** subject assigned to another doctor.
  - Target subject must not already be owned by another doctor (`AdminId != doctor.Id`).
  - Optional multiple department IDs.
- Successful → subject created with `IsDeleted = false`.

### 3. Searching doctors / TAs / Leaders

- Searching for other `Doctor`, `TeachingAssistant` (TA) or `Leader` returns **name and email** (Doctor/TA/Leader) or **name and id** (Leader).
- Lookup by **name** and by **ID**.

### 4. Students & enrollments

- Students can request to join a subject (pending enrollment request).
- Doctor (and optionally TA/Leader) can view pending requests: **student name, student id, subject, status (pending/accepted/rejected)**.
- Actions: **Accept** → enroll; **Reject** → store reason.

### 5. Chosen subjects

- A subject marked "chosen" is assigned to a specific doctor/TA/Leader (`AdminId` points to them).
- Doctor lists chosen subjects together with opened/closed ones and shows accepted-student counts.

### 6. Pending students per subject

- Doctor lists every student whose request to join a subject is still **pending**, showing name, id, subject, and status.
- He can **accept all** requests at once (bulk accept across all his subjects).

### 7. Accepting requests

- Accept → student enrolled in that subject.
- Reject → reason recorded.

### 8. Settings (profile)

- In settings, a doctor can change his **name** (`UserName`) and **password**.

### 9. Security (existing)

- Every `/api/doctor*` endpoint requires the `Doctor` role and `isDeleted = false`.
- Tokens carry an `isDeleted` claim; if missing or `true`, token issuance is denied.
