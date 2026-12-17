import type { IconName } from '../Icon';
import type { Locale } from '../../preferences/preferences';
import { BrandLogo } from '../BrandLogo';
import { Button } from '../Button';

export type StudioSection =
  | 'overview' | 'workspaces' | 'projects' | 'repositories' | 'users' | 'architecture-profiles' | 'workbench' | 'entities' | 'graph' | 'execution-flow' | 'generation' | 'releases'
  | 'templates' | 'factory' | 'agent-workbench' | 'agent-evaluation' | 'operations' | 'guide';

export type StudioDestination = {
  id: StudioSection;
  label: string;
  icon: IconName;
};

export type ShellProject = { id: string; name: string };

interface StudioNavigationProps {
  items: readonly StudioDestination[];
  section: StudioSection;
  locale: Locale;
  role: string;
  workspaceId: string;
  projects: readonly ShellProject[];
  project?: ShellProject;
  drawer?: boolean;
  collapsed?: boolean;
  onToggle?: () => void;
  onNavigate: (section: StudioSection) => void;
  onSelectProject: (id: string) => void;
  onSignOut: () => void;
}

export function StudioNavigation({
  items, section, locale, role, workspaceId, projects, project,
  drawer, collapsed, onToggle, onNavigate, onSelectProject, onSignOut,
}: StudioNavigationProps) {
  const isVi = locale === 'vi';
  return (
    <aside className={drawer ? 'bf-sidebar bf-sidebar--drawer' : 'bf-sidebar'}>
      <div className="bf-sidebar__brand">
        <BrandLogo variant="inverse" size="sm" />
        {onToggle && <Button
          unstyled className="bf-nav-item bf-sidebar__toggle"
          icon={collapsed ? 'chevron-right' : 'arrow-left'}
          label={collapsed ? (isVi ? 'Mở rộng thanh bên' : 'Expand sidebar') : (isVi ? 'Thu gọn thanh bên' : 'Collapse sidebar')}
          onActivate={onToggle}
        />}
      </div>
      <div className="bf-sidebar__context">
        <p>{isVi ? 'Không gian làm việc' : 'Workspace'} · {workspaceId.slice(0, 8)}</p>
        {(projects.length > 0 || project) && (
          <label>
            <span>{isVi ? 'Dự án đang mở' : 'Active project'}</span>
            <select value={project?.id ?? ''} onChange={event => onSelectProject(event.target.value)}>
              <option value="" disabled>{isVi ? 'Chọn dự án' : 'Select project'}</option>
              {projects.map(row => <option key={row.id} value={row.id}>{row.name || row.id}</option>)}
            </select>
          </label>
        )}
      </div>
      <nav className="bf-sidebar__nav" data-tour="sidebar-nav" aria-label={isVi ? 'Điều hướng chính' : 'Main navigation'}>
        {items.map(item => (
          <Button key={item.id} unstyled data-tour={`nav-${item.id}`}
            className={section === item.id ? 'bf-nav-item is-active' : 'bf-nav-item'}
            aria-current={section === item.id ? 'page' : undefined}
            label={item.label} icon={item.icon} iconSize={18}
            onActivate={() => onNavigate(item.id)}
          />
        ))}
      </nav>
      <div className="bf-sidebar__bottom">
        <span className="bf-sidebar__role">{role}</span>
        <Button unstyled className="bf-nav-item" icon="log-out"
          label={isVi ? 'Đăng xuất' : 'Sign out'} onActivate={onSignOut} />
      </div>
    </aside>
  );
}

export function StudioContextTrail({ project, label, locale, onProjects }: {
  project?: ShellProject;
  label: string;
  locale: Locale;
  onProjects: () => void;
}) {
  const isVi = locale === 'vi';
  return (
    <nav className="bf-context-trail" aria-label={isVi ? 'Đường dẫn' : 'Breadcrumb'}>
      <ol>
        <li>Studio</li>
        {project && <>
          <li><Button variant="quiet" size="sm" label={isVi ? 'Dự án' : 'Projects'} onActivate={onProjects} /></li>
          <li>{project.name || project.id}</li>
        </>}
        <li aria-current="page">{label}</li>
      </ol>
    </nav>
  );
}
