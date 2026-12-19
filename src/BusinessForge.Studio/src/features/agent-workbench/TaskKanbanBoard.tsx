import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { Panel } from '../../shared/ui/Panel';
import type { ImplementationTaskItem } from '../../shared/api/agent-platform-api';

interface TaskKanbanBoardProps {
  tasks: ImplementationTaskItem[];
  selectedId: string;
  canEdit: boolean;
  isAdmin: boolean;
  busy: boolean;
  onSelect: (id: string) => void;
  onAction: (taskId: string, action: string) => void;
}

const KANBAN_COLUMNS: readonly {
  id: string;
  title: string;
  statuses: readonly string[];
  tone: 'neutral' | 'info' | 'warning' | 'success';
}[] = [
  { id: 'queued', title: 'Queued / Planned', statuses: ['Planned', 'Pending', 'Queued'], tone: 'neutral' },
  { id: 'active', title: 'In Progress', statuses: ['Running', 'InProgress', 'Paused'], tone: 'info' },
  { id: 'review', title: 'Review & Blocked', statuses: ['Completed', 'AwaitingApproval', 'Blocked', 'Failed'], tone: 'warning' },
  { id: 'done', title: 'Accepted & Released', statuses: ['Accepted', 'Released', 'Rejected'], tone: 'success' },
];

/**
 * AW-04 Kanban Task Board grouping Implementation Tasks by lifecycle column with real transition actions.
 */
export function TaskKanbanBoard({
  tasks,
  selectedId,
  canEdit,
  isAdmin,
  busy,
  onSelect,
  onAction,
}: TaskKanbanBoardProps) {
  return (
    <Panel heading="Kanban Task Board (AW-04)">
      <div
        style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))',
          gap: 12,
        }}
        aria-label="Kanban Task Board"
      >
        {KANBAN_COLUMNS.map(col => {
          const items = tasks.filter(t => col.statuses.includes(t.status));
          return (
            <div
              key={col.id}
              style={{
                border: '1px solid var(--bf-color-border)',
                borderRadius: 10,
                padding: 10,
                background: 'var(--bf-color-surface-subtle)',
                display: 'grid',
                gap: 8,
                alignContent: 'start',
              }}
            >
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <strong style={{ fontSize: 13 }}>{col.title}</strong>
                <Badge tone={col.tone}>{items.length}</Badge>
              </div>
              {items.length === 0 ? (
                <small className="muted">Không có task</small>
              ) : (
                items.map(task => (
                  <div
                    key={task.id}
                    style={{
                      border: task.id === selectedId
                        ? '2px solid var(--bf-color-primary)'
                        : '1px solid var(--bf-color-border)',
                      borderRadius: 8,
                      padding: 10,
                      background: 'var(--bf-color-surface)',
                      display: 'grid',
                      gap: 6,
                    }}
                  >
                    <div style={{ display: 'flex', justifyContent: 'space-between', gap: 6, alignItems: 'start' }}>
                      <strong style={{ fontSize: 13 }}>{task.title}</strong>
                      <Badge tone={col.tone}>{task.status}</Badge>
                    </div>
                    <small className="muted">
                      Agent: {task.assignedAgentId || 'Unassigned'} · Retries: {task.retryCount}
                    </small>
                    <div className="bf-row-actions">
                      <Button
                        size="sm"
                        variant={task.id === selectedId ? 'primary' : 'quiet'}
                        label={task.id === selectedId ? 'Đang chọn' : 'Xem'}
                        onActivate={() => onSelect(task.id)}
                      />
                      {canEdit && (task.status === 'Planned' || task.status === 'Pending' || task.status === 'Paused') && (
                        <Button
                          size="sm"
                          variant="secondary"
                          disabled={busy}
                          label="Start"
                          onActivate={() => onAction(task.id, 'start')}
                        />
                      )}
                      {isAdmin && task.status === 'Accepted' && (
                        <Button
                          size="sm"
                          variant="secondary"
                          disabled={busy}
                          label="Release"
                          onActivate={() => onAction(task.id, 'release')}
                        />
                      )}
                    </div>
                  </div>
                ))
              )}
            </div>
          );
        })}
      </div>
    </Panel>
  );
}
