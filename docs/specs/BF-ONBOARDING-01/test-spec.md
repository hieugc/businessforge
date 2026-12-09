# Independent Test Specification — BF-ONBOARDING-01

| Test ID | Layer | Given | When | Expected Result | Command |
|---|---|---|---|---|---|
| ONB-T01 | Unit | Invalid slug `'CRM!'` | `validateWizardStep` | Rejects with field error `'slug'` | `node --test tests/projects/onboarding-wizard.test.mjs` |
| ONB-T02 | Unit | `Quick Start` draft without JSON | `buildInitialManifestFromWizard` | Emits valid schema with explicit `features` and `roles` | `node --test tests/projects/onboarding-wizard.test.mjs` |
| ONB-T03 | E2E | Authenticated Editor | Completes 5 steps & clicks Generate | Project + Revision + Job created cleanly | Playwright `tests/E2E/onboarding-wizard.cjs` |
