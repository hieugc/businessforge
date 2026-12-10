# Code review checklist

1. Is the business rule and acceptance ID unchanged or explicitly updated? Is the diff limited to approved and owned paths?
2. Did contracts, dependency direction, workspace scope and diagnostics stay intact? Is there any newly hand-written duplicate generated code?
3. Did the change preserve existing draft/revision semantics, accessibility and empty/error behavior where relevant?
4. Did the evidence exercise a meaningful positive and negative case at the correct boundary? Do the tested SHA, ZIP and reported output match?
5. Report findings by severity with file/line; then tested and NotRun. Do not equate clean checks with approval, deployment, or push.
