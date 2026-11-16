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

## 2. More standards

Additional backend coding standards are added here as numbered sections.
