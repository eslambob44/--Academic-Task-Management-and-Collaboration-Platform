# explain-to-frontend Skill

**Purpose:**
Provides an explicit workflow for keeping frontend developers informed about backend-only features and APIs.

---

**How it works:**
- When you say "explain to front-end", the agent will update the root-level `backend-job` file.
- For every backend feature (endpoint, API, flow) that is not yet implemented in the frontend, the agent will:
    1. Add or update a section documenting:
        - The API endpoint (HTTP method and path)
        - Request body schema/example
        - Response body schema/example
        - A brief explanation of feature/purpose and notes for frontend integration
    2. Ensure the documentation is clear and actionable for frontend developers.

**Format:**
- The `backend-job` file will be structured in plain text or Markdown, with each API/feature clearly separated.

---

**Trigger:**
- When you instruct the agent with "explain to front-end" (or related language), this workflow is invoked and the `backend-job` file is updated with new or changed backend features.

**Location:**
- This skill applies for the root-level files in the repository, specifically updating `backend-job` in the project root.

---

**Note:**
- No runtime or code changes are made—this process is informative/documentational only.
- It is the single source of truth for unfinished backend features needing frontend attention.