# Current Features — Admin UI generation notes

Generated admin pages live in `front-end/` next to `admin-overview.html` and `admin-doctors.html`.
This file records the remaining admin pages, shared controllers/components, API availability and the
Figma node links found so far.

## Locked decisions

- Every page in this document is role-protected with `<body data-role="admin">`.
- All admin pages use the shared sidebar shell; do not build a new sidebar per page.
- All pages must work in light and dark mode using tokens from `css/variables.css`. Do not hardcode colours.
- Do not call `fetch` from a page script. Backend calls go through `js/admin-api.js` or
  `js/departments-api.js`.
- Data tables use **7 rows per page** where pagination is shown.
- Where a backend endpoint does not exist yet, ship the UI only and show a visible stub message.
  Do not fake a successful API call.
- Delete confirmation always uses the shared `components/delete-modal.html` + `js/modal.js`.
- Admin pages do **not** include a theme toggle.

## Common controllers / components

| File | Purpose |
|---|---|
| `js/theme.js` | Must be first in `<head>`; toggles `.dark`; sets up `.theme-icon--light` / `.theme-icon--dark` pairs. |
| `css/variables.css` | All colour tokens; add any new colour to both `:root` and `.dark`. |
| `css/global.css` | Base styles; load after `variables.css`. |
| `css/layout.css` | Fixed sidebar shell, mobile topbar, drawer overlay and responsive breakpoints. |
| `css/admin.css` | Shared admin primitives: page header, buttons, toolbar/chips/search, cards, stat cards, avatars, status pills, tables, empty states, pagination, forms and modal. |
| `js/token-store.js` | Token/session storage; used by the role guard and API layer. |
| `js/api-core.js` | `API_BASE_URL`, `apiRequest`, `apiRequestWithAuth`, `apiLogin`, automatic refresh. |
| `js/role-guard.js` | Reads `<body data-role="admin">` and blocks non-admin users. |
| `js/admin-api.js` | All `/api/admin` calls. Page scripts call this module, never `fetch`. |
| `js/departments-api.js` | `departmentsApi.getAll()` for department `<select>` lists; backend route is spelled `/api/departements/departments`. |
| `js/layout.js` | Loads `components/sidebar.html` and `components/delete-modal.html`; handles profile initials, `data-active`, off-canvas drawer, Escape/overlay close. |
| `js/modal.js` | Shared delete modal controller. Exposes `deleteModal.open({ entity, name, subtitle, onConfirm })`, `deleteModal.close()` and `deleteModal.setConfirmHandler(fn)`. Supports `[data-delete]` delegation. |
| `components/sidebar.html` | Shared nav. `data-active`: `overview`, `doctors`, `subjects`, `settings`. |
| `components/delete-modal.html` | Shared delete dialog. Requires `<div id="deleteModal"></div>` on the page. Supports `entity: "doctor"` and `entity: "subject"`. |

### Standard admin page skeleton

```html
<head>
  <script src="./js/theme.js"></script>
  <link rel="stylesheet" href="./css/variables.css" />
  <link rel="stylesheet" href="./css/global.css" />
  <link rel="stylesheet" href="./css/layout.css" />
  <link rel="stylesheet" href="./css/admin.css" />

  <script src="./js/token-store.js"></script>
  <script src="./js/api-core.js"></script>
  <script src="./js/admin-api.js"></script>
  <!-- add departments-api.js here when the page has a department select -->
  <script src="./js/role-guard.js"></script>
  <script src="./js/layout.js" defer></script>
  <script src="./js/modal.js" defer></script> <!-- only for pages with delete -->
</head>
<body data-role="admin">
  <div id="sidebar" data-active="doctors"></div>

  <main class="admin-content">
    <!-- page content -->
  </main>

  <div id="deleteModal"></div> <!-- only for pages with delete -->

  <script src="./js/page-script.js" defer></script>
</body>
```

Serve through Live Server (`http://`), not `file://`; the role guard fetches `forbidden.html` and
`layout.js` fetches the shared partials.

## API surface available now

Front-end wrappers and matching backend routes:

| Front-end function | Backend route | Notes |
|---|---|---|
| `adminApi.login(credentials)` | `POST /api/admin/login` | Not used by the admin area pages; login is on `index.html`. |
| `adminApi.getCurrent()` | `GET /api/admin/current` | Used by `role-guard.js`; caches profile in `sessionStorage.profile`. |
| `adminApi.addDoctor(data)` | `POST /api/admin/doctors` | Body: `{ userName, email, password, departmentId }`. |
| `adminApi.listDoctors()` | `GET /api/admin/doctors` | Returns `DoctorResponseDTO[]`. |
| `adminApi.resendDoctorConfirmation(id)` | `POST /api/admin/doctors/{id}/resend-confirmation` | Used by Overview and Doctors. |
| `departmentsApi.getAll()` | `GET /api/departements/departments` | Use for department dropdowns. |

`DoctorResponseDTO` fields available to the UI:
`id`, `userId`, `adminId`, `departmentId`, `name`, `email`, `emailConfirmed`, `departmentName`,
`createdAtUtc`. Dates are displayed as `Jan 12, 2026` or `—`.

Not available yet — build UI with visible stubs only:

- update/edit doctor
- delete doctor
- subject list/create/update/delete
- admin change-password/update-settings

## Already generated — reference implementations

