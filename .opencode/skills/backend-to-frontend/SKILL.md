---
name: Backend to Frontend
description: Backend-only, read-only for code. Triggered when the user says "report to the front-end" (or asks for a frontend handover). Reports what changed in the Backend API — endpoints added/edited/deleted, request and response bodies, valid and invalid input, the exact errors returned for invalid input, and a brief explanation — by appending it to backend-job.md in the repository root.
---

# Backend to Frontend

**Scope: Backend project only** (`Backend/api-layer`, `Backend/Business-Layer`, `Backend/DataAccess-Layer`, `Backend/Test-Layer`).

This skill does not change code, does not build, does not run tests, and does not touch the database.
Its only write target is **`backend-job.md`** in the repository root. Nothing else may be modified.

## Trigger

Use it when the user says **"report to the front-end"**, or equivalent handover requests: "give the frontend the API changes", "what do the frontend devs need", "update backend-job.md".

## Step 1 — Read the current handover document

Read `backend-job.md` fully before writing. It is a running document:

- Section order and heading style are `## <Feature area>` then `### <Sub-feature>`.
- Per endpoint it uses `**API Endpoint:**` with the verb and route, optional `**Query Parameters (optional):**`, `**Request Body:**` with a JSON example, `**Response Body Example (200 OK):` with JSON, error bullets listing status + `errorCode`, and a closing `**Frontend integration notes:**` / `**Explanation:**`.
- It ends with an italic `(Last updated: YYYY-MM-DD)` line.
- JSON shape in the document uses camelCase; keep it camelCase even if the C# model uses PascalCase.

Match that style exactly. Do not restyle, reorder or rewrite existing sections.

## Step 2 — Establish what changed

Read-only investigation:

- `git status` and `git diff --stat` for uncommitted work; if the user names a branch, commit or range, diff from that base (`git diff <base>...HEAD`).
- If there is no diff and no range given, ask which feature or commit to cover. Never guess.
- Endpoint surface comes from `Backend/api-layer/Controllers/*`; then follow controller → interface → service for validation and error codes.

## Step 3 — Derive the facts from code

For each touched action read and record:

| Fact | Source |
|---|---|
| Verb + route | `[HttpGet]` etc. + class `[Route]` |
| Auth | `[Authorize(Roles/Policy)]`, `[AllowAnonymous]`, or none |
| Rate limit | `[EnableRateLimiting("...")]` |
| Request body / query | the bound model class and its DataAnnotations |
| Response body | the DTO actually returned, plus `[ProducesResponseType]` |
| Real status codes | the `return Ok/BadRequest/NotFound/...` statements — they win over the attributes |
| Valid input | DataAnnotations **and** every guard in the Business-Layer method (blank, regex, range, uniqueness, existence), in the order they run |
| Invalid input + error | each guard's exact `ErrorCode` and `Description`, with its HTTP status |

Report error codes and messages verbatim. Mark optional/nullable fields as optional. Describe a shared response shape once and reference it afterwards.

## Step 4 — Append to `backend-job.md`

### Appending rules

1. **Never delete, reorder or rewrite existing sections.** Only append, or update the section that documents the same endpoint.
2. **Deduplicate by endpoint.** If `backend-job.md` already documents `POST /api/student/register`, update that existing block in place with the new behavior instead of adding a duplicate. Keep the section where it is.
3. New feature areas go at the end of the document, above the `(Last updated: ...)` line.
4. Group the new content into one `## <Feature area>` section containing a `### <Sub-feature>` per endpoint, in this order: **Added**, then **Edited**, then **Removed** endpoints.
5. **Removed endpoints** get their own `### Removed endpoints` block: route, the verb, one line saying the frontend must stop calling it, and what replaces it if anything. Do not delete the old section silently.
6. Required info for every endpoint block, in the document's own style:
   - `**API Endpoint:**` verb + route, auth requirement, rate limit if any.
   - `**Request Body:**` JSON example or "None"; query parameters listed separately.
   - `**Response Body Example (200 OK):**` JSON in camelCase, with the actual success status code if it is not 200.
   - **Valid input** — the rules a client must satisfy, as bullets.
   - **Invalid input** — each case with status, `errorCode` and message.
   - `**Explanation:**` / `**Frontend integration notes:**` — two or three plain-English lines: what it does and what the client must do.
7. Update the final line to `(Last updated: <today's date, YYYY-MM-DD>)`.
8. Write dates, IDs and JSON values as realistic examples consistent with the document's existing samples.

## Step 5 — Reply in chat

Keep it to a short summary, not a second copy of the report:

- one line saying the report was appended to `backend-job.md`;
- the list of sections added or updated (headings only);
- **breaking changes** for the client (new required fields, changed response shapes, tightened auth, removed routes) — these come first and explicitly;
- anything unverified (no diff available, unreadable file, tests not run).

## Hard rules

- No invented endpoints, fields, status codes or error codes — every line must trace to a file you read.
- No frontend code, no TypeScript types, no suggestions or refactors unless the user asks.
- No source-code edits, no `dotnet build/test/ef`, no git write commands.
- If the API surface did not change, say exactly that in one line, write nothing to `backend-job.md`, and stop.
