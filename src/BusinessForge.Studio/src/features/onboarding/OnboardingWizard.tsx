import { useRef, useState } from 'react';
import { ApiError, commitProjectRevision, createProject, enqueueGeneration } from '../../shared/api/session-api';
import type { Project } from '../../shared/api/session-api';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { buildInitialManifestFromWizard, submitOnboardingWizard, validateWizardStep } from './onboarding-wizard';
import type { OnboardingMode, OnboardingWizardDraft, ProjectSourceKind, WizardSubmissionState } from './onboarding-wizard';

async function sha256Hex(text: string): Promise<string> {
  const buf = await crypto.subtle.digest('SHA-256', new TextEncoder().encode(text));
  return Array.from(new Uint8Array(buf)).map((b) => b.toString(16).padStart(2, '0')).join('');
}

export interface OnboardingWizardProps {
  token: string;
  mode?: 'create' | 'edit';
  initialProject?: Project;
  onCreated: (signal: AbortSignal) => Promise<void>;
  onOpenStudio?: (project: Project) => void;
  onSignOut: () => void;
}

const STEPS = ['Nguồn Project', 'Domain & Entity', 'Features & Quyền', 'Kiến trúc', 'Xem lại & Tạo'] as const;

const STAGE_GUIDANCE: readonly (readonly string[])[] = [
  ['Chọn nguồn khởi tạo phù hợp với project mới hoặc repository sẵn có.', 'Slug chỉ dùng chữ thường, số và dấu gạch ngang (ví dụ: crm, orders-app).', 'Tên ứng dụng hiển thị trong Studio catalog và dashboard.'],
  ['Khai báo Entity nghiệp vụ trung tâm đầu tiên (ví dụ: Lead, Order, Employee).', 'Có thể bổ sung thêm Entity và quan hệ khóa ngoại trong Entity Designer sau.'],
  ['Chỉ bật các thao tác được cấp quyền rõ ràng (List Query, Create Command).', 'ModelGen không tự suy diễn CRUD nếu chưa được khai báo.'],
  ['Quick Start dùng kiến trúc chuẩn modular-monolith-clean-ddd-vslice@1.0.0.', 'Chuyển sang Advanced Mode nếu cần tùy biến Architecture Profile.'],
  ['Kiểm tra lại Slug, Entity và số Feature trước khi khởi tạo.', 'Sau khi tạo, mở Business Workbench để khai báo Rule, Flow và sinh app.'],
];

