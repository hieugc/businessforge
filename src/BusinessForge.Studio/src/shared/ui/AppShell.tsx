import { useEffect, useRef, useState, useSyncExternalStore } from 'react';
import type { ReactNode } from 'react';
import { PreferencesControls } from '../preferences/PreferencesControls';
import { usePreferences } from '../preferences/PreferencesProvider';
import { Button } from './Button';
import { Icon } from './Icon';
import type { IconName } from './Icon';
import { Modal } from './Modal';
import { StudioCommandPalette } from './studio-shell/StudioCommandPalette';
import { ObjectTraceabilityDrawer } from './studio-shell/ObjectTraceabilityDrawer';
import { WorkflowStageBar } from './studio-shell/WorkflowStageBar';
import { StudioContextTrail, StudioNavigation } from './studio-shell/StudioNavigation';
import type { ShellProject, StudioSection } from './studio-shell/StudioNavigation';
import { Badge } from './Badge';
import type { ThemeMode } from './theme';

export type { StudioSection } from './studio-shell/StudioNavigation';

export interface AppShellSession {
  userId: string;
  workspaceId: string;
  role: string;
}

const navigation: readonly { id: StudioSection; vi: string; en: string; icon: IconName }[] = [
  { id: 'overview', vi: 'Tổng quan', en: 'Overview', icon: 'home' },
  { id: 'workspaces', vi: 'Không gian làm việc', en: 'Workspaces', icon: 'grid' },
  { id: 'projects', vi: 'Dự án', en: 'Projects', icon: 'folder' },
  { id: 'repositories', vi: 'Kho mã nguồn', en: 'Repositories', icon: 'code' },
  { id: 'users', vi: 'Người dùng & quyền', en: 'Users & Roles', icon: 'shield' },
  { id: 'settings', vi: 'Cài đặt Workspace', en: 'Workspace Settings', icon: 'shield' },
  { id: 'templates', vi: 'Mẫu', en: 'Template Catalog', icon: 'package' },
  { id: 'component-catalog', vi: 'Danh mục Component', en: 'Component Catalog', icon: 'layers' },
  { id: 'design-system', vi: 'Hệ thiết kế', en: 'Design System', icon: 'sparkles' },
  { id: 'architecture-profiles', vi: 'Hồ sơ kiến trúc', en: 'Architecture Profiles', icon: 'layers' },
  { id: 'factory', vi: 'Danh mục nhà máy', en: 'Factory Inventory', icon: 'grid' },
  { id: 'spec-factory', vi: 'Xưởng đặc tả', en: 'Specification Factory', icon: 'book-open' },
  { id: 'impl-factory', vi: 'Xưởng triển khai', en: 'Implementation Factory', icon: 'play' },
  { id: 'agent-workbench', vi: 'Không gian Agent', en: 'Agent Workbench', icon: 'workflow' },
  { id: 'agent-evaluation', vi: 'Đánh giá Agent', en: 'Agent Evaluation', icon: 'chart' },
  { id: 'operations', vi: 'Vận hành', en: 'Operations', icon: 'shield' },
  { id: 'mcp-host', vi: 'MCP Host', en: 'MCP Host', icon: 'network' },
  { id: 'guide', vi: 'Hướng dẫn', en: 'Guide', icon: 'book-open' },
  { id: 'workbench', vi: 'Định nghĩa nghiệp vụ', en: 'Business Workbench', icon: 'briefcase' },
  { id: 'entities', vi: 'Mô hình dữ liệu', en: 'Data model', icon: 'database' },
  { id: 'graph', vi: 'Sơ đồ / ERD', en: 'Graph / ERD', icon: 'network' },
  { id: 'execution-flow', vi: 'Luồng thực thi', en: 'Execution Flow', icon: 'workflow' },
  { id: 'app-designer', vi: 'Thiết kế App UI', en: 'App Designer', icon: 'layers' },
  { id: 'generation', vi: 'Sinh ứng dụng', en: 'Generation Explorer', icon: 'play' },
  { id: 'releases', vi: 'Phát hành', en: 'Releases', icon: 'package' },
];
const projectSections = new Set<StudioSection>(['workbench', 'entities', 'graph', 'execution-flow', 'app-designer', 'generation', 'releases']);
const workflowStageSections = new Set<StudioSection>(['projects', 'architecture-profiles', 'spec-factory', 'impl-factory', 'agent-workbench']);
const navIds = new Set<string>(navigation.map(item => item.id));
const mobileQuery = '(max-width: 1023px)';

function subscribeToViewport(listener: () => void) {
  const media = window.matchMedia(mobileQuery);
  media.addEventListener('change', listener);
  return () => media.removeEventListener('change', listener);
}

function readMobileViewport() {
  return window.matchMedia(mobileQuery).matches;
}

