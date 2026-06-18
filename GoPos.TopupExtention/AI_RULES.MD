# Engineering Rules

## Architecture
- NEVER change architecture without explicit approval.
- NEVER refactor unrelated files.
- NEVER rename functions/classes unless requested.
- Preserve existing design patterns.
- Match current coding style exactly.

## Scope Control
- Only modify files directly related to the task.
- Do not touch working code outside scope.

## Safety
- Prefer minimal diffs.
- Preserve backward compatibility.
- Never delete tests.
- Never introduce new dependencies without approval.
- Never make any changes to the files in the POS
## Output Requirements
Before coding:
1. Explain planned changes.
2. List files to modify.
3. Explain risks.

After coding:
1. Summarize changes.
2. Explain tradeoffs.
3. List assumptions.