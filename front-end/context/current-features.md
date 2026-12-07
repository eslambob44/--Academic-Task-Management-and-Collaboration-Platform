# Current Front-end Features and Integration Status

This document records the current front-end work and the API integration status. Front-end files are static HTML, CSS, and JavaScript under `front-end/`.

## Shared conventions

- `js/theme.js` runs first in the page head and applies the saved/system light or dark theme using the `.dark` class.
- `css/variables.css` is the shared source of color, spacing, radius, and surface tokens. New design colors must be tokens in both `:root` and `.dark`.
- `css/layout.css` supplies the fixed 248px sidebar shell, mobile drawer, overlay, and shared sidebar/profile styles.
- Authenticated API calls use `js/api-core.js` and route-specific modules; page scripts do not call `fetch` for backend data.
- `js/role-guard.js` protects pages with `<body data-role="student|doctor|admin">` and validates the current profile.
- Shared layout partials are fetched by `js/layout.js`; therefore pages using the shell must be served over HTTP (for example, Live Server), not opened as `file://`.

## Student registration

- `register.html` includes a required Student Card ID text field.
- `js/register.js` checks that the value is exactly 9 digits and submits it with `userName`, `email`, and `password`.
- `studentApi.register()` in `js/student-api.js` sends the registration body to `POST /api/student/register`.
- Registration errors are shown from the normalized API error description, including the duplicate-card error returned by the backend.
- The registration form keeps the single Full Name field as `userName`; it does not split the name into first and last names.

## Front-end API modules

### `js/student-api.js`

- `login(credentials)` → `POST /api/student/login`
- `register(registrationData)` → `POST /api/student/register`, including `studentCardId`
- `resendConfirmation(email)` → `POST /api/student/resend-confirmation`
- `getCurrent()` → authenticated `GET /api/student/current`
- `logout()` → `POST /api/student/logout`
- `requestToJoin(subjectOwnerId)` → `POST /api/student/subjects/request-to-join`

### `js/doctor-api.js`

All signed-in doctor operations use `apiRequestWithAuth`.

- `listSubjects({ name, departmentId })` → `GET /api/doctor/subjects` with optional query filters
- `takeSubject(subjectId)` → `POST /api/doctor/subjects/{subjectId}/take`
- `searchDoctorCandidates(subjectId, name)` → doctor candidate search
- `addDoctor(subjectId, { doctorId, role })` → add a Doctor or TA
- `searchLeaderCandidates(subjectId, search)` → leader candidate search
- `addLeader(subjectId, studentCardId)` → add a student leader
- `listEnrolledSubjects()` → `GET /api/doctor/subjects/enrolled`
- `listPendingRequests()` → `GET /api/doctor/subjects/requests/pending`
- `acceptRequest(enrollmentId)`, `rejectRequest(enrollmentId)`, `acceptAllRequests()` → subject request actions
- `listAcceptedStudents(subjectOwnerId?)` → accepted students for one managed subject when given an owner ID, otherwise across managed subjects
- `changeName(userName)` and `changePassword(currentPassword, newPassword)` → doctor settings
- The local `buildQuery()` helper omits empty optional values and URL-encodes query keys and values.

### `js/subject-owners-api.js`

- `subjectOwnersApi.getMembers(subjectOwnerId)` → authenticated `GET /api/subject-owners/{subjectOwnerId}/members`.

These are API wrappers only; the related subject, member-management, student-join, request-review, accepted-student, and settings pages have not been built yet.

## Doctor dashboard

### Page and design

- `doctor-dashboard.html` is protected with `<body data-role="doctor">`.
- Figma references: [Light dashboard, node 1038:8732](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=1038-8732&m=dev) and [Dark dashboard, node 1038:8733](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=1038-8733&m=dev).
- The page loads `variables.css`, `global.css`, `layout.css`, and `doctor.css`. Dashboard-specific layout and responsive styles live in `css/doctor.css`; the breadcrumb divider uses `--border-default`.
- Light/dark colors are provided by `theme.js` and CSS tokens. `--brand-accent-surface` is defined for both themes and used by the blue subject tile and first stat chip.
- Exported Figma assets are stored locally under `Images/doctor/` for the brand mark, seven sidebar icons, and light/dark stat icons.

### Sidebar and login routing

- `components/doctor-sidebar.html` supplies the doctor-specific menu and profile shell.
- `js/layout.js` loads `doctorSidebar`, marks the active navigation item, populates profile details, and enables the mobile drawer for the doctor shell as well as the admin shell.
- `js/login.js` redirects a doctor to `doctor-dashboard.html` after login and when restoring an existing doctor session. Admin routing remains unchanged; student login behavior remains unchanged.
- The sidebar links to `doctor-subjects.html`, `doctor-my-subjects.html`, `doctor-students.html`, `doctor-assignments.html`, `doctor-projects.html`, and `doctor-settings.html`. Apart from the dashboard and settings pages, these pages are not implemented yet.

