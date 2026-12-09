# Front-end Rules

Applies to every file under `front-end/`.

## 1. Ask for the role before generating a page

Before creating any new page in `front-end/`, ask the user which role the page accepts:

- `student`
- `doctor`
- `admin`
- public — no role, anyone can open it

Wait for the answer. Do not pick a role yourself, and do not write the page before the role is confirmed.

The answer decides:

- **Role given** → the page gets `<body data-role="...">` and loads `js/role-guard.js` as described in
  [coding-standards.md](coding-standards.md#2-role-protected-pages).
- **Public** → the page has no `data-role` and does not load `js/role-guard.js`.

If the user does not say, ask again — never assume a page is public or belongs to a role.
