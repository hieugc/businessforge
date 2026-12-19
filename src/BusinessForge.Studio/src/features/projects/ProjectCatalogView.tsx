import { useId, useState } from 'react';
import type { Project } from '../../shared/api/session-api';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { EmptyState } from '../../shared/ui/EmptyState';
import { FormField } from '../../shared/ui/FormField';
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
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const searchId = useId();
  const [search, setSearch] = useState('');
  const [sort, setSort] = useState<'name' | 'entities'>('name');
  const query = search.trim().toLocaleLowerCase(locale);
  const filtered = projects.filter(project =>
    [project.name, project.id, project.description].some(value => value?.toLocaleLowerCase(locale).includes(query))
  ).sort((first, second) => {
    const nameOrder = (first.name || first.id).localeCompare(second.name || second.id, locale);
    return sort === 'entities' ? (second.entityCount ?? 0) - (first.entityCount ?? 0) || nameOrder : nameOrder;
  });

  const hasRepo = Boolean(bindingLabel && !bindingLabel.toLowerCase().includes('chưa') && !bindingLabel.toLowerCase().includes('not configured'));

  return (
    <section className="bf-project-catalog" aria-busy={loading}>
      <StatusMessage kind="status" message={loading ? (isVi ? 'Đang tải project…' : 'Loading projects…') : ''} />
      {error && (
        <div className="bf-panel bf-project-catalog__error">
          <StatusMessage kind="error" message={error} />
          <Button label={isVi ? 'Thử lại' : 'Retry'} variant="secondary" disabled={loading} onActivate={onRetry} />
        </div>
      )}
      {!loading && !error && projects.length === 0 && (
        <EmptyState
          illustration="projects"
          title={isVi ? 'Workspace chưa có project' : 'No projects yet'}
          description={isVi ? 'Tạo project đầu tiên để bắt đầu.' : 'Create your first project to get started.'}
          action={onCreate ? <Button label={isVi ? 'Tạo project' : 'New project'} icon="plus" onActivate={onCreate} /> : undefined}
        />
      )}
      {projects.length > 0 && <div className="bf-project-toolbar">
        <FormField id={searchId} type="search" label={isVi ? 'Tìm dự án' : 'Find projects'}
          value={search} onValueChange={setSearch}
          placeholder={isVi ? 'Tên, slug hoặc mô tả' : 'Name, slug or description'} />
        <label>
          <span>{isVi ? 'Sắp xếp' : 'Sort'}</span>
          <select value={sort} onChange={event => setSort(event.target.value === 'entities' ? 'entities' : 'name')}>
            <option value="name">{isVi ? 'Tên' : 'Name'}</option>
            <option value="entities">{isVi ? 'Số thực thể' : 'Entity count'}</option>
          </select>
        </label>
      </div>}
      {!loading && !error && projects.length > 0 && filtered.length === 0 && (
        <EmptyState illustration="search" compact title={isVi ? 'Không tìm thấy dự án' : 'No matching projects'}
          description={isVi ? 'Thử tìm bằng tên hoặc slug khác.' : 'Try another name or slug.'}
          action={<Button label={isVi ? 'Xóa bộ lọc' : 'Clear search'} variant="secondary" onActivate={() => setSearch('')} />}
        />
      )}
      <div className="bf-project-grid">
        {filtered.map(project => {
          const count = project.entityCount ?? 0;
          const countLabel = isVi ? `${count} thực thể` : `${count} ${count === 1 ? 'entity' : 'entities'}`;
          return (
            <article className="bf-project-card" key={project.id}>
              <div className="bf-project-card__top">
                <span className="bf-project-card__icon"><Icon name="folder" size={20} /></span>
                {hasRepo ? <Badge tone="success" title={bindingLabel}>{bindingLabel}</Badge> : null}
              </div>
              <h2>
                <Button
                  unstyled
                  className="bf-project-card__title-btn"
                  label={project.name || project.id}
                  onActivate={() => onOpen(project)}
                />
              </h2>
              <p className="bf-project-card__description">{project.description || 'Business Definition project'}</p>
              <div className="bf-project-card__meta">
                <span><Icon name="layers" size={14} />{countLabel}</span>
                <code>{project.id}</code>
              </div>
              <div className="bf-project-card__footer">
                {onEdit && <Button label={isVi ? 'Chỉnh sửa' : 'Edit'} variant="quiet" size="sm" onActivate={() => onEdit(project)} />}
                <Button label={isVi ? 'Mở Canvas' : 'Open Canvas'} variant="primary" size="sm" onActivate={() => onOpen(project)} />
              </div>
            </article>
          );
        })}
      </div>
    </section>
  );
}