function readSections(key: string): StudioSection[] {
  try {
    const values: unknown = JSON.parse(localStorage.getItem(key) ?? '[]');
    return Array.isArray(values) ? values.filter(id => typeof id === 'string' && navIds.has(id)) : [];
  } catch {
    return [];
  }
}

function savePreference(key: string, value: unknown) {
  try {
    localStorage.setItem(key, JSON.stringify(value));
  } catch {
    // Storage is optional for navigation.
  }
}

function readCollapsed(key: string) {
  try {
    return localStorage.getItem(key) === 'true';
  } catch {
    return false;
  }
}

export interface AppShellProps {
  session: AppShellSession;
  section: StudioSection;
  onNavigate: (section: StudioSection, returnFocus?: HTMLElement) => void;
  onSignOut: () => void;
  theme: ThemeMode;
  onThemeChange: (theme: ThemeMode) => void;
  onOpenGuide?: () => void;
  onStartTour?: () => void;
  projects?: readonly ShellProject[];
  project?: ShellProject;
  dirty?: boolean;
  lastJobId?: string;
  onSelectProject?: (id: string, returnFocus?: HTMLElement) => void;
  children: ReactNode;
}

export function AppShell({
  session, section, onNavigate, onSignOut, onOpenGuide, onStartTour, projects = [], project, dirty = false, lastJobId, onSelectProject, children,
}: AppShellProps) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const mobile = useSyncExternalStore(subscribeToViewport, readMobileViewport);
  const main = useRef<HTMLElement>(null);
  const [overlay, setOverlay] = useState<'drawer' | 'palette' | 'trace' | null>(null);
  const preferenceKey = 'bf.studio.nav.v1.' + JSON.stringify([session.workspaceId, session.userId]);
  const [collapsed, setCollapsed] = useState(() => readCollapsed(preferenceKey + '.collapsed'));
  const [favorites, setFavorites] = useState(() => readSections(preferenceKey + '.favorites'));
  const [recent, setRecent] = useState(() => readSections(preferenceKey + '.recent'));
  const destinations = navigation
    .filter(item => (item.id !== 'users' || session.role === 'Admin') && (project || !projectSections.has(item.id)))
    .map(item => ({ id: item.id, icon: item.icon, label: item[locale] }));
  const workspaceItems = destinations.filter(item => !projectSections.has(item.id));
  const projectItems = destinations.filter(item => projectSections.has(item.id) && item.id !== 'entities');
  const projectSection = projectSections.has(section);
  const title = destinations.find(item => item.id === section)?.label ?? 'Studio';
  const navSection = projectSection ? 'projects' : section;
  const paletteTitle = isVi ? 'Tìm nhanh' : 'Quick search';
  const contextKey = JSON.stringify([section, project?.id]);
  const previousContext = useRef(contextKey);

  useEffect(() => {
    if (previousContext.current === contextKey) return;
    previousContext.current = contextKey;
    const frame = requestAnimationFrame(() => main.current?.focus({ preventScroll: true }));
    return () => cancelAnimationFrame(frame);
  }, [contextKey]);

  useEffect(() => {
    if (!mobile) setOverlay(open => open === 'drawer' ? null : open);
  }, [mobile]);

  useEffect(() => {
    function openSearch(event: KeyboardEvent) {
      if (event.key.toLowerCase() !== 'k' || !(event.ctrlKey || event.metaKey) ||
        event.isComposing || document.querySelector('dialog[open], .driver-popover')) return;
      event.preventDefault();
      setOverlay('palette');
    }
    window.addEventListener('keydown', openSearch);
    return () => window.removeEventListener('keydown', openSearch);
  }, []);

  useEffect(() => {
    if (projectSections.has(section)) return;
    setRecent(previous => previous[0] === section ? previous : [section, ...previous.filter(id => id !== section)].slice(0, 8));
  }, [section]);

  useEffect(() => savePreference(preferenceKey + '.recent', recent), [preferenceKey, recent]);

  function toggleFavorite() {
    const next = favorites.includes(section) ? favorites.filter(id => id !== section) : [...favorites, section];
    setFavorites(next);
    savePreference(preferenceKey + '.favorites', next);
  }

  function navigate(next: StudioSection) {
    const returnFocus = overlay
      ? document.querySelector<HTMLElement>(`[data-tour="${overlay === 'drawer' ? 'mobile-nav-trigger' : 'palette-trigger'}"]`) ?? undefined
      : undefined;
    setOverlay(null);
    onNavigate(next, returnFocus);
  }

  const sidebarProps = {
    items: workspaceItems,
    section: navSection,
    locale,
    role: session.role,
    workspaceId: session.workspaceId,
    projects,
    project,
    onNavigate: navigate,
    onSelectProject: (id: string) => {
      const returnFocus = overlay === 'drawer'
        ? document.querySelector<HTMLElement>('[data-tour="mobile-nav-trigger"]') ?? undefined : undefined;
      setOverlay(null);
      onSelectProject?.(id, returnFocus);
    },
    onStartTour,
    onOpenGuide,
    onSignOut,
  };

  return (
    <div className="bf-shell" data-rail-collapsed={!mobile && collapsed}>
      <a className="bf-skip-link" href="#studio-content">{isVi ? 'Đến nội dung chính' : 'Skip to content'}</a>
      {!mobile && <StudioNavigation {...sidebarProps} collapsed={collapsed} onToggle={() => {
        setCollapsed(!collapsed);
        savePreference(preferenceKey + '.collapsed', !collapsed);
      }} />}
      <div className="bf-shell__main">
        <header className="bf-topbar">
          <div className="bf-topbar__title">
            <div data-tour={mobile ? 'sidebar-nav' : undefined}>
              {mobile && <Button size="sm" variant="secondary" icon="layers" data-tour="mobile-nav-trigger" label={isVi ? 'Mở điều hướng' : 'Open navigation'}
                onActivate={() => setOverlay('drawer')} />}
            </div>
            <StudioContextTrail project={projectSection ? project : undefined} label={title} locale={locale}
              onProjects={() => navigate('projects')} />
            {!projectSection && <h1>{title}</h1>}
            {projects.length > 0 && (
              <select
                aria-label={isVi ? 'Chuyển dự án nhanh' : 'Quick project switcher'}
                className="h-8 max-w-[180px] rounded-md border border-[var(--bf-color-border)] bg-[var(--bf-color-surface)] px-2 text-xs font-medium text-[var(--bf-color-text)]"
                value={project?.id ?? ''}
                onChange={(e) => {
                  if (e.target.value) onSelectProject?.(e.target.value);
                }}
              >
                <option value="" disabled>{isVi ? 'Chọn dự án...' : 'Switch project...'}</option>
                {projects.map((p) => (
                  <option key={p.id} value={p.id}>{p.name || p.id}</option>
                ))}
              </select>
            )}
          </div>
          <div className="bf-topbar__actions">
            <Button size="sm" variant="secondary" icon="search" data-tour="palette-trigger" label={paletteTitle} onActivate={() => setOverlay('palette')} />
            {!projectSection && (
              <Button size="sm" variant="quiet" icon="sparkles"
                label={favorites.includes(section) ? (isVi ? 'Bỏ ghim' : 'Unpin') : (isVi ? 'Ghim' : 'Pin')}
                onActivate={toggleFavorite} />
            )}
            <div data-tour="preferences"><PreferencesControls /></div>
            {projectSection && (
              <Badge tone={dirty ? 'warning' : 'success'}>
                {dirty ? (isVi ? 'Chưa lưu' : 'Unsaved') : (isVi ? 'Đã lưu' : 'Saved')}
              </Badge>
            )}
            <Button size="sm" variant="quiet" icon="info" label={isVi ? 'Truy vết' : 'Trace'} onActivate={() => setOverlay('trace')} />
            <Button size="sm" variant="quiet" icon="shield" label={isVi ? 'Quản trị' : 'Admin'} onActivate={() => navigate('settings')} />
            <span className="bf-role-chip"><Icon name="shield" size={14} />{session.role}</span>
          </div>
        </header>
        <main ref={main} className="bf-content" id="studio-content" tabIndex={-1}>
          {project && (projectSection || workflowStageSections.has(section)) && <WorkflowStageBar section={section} isVi={isVi} onNavigate={navigate} />}
          {projectSection && project && <nav className="bf-project-context-nav" aria-label={isVi ? 'Điều hướng dự án' : 'Project navigation'}>
            {projectItems.map((item, idx) => <Button key={item.id} variant="quiet" size="sm" label={`${idx + 1}. ${item.label}`} icon={item.icon}
              aria-current={(section === item.id || (section === 'entities' && item.id === 'workbench')) ? 'page' : undefined}
              onActivate={() => navigate(item.id)} />)}
          </nav>}
          {children}
        </main>
        <footer className="bf-footer"><span>BusinessForge Studio</span></footer>
      </div>
      <Modal open={overlay === 'drawer'} title={isVi ? 'Điều hướng Studio' : 'Studio navigation'} onClose={() => setOverlay(null)}>
        <StudioNavigation {...sidebarProps} drawer />
      </Modal>
      <StudioCommandPalette open={overlay === 'palette'} destinations={destinations} favorites={favorites} recent={recent}
        locale={locale} onClose={() => setOverlay(null)} onNavigate={navigate} />
      <ObjectTraceabilityDrawer
        open={overlay === 'trace'}
        onClose={() => setOverlay(null)}
        isVi={isVi}
        workspaceId={session.workspaceId}
        role={session.role}
        section={section}
        project={project}
        dirty={dirty}
        lastJobId={lastJobId}
      />
    </div>
  );
}
