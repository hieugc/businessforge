import type { ProjectCanvasMode } from '../../shared/ui/studio-shell/ProjectCanvasTopbar';

export type WorkbenchTab =
  | 'model'
  | 'features'
  | 'rules'
  | 'permissions'
  | 'graph'
  | 'lifecycle'
  | 'impact'
  | 'app-designer'
  | 'api'
  | 'testing'
  | 'diff'
  | 'review'
  | 'generation'
  | 'releases'
  | 'json';

export type ActiveWorkbenchTab = Exclude<WorkbenchTab, 'json'>;

/**
 * Normalizes legacy and current workbench tab identifiers, flagging `?tab=json`
 * so the shared JSON modal opens without treating JSON as a workflow step.
 */
export function resolveWorkbenchTab(
  tab: WorkbenchTab,
  canEdit: boolean,
): { activeTab: ActiveWorkbenchTab; openJson: boolean } {
  if (tab === 'json') {
    return { activeTab: 'model', openJson: true };
  }
  if (tab === 'testing' && !canEdit) {
    return { activeTab: 'diff', openJson: false };
  }
  return { activeTab: tab, openJson: false };
}

/**
 * Maps a workbench sub-tab to its parent 6-step App Completion Flow mode.
 */
export function tabToMode(tab: ActiveWorkbenchTab): ProjectCanvasMode {
  if (tab === 'features' || tab === 'rules' || tab === 'permissions') return 'rules';
  if (tab === 'graph' || tab === 'lifecycle' || tab === 'impact') return 'flows';
  if (tab === 'app-designer' || tab === 'api') return 'ui-api';
  if (tab === 'testing' || tab === 'diff' || tab === 'review') return 'verify';
  if (tab === 'generation' || tab === 'releases') return 'build-release';
  return 'data';
}

/**
 * Returns the default sub-tab when switching to a top-level flow step.
 */
export function modeToDefaultTab(mode: ProjectCanvasMode, canEdit = true): ActiveWorkbenchTab {
  if (mode === 'rules') return 'features';
  if (mode === 'flows') return 'graph';
  if (mode === 'ui-api') return 'app-designer';
  if (mode === 'verify') return canEdit ? 'testing' : 'diff';
  if (mode === 'build-release') return 'generation';
  return 'model';
}
