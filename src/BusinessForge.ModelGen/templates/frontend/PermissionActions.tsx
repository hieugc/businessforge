import {useRef, useState} from 'react';
import type {
  PermissionActions,
  TransitionCapability,
  WorkflowRecordRef,
  WorkflowTransitionResult,
} from '../../../BusinessForge.Studio/src/shared/contracts/generated-frontend';
import {PermissionActionError} from './permission-actions-model';

export interface WorkflowActionsProps {
  readonly record: WorkflowRecordRef;
  readonly allowed: readonly TransitionCapability[];
  readonly version: string;
  readonly actions: PermissionActions;
  readonly onTransitioned?: (result: WorkflowTransitionResult) => void;
  readonly onReloadRequired?: () => void;
  readonly onCapabilitiesRevoked?: () => void;
}

export function WorkflowActions({
  record,
  allowed,
  version,
  actions,
  onTransitioned,
  onReloadRequired,
  onCapabilitiesRevoked,
}: WorkflowActionsProps) {
  const [pendingId, setPendingId] = useState<string | null>(null);
  const [confirming, setConfirming] = useState<TransitionCapability | null>(null);
  const [error, setError] = useState<string>('');
  const [conflict, setConflict] = useState(false);
  const headingRef = useRef<HTMLHeadingElement | null>(null);

  async function runTransition(item: TransitionCapability) {
    if (pendingId) return;
    setPendingId(item.transitionId);
    setError('');
    setConflict(false);
    setConfirming(null);
    const controller = new AbortController();
    try {
      const result = await actions.invokeTransition(
        {
          record,
          transitionId: item.transitionId,
          expectedVersion: version,
          idempotencyKey: crypto.randomUUID(),
        },
        controller.signal,
      );
      onTransitioned?.(result);
      headingRef.current?.focus();
    } catch (reason) {
      if (reason instanceof PermissionActionError && reason.status === 403) {
        onCapabilitiesRevoked?.();
      }
      if (reason instanceof PermissionActionError && (reason.status === 409 || reason.status === 412)) {
        setConflict(true);
      }
      setError(reason instanceof Error ? reason.message : 'Transition failed.');
    } finally {
      setPendingId(null);
    }
  }

  return (
    <section aria-label="Workflow actions">
      <h3 ref={headingRef} tabIndex={-1}>
        Workflow actions
      </h3>
      {error && <p role="alert" className="error">{error}</p>}
      {conflict && onReloadRequired && (
        <button type="button" className="button-secondary" onClick={onReloadRequired}>
          Reload record
        </button>
      )}
      {confirming && (
        <div role="dialog" aria-label={`Confirm ${confirming.label}`}>
          <p>Confirm action: {confirming.label}?</p>
          <button type="button" onClick={() => void runTransition(confirming)} disabled={pendingId !== null}>
            Confirm
          </button>
          <button type="button" className="button-secondary" onClick={() => setConfirming(null)}>
            Cancel
          </button>
        </div>
      )}
      <div className="tabs">
        {allowed.length === 0 ? (
          <p className="muted">No transitions permitted in current state.</p>
        ) : (
          allowed.map((item) => (
            <button
              key={item.transitionId}
              type="button"
              disabled={pendingId !== null}
              onClick={() => (item.requiresConfirmation ? setConfirming(item) : void runTransition(item))}
            >
              {pendingId === item.transitionId ? 'Working…' : item.label}
            </button>
          ))
        )}
      </div>
    </section>
  );
}
