import { useEffect } from 'react';

const SECTION_TO_ROUTE: Record<string, string> = {
  overview: '/w/overview',
  workspaces: '/workspaces',
  projects: '/w/projects',
  repositories: '/w/connections',
  users: '/w/users',
  settings: '/w/settings',
  workbench: '/p/design',
  entities: '/p/design/entities',
  graph: '/p/design/features',
  'execution-flow': '/p/design/flows',
  'architecture-profiles': '/p/design/profiles',
  'app-designer': '/p/app-design',
  templates: '/w/components',
  'component-catalog': '/w/components',
  'design-system': '/w/design-system',
  generation: '/p/generation/pipeline',
  releases: '/p/releases',
  operations: '/w/operations/health',
  'mcp-host': '/mcp/host',
  factory: '/w/factory',
  'agent-workbench': '/a/agents',
  'spec-factory': '/a/specifications',
  'impl-factory': '/a/implementations',
  'agent-evaluation': '/a/evaluations',
  guide: '/guide',
};

const ROUTE_TO_SECTION: Record<string, string> = Object.fromEntries(
  Object.entries(SECTION_TO_ROUTE).map(([sec, route]) => [route, sec]),
);

export function sectionToCanonicalRoute(section: string): string {
  return SECTION_TO_ROUTE[section] ?? '/w/overview';
}

export function readInitialSection<TSection extends string>(fallback: TSection): TSection {
  if (typeof window === 'undefined') return fallback;
  const m = window.location.hash.match(/section=([a-z-]+)/);
  if (m?.[1]) return m[1] as TSection;
  const byPath = ROUTE_TO_SECTION[window.location.pathname];
  return (byPath as TSection | undefined) ?? fallback;
}

export function readInitialWorkbenchTab<TTab extends string>(fallback: TTab): TTab {
  const m = typeof window !== 'undefined' ? window.location.hash.match(/tab=([a-z-]+)/) : null;
  return (m?.[1] as TTab | undefined) ?? fallback;
}

export function useDashboardHashSync<TSection extends string, TTab extends string, TProject extends { id: string }>(options: {
  section: TSection;
  setSection: (s: TSection) => void;
  workbenchTab: TTab;
  setWorkbenchTab: (t: TTab) => void;
  isWorkbenchSection: boolean;
  projectsLoading: boolean;
  projects: readonly TProject[];
  selectedProject: TProject | null;
  setSelectedProject: (p: TProject | null) => void;
  onHashNavigate?: (nextSection: TSection, nextTab?: TTab) => void;
}) {
  const {
    section,
    setSection,
    workbenchTab,
    setWorkbenchTab,
    isWorkbenchSection,
    projectsLoading,
    projects,
    selectedProject,
    setSelectedProject,
    onHashNavigate,
  } = options;

  useEffect(() => {
    if (typeof window === 'undefined' || projectsLoading) return;
    if (!selectedProject && window.location.hash.includes('project=') && projects.length > 0) return;
    const params = new URLSearchParams();
    params.set('section', section);
    if (selectedProject?.id) params.set('project', selectedProject.id);
    if (isWorkbenchSection) params.set('tab', workbenchTab);
    const nextHash = `#${params.toString()}`;
    const canonicalPath = sectionToCanonicalRoute(section);
    if (window.location.pathname !== canonicalPath || window.location.hash !== nextHash) {
      window.history.pushState(null, '', `${canonicalPath}${nextHash}`);
    }
  }, [section, selectedProject, selectedProject?.id, workbenchTab, isWorkbenchSection, projectsLoading, projects.length]);

  useEffect(() => {
    if (typeof window === 'undefined') return;
    const syncFromHash = () => {
      const mSec = window.location.hash.match(/section=([a-z-]+)/);
      const mTab = window.location.hash.match(/tab=([a-z-]+)/);
      const resolvedSec = mSec?.[1] ?? ROUTE_TO_SECTION[window.location.pathname];
      if (onHashNavigate && resolvedSec) {
        onHashNavigate(resolvedSec as TSection, mTab?.[1] as TTab | undefined);
        return;
      }
      if (resolvedSec) setSection(resolvedSec as TSection);
      if (mTab?.[1]) setWorkbenchTab(mTab[1] as TTab);
    };
    window.addEventListener('popstate', syncFromHash);
    window.addEventListener('hashchange', syncFromHash);
    return () => {
      window.removeEventListener('popstate', syncFromHash);
      window.removeEventListener('hashchange', syncFromHash);
    };
  }, [setSection, setWorkbenchTab, onHashNavigate]);

  useEffect(() => {
    if (typeof window === 'undefined' || selectedProject || projects.length === 0) return;
    const mProj = window.location.hash.match(/project=([^&]+)/);
    if (mProj?.[1]) {
      const found = projects.find(p => p.id === decodeURIComponent(mProj[1]));
      if (found) setSelectedProject(found);
    }
  }, [projects, selectedProject, setSelectedProject]);
}
