import type { Project, Session } from '../../shared/api/session-api';
import type { RepositoryBinding, Versioned } from '../../shared/contracts/studio-authoring';
import type { StudioSection } from '../../shared/ui/AppShell';
import { PageHeader } from '../../shared/ui/PageHeader';
import { ArchitectureProfilesView } from '../../features/architecture/ArchitectureProfilesView';
import { FactoryViewsInventory } from '../../features/factory-views/FactoryViewsInventory';
import { ReleasesView } from '../../features/generation/ReleasesView';
import { UserGuideWorkbench } from '../../features/guide/UserGuideWorkbench';
import { RepositoryConnectionsView } from '../../features/projects/RepositoryConnectionsView';
import { ComponentCatalogPanel } from '../../features/template-catalog/ComponentCatalogPanel';
import { DesignSystemShowcase } from '../../features/template-catalog/DesignSystemShowcase';
import { TemplateCatalogPanel } from '../../features/template-catalog/TemplateCatalogPanel';
import { McpHostView } from '../../features/operations/McpHostView';
import { UsersAdminView } from '../../features/users/UsersAdminView';
import { WorkspaceSettingsView } from '../../features/workspaces/WorkspaceSettingsView';
import { PermissionDeniedView } from './NavigationStateViews';

export interface WorkspaceSecondarySectionsProps {
  section: StudioSection;
  session: Session;
  activeProject: Project | null | undefined;
  onBindingChange: (binding: Versioned<RepositoryBinding> | null) => void;
  onBackToOverview: () => void;
  onSignOut: () => void;
}

/**
 * Renders non-workbench Studio sections (catalogs, admin, ops, agent views, and guides)
 * to keep WorkspaceDashboard focused on shell state, navigation, and project lifecycle.
 */
export function WorkspaceSecondarySections({
  section,
  session,
  activeProject,
  onBindingChange,
  onBackToOverview,
  onSignOut,
}: WorkspaceSecondarySectionsProps) {
  return (
    <>
      {section === 'templates' && (
        <>
          <PageHeader
            eyebrow="REUSABLE BUILDING BLOCKS"
            title="Template Catalog"
            description="Tra cứu template được bật cho workspace. Trạng thái rỗng chỉ hiển thị sau khi API tải thành công."
          />
          <div data-tour="template-catalog"><TemplateCatalogPanel token={session.token} /></div>
          <ComponentCatalogPanel />
        </>
      )}

      {section === 'factory' && (
        <>
          <PageHeader
            eyebrow="READ-ONLY INVENTORY"
            title="Factory model / view inventory"
            description="Danh mục descriptor hiện có; các mục inventory không đồng nghĩa với route runtime đã được triển khai."
          />
          <div data-tour="factory-inventory"><FactoryViewsInventory defaultOpen /></div>
        </>
      )}

      {section === 'repositories' && (
        <RepositoryConnectionsView
          session={session}
          projectId={activeProject?.id}
          projectName={activeProject?.name}
          onBindingChange={onBindingChange}
          onSignOut={onSignOut}
        />
      )}

      {section === 'releases' && (
        <ReleasesView
          token={session.token}
          role={session.role}
          projectId={activeProject?.id}
          projectName={activeProject?.name}
          onSignOut={onSignOut}
        />
      )}

      {section === 'users' && session.role === 'Admin' && (
        <UsersAdminView token={session.token} currentUserId={session.userId} onSignOut={onSignOut} />
      )}
      {section === 'users' && session.role !== 'Admin' && (
        <PermissionDeniedView role={session.role} onBack={onBackToOverview} />
      )}

      {section === 'settings' && <WorkspaceSettingsView workspaceId={session.workspaceId} />}

      {section === 'component-catalog' && <ComponentCatalogPanel />}

      {section === 'design-system' && <DesignSystemShowcase />}

      {section === 'mcp-host' && <McpHostView token={session.token} role={session.role} />}

      {section === 'architecture-profiles' && (
        <ArchitectureProfilesView
          token={session.token}
          role={session.role}
          projectId={activeProject?.id}
          projectName={activeProject?.name}
          onSignOut={onSignOut}
        />
      )}

      {section === 'guide' && <div data-tour="feature-guide"><UserGuideWorkbench onBack={onBackToOverview} /></div>}
    </>
  );
}
