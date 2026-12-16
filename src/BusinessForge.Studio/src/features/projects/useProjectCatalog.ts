import {useCallback, useEffect, useRef, useState} from 'react';
import type {ProjectCatalogState} from '../../shared/contracts/studio-authoring';
import {listProjects} from '../../shared/api/session-api';
import type {Session} from '../../shared/api/session-api';
import {createProjectCatalogController} from './project-catalog';
import type {ProjectCatalogController, ProjectCatalogSnapshot} from './project-catalog';

export function useProjectCatalog(
  session: Session,
  onSignOut?: () => void,
  signal?: AbortSignal,
): ProjectCatalogState {
  const onSignOutRef = useRef(onSignOut);
  onSignOutRef.current = onSignOut;

  const [snapshot, setSnapshot] = useState<ProjectCatalogSnapshot>({
    workspaceId: session.workspaceId,
    projects: [],
    loading: true,
    error: null,
  });

  const controllerRef = useRef<ProjectCatalogController | null>(null);
  if (!controllerRef.current) {
    controllerRef.current = createProjectCatalogController({
      listProjects,
      onSignOut: () => onSignOutRef.current?.(),
      onChange: setSnapshot,
    });
  }

  useEffect(() => {
    const controller = controllerRef.current!;
    void controller.setSession(session, signal);
    return () => controller.dispose();
  }, [session, signal]);

  const reload = useCallback((reloadSignal?: AbortSignal) => {
    return controllerRef.current!.reload(reloadSignal ?? signal);
  }, [signal]);

  if (snapshot.workspaceId !== session.workspaceId) {
    return { projects: [], loading: true, error: null, reload };
  }

  return {
    projects: snapshot.projects,
    loading: snapshot.loading,
    error: snapshot.error,
    reload,
  };
}
