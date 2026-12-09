# Interface Contract — BF-ONBOARDING-01

```ts
export type OnboardingMode = 'quick-start' | 'advanced';
export type ProjectSourceKind = 'blank' | 'template' | 'import' | 'existing-repo';

export interface OnboardingWizardDraft {
  mode: OnboardingMode;
  sourceKind: ProjectSourceKind;
  slug: string;
  name: string;
  description: string;
  templateId?: string;
  repositoryUrl?: string;
  architectureProfile: string;
  currentStep: number;
}

export function validateWizardStep(draft: OnboardingWizardDraft): { valid: boolean; errors: Record<string, string> };
export function buildInitialManifestFromWizard(draft: OnboardingWizardDraft): Record<string, unknown>;
```
