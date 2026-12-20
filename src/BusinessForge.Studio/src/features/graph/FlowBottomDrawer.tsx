import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import type { FlowSimulationResponse } from './flow-api';

export interface FlowBottomDrawerProps {
  idBase: string;
  isVi: boolean;
  bottomTab: 'validate' | 'trace';
  sampleFlag: 'true' | 'false';
  canRun: boolean;
  validationResult: { valid: boolean; diagnostics: Array<{ nodeId?: string; message: string }> } | null;
  trace?: FlowSimulationResponse;
  onTabChange: (tab: 'validate' | 'trace') => void;
  onSampleFlagChange: (value: 'true' | 'false') => void;
  onRun: (action: 'validate' | 'simulate') => void;
}

export function FlowBottomDrawer({
  idBase,
  isVi,
  bottomTab,
  sampleFlag,
  canRun,
  validationResult,
  trace,
  onTabChange,
  onSampleFlagChange,
  onRun,
}: FlowBottomDrawerProps) {
  return (
    <section
      className="bf-flow-bottom-drawer"
      aria-live="polite"
      aria-label={isVi ? 'Kiểm tra và mô phỏng Flow' : 'Flow validation and simulation'}
    >
      <div className="bf-flow-bottom-drawer__head">
        <Tabs
          idBase={`${idBase}-bottom`}
          label={isVi ? 'Kiểm tra & Mô phỏng' : 'Validate & Simulate'}
          activeId={bottomTab}
          items={[
            {
              id: 'validate',
              label: `Validate${validationResult && !validationResult.valid ? ` (${validationResult.diagnostics.length})` : ''}`,
            },
            { id: 'trace', label: 'Simulation trace' },
          ]}
          onChange={onTabChange}
        />
        <div className="bf-flow-bottom-drawer__actions">
          {bottomTab === 'trace' && (
            <label className="bf-flow-sample-label">
              <span>flag</span>
              <select
                className="bf-flow-select"
                value={sampleFlag}
                onChange={(e) => onSampleFlagChange(e.target.value as 'true' | 'false')}
              >
                <option value="true">true</option>
                <option value="false">false</option>
              </select>
            </label>
          )}
          {canRun && (
            <Button
              variant={bottomTab === 'trace' ? 'primary' : 'secondary'}
              size="sm"
              label={bottomTab === 'trace' ? '▶ Simulate' : '✓ Validate'}
              onActivate={() => onRun(bottomTab === 'trace' ? 'simulate' : 'validate')}
            />
          )}
        </div>
      </div>

      {bottomTab === 'validate' ? (
        <div className="bf-flow-bottom-drawer__body">
          {!validationResult ? (
            <span className="bf-flow-muted">
              {isVi ? 'Nhấn Validate để kiểm tra cấu trúc Flow (cần ít nhất 1 node End).' : 'Run Validate to check Flow structure.'}
            </span>
          ) : validationResult.valid ? (
            <StatusMessage kind="success" message={isVi ? 'Flow hợp lệ, sẵn sàng sinh code.' : 'Flow is valid.'} />
          ) : (
            <ul className="bf-flow-diag-list">
              {validationResult.diagnostics.map((d, i) => (
                <li key={i}>
                  <StatusMessage kind="error" message={d.message} />
                </li>
              ))}
            </ul>
          )}
        </div>
      ) : (
        <div className="bf-flow-bottom-drawer__body">
          {!trace ? (
            <span className="bf-flow-muted">
              {isVi ? 'Chọn sample input rồi nhấn Simulate để xem đường chạy.' : 'Pick sample input and run Simulate to inspect execution trace.'}
            </span>
          ) : (
            <div className="bf-flow-trace-row">
              <Badge tone={trace.errorCode ? 'danger' : 'success'}>{trace.status}</Badge>
              {trace.errorCode && <code>{trace.errorCode}</code>}
              <ol className="bf-flow-trace-pills">
                {trace.trace.map((step, index) => (
                  <li key={index} data-node-id={typeof step === 'string' ? step : undefined}>
                    {typeof step === 'string' ? <code>{step}</code> : step.message}
                  </li>
                ))}
              </ol>
            </div>
          )}
        </div>
      )}
    </section>
  );
}
