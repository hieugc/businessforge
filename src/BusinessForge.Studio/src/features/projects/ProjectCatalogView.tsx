import type { Project } from '../../shared/api/session-api';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { EmptyState } from '../../shared/ui/EmptyState';
import { Icon } from '../../shared/ui/Icon';
import { StatusMessage } from '../../shared/ui/StatusMessage';

export interface ProjectCatalogViewProps {
  projects: readonly Project[];
  loading: boolean;
  error?: string;
  bindingLabel: string;
  onRetry: () => void;
  onOpen: (project: Project) => void;
  onEdit?: (project: Project) => void;
  onCreate?: () => void;
}

/** Renders the catalog without owning session, queries, or mutations. */
export function ProjectCatalogView({
  projects, loading, error, bindingLabel, onRetry, onOpen, onEdit, onCreate,
}: ProjectCatalogViewProps) {
  return (
    <section className="bf-project-catalog" aria-busy={loading}>
      <StatusMessage kind="status" message={loading ? 'Đang tải project…' : ''} />
      {error && (
        <div className="bf-panel bf-project-catalog__error">
          <StatusMessage kind="error" message={error} />
          <Button label="Thử lại" variant="secondary" disabled={loading} onActivate={onRetry} />
        </div>
      )}
      {!loading && !error && projects.length === 0 && (
        <EmptyState
          illustration="projects"
          title="Workspace chưa có project"
          description="Tạo project đầu tiên hoặc kiểm tra quyền truy cập workspace để bắt đầu."
          action={onCreate ? <Button label="Tạo project" icon="plus" onActivate={onCreate} /> : undefined}
        />
      )}
      <div className="bf-project-grid">
        {projects.map(project => (
          <article className="bf-project-card" key={project.id}>
            <div className="bf-project-card__top">
              <span className="bf-project-card__icon"><Icon name="folder" size={20} /></span>
              <Badge tone="neutral">Project</Badge>
            </div>
            <h2>{project.name || project.id}</h2>
            <p className="bf-project-card__description">{project.description || 'Business Definition project'}</p>
            <div className="bf-project-card__meta">
              <span><Icon name="layers" size={14} />{project.entityCount ?? 0} entities</span>
              <span title={bindingLabel}>{bindingLabel}</span>
            </div>
            <div className="bf-project-card__footer">
              <code>{project.id}</code>
              <div style={{ display: 'flex', gap: '8px' }}>
                {onEdit && <Button label="Chỉnh sửa" variant="secondary" onActivate={() => onEdit(project)} />}
                <Button label="Open Studio" variant="secondary" onActivate={() => onOpen(project)} />
              </div>
            </div>
          </article>
        ))}
      </div>
    </section>
  );
}
