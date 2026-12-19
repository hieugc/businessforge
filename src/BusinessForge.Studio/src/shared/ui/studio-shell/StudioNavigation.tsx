import { useState } from 'react';
import type { IconName } from '../Icon';
import type { Locale } from '../../preferences/preferences';
import { BrandLogo } from '../BrandLogo';
import { Button } from '../Button';

export type StudioSection =
  | 'overview' | 'workspaces' | 'projects' | 'repositories' | 'users' | 'settings'
  | 'architecture-profiles' | 'workbench' | 'entities' | 'graph' | 'execution-flow'
  | 'app-designer' | 'generation' | 'releases'
  | 'templates' | 'component-catalog' | 'design-system' | 'factory'
  | 'agent-workbench' | 'spec-factory' | 'impl-factory' | 'agent-evaluation'
  | 'operations' | 'mcp-host' | 'guide';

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
  onStartTour?: () => void;
  onOpenGuide?: () => void;
  onSignOut: () => void;
}

const COLLAPSED_GROUPS_KEY = 'bf.nav.collapsedGroups';

const NAV_GROUPS: readonly {
  id: string;
  vi: string;
  en: string;
  defaultCollapsed?: boolean;
  ids: readonly StudioSection[];
}[] = [
  { id: 'workspace', vi: 'Không gian làm việc', en: 'Workspace', ids: ['overview', 'projects', 'workspaces'] },
  { id: 'business-design', vi: 'Thiết kế nghiệp vụ', en: 'Business Design', ids: ['workbench', 'entities', 'graph', 'execution-flow', 'architecture-profiles'] },
  { id: 'spec-factory', vi: 'Xưởng đặc tả', en: 'Specification Factory', ids: ['spec-factory'] },
  { id: 'impl-factory', vi: 'Xưởng triển khai', en: 'Implementation Factory', ids: ['impl-factory', 'generation', 'releases'] },
  { id: 'agent-workbench', vi: 'Điều phối Agent', en: 'Agent Workbench', ids: ['agent-workbench'] },
  { id: 'evaluation', vi: 'Đánh giá & Benchmark', en: 'Evaluation', ids: ['agent-evaluation'] },
  { id: 'app-designer', vi: 'Thiết kế ứng dụng', en: 'Application Designer', ids: ['app-designer', 'templates', 'component-catalog', 'design-system'] },
  { id: 'operations', vi: 'Vận hành & Giám sát', en: 'Operations', ids: ['operations', 'factory'] },
  { id: 'administration', vi: 'Quản trị hệ thống', en: 'Administration', ids: ['repositories', 'users', 'settings'] },
  { id: 'surfaces', vi: 'Bề mặt mở rộng', en: 'Platform Surfaces', defaultCollapsed: true, ids: ['mcp-host', 'guide'] },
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
  drawer, collapsed, onToggle, onNavigate, onSelectProject, onStartTour, onOpenGuide, onSignOut,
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
          const isGroupCollapsed = !collapsed && !hasActive && (collapsedGroups[group.id] ?? Boolean(group.defaultCollapsed));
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
        {onStartTour && (
          <Button unstyled className="bf-nav-item" data-tour="tour-trigger" icon="play" iconSize={18}
            label="User Onboarding Tour" onActivate={onStartTour} />
        )}
        {onOpenGuide && (
          <Button unstyled className="bf-nav-item" icon="book-open" iconSize={18}
            label={isVi ? 'Hướng dẫn nhanh' : 'Quick guide'} onActivate={onOpenGuide} />
        )}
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
