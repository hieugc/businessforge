import { useRef, useState } from 'react';
import { ApiError, commitProjectRevision, createProject, enqueueGeneration } from '../../shared/api/session-api';
import type { Project } from '../../shared/api/session-api';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { submitOnboardingWizard, suggestSlugFromName, validateWizardStep } from './onboarding-wizard';
import type { OnboardingWizardDraft, WizardSubmissionState } from './onboarding-wizard';
import type { WizardCreatedResult } from './OnboardingModal';

async function persistProjectProfile(token: string, projectId: string, architectureProfileId: string): Promise<void> {
  const response = await fetch(`/api/projects/${encodeURIComponent(projectId)}/settings`, {
    method: 'PUT',
    headers: {
      accept: 'application/json, application/problem+json',
      authorization: `Bearer ${token}`,
      'content-type': 'application/json',
    },
    body: JSON.stringify({ architectureProfileId, architectureProfileVersion: '1.0.0' }),
    cache: 'no-store',
  });
  if (!response.ok) {
    throw new ApiError(response.status, 'session', `Settings update failed (${response.status})`);
  }
}

async function sha256Hex(text: string): Promise<string> {
  const buf = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return Array.from(new Uint8Array(buf)).map((b) => b.toString(16).padStart(2, '0')).join('');
}

export interface OnboardingWizardProps {
  token: string;
  mode?: 'create' | 'edit';
  initialProject?: Project;
  onCreated: (signal: AbortSignal, created?: WizardCreatedResult) => Promise<void>;
  onOpenStudio?: (project: Project) => void;
  onOpenTemplates?: () => void;
  onSignOut: () => void;
}

