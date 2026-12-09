import { useEffect, useRef, useState } from 'react';
import type { Project, Session } from '../../shared/api/session-api';
import { GenerationExplorer } from '../../features/generation/GenerationExplorer';
import { FactoryViewsInventory } from '../../features/factory-views/FactoryViewsInventory';
import { TemplateCatalogPanel } from '../../features/template-catalog/TemplateCatalogPanel';
import { ProjectWorkbench } from '../../features/business-definition/ProjectWorkbench';
import { UserGuideWorkbench } from '../../features/guide/UserGuideWorkbench';
import { describeRepositoryBinding } from '../../features/projects/project-catalog';
import { useProjectCatalog } from '../../features/projects/useProjectCatalog';
import { ProjectCreateForm } from '../../features/projects/ProjectCreateForm';
import { ProjectCatalogView } from '../../features/projects/ProjectCatalogView';

export function WorkspaceDashboard({ session, onSignOut }: { session: Session; onSignOut: () => void }) {
  const { projects, loading, error, reload } = useProjectCatalog(session, onSignOut);
  const [selectedProject, setSelectedProject] = useState<Project | null>(null);
  const [showGuide, setShowGuide] = useState(false);
  const slugInputRef = useRef<HTMLInputElement | null>(null);
  const canCreate = ['admin', 'editor'].includes(session.role.toLowerCase());

  useEffect(() => {
    setSelectedProject(null);
  }, [session.workspaceId]);

  if (selectedProject) {
    return (
      <ProjectWorkbench
        session={session}
        project={selectedProject}
        onBack={() => setSelectedProject(null)}
        onSignOut={onSignOut}
      />
    );
  }
  if (showGuide) return <UserGuideWorkbench onBack={() => setShowGuide(false)} />;

  const bindingStatus = describeRepositoryBinding(null);

  return (
    <>
      <section className="hero">
        <p className="eyebrow">WORKSPACE OVERVIEW</p>
        <h1>Projects</h1>
        <p>Workspace: {session.workspaceId} · {session.role}</p>
        <button onClick={() => void reload()} disabled={loading}>Làm mới</button>
        <button type="button" className="button-secondary" onClick={() => setShowGuide(true)}>
          Hướng dẫn (3D)
        </button>
      </section>
      <ProjectCatalogView
        projects={projects}
        loading={loading}
        error={error?.message}
        bindingLabel={bindingStatus.configured ? bindingStatus.binding.value.remoteUrl : bindingStatus.message}
        onRetry={() => void reload()}
        onOpen={setSelectedProject}
        onCreate={canCreate ? () => slugInputRef.current?.focus() : undefined}
      />
      {canCreate && (
        <ProjectCreateForm
          token={session.token}
          workspaceId={session.workspaceId}
          slugInputRef={slugInputRef}
          onCreated={(signal) => reload(signal)}
          onSignOut={onSignOut}
        />
      )}
      <TemplateCatalogPanel token={session.token} />
      <FactoryViewsInventory />
      <GenerationExplorer session={session} onSignOut={onSignOut} />
    </>
  );
}
