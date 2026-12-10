import type { ReactNode } from 'react';
export interface AppShellSession {
  userId: string;
  workspaceId: string;
  role: string;
}
import { BrandLogo } from './BrandLogo';
import { Icon } from './Icon';
import type { IconName } from './Icon';
import { PreferencesControls } from '../preferences/PreferencesControls';
import { usePreferences } from '../preferences/PreferencesProvider';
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
  | 'agent-workbench'
  | 'agent-evaluation'
  | 'operations'
  | 'guide';

interface NavigationItem {
  id: StudioSection;
  label: string;
  icon: IconName;
}

const navigation: NavigationItem[] = [
  { id: 'overview', label: 'Tổng quan', icon: 'home' },
  { id: 'projects', label: 'Projects', icon: 'folder' },
  { id: 'templates', label: 'Templates', icon: 'package' },
  { id: 'factory', label: 'Factory inventory', icon: 'grid' },
  { id: 'agent-workbench', label: 'Agent Workbench', icon: 'workflow' },
  { id: 'agent-evaluation', label: 'Agent Evaluation', icon: 'chart' },
  { id: 'operations', label: 'Operations', icon: 'shield' },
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
  'agent-workbench': 'Agent Workbench',
  'agent-evaluation': 'Agent Evaluation',
  operations: 'Operations Ecosystem',
  guide: 'Hướng dẫn',
};

export interface AppShellProps {
  session: AppShellSession;
  section: StudioSection;
  onNavigate: (section: StudioSection) => void;
  onSignOut: () => void;
  theme: ThemeMode;
  onThemeChange: (theme: ThemeMode) => void;
  onOpenGuide?: () => void;
  onStartTour?: () => void;
  children: ReactNode;
}

export function AppShell({
  session,
  section,
  onNavigate,
  onSignOut,
  onOpenGuide,
  onStartTour,
  children,
}: AppShellProps) {
  const { t } = usePreferences();
  const selectedNav = ['workbench','entities','graph','generation'].includes(section) ? 'projects' : section;
  const role = session.role || 'Member';
  const workspaceShort = session.workspaceId.slice(0, 8);

  return (
    <div className="bf-shell">
      <aside className="bf-sidebar">
        <div className="bf-sidebar__brand">
          <BrandLogo variant="inverse" size="md" />
        </div>
        <p className="bf-sidebar__caption">WORKSPACE</p>
        <nav className="bf-sidebar__nav" aria-label="Điều hướng chính" data-tour="sidebar-nav">
          {navigation.map(item => (
            <button
              key={item.id}
              type="button"
              data-tour={`nav-${item.id}`}
              className={selectedNav === item.id ? 'bf-nav-item is-active' : 'bf-nav-item'}
              aria-current={selectedNav === item.id ? 'page' : undefined}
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
            <span>{t('signOut')}</span>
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
            {onStartTour ? (
              <button
                type="button"
                data-tour="tour-trigger"
                className="bf-button bf-button--secondary bf-button--sm"
                onClick={onStartTour}
              >
                <Icon name="play" size={15} />
                <span>User Onboarding Tour</span>
              </button>
            ) : null}
            {onOpenGuide ? (
              <button type="button" className="bf-button bf-button--secondary bf-button--sm" onClick={onOpenGuide}>
                <Icon name="book-open" size={15} />
                <span>Hướng dẫn nhanh</span>
              </button>
            ) : null}
            <div data-tour="preferences">
              <PreferencesControls />
            </div>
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
