# Independent review

Review is a separate role/session from implementation where required. Never invent an independent reviewer or imply that a self-review is independent.

1. Read the pinned spec, acceptance IDs, reserved files and candidate SHA/diff fingerprint. Inspect the actual diff and independent expected results before reading implementation claims.
2. Check scope, architecture, reuse, permissions and regression risks. Match each predicate to the original command/runtime evidence on the exact candidate. Reject stale evidence, mock-only proof for a real path, zero selected tests, or altered assertions.
3. Return PASS, FAIL, BLOCKED or NotRun per predicate with file/line or evidence reference. Separate local check status from independent and release acceptance.
4. For failure, return one bounded finding with observed evidence and a next check. Contract gaps go to SPEC; implementation defects go to BUILD. Do not edit source during review-only work.
