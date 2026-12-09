# Front-end — Index

Rules: [`context/rules.md`](context/rules.md) — read it before creating any page; it requires asking which role the page accepts.

Coding standards: [`context/coding-standards.md`](context/coding-standards.md) — read it before adding or editing any page, style or script.

## Key files

- [`css/variables.css`](css/variables.css) — every color token; light values in `:root`, dark values in `.dark`.
- [`css/global.css`](css/global.css) — shared layout and components; uses tokens only.
- [`js/theme.js`](js/theme.js) — light/dark mode controller, included in the `<head>` of every page.
- [`js/token-store.js`](js/token-store.js) — access/refresh token storage and the session role.
- [`js/api-core.js`](js/api-core.js) — `API_BASE_URL`, request helpers, auto-refresh, `apiLogin`.
- [`js/role-guard.js`](js/role-guard.js) — protects a page declared with `<body data-role="...">`.
- [`js/auth-api.js`](js/auth-api.js) — `/api/auth` password reset.
- [`js/student-api.js`](js/student-api.js) — `/api/student` registration, login, profile.
- [`js/doctor-api.js`](js/doctor-api.js) — `/api/doctor` login and profile.
- [`js/admin-api.js`](js/admin-api.js) — `/api/admin` login, profile, doctor management.
- [`js/departments-api.js`](js/departments-api.js) — `/api/departements` department list.
- Pages: [`index.html`](index.html) (login), [`register.html`](register.html), [`forgot-password.html`](forgot-password.html), [`forbidden.html`](forbidden.html) (403 page).