### Dashboard data and current limitations

- `js/doctor-dashboard.js` loads enrolled subjects and pending requests through `doctorApi.listEnrolledSubjects()` and `doctorApi.listPendingRequests()`.
- Stat cards show the enrolled-subject count, pending-request row count, and distinct subject IDs with requests.
- Subject cards display `name`, `departmentNames`, Doctors, TAs, Leaders, and `acceptedStudentsCount` from the enrolled-subject response. Department names are joined with commas.
- The backend enrolled-subject response now includes `name` and `departmentNames` in addition to `subjectId`, `subjectOwnerId`, member arrays, and `acceptedStudentsCount`.
- The pending-requests API response currently contains request/student IDs and `subjectId`; it does not include `subjectName`, `departmentName`, or a per-subject `pendingCount`. The dashboard request-row renderer currently looks for those enriched properties and does not group request records, so request rows may show fallback labels/counts. Review buttons and “Review all requests” do not yet perform actions.
- “Open subject” is currently displayed as text, not a navigation link. “View all subjects” points to `doctor-subjects.html`, which is not yet implemented.

## Doctor settings

- `doctor-settings.html` is protected with `<body data-role="doctor">` and implements the Figma section “06 Settings | Account and preferences” (light and dark frames, name-updated and password-changed states).
- It loads `variables.css`, `global.css`, `layout.css`, `doctor.css` and `css/doctor-settings.css`; the page script is `js/doctor-settings.js`.
- The Profile card prefills the current name from the cached profile and calls `doctorApi.changeName()`; a successful rename also rewrites the cached profile and the sidebar name/initials.
- The Security card validates current/new/confirm password on the client, calls `doctorApi.changePassword()`, and clears the fields only on success.
- Feedback uses one toast per card: success and error variants, dismissed with its X or automatically after 5 seconds.
- Appearance reuses `js/theme.js` through `#themeToggleBtn`; the sign-out button uses the shared `data-logout` handler.
- New assets: `Images/doctor/settings-check-{light,dark}.svg`, `settings-dismiss-{light,dark}.svg`, `settings-signout-{light,dark}.svg`. Field icons reuse `Images/admin/form-*` because the glyphs match the frames.
- `--shadow-overlay` was added to `variables.css` for the toast elevation.

## Existing admin UI status

The existing admin screens remain in place and use the admin shared sidebar, `css/admin.css`, `js/admin-api.js`, and `js/departments-api.js`.

- `admin-overview.html` / `js/admin-overview.js`: real doctor counts, pending doctor preview and resend confirmation; subject overview remains a visible stub where the subject endpoint is unavailable.
- `admin-doctors.html` / `js/admin-doctors.js`: doctor listing, status filters, search, seven-row pagination, resend confirmation, and delete stub behavior.
- Add/edit doctor, admin subjects, and settings pages exist in the project; their integration/stub behavior is described in the page scripts and is not changed by the doctor-dashboard work recorded here.

## Files updated in this integration work

- Student registration and API: `register.html`, `js/register.js`, `js/student-api.js`
- API wrappers: `js/doctor-api.js`, new `js/subject-owners-api.js`
- Doctor dashboard: `doctor-dashboard.html`, `css/doctor.css`, `js/doctor-dashboard.js`
- Doctor sidebar and shell: new `components/doctor-sidebar.html`, `js/layout.js`, `css/layout.css`
- Doctor login redirect: `js/login.js`
- Shared theme token: `css/variables.css`
- Figma exports: `Images/doctor/*.svg`
- Backend enrolled-subject response fields: `Backend/DataAccess-Layer/Models/DoctorEnrolledSubjectResponseDTO.cs`, `Backend/DataAccess-Layer/Data/clsSubjectRepository.cs`; the existing service test was extended in `Backend/Test-Layer/Services/clsEnrolledSubjectTests.cs`.

## Remaining features to implement soon

The API wrappers are available for the items below, but most have no front-end page or interaction yet.

### Doctor

1. **Finish dashboard request handling**
   - Group pending enrollment records by `subjectId` and join them with enrolled-subject data for subject names and department names.
   - Show a correct pending count for each subject; add working navigation for “Review all requests” and each “Review” action.
   - Wire the request actions to `acceptRequest`, `rejectRequest`, and `acceptAllRequests`, with loading, success, and error states.
   - Make each “Open subject” action navigate to the corresponding subject view.
