import { useState } from 'react';
import { ApiError, createProject } from '../../shared/api/session-api';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { buildInitialManifestFromWizard, validateWizardStep } from './onboarding-wizard';
import type { OnboardingMode, OnboardingWizardDraft, ProjectSourceKind } from './onboarding-wizard';

export interface OnboardingWizardProps {
  token: string;
  onCreated: (signal: AbortSignal) => Promise<void>;
  onSignOut: () => void;
}

const STEPS = ['Nguồn Project', 'Domain & Entity', 'Features & Quyền', 'Kiến trúc', 'Xem lại & Tạo'];

export function OnboardingWizard({ token, onCreated, onSignOut }: OnboardingWizardProps) {
  const [draft, setDraft] = useState<OnboardingWizardDraft>({
    mode: 'quick-start',
    sourceKind: 'blank',
    slug: '',
    name: '',
    description: '',
    architectureProfile: 'modular-monolith-clean-ddd-vslice@1.0.0',
    currentStep: 1,
    primaryEntityName: 'Lead',
    enableList: true,
    enableCreate: false,
  });
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState('');

  async function finishWizard() {
    const check = validateWizardStep(draft);
    if (!check.valid) {
      setErrors(check.errors);
      return;
    }
    const ctrl = new AbortController();
    setBusy(true);
    setSubmitError('');
    try {
      await createProject(
        token,
        { slug: draft.slug.trim(), name: draft.name.trim(), description: draft.description },
        ctrl.signal
      );
      if (!ctrl.signal.aborted) {
        setDraft((prev) => ({ ...prev, slug: '', name: '', description: '', currentStep: 1 }));
        await onCreated(ctrl.signal);
      }
    } catch (err) {
      if (ctrl.signal.aborted) return;
      if (err instanceof ApiError && err.status === 401) onSignOut();
      else setSubmitError(err instanceof Error ? err.message : String(err));
    } finally {
      if (!ctrl.signal.aborted) setBusy(false);
    }
  }

  const preview = buildInitialManifestFromWizard(draft);

  return (
    <Panel heading="Wizard khởi tạo ứng dụng (Quick Start / Advanced)">
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '12px' }}>
        <small>Bước {draft.currentStep}/{STEPS.length}: {STEPS[draft.currentStep - 1]}</small>
        <div style={{ display: 'flex', gap: '6px' }}>
          <Button
            label="Quick Start"
            variant={draft.mode === 'quick-start' ? 'primary' : 'secondary'}
            onActivate={() => setDraft({ ...draft, mode: 'quick-start' as OnboardingMode })}
          />
          <Button
            label="Advanced Mode"
            variant={draft.mode === 'advanced' ? 'primary' : 'secondary'}
            onActivate={() => setDraft({ ...draft, mode: 'advanced' as OnboardingMode })}
          />
        </div>
      </div>

      {draft.currentStep === 1 && (
        <div style={{ display: 'grid', gap: '10px' }}>
          <label>
            Nguồn khởi tạo
            <select
              value={draft.sourceKind}
              onChange={(e) => setDraft({ ...draft, sourceKind: e.target.value as ProjectSourceKind })}
            >
              <option value="blank">Blank Project</option>
              <option value="template">Start From Template</option>
              <option value="import">Import Business Definition</option>
              <option value="existing-repo">Existing Repository</option>
            </select>
          </label>
          <FormField
            id="wiz-slug"
            label="Slug"
            required
            value={draft.slug}
            error={errors.slug}
            onValueChange={(v) => setDraft({ ...draft, slug: v })}
          />
          <FormField
            id="wiz-name"
            label="Tên ứng dụng"
            required
            value={draft.name}
            error={errors.name}
            onValueChange={(v) => setDraft({ ...draft, name: v })}
          />
        </div>
      )}

      {draft.currentStep === 2 && (
        <FormField
          id="wiz-entity"
          label="Entity nghiệp vụ đầu tiên"
          value={draft.primaryEntityName ?? ''}
          onValueChange={(v) => setDraft({ ...draft, primaryEntityName: v })}
        />
      )}

      {draft.currentStep === 3 && (
        <div style={{ display: 'flex', gap: '16px' }}>
          <label className="check-label">
            <input
              type="checkbox"
              checked={draft.enableList !== false}
              onChange={(e) => setDraft({ ...draft, enableList: e.target.checked })}
            />
            Bật List Query
          </label>
          <label className="check-label">
            <input
              type="checkbox"
              checked={draft.enableCreate === true}
              onChange={(e) => setDraft({ ...draft, enableCreate: e.target.checked })}
            />
            Bật Create Command
          </label>
        </div>
      )}

      {draft.currentStep === 4 && (
        <FormField
          id="wiz-profile"
          label="Architecture Profile"
          value={draft.architectureProfile}
          readOnly={draft.mode === 'quick-start'}
          onValueChange={(v) => setDraft({ ...draft, architectureProfile: v })}
        />
      )}

      {draft.currentStep === 5 && (
        <div>
          <p>Project: <strong>{draft.slug || '(chưa nhập)'}</strong> · Entity: <strong>{preview.entities[0]?.name}</strong> · Features: {preview.features.length}</p>
        </div>
      )}

      <div style={{ display: 'flex', gap: '8px', marginTop: '12px' }}>
        <Button
          label="Quay lại"
          variant="secondary"
          disabled={draft.currentStep <= 1 || busy}
          onActivate={() => setDraft((p) => ({ ...p, currentStep: Math.max(1, p.currentStep - 1) }))}
        />
        {draft.currentStep < STEPS.length ? (
          <Button
            label="Tiếp tục"
            onActivate={() => setDraft((p) => ({ ...p, currentStep: Math.min(STEPS.length, p.currentStep + 1) }))}
          />
        ) : (
          <Button label="Khởi tạo Project" busy={busy} onActivate={() => void finishWizard()} />
        )}
      </div>
      <StatusMessage kind="error" message={submitError} />
    </Panel>
  );
}
