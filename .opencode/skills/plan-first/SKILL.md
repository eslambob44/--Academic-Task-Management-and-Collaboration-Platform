---
name: Plan First
description: Backend-only. Use when the user asks for a plan for a new requirement in the Backend project. Write a user story and a detailed file-by-file plan in plain English; write exact code only after the user asks for code.
---

# Plan First

**Scope: Backend project only** (`Backend/api-layer`, `Backend/Business-Layer`, `Backend/DataAccess-Layer`, `Backend/Test-Layer`). Do not apply this skill to non-Backend work.

## When to use

Use this skill whenever the user asks for a plan, design, or approach for a new requirement — for example: "plan this", "what files will you edit", or "how would you implement X".

## Mode 1 — Plan (default)

When the user asks for a plan, respond with:

1. **User story** — one paragraph in the form: "As a <role>, I want <goal> so that <benefit>."
2. **Detailed plan** — numbered steps describing the approach.
3. **Files to edit** — for each file:
   - Full path.
   - What changes in plain English.
   - Why the change is needed.
4. **Risks / open questions** — only if something is unclear or risky.

Rules for plan mode:

- Do not write code.
- Do not edit files.
- Keep it concise but specific.
- If the requirement is ambiguous, ask a short clarifying question before planning.

## Mode 2 — Code

When the user replies with "what code", "code", "write the code", or similar, switch to code mode.

For each file:

- State the full path.
- Say whether the code is added or replaces existing code.
- Provide the exact code in a fenced code block.
- If editing, show the exact old snippet to find and the exact new snippet.
- Do not summarize or paraphrase the code.

## Example

User: "Plan adding doctor soft-delete protection."

Response:

- **User story:** As a doctor, I want my account to stay active so that I can keep using the system.
- **Plan:**
  1. Add an `isDeleted` check to the doctor login path.
  2. Add the same check to the `[Authorize]` policy.
  3. Update the token service to include the claim.
- **Files to edit:**
  - `Backend/Business-Layer/Services/clsDoctor.cs` — reject login when `IsDeleted` is true.
  - `Backend/api-layer/Controllers/DoctorController.cs` — require `isDeleted = false` on protected endpoints.

Then user: "what code"

Response:

- `Backend/Business-Layer/Services/clsDoctor.cs` — add this check after the password validation:

```csharp
if (doctor.IsDeleted)
{
    return IdentityResult.Failed(new IdentityError { Description = "Account is deleted." });
}
```