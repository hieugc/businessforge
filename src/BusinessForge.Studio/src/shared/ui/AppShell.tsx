import type { ReactNode } from 'react';
export interface AppShellSession {
  userId: string;
  workspaceId: string;
  role: string;
}
import { BrandLogo } from './BrandLogo';
import { Icon } from './Icon';
import type { IconName } from './Icon';
import { ThemePicker } from './ThemePicker';
import type { ThemeMode } from './theme';

export type StudioSection =
  | 'overview'
  | 'projects'
  | 'workbench'
  | 'entities'
  | 'graph'
  | 'generation'
  | 'templates'
  | 'factory'
  | 'guide';

interface NavigationItem {
  id: StudioSection;
  label: string;
  icon: IconName;
}

const navigation: NavigationItem[] = [
  { id: 'overview', label: 'Tổng quan', icon: 'home' },
  { id: 'projects', label: 'Projects', icon: 'folder' },
  { id: 'workbench', label: 'Business Workbench', icon: 'briefcase' },
  { id: 'entities', label: 'Entity Designer', icon: 'layers' },
  { id: 'graph', label: 'Graph / ERD', icon: 'network' },
  { id: 'generation', label: 'Generation', icon: 'play' },
  { id: 'templates', label: 'Templates', icon: 'package' },
  { id: 'factory', label: 'Factory inventory', icon: 'grid' },
  { id: 'guide', label: 'Hướng dẫn', icon: 'book-open' },
];

const pageTitles: Record<StudioSection, string> = {
  overview: 'Tổng quan',
  projects: 'Projects',
  workbench: 'Business Workbench',
  entities: 'Entity Designer',
  graph: 'Graph / ERD',
  generation: 'Generation Explorer',
  templates: 'Template Catalog',
  factory: 'Factory Inventory',
  guide: 'Hướng dẫn',
};

export interface AppShellProps {
  session: AppShellSession;
  section: StudioSection;
  onNavigate: (section: StudioSection) => void;
  onSignOut: () => void;
  theme: ThemeMode;
  onThemeChange: (theme: ThemeMode) => void;
  children: ReactNode;
}

export function AppShell({
  session,
  section,
  onNavigate,
  onSignOut,
  theme,
  onThemeChange,
  children,
}: AppShellProps) {
  const role = session.role || 'Member';
  const workspaceShort = session.workspaceId.slice(0, 8);

  return (
    <div className="bf-shell">
      <aside className="bf-sidebar">
        <div className="bf-sidebar__brand">
          <BrandLogo variant="inverse" size="md" />
        </div>
        <p className="bf-sidebar__caption">WORKSPACE</p>
        <nav className="bf-sidebar__nav" aria-label="Điều hướng chính">
          {navigation.map(item => (
            <button
              key={item.id}
              type="button"
              className={section === item.id ? 'bf-nav-item is-active' : 'bf-nav-item'}
              aria-current={section === item.id ? 'page' : undefined}
              onClick={() => onNavigate(item.id)}
            >
              <Icon name={item.icon} size={18} />
              <span>{item.label}</span>
            </button>
          ))}
        </nav>
        <div className="bf-sidebar__bottom">
          <div className="bf-workspace-identity">
            <span className="bf-workspace-identity__avatar">{role.slice(0, 1).toUpperCase()}</span>
            <span className="bf-workspace-identity__copy">
              <strong>{role}</strong>
              <small>Workspace · {workspaceShort}</small>
            </span>
          </div>
          <button type="button" className="bf-signout" onClick={onSignOut}>
            <Icon name="log-out" size={17} />
            <span>Đăng xuất</span>
          </button>
        </div>
      </aside>

      <div className="bf-shell__main">
        <header className="bf-topbar">
          <div className="bf-topbar__title">
            <p>BusinessForge <span>/</span> Studio</p>
            <h1>{pageTitles[section]}</h1>
          </div>
          <div className="bf-topbar__actions">
            <ThemePicker value={theme} onChange={onThemeChange} />
            <span className="bf-role-chip"><Icon name="shield" size={15} />{role}</span>
          </div>
        </header>
        <main className="bf-content">{children}</main>
        <footer className="bf-footer">
          <span>BusinessForge Studio</span>
          <span>Business Definition · Model · Generate</span>
        </footer>
      </div>
    </div>
  );
}
