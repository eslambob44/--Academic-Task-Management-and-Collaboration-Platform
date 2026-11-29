# Backend-only Features Pending Frontend Integration

---

## Student Card ID (Registration & Uniqueness)

**API Endpoint:**
POST /api/student/register

**Request Body Example:**
```json
{
  "firstName": "John",
  "lastName": "Doe",
  "email": "johndoe@example.com",
  "password": "StrongPass!123",
  "studentCardId": "231600348"
}
```

- `studentCardId`: string (exactly 9 digits, required, must be unique)

**Response Body Example (Success):**
```json
{
  "studentId": 42,
  "firstName": "John",
  "lastName": "Doe",
  "email": "johndoe@example.com",
  "studentCardId": "231600348"
}
```

**Error Response Example (Duplicate):**
- Returns HTTP 400 BadRequest:
```json
{
  "errorCode": "StudentIdTaken",
  "error": "This student card ID is already in use."
}
```

**Explanation:**
- The backend now requires a unique 9-digit studentCardId when registering a new student.
- The field must be a string of exactly 9 digits (e.g., "231600348"); registration will fail otherwise.
- If the card ID is already taken, API returns 400 with error `StudentIdTaken`.
- This field is not optional and must be provided by the frontend during registration.

---

## Doctor Subject Browsing and Taking

### List and filter subjects

**API Endpoint:**
`GET /api/doctor/subjects`

**Query Parameters (optional):**
- `name`: partial subject-name search; the subject name must contain this value.
- `departmentId`: department ID.
- When both are provided, the subject must match both filters.

**Request Body:** None.

**Response Body Example (200 OK):**
```json
[
  {
    "id": 12,
    "name": "Embedded Systems",
    "departmentIds": [3],
    "adminId": 2,
    "isOpen": true,
    "isDeleted": false,
    "departmentNames": ["Computer Engineering"],
    "status": "Opened"
  }
]
```

`status` is a string enum:
- `Opened`: subject is open and no doctor owns it.
- `Closed`: subject is closed.
- `Chosen`: subject is open and has an owner.

The endpoint requires a valid Doctor access token; deleted doctors are not authorized.

### Take an available subject

**API Endpoint:**
`POST /api/doctor/subjects/{subjectId}/take`

**Request Body:** None. Replace `{subjectId}` with the subject's numeric ID.

**Response Body Example (200 OK):**
```json
{
  "id": 12,
  "name": "Embedded Systems",
  "departmentIds": [3],
  "adminId": 2,
  "isOpen": true,
  "isDeleted": false,
  "departmentNames": ["Computer Engineering"],
  "status": "Chosen"
}
```

**Error Response Example (400 Bad Request):**
```json
{
  "errorCode": "SubjectNotAvailable",
  "description": "The subject is closed or has already been taken."
}
```

The doctor can take only an open subject that has no owner. The database enforces one owner per subject, including concurrent take attempts. A nonexistent subject returns HTTP 404 with `errorCode` `SubjectNotFound`.

**Frontend integration notes:**
- Display subjects under the category indicated by `status`.
- Send the selected subject ID to the take endpoint; no request body is needed.
- Adding a subject member is supported through the APIs below.

### Search and add doctors / TAs

**Search API:**
`GET /api/doctor/subjects/{subjectId}/doctor-candidates?name=Alex`

- `name` is a partial-name search.
- Returns matching doctors with their profile ID, name, and email:
```json
[
  {
    "doctorId": 18,
    "name": "Alex Smith",
    "email": "alex@example.com"
  }
]
```

**Add API:**
`POST /api/doctor/subjects/{subjectId}/doctors`

**Request Body:**
```json
{
  "doctorId": 18,
  "role": "TA"
}
```

`role` must be `Doctor` or `TA`. A successful add returns HTTP 201 and the created membership, including its ID, subject ID, doctor ID, name, email, and role.

### Search and add student leaders

**Search API:**
`GET /api/doctor/subjects/{subjectId}/leader-candidates?search=231600`

- The single `search` parameter matches partial student names or partial student card IDs.
- Returns matches with name and student card ID:
```json
[
  {
    "studentCardId": "231600348",
    "name": "Sam Lee"
  }
]
```

**Add API:**
`POST /api/doctor/subjects/{subjectId}/leaders`

**Request Body:**
```json
{
  "studentCardId": "231600348"
}
```

Adding a leader also enrolls them as accepted automatically. The 201 response includes the created leader membership and its accepted enrollment details.

### List members by subject-owner ID

**API Endpoint:**
`GET /api/subject-owners/{subjectOwnerId}/members`

- Requires any authenticated account; it is not restricted to the Doctor role.
- Returns separate `doctors`, `tas`, and `leaders` arrays.
- Doctor and TA entries contain name and email; leader entries contain name and `studentCardId`.
- The subject owner is included in the `doctors` array and is not duplicated if also added as a doctor member.
- An unknown owner ID returns HTTP 404.

### List a doctor's enrolled subjects