export function OnboardingWizard({
  token,
  mode = 'create',
  initialProject,
  onCreated,
  onOpenStudio,
  onSignOut,
}: OnboardingWizardProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const isEdit = mode === 'edit' && Boolean(initialProject);
  const [slugTouched, setSlugTouched] = useState(false);
  const [draft, setDraft] = useState<OnboardingWizardDraft>(() => ({
    mode: 'quick-start',
    sourceKind: isEdit ? 'existing-repo' : 'blank',
    slug: initialProject?.id ?? '',
    name: initialProject?.name ?? '',
    description: initialProject?.description ?? '',
    architectureProfile: 'modular-monolith-clean-ddd-vslice@1.0.0',
    currentStep: 1,
    primaryEntityName: 'Lead',
    enableList: true,
    enableCreate: true,
    enqueueOnCreate: true,
  }));
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const submissionRef = useRef<WizardSubmissionState>({ projectCreated: false });

  async function handleSubmit(event: React.FormEvent) {
    event.preventDefault();
    if (isEdit && initialProject) {
      setBusy(true);
      setSubmitError('');
      try {
        if (draft.architectureProfile) {
          await persistProjectProfile(token, initialProject.id, draft.architectureProfile);
        }
        onOpenStudio?.({
          ...initialProject,
          name: draft.name.trim() || initialProject.name,
          description: draft.description,
        });
      } catch (err) {
        setSubmitError(err instanceof Error ? err.message : 'Không thể lưu cấu hình project.');
      } finally {
        setBusy(false);
      }
      return;
    }

    if (busy) return;
    const check = validateWizardStep(draft);
    if (!check.valid) {
      setErrors(check.errors);
      return;
    }
    setErrors({});
    const ctrl = new AbortController();
    setBusy(true);
    setSubmitError('');
    try {
      const result = await submitOnboardingWizard(draft, submissionRef.current, {
        createProject: (input) => createProject(token, input, ctrl.signal),
        saveSettings: (projectId, settings) => persistProjectProfile(token, projectId, settings.architectureProfileId),
        commitRevision: (projectId, baseRev, snapshot, digest) =>
          commitProjectRevision(token, projectId, baseRev, snapshot, digest, ctrl.signal),
        enqueueGeneration: (projectId, version, sha, idempotencyKey) =>
          enqueueGeneration(token, projectId, version, sha, idempotencyKey, ctrl.signal),
        sha256: sha256Hex,
        newIdempotencyKey: () => crypto.randomUUID(),
        onProgress: (partial) => {
          submissionRef.current = partial;
        },
      });
      if (!ctrl.signal.aborted) {
        const createdProject: Project = {
          id: draft.slug.trim(),
          name: draft.name.trim(),
          description: draft.description,
          entityCount: 1,
          file: `${draft.slug.trim()}.json`,
        };
        submissionRef.current = { projectCreated: false };
        await onCreated(ctrl.signal, { project: createdProject, enqueuedJobId: result.enqueuedJobId });
      }
    } catch (err) {
      if (ctrl.signal.aborted) return;
      if (err instanceof ApiError && err.status === 401) onSignOut();
      else setSubmitError(err instanceof Error ? err.message : String(err));
    } finally {
      if (!ctrl.signal.aborted) setBusy(false);
    }
  }

  return (
    <form className="flex flex-col gap-3 w-full" onSubmit={(e) => void handleSubmit(e)}>
      <p className="text-xs text-[var(--bf-color-text-muted)]">
        {isVi
          ? 'Khởi tạo project, lưu revision đầu tiên và mở thẳng Studio Canvas để thiết kế tiếp.'
          : 'Create the project, commit the initial revision, and open the Studio Canvas immediately.'}
      </p>
      <FormField
        id="wizard-project-name"
        label={isVi ? 'Tên project' : 'Project name'}
        required
        placeholder={isVi ? 'Ví dụ: Orders App' : 'e.g. Orders App'}
        value={draft.name}
        error={errors.name}
        onValueChange={(value) => {
          setDraft((prev) => ({
            ...prev,
            name: value,
            slug: !isEdit && !slugTouched ? suggestSlugFromName(value) : prev.slug,
          }));
        }}
      />
      <FormField
        id="wizard-project-slug"
        label={isVi ? 'Slug (mã định danh)' : 'Slug (identifier)'}
        required
        readOnly={isEdit}
        placeholder="orders-app"
        hint={isVi ? 'Chữ thường, số và dấu gạch ngang - (2–63 ký tự).' : 'Lowercase letters, digits, and hyphens (2–63 chars).'}
        value={draft.slug}
        error={errors.slug}
        onValueChange={(value) => {
          setSlugTouched(true);
          setDraft((prev) => ({ ...prev, slug: value }));
        }}
      />
      <label className="flex flex-col gap-1.5 text-sm">
        <span className="font-medium">{isVi ? 'Mô tả' : 'Description'}</span>
        <textarea
          rows={2}
          maxLength={500}
          className="w-full rounded-lg border px-3 py-2 text-sm"
          placeholder={isVi ? 'Mô tả ngắn về phạm vi nghiệp vụ...' : 'Short business scope description...'}
          value={draft.description}
          onChange={(e) => setDraft((prev) => ({ ...prev, description: e.target.value }))}
        />
      </label>

      {!isEdit && (
        <details className="rounded-lg border border-[var(--bf-color-border)] p-3 text-sm">
          <summary className="cursor-pointer font-medium">
            {isVi ? 'Tuỳ chọn khởi tạo (Entity & Kiến trúc)' : 'Initial options (Entity & Architecture)'}
          </summary>
          <div className="mt-3 flex flex-col gap-3">
            <FormField
              id="wizard-entity-name"
              label={isVi ? 'Entity khởi tạo' : 'Initial Entity'}
              value={draft.primaryEntityName ?? 'Lead'}
              error={errors.primaryEntityName}
              onValueChange={(value) => setDraft((prev) => ({ ...prev, primaryEntityName: value }))}
            />
            <FormField
              id="wizard-arch-profile"
              label="Architecture Profile"
              value={draft.architectureProfile}
              onValueChange={(value) => setDraft((prev) => ({ ...prev, architectureProfile: value }))}
            />
          </div>
        </details>
      )}

      <StatusMessage kind="error" message={submitError} />
      <div className="flex justify-end gap-2 pt-1">
        <Button
          type="submit"
          busy={busy}
          label={busy
            ? (isVi ? 'Đang khởi tạo…' : 'Creating…')
            : isEdit
              ? (isVi ? 'Lưu & Mở Studio Canvas' : 'Save & Open Canvas')
              : (isVi ? 'Tạo & Mở Studio Canvas' : 'Create & Open Canvas')}
        />
      </div>
    </form>
  );
}