| Page | Logic | Figma |
|---|---|---|
| `admin-overview.html` | `js/admin-overview.js` | Light: [255:8290](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=255-8290&m=dev) · Dark: [255:8473](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=255-8473&m=dev) |
| `admin-doctors.html` | `js/admin-doctors.js` | See the Doctors states table below. |

Overview behaviour: real doctor counts from `adminApi.listDoctors()`, first 3 pending doctors,
“View all” to `admin-doctors.html?filter=pending`, inline resend status, and a visible stub note on
the Subjects card.

Doctors behaviour: real `listDoctors()` data; All/Active/Pending chips; name/email search; 7 rows
per page; `?filter=pending`; `admin-add-doctor.html` and `admin-edit-doctor.html?id=<id>` links;
Resend for pending rows; delete opens the shared modal but shows
`Delete endpoint not available yet. <name> was not deleted.`; full no-result and no-doctor states.

### Doctors Figma states

| State | Light | Dark |
|---|---|---|
| General | [253:8440](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=253-8440&m=dev) | [253:8761](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=253-8761&m=dev) |
| Search / filtered | [277:6249](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=277-6249&m=dev) | [277:11074](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=277-11074&m=dev) |
| No result | [456:12485](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=456-12485&m=dev) | [456:12968](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=456-12968&m=dev) |
| No doctors | [456:12324](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=456-12324&m=dev) | [456:12806](https://www.figma.com/design/Sl5zrAsL6eEawwaAPxGGLc/UI-UX-project?node-id=456-12806&m=dev) |

## Pages still to generate

All paths are relative to `front-end/`.

| File | Nav / entry | Figma | Data & API | Required UI / states | Stub or status |
|---|---|---|---|---|---|
| `admin-add-doctor.html` | Doctors → **Add Doctor** link already points here. Active nav: `doctors`. | **TBD** — no node URL found. | Real: `departmentsApi.getAll()` for the select, `adminApi.addDoctor()` on submit. | Full-name/userName, email, password, department select; validation; saving state; success message; Cancel back to doctors; light/dark form styling. | Endpoint exists — wire for real. |
| `admin-edit-doctor.html` | Doctors row **Edit** link already points here with `?id=<id>`. Active nav: `doctors`. | **TBD** — no node URL found. | Prefill can be found from `adminApi.listDoctors()` by `id`; department options from `departmentsApi.getAll()`. | Same form shape as Add Doctor; read-only heading with doctor name/email; Save/Cancel. | No update endpoint — Save must show `Edit endpoint not available yet. <name> was not updated.` |
| `admin-subjects.html` | Sidebar **Subjects**. Active nav: `subjects`. | **TBD** — no node URL found. | No subject endpoint yet. Use demo rows only. | Page header, Add Subject button, table/card list, Edit and Delete actions, 7 rows/page, no-result/no-subject states if designed. | Visible stub: subjects are demo data and will load from the functional layer. Delete uses shared modal then subject-delete stub. |
| `admin-add-subject.html` | Subjects → **Add Subject**. Active nav: `subjects`. | **TBD** — no node URL found. | No subject endpoint yet. | Subject name, department/description fields as designed; validation; Save/Cancel. | Save shows subject-create stub; do not pretend data was saved. |
| `admin-edit-subject.html` | Subjects row **Edit**. Active nav: `subjects`. | **TBD** — no node URL found. | No subject endpoint yet. | Same form shape as Add Subject, prefilled from demo data if needed. | Save shows subject-update stub. |
| `admin-settings.html` | Sidebar **Settings**. Active nav: `settings`. | **TBD** — no node URL found. | No admin settings/change-password endpoint yet. Can display cached `sessionStorage.profile` or `adminApi.getCurrent()` for read-only identity. | Account/profile read-only area; **Change password** section with current/new/confirm fields. | Save/change-password shows settings endpoint stub. |

## Figma asset conventions

Exported admin assets are in `Images/admin/`. Use light/dark pairs with:
`class="theme-icon theme-icon--light"` and `class="theme-icon theme-icon--dark"`.

Known pairs include:

- `admin-add-light.svg` / `admin-add-dark.svg`
- `admin-edit-light.svg` / `admin-edit-dark.svg`
- `admin-row-delete-light.svg` / `admin-row-delete-dark.svg`
- `resend-light.svg` / `resend-dark.svg`
- `delete-light.svg` / `delete-dark.svg`
- `empty-search-light.svg` / `empty-search-dark.svg`
- `empty-users-light.svg` / `empty-users-dark.svg`
- `chevron-muted-light.svg` / `chevron-muted-dark.svg`
- `chevron-active-light.svg` / `chevron-active-dark.svg`
- `stat-*-light.svg` / `stat-*-dark.svg`
- `nav-*.svg` and `logo-mark.svg`

If a new colour is needed for a new screen, add one token to `:root` and `.dark` in
`css/variables.css`; do not add raw hex values to page CSS.

Responsive behaviour is already handled at 1200/900/600 in `css/layout.css` and `css/admin.css`:
off-canvas drawer, mobile topbar, stacking stat cards/cards/toolbar/forms, table horizontal scroll and
modal sizing. New pages should reuse those classes instead of adding page-specific breakpoints.

## Open information needed

- Exact Figma node URLs for Add Doctor, Edit Doctor, Subjects, Add Subject, Edit Subject and
  Settings/Change password.
- Exact field names and validation rules for Subject forms and Settings, once their backend endpoints
  are specified.
- Whether Settings should contain anything besides Change password.