**API Endpoint:**
`GET /api/doctor/subjects/enrolled`

- Returns subjects the authenticated doctor owns or is added to as a Doctor/TA.
- Requires a valid Doctor token and the non-deleted doctor policy.
- Each subject includes `subjectId`, `subjectOwnerId`, and separate member arrays:
```json
[
  {
    "subjectId": 12,
    "subjectOwnerId": 8,
    "doctors": [
      { "name": "Doctor Name", "email": "doctor@example.com" }
    ],
    "tas": [
      { "name": "TA Name", "email": "ta@example.com" }
    ],
    "leaders": [
      { "name": "Student Name", "studentCardId": "231600348" }
    ],
    "acceptedStudentsCount": 5
  }
]
```

`acceptedStudentsCount` is the number of students whose enrollment in that subject has been accepted.

### Duplicate and authorization errors

- Adding the same doctor or leader to the same subject returns HTTP 400 with `errorCode` `MemberAlreadyAdded`.
- Searching or adding members requires the subject owner or an assigned doctor/TA. Otherwise, the API returns HTTP 403 with `errorCode` `MemberManagementForbidden`.

## Student Request-to-Join

**API Endpoint:**
`POST /api/student/subjects/request-to-join`

- Requires a valid Student token.
- The student picks a subject group by its `subjectOwnerId` (the same id returned as `subjectOwnerId` in the enrolled-subjects and members APIs).

**Request Body:**
```json
{
  "subjectOwnerId": 8
}
```

**Response Body Example (200 OK):**
```json
{
  "enrollmentId": 4,
  "subjectOwnerId": 8,
  "subjectId": 12,
  "studentId": 17,
  "studentCardId": "231600348",
  "name": "Sam Lee"
}
```

**Error Responses:**
- 400 `InvalidRequest` — missing/invalid `subjectOwnerId`.
- 400 `RequestNotCreated` — the subject owner does not exist, or the student already has a pending/accepted enrollment for it.
- 401 — not logged in / not a student.

---

## Doctor — Subject Requests (`/api/doctor/subjects`)

All endpoints require a valid Doctor token and the non-deleted doctor policy. "Pending" means an enrollment that has not been accepted yet.

### List pending requests

**API Endpoint:**
`GET /api/doctor/subjects/requests/pending`

- Returns pending requests for every subject the doctor owns or is added to as Doctor/TA.

**Response Body Example (200 OK):**
```json
[
  {
    "enrollmentId": 4,
    "subjectOwnerId": 8,
    "subjectId": 12,
    "studentId": 17,
    "studentCardId": "231600348",
    "name": "Sam Lee"
  }
]
```

### Accept one request

**API Endpoint:**
`POST /api/doctor/subjects/requests/{enrollmentId}/accept`

- 200 → the accepted request object (same shape as above).
- 400 `InvalidRequest`.
- 404 `RequestNotFound` — missing, already accepted, or you do not manage that subject.

### Reject one request

**API Endpoint:**
`POST /api/doctor/subjects/requests/{enrollmentId}/reject`

- 204 → success (the request row is deleted).
- 400 `InvalidRequest`.
- 404 `RequestNotFound`.

### Accept all requests

**API Endpoint:**
`POST /api/doctor/subjects/requests/accept-all`

- 200 → `{ "acceptedCount": 3 }` (number of requests accepted).

---

## Doctor — Accepted Students (`/api/doctor/subjects`)

Both endpoints require a valid Doctor token and the non-deleted doctor policy.

### Accepted students for one subject (Option A)

**API Endpoint:**
`GET /api/doctor/subjects/{subjectOwnerId}/students/accepted`

### Accepted students across all your subjects (Option B)

**API Endpoint:**
`GET /api/doctor/subjects/students/accepted`

- Each row is tagged with the subject it belongs to, so a student accepted in two subjects appears twice.

**Response Body Example (200 OK, both endpoints):**
```json
[
  {
    "studentId": 17,
    "studentCardId": "231600348",
    "name": "Sam Lee",
    "subjectOwnerId": 8,
    "subjectId": 12,
    "subjectName": "Embedded Systems"
  }
]
```

---

## Doctor — Settings (`/api/doctor`)

Both endpoints require a valid Doctor token and the non-deleted doctor policy.

### Change name

**API Endpoint:**
`PUT /api/doctor/settings/name`

**Request Body:**
```json
{
  "userName": "New Name"
}
```

- 204 → success.
- 400 `InvalidRequest` or an Identity error (e.g. the user name is taken).
- 404 `DoctorNotFound`.

### Change password

**API Endpoint:**
`PUT /api/doctor/settings/password`

- The current password is required and verified before the new one is set.

**Request Body:**
```json
{
  "currentPassword": "OldPass1!",
  "newPassword": "NewPass1!"
}
```

- 204 → success.
- 400 `InvalidRequest` or an Identity error (wrong current password, weak new password, etc.).
- 404 `DoctorNotFound`.

---

(Last updated: 2026-11-28)
