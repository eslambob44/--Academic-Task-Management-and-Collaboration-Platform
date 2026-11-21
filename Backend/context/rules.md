# Backend Rules — Approval Gate (MANDATORY)

Applies to every agent and every model working anywhere under `Backend/`
(`api-layer`, `Business-Layer`, `DataAccess-Layer`, `Test-Layer`).
These rules override the default mode behaviour: **they apply in Build mode too.**

## 1. No execution without an approved plan
Before creating, editing, deleting, moving or renaming any file, and before running
any command that changes state, you MUST:

1. Write a plan in the chat.
2. List every file you will ADD and every file you will EDIT (full paths).
3. Describe what changes in each file and why.
4. Wait for the user's explicit approval.

Approval words are only: "approved", "go ahead", "yes do it", or equivalent explicit
confirmation. Silence, a related question, or a new topic is NOT approval.

## 2. Required plan format
- Goal: one or two lines.
- Files to add: path + purpose.
- Files to edit: path + exact change summary.
- Files to delete/move: path + reason.
- Commands to run: full command + why.
- Risks/impact: layers affected, DB migrations, breaking API changes.

Keep it short. Do not dump full file contents unless asked.

## 3. No assumptions, suggestions or ideas — ask first
Do not fill gaps with your own judgement. If any of the following is unclear, STOP and ask:

- Ambiguous requirement, naming, folder placement, or which layer a change belongs in.
- Missing detail: field types, validation rules, API shape, error handling, status codes.
- Anything you would have to "assume" to proceed.
- Any design decision that has more than one reasonable option.

Do not propose unsolicited improvements, refactors, extra features, "better
approaches", alternative libraries, or future work. Do not add anything the user
did not ask for. Answer the question asked, then stop.

When something is genuinely unknown, ask a short, specific question and offer the
concrete options you see — the user decides. Never pick for them.

## 4. Scope lock
Execute only what was approved.
If you discover that extra files, refactors, package installs, or a different approach
are needed, STOP, report it, and ask for approval again. Never widen scope silently.
Not sure what was approved? Ask — do not guess.

## 5. Never run these without explicit approval
- `dotnet build`, `dotnet run`, `dotnet test`, `dotnet ef ...`
- `git commit`, `git push`, `git reset`, `git checkout`, branch changes
- package add/remove (`dotnet add package`, NuGet edits)
- anything writing to a database, or deleting files

Read-only investigation is always allowed and needs no approval:
reading files, listing directories, grep/search, `git status`, `git diff`, `git log`.

## 6. Layer discipline
- `api-layer` — controllers/DI only. No business logic, no EF queries.
- `Business-Layer` — use cases/rules. No EF or HTTP concerns.
- `DataAccess-Layer` — entities, DbContext, repositories.
- `Test-Layer` — tests. Never referenced by production projects.
Respect existing naming, style and project references. No new projects or packages
without approval.

## 7. Response when done
After approved work: list files actually changed, what each change does, and anything
left undone or unverified. State clearly if nothing was built or tested (because of rule 5).