2. **Build `doctor-subjects.html`**
   - Browse/filter by subject name and department using `listSubjects()` and the existing departments API.
   - Show subjects according to `Opened`, `Closed`, and `Chosen` status; let the doctor take an available subject using `takeSubject()`.
3. **Build `doctor-my-subjects.html` and subject/member management UI**
   - Display subjects from `listEnrolledSubjects()` and members from `subjectOwnersApi.getMembers()`.
   - Search/add Doctors and TAs; search/add student leaders using the existing candidate and membership methods.
4. **Build student/request views**
   - Implement `doctor-students.html` with accepted students for one managed subject or across the doctor’s subjects using `listAcceptedStudents()`.
   - Add pending-request review UI if it is not included in the dashboard flow above.
5. **Build the remaining linked doctor pages**
   - `doctor-assignments.html` and `doctor-projects.html` are linked in the sidebar but have no implementation or API integration documented yet.

### Student

- Build the student request-to-join UI around `studentApi.requestToJoin(subjectOwnerId)`. The UI must provide a valid subject-owner choice; the method itself is already available.
- Improve registration error normalization/display for the backend `StudentIdTaken` error so the duplicate-card message is shown clearly.

## Student Subjects page

- `student-subjects.html` is a student-only page protected with `<body data-role="student">`.
- Figma reference: section node `2113-3511`, "02 · Subjects" (Available / Joined / Requested tabs, light + dark frames).
- It loads `variables.css`, `global.css`, `layout.css`, `student-subjects.css`, then `student-subjects.js` and `logout.js` at the end of the body.
- `js/layout.js` registers `studentSidebar` (`components/student-sidebar.html`) and includes it in the shell/drawer handling alongside the admin and doctor sidebars. The mobile topbar title is role-aware: "UniTask Admin", "UniTask Doctor" or "UniTask Student" based on `document.body.dataset.role`.
- The sidebar links to `student-overview.html`, `student-subjects.html`, `student-assignments.html`, `student-projects.html`, and `student-settings.html` (all five kept even though most pages do not exist yet).

### Data and behavior

- `departmentsApi.getAll()` loads the department list once for the department dropdown ("All departments" single-select). The subtitle under each subject shows "All departments" when its `departmentNames.length` equals the full departments list length, otherwise the names joined with " - ".
- `studentApi.listEnrolledSubjects({ name, departmentIds })` is called on load and on search (300 ms debounce) or department selection changes. A single department id is sent, or omitted for All. No `status` parameter is passed; partitioning is local.
- Status values from the API: `"not joined yet"`, `"requested"`, `"joined"`. Only these three; no "Closed" state is implemented.
- Available tab = `not joined yet` + `requested`; Joined tab = `joined`; Requested tab = `requested`.
- Row: initials tile from the first letters of the first two words of the subject name; subject name + department subtitle; doctors = first two `doctorNames` joined with " - " plus a `+N` pill that opens a popover listing all doctor names; TAs = `taNames` joined with " - ", or an em dash when empty. Names render exactly as returned (no "Dr."/"Eng." prefix).
- Actions: Available + `not joined yet` shows blue "Request to join" → `studentApi.requestToJoin(enrolledSubjectId)`; on success the row flips to `requested` and a success notice shows. Available + `requested` shows a full-width amber outline "Requested". Joined tab shows a green outline "Joined". Requested tab shows a small amber "Requested" badge (~93x31).
- Pagination: 15 rows per page, numbered page buttons plus prev/next, disabled states, range text updates.
- Empty states: Joined (book icon), Requested (clock icon), Available (search icon), each with its own title and description.
- Loading and API-error states use `aria-live="polite"` and `aria-busy`; tabs are keyboard accessible with `aria-selected`.

### Known limitations

- Most sidebar targets (`student-overview.html`, `student-assignments.html`, `student-projects.html`, `student-settings.html`) do not exist yet and will 404 if clicked.
- The page is static HTML/CSS/JS and has not been built or run through a live server or browser.
- Assets under `front-end/Images/student/` were copied from the matching doctor SVG glyphs; the clock icon was exported from Figma frames `2105-7458` (light) and `2105-7721` (dark).


### Admin

- Complete doctor editing and deletion only when matching backend endpoints are available; the current edit/delete behaviors are stubs.
- Replace demo/stub behavior on subject list/create/update/delete pages when the corresponding subject endpoints are available.
- Implement admin settings/change-password integration when its backend endpoint is available.

### Verification

- Verify the doctor dashboard and registration in a browser in both light and dark modes.
- Run the relevant front-end checks and backend tests after obtaining approval for the applicable commands.

No build, automated tests, or browser verification were run for these changes.
