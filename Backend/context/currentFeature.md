# Backend Feature Status — Doctors and Subjects

## Implemented

- Student registration requires a unique 9-digit `studentCardId`; the database migration also populated existing student records.
- Doctors can browse subjects by `Opened`, `Closed`, and `Chosen` status and filter by name and department ID.
- Doctors can take an available open subject. `SubjectOwners` enforces one owner per subject.
- Added the `SubjectDoctorMembers`, `SubjectLeaders`, and `studentSubjectEnrollment` tables. Adding a leader creates an accepted enrollment.
- Doctors/TAs can search for doctor candidates by partial name and add them with the `Doctor` or `TA` role.
- Subject members can search for student leaders by partial name or partial student card ID and add them as leaders. Duplicate membership additions are rejected.
- `GET /api/subject-owners/{subjectOwnerId}/members` lists doctors, TAs, and leaders for an owner ID; any authenticated account can access it.
- `GET /api/doctor/subjects/enrolled` lists subjects the authenticated doctor owns or is added to as a Doctor/TA, including `subjectId`, `subjectOwnerId`, doctors, TAs, and leaders.
- Enrollment-related business operations are separated into `clsEnrolledSubject`; `clsSubject` handles subject administration.
- Swagger UI supports JWT Bearer authorization for protected endpoints.

## Remaining

- Student request-to-join API.
- Doctor APIs to list pending requests, accept or reject individual requests with a rejection reason, and accept all requests.
- API to list accepted students and include accepted-student counts in enrolled-subject results.
- Doctor settings APIs to change the doctor’s name and password.
