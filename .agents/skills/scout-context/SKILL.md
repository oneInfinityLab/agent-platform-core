---
name: scout-context
description: Read-only codebase reconnaissance to extract minimal symbol definitions and dependency edges before writing code.
---

# Scout Context Workflow

When exploring unfamiliar parts of the repository:
1. **Locate entry points** using file-name search (`glob`) or symbol search (`grep`)—never dump entire directories.
2. **Extract contracts only:** Read exported types, interfaces, schema definitions, and function signatures first. Skip implementation bodies unless tracing a specific bug.
3. **Summarize the blast radius:** Output a concise list of:
   - Target files to modify (max 3–5 per iteration)
   - Upstream callers that depend on changed signatures
   - Existing test files covering those modules
4. **Stop and confirm** the plan before writing implementation code.
