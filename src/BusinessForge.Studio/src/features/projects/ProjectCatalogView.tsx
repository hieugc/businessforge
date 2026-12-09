import type { Project } from '../../shared/api/session-api';
import { StatusMessage } from '../../shared/ui/StatusMessage';

export interface ProjectCatalogViewProps {
  projects: readonly Project[];
  loading: boolean;
  error?: string;
  bindingLabel: string;
  onRetry: () => void;
  onOpen: (project: Project) => void;
  onCreate?: () => void;
}

/** Renders the catalog without owning session, queries, or mutations. */
export function ProjectCatalogView({
  projects, loading, error, bindingLabel, onRetry, onOpen, onCreate,
}: ProjectCatalogViewProps) {
  return (
    <>
      <StatusMessage kind="status" message={loading ? 'Đang tải project…' : ''} />
      {error && (
        <div className="panel">
          <StatusMessage kind="error" message={error} />
          <button type="button" className="button-secondary" onClick={onRetry} disabled={loading}>
            Thử lại
          </button>
        </div>
      )}
      {!loading && !error && projects.length === 0 && (
        <div className="panel">
          <p>Workspace chưa có project.</p>
          {onCreate && <button type="button" onClick={onCreate}>Create project</button>}
        </div>
      )}
      <section className="grid">
        {projects.map((project) => (
          <article key={project.id}>
            <span className="icon">BF</span>
            <h2>{project.name || project.id}</h2>
            <p>{project.description}</p>
            <p>{project.entityCount} entities defined</p>
            <p className="muted">
              {bindingLabel}
            </p>
            <code>{project.id}</code>
            <button type="button" className="button-secondary" onClick={() => onOpen(project)}>
              Open Studio
            </button>
          </article>
        ))}
      </section>
    </>
  );
}
