# Backend Coding Standards

Applies to every project under `Backend/`
(`api-layer`, `Business-Layer`, `DataAccess-Layer`, `Test-Layer`).
The approval gate in [rules.md](rules.md) applies to this file too.

## 1. Class name prefix: `cls`

Every class name starts with the lowercase prefix `cls` followed by a PascalCase name.

```csharp
public class clsStudentService { }
public sealed class clsEnrollmentRepository { }
public abstract class clsBaseValidator { }
public static class clsDateHelper { }
public class clsDuplicateEnrollmentException : Exception { }
```

**Exceptions — no `cls` prefix:**
- **DTOs** — plain PascalCase.
- **Entities** — plain PascalCase.
- **Controllers** — plain PascalCase.

**Not covered by this rule (unchanged):**
- **Interfaces** — keep the `I` prefix (`IStudentRepository`).
- **Enums** — plain PascalCase, no prefix.

## 2. Layer Communication & Dependency Rule

The `api-layer` is strictly prohibited from interacting directly with the `DataAccess-Layer` (e.g., injecting repositories or DbContext into controllers). 

All queries, commands, and data operations must be encapsulated within and accessed through the `Business-Layer` services/use-cases. Controllers in `api-layer` should only depend on Business-Layer interfaces.

## 3. More standards

Additional backend coding standards are added here as numbered sections.

## 4. Deleted-doctor authorization

Every endpoint that requires the `Doctor` role must also require `isDeleted = false`.
Access tokens must include an `isDeleted` claim on login and refresh. If the claim
is missing or `true`, authorization must fail and the client must log in again.
