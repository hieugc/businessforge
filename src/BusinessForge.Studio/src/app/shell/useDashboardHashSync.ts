import { useEffect } from 'react';

export function readInitialSection<TSection extends string>(fallback: TSection): TSection {
  const m = typeof window !== 'undefined' ? window.location.hash.match(/section=([a-z-]+)/) : null;
  return (m?.[1] as TSection | undefined) ?? fallback;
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
    if (window.location.hash !== nextHash) {
      window.history.pushState(null, '', nextHash);
    }
  }, [section, selectedProject, selectedProject?.id, workbenchTab, isWorkbenchSection, projectsLoading, projects.length]);

  useEffect(() => {
    if (typeof window === 'undefined') return;
    const syncFromHash = () => {
      const mSec = window.location.hash.match(/section=([a-z-]+)/);
      const mTab = window.location.hash.match(/tab=([a-z-]+)/);
      if (onHashNavigate && mSec?.[1]) {
        onHashNavigate(mSec[1] as TSection, mTab?.[1] as TTab | undefined);
        return;
      }
      if (mSec?.[1]) setSection(mSec[1] as TSection);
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