export function OnboardingWizard({
  token,
  mode = 'create',
  initialProject,
  onCreated,
  onOpenStudio,
  onSignOut,
}: OnboardingWizardProps) {
  const isEdit = mode === 'edit' && Boolean(initialProject);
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
    enableCreate: false,
  }));
  const [coachingOpen, setCoachingOpen] = useState(true);
  const [errors, setErrors] = useState<Record<string, string>>({});
  const [busy, setBusy] = useState(false);
  const [submitError, setSubmitError] = useState('');
  const submissionRef = useRef<WizardSubmissionState>({ projectCreated: false });

  async function finishWizard() {
    if (isEdit && initialProject) {
      onOpenStudio?.({
        ...initialProject,
        name: draft.name.trim() || initialProject.name,
        description: draft.description,
      });
      return;
    }
    if (busy) return;
    const check = validateWizardStep(draft);
    if (!check.valid) {
      setErrors(check.errors);
      setDraft((p) => ({ ...p, currentStep: 1 }));
      return;
    }
    const ctrl = new AbortController();
    setBusy(true);
    setSubmitError('');
    try {
      submissionRef.current = await submitOnboardingWizard(draft, submissionRef.current, {
        createProject: (input) => createProject(token, input, ctrl.signal),
        commitRevision: (projectId, baseRev, snapshot, digest) =>
          commitProjectRevision(token, projectId, baseRev, snapshot, digest, ctrl.signal),
        enqueueGeneration: (projectId, version, sha, idempotencyKey) =>
          enqueueGeneration(token, projectId, version, sha, idempotencyKey, ctrl.signal),
        sha256: sha256Hex,
        newIdempotencyKey: () => crypto.randomUUID(),
      });
      if (!ctrl.signal.aborted) {
        submissionRef.current = { projectCreated: false };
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
  const stepIndex = draft.currentStep - 1;
  const heading = isEdit
    ? `Chỉnh sửa Project: ${initialProject?.name || initialProject?.id}`
    : 'Wizard khởi tạo ứng dụng (Quick Start / Advanced)';

  return (
    <Panel heading={heading}>
      <div className="bf-process-panel">
        <div className="bf-process-header">
          <small>Bước {draft.currentStep}/{STEPS.length}: {STEPS[stepIndex]}</small>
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

        <div className="bf-process-bar">
          <button
            type="button"
            className="bf-process-toggle"
            aria-expanded={coachingOpen}
            aria-label={coachingOpen ? 'Thu gọn chi tiết bước' : 'Mở rộng chi tiết bước'}
            onClick={() => setCoachingOpen((v) => !v)}
          >
            {coachingOpen ? '▾' : '▸'}
          </button>
          <div className="bf-process-track" role="tablist" aria-label="Quy trình khởi tạo project">
            {STEPS.map((label, idx) => {
              const stageNum = idx + 1;
              const stateClass =
                stageNum < draft.currentStep ? 'is-completed' : stageNum === draft.currentStep ? 'is-active' : 'is-upcoming';
              return (
                <button
                  key={label}
                  type="button"
                  role="tab"
                  aria-selected={stageNum === draft.currentStep}
                  className={`bf-process-stage ${stateClass}`}
                  onClick={() => setDraft((p) => ({ ...p, currentStep: stageNum }))}
                >
                  {stageNum < draft.currentStep ? `✓ ${label}` : label}
                </button>
              );
            })}
          </div>
          {draft.currentStep < STEPS.length ? (
            <Button
              label="Tiếp tục"
              onActivate={() => setDraft((p) => ({ ...p, currentStep: Math.min(STEPS.length, p.currentStep + 1) }))}
            />
          ) : (
            <Button
              label={isEdit ? 'Lưu & Mở Studio' : 'Khởi tạo Project'}
              busy={busy}
              onActivate={() => void finishWizard()}
            />
          )}
        </div>

        {coachingOpen && (
          <div className="bf-process-coaching">
            <div>
              <h3 className="bf-process-section-title">Thông tin bước hiện tại</h3>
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
                    readOnly={isEdit}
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
                <div style={{ display: 'flex', gap: '16px', flexWrap: 'wrap' }}>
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
                <div style={{ display: 'grid', gap: '8px' }}>
                  <p style={{ margin: 0 }}>
                    Project: <strong>{draft.slug || '(chưa nhập)'}</strong> · Entity:{' '}
                    <strong>{preview.entities[0]?.name}</strong> · Features: {preview.features.length}
                  </p>
                  {!isEdit && (
                    <label className="check-label">
                      <input
                        type="checkbox"
                        checked={draft.enqueueOnCreate === true}
                        onChange={(e) => setDraft({ ...draft, enqueueOnCreate: e.target.checked })}
                      />
                      Lưu revision &amp; Tạo generation job ngay
                    </label>
                  )}
                </div>
              )}
            </div>

            <div className="bf-process-guidance">
              <h3 className="bf-process-section-title">Hướng dẫn thực hiện</h3>
              <ul>
                {STAGE_GUIDANCE[stepIndex]?.map((tip) => (
                  <li key={tip}>{tip}</li>
                ))}
              </ul>
            </div>
          </div>
        )}

        <div style={{ display: 'flex', gap: '8px', justifyContent: 'space-between', alignItems: 'center' }}>
          <Button
            label="Quay lại"
            variant="secondary"
            disabled={draft.currentStep <= 1 || busy}
            onActivate={() => setDraft((p) => ({ ...p, currentStep: Math.max(1, p.currentStep - 1) }))}
          />
          <StatusMessage kind="error" message={submitError} />
        </div>
      </div>
    </Panel>
  );
}
