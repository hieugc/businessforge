import { useState } from 'react';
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

const COLLAPSED_GROUPS_KEY = 'bf.nav.collapsedGroups';

const NAV_GROUPS: readonly {
  id: string;
  vi: string;
  en: string;
  ids: readonly StudioSection[];
}[] = [
  { id: 'workspace', vi: 'Không gian làm việc', en: 'Workspace', ids: ['overview', 'workspaces', 'projects', 'repositories', 'users'] },
  { id: 'project', vi: 'Thiết kế & Sinh mã', en: 'Project & Factory', ids: ['workbench', 'entities', 'graph', 'execution-flow', 'generation', 'releases'] },
  { id: 'catalogs', vi: 'Danh mục & AI', en: 'Catalogs & AI', ids: ['templates', 'architecture-profiles', 'factory', 'agent-workbench', 'agent-evaluation'] },
  { id: 'operations', vi: 'Vận hành & Hướng dẫn', en: 'Operations & Guide', ids: ['operations', 'guide'] },
];

function readCollapsedGroups(): Record<string, boolean> {
  try {
    const raw = localStorage.getItem(COLLAPSED_GROUPS_KEY);
    return raw ? (JSON.parse(raw) as Record<string, boolean>) : {};
  } catch {
    return {};
  }
}

export function StudioNavigation({
  items, section, locale, role, workspaceId, projects, project,
  drawer, collapsed, onToggle, onNavigate, onSelectProject, onSignOut,
}: StudioNavigationProps) {
  const isVi = locale === 'vi';
  const [collapsedGroups, setCollapsedGroups] = useState<Record<string, boolean>>(readCollapsedGroups);

  function toggleGroup(groupId: string) {
    setCollapsedGroups(prev => {
      const next = { ...prev, [groupId]: !prev[groupId] };
      try { localStorage.setItem(COLLAPSED_GROUPS_KEY, JSON.stringify(next)); } catch { /* optional */ }
      return next;
    });
  }

  const grouped = NAV_GROUPS
    .map(group => ({
      ...group,
      groupItems: items.filter(item => group.ids.includes(item.id)),
    }))
    .filter(group => group.groupItems.length > 0);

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
        {grouped.map(group => {
          const hasActive = group.groupItems.some(item => item.id === section);
          const isGroupCollapsed = !collapsed && !hasActive && Boolean(collapsedGroups[group.id]);
          return (
            <div key={group.id} className="bf-nav-group">
              {!collapsed && (
                <Button
                  unstyled
                  className="bf-nav-group__header"
                  aria-expanded={!isGroupCollapsed}
                  label={`${isVi ? group.vi : group.en} ${isGroupCollapsed ? '▸' : '▾'}`}
                  onActivate={() => toggleGroup(group.id)}
                />
              )}
              {!isGroupCollapsed && (
                <div className="bf-nav-group__items">
                  {group.groupItems.map(item => (
                    <Button key={item.id} unstyled data-tour={`nav-${item.id}`}
                      className={section === item.id ? 'bf-nav-item is-active' : 'bf-nav-item'}
                      aria-current={section === item.id ? 'page' : undefined}
                      label={item.label} icon={item.icon} iconSize={18}
                      onActivate={() => onNavigate(item.id)}
                    />
                  ))}
                </div>
              )}
            </div>
          );
        })}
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
