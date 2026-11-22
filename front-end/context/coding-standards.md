# Front-end Coding Standards

Applies to every file under `front-end/`.

## 1. Light and dark mode

Light and dark mode are managed by two files only:

- [`js/theme.js`](../js/theme.js) — decides the theme and toggles the `.dark` class on `<html>`.
- [`css/variables.css`](../css/variables.css) — holds every color as a token, once for light in `:root` and once for dark in `.dark`.

Rules:

- Include `theme.js` in the `<head>` of every page, before the stylesheets.
- Link `css/variables.css` before any other stylesheet.
- Never hardcode a color. Use `var(--token)`; a color that only looks right in one mode is a bug.
- A new color is added to both `:root` and `.dark` in `variables.css`.
- The toggle uses the ids `#themeToggleBtn`, `#themeIcon` and `#themeLabel`; `theme.js` wires them, the page only provides the markup.

```html
<head>
  <script src="./js/theme.js"></script>
  <link rel="stylesheet" href="./css/variables.css" />
  <link rel="stylesheet" href="./css/global.css" />
</head>
```

## 2. Role-protected pages

A page that only certain roles may see is protected by [`js/role-guard.js`](../js/role-guard.js).
Declare the allowed role on the `<body>`:

```html
<body data-role="admin">
```

Allowed values: `student`, `doctor`, `admin`. A page without `data-role` is public and is not checked.

The guard reads `userRole` from `sessionStorage`. When no profile is cached it calls the `getCurrent`
of the declared role, caches the profile and rewrites the role in the session, then shows the page
only when the role matches. Otherwise it replaces the body with `forbidden.html`.

Load order in the `<head>`, before the page renders:

```html
<script src="./js/token-store.js"></script>
<script src="./js/api-core.js"></script>
<!-- the route file of the declared role -->
<script src="./js/admin-api.js"></script>
<script src="./js/role-guard.js"></script>
```

- The route file of the declared role must be loaded, otherwise the check fails and the page is forbidden.
- `forbidden.html` must sit in the same directory as the protected page.
- Pages must be served over http (Live Server), not opened as `file://`, because the guard fetches `forbidden.html`.

## 3. API calls

Never call `fetch` from a page script. Every backend route has one module in `js/`, and all calls go through it:

| File | Backend route | Functions |
|---|---|---|
| [`js/auth-api.js`](../js/auth-api.js) | `/api/auth` | `forgotPassword`, `verifyCode`, `resetPassword` |
| [`js/student-api.js`](../js/student-api.js) | `/api/student` | `login`, `register`, `resendConfirmation`, `getCurrent` |
| [`js/doctor-api.js`](../js/doctor-api.js) | `/api/doctor` | `login`, `getCurrent` |
| [`js/admin-api.js`](../js/admin-api.js) | `/api/admin` | `login`, `getCurrent`, `addDoctor`, `listDoctors`, `resendDoctorConfirmation` |
| [`js/departments-api.js`](../js/departments-api.js) | `/api/departements` | `getAll` |

- Every route file needs [`js/api-core.js`](../js/api-core.js), which holds `API_BASE_URL`, `apiRequest`,
  `apiRequestWithAuth` and `apiLogin`.
- Functions that need a signed-in user use `apiRequestWithAuth`: it sends the Bearer token, refreshes the
  pair once on a 401 and retries once.
- Login is the exception: a page calls `apiLogin(role, credentials)` and then
  `tokenStore.save(response, role, rememberMe)`.
- Every failure is thrown as `{ status, errorCode, description }`. Show `error.description` to the user.
- A new endpoint is added to the matching `x-api.js` file, never to a page script.

Load order at the end of `<body>`:

```html
<script src="./js/token-store.js"></script>
<script src="./js/api-core.js"></script>
<script src="./js/admin-api.js"></script>
<script src="./js/page-script.js"></script>
```
