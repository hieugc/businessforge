import {useEffect, useMemo, useRef, useState} from 'react';
import type {ContractDiagnostic} from '../../shared/contracts/generated-frontend';
import type {RevisionValidationResult} from '../../shared/contracts/studio-authoring';
import {commitProjectRevision, type ProjectManifest, type Session} from '../../shared/session-api';
import {StatusMessage} from '../../shared/ui/StatusMessage';
import type {ManifestDraft} from '../entity-designer/model-draft';
import {
  buildOperationPreview,
  createApiValidationDesigner,
  findDuplicateRoutes,
  validateSamplePayload,
  type FeatureSpecLike,
} from './api-validation-designer';

export interface ApiValidationDesignerProps {
  readonly session: Session;
  readonly manifest: ProjectManifest;
  readonly draftModel: ManifestDraft | null;
  readonly canEdit: boolean;
  readonly onCommit?: () => Promise<void>;
}

type PreviewTab = 'request' | 'response' | 'errors';

export function ApiValidationDesigner({
  session,
  manifest,
  draftModel,
  canEdit,
  onCommit,
}: ApiValidationDesignerProps) {
  const features = useMemo(
    () => (Array.isArray(draftModel?.features) ? draftModel.features : []) as Array<{id?: string; name?: string}>,
    [draftModel],
  );
  const [selectedFeatureId, setSelectedFeatureId] = useState<string>(() => features[0]?.id ?? features[0]?.name ?? '');
  const [previewTab, setPreviewTab] = useState<PreviewTab>('request');
  const [sampleJson, setSampleJson] = useState<string>('{}');
  const [busy, setBusy] = useState(false);
  const [validationResult, setValidationResult] = useState<RevisionValidationResult | null>(null);
  const routeInputRef = useRef<HTMLInputElement | null>(null);

  const activeFeatureId =
    features.find((f) => f.id === selectedFeatureId || f.name === selectedFeatureId)?.id ??
    features[0]?.id ??
    features[0]?.name ??
    '';

  const previewResult = useMemo(
    () => (draftModel && activeFeatureId ? buildOperationPreview(draftModel, activeFeatureId) : null),
    [draftModel, activeFeatureId],
  );

  const sampleIssues = useMemo(() => {
    if (!draftModel || !activeFeatureId) return [];
    try {
      const parsedSample = JSON.parse(sampleJson) as Record<string, unknown>;
      return validateSamplePayload(draftModel, activeFeatureId, parsedSample);
    } catch {
      return [{parameterPath: 'sample', errorCode: 'INVALID_SAMPLE_JSON', message: 'Sample JSON is invalid.'}];
    }
  }, [draftModel, activeFeatureId, sampleJson]);

  const designer = useMemo(() => createApiValidationDesigner({saveRevision: commitProjectRevision}), []);

  const allDiagnostics = useMemo(() => {
    const combined: ContractDiagnostic[] = [
      ...(previewResult && !previewResult.ok ? previewResult.diagnostics : []),
      ...(draftModel && Array.isArray(draftModel.features)
        ? findDuplicateRoutes(draftModel.features as FeatureSpecLike[])
        : []),
      ...(validationResult?.diagnostics ?? []),
    ];
    const seen = new Set<string>();
    return combined.filter((diag) => {
      const key = `${diag.code}:${diag.path}`;
      if (seen.has(key)) return false;
      seen.add(key);
      return true;
    });
  }, [previewResult, draftModel, validationResult]);

  const duplicateRouteDiag = allDiagnostics.find((d) => d.code === 'DUPLICATE_HTTP_ROUTE');

  useEffect(() => {
    if (duplicateRouteDiag) {
      routeInputRef.current?.focus();
    }
  }, [duplicateRouteDiag]);

  async function handleValidateAndSave(commitAfter: boolean) {
    if (!draftModel) return;
    setBusy(true);
    const controller = new AbortController();
    try {
      const canonicalSnapshot = JSON.stringify(draftModel, null, 2);
      const result = await designer.validateDraft(
        session,
        {
          projectId: manifest.projectId,
          baseRevisionId: manifest.revisionId,
          canonicalSnapshot,
          digest: manifest.digest,
        },
        controller.signal,
      );
      setValidationResult(result);
      if (
        result.diagnostics.some((d) => d.code === 'DUPLICATE_HTTP_ROUTE') ||
        allDiagnostics.some((d) => d.code === 'DUPLICATE_HTTP_ROUTE')
      ) {
        routeInputRef.current?.focus();
      }
      if (commitAfter && result.status === 'accepted' && allDiagnostics.length === 0 && onCommit && canEdit) {
        await onCommit();
      }
    } finally {
      setBusy(false);
    }
  }

  const previewValue = previewResult?.ok ? previewResult.value : null;

  return (
    <section className="panel designer-panel" aria-label="API & validation designer">
      <div className="workbench-heading">
        <div>
          <h2>API & validation designer</h2>
          <p className="muted">Derived from canonical features, input/output contracts, and validation rules.</p>
        </div>
        <div className="button-row">
          <button type="button" onClick={() => void handleValidateAndSave(false)} disabled={busy || !draftModel}>
            {busy ? 'Validating…' : 'Validate contract'}
          </button>
          {canEdit && (
            <button
              type="button"
              onClick={() => void handleValidateAndSave(true)}
              disabled={busy || !draftModel || allDiagnostics.length > 0 || validationResult?.status === 'rejected'}
            >
              Validate & save
            </button>
          )}
        </div>
      </div>

      {duplicateRouteDiag && <StatusMessage kind="error" message={duplicateRouteDiag.message} />}

      {!draftModel || features.length === 0 ? (
        <p className="muted">No features declared in this Business Definition yet.</p>
      ) : (
        <div className="designer-grid">
          <div className="field-list">
            <label>
              Feature operation
              <select value={activeFeatureId} onChange={(e) => setSelectedFeatureId(e.target.value)}>
                {features.map((f, idx) => {
                  const id = f.id ?? f.name ?? `feature-${idx}`;
                  return (
                    <option key={id} value={id}>
                      {f.name ?? id}
                    </option>
                  );
                })}
              </select>
            </label>
            <label>
              HTTP Method
              <input type="text" readOnly value={previewValue?.method ?? ''} />
            </label>
            <label>
              Route Path
              <input ref={routeInputRef} type="text" readOnly value={previewValue?.path ?? ''} />
            </label>
            <label>
              Sample Payload JSON
              <textarea
                className="json-editor"
                spellCheck={false}
                value={sampleJson}
                onChange={(e) => setSampleJson(e.target.value)}
              />
            </label>
          </div>

          <div className="designer-pane">
            <div className="tabs" role="tablist" aria-label="API preview">
              <button type="button" className={previewTab === 'request' ? 'tab active' : 'tab'} onClick={() => setPreviewTab('request')}>
                Request
              </button>
              <button type="button" className={previewTab === 'response' ? 'tab active' : 'tab'} onClick={() => setPreviewTab('response')}>
                Response
              </button>
              <button type="button" className={previewTab === 'errors' ? 'tab active' : 'tab'} onClick={() => setPreviewTab('errors')}>
                Errors ({allDiagnostics.length + sampleIssues.length})
              </button>
            </div>
            <pre className="code-preview">
              {JSON.stringify(
                previewTab === 'request'
                  ? previewValue?.parameters ?? []
                  : previewTab === 'response'
                    ? previewValue?.responses ?? []
                    : {
                        diagnostics: allDiagnostics,
                        validationRuleIds: previewValue?.validationRuleIds ?? [],
                        sampleIssues,
                      },
                null,
                2,
              )}
            </pre>
            {previewTab === 'errors' && (sampleIssues.length > 0 || (previewValue?.validationRuleIds.length ?? 0) > 0) && (
              <ul className="field-list" aria-label="Validation rule issues">
                {sampleIssues.map((issue, idx) => (
                  <li key={`${issue.parameterPath}-${issue.errorCode}-${idx}`} className="relationship-row">
                    <strong>
                      {issue.ruleId ? `${issue.ruleId} · ` : ''}
                      {issue.errorCode}
                    </strong>
                    <span>
                      {issue.parameterPath}: {issue.message}
                    </span>
                  </li>
                ))}
              </ul>
            )}
            {validationResult && (
              <StatusMessage
                kind={validationResult.status === 'accepted' ? 'success' : 'error'}
                message={`Validation status: ${validationResult.status}`}
              />
            )}
          </div>
        </div>
      )}
    </section>
  );
}
