import { useCallback, useEffect, useState } from 'react';
import { PageHeader } from '../../shared/ui/PageHeader';
import { Tabs } from '../../shared/ui/Tabs';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import {
  agentWorkbenchApi,
  type AgentRecordItem,
  type ImplementationTaskItem,
  type SpecificationTaskItem,
} from '../../shared/api/agent-platform-api';
import { SpecificationFactoryPanel } from './SpecificationFactoryPanel';
import { ImplementationFactoryPanel } from './ImplementationFactoryPanel';
import { AgentManagementPanel } from './AgentManagementPanel';

type WorkbenchTab = 'spec-factory' | 'impl-factory' | 'agents';

const LIFECYCLE_STAGES = [
  'USER REQUEST', 'INTENT ALIGNMENT', 'SPECIFICATION FACTORY', 'ARCHITECTURE ARENA',
  'PROTOTYPE', 'CROSS-MODEL REVIEW', 'SPEC APPROVAL', 'IMPLEMENTATION PLAN',
  'TASK DAG', 'AGENT ASSIGNMENT', 'TOOL IMPLEMENTATION', 'TDD',
  'VERIFICATION', 'INDEPENDENT REVIEW', 'ACCEPTANCE', 'RELEASE',
];

export interface AgentWorkbenchProps {
  token: string;
  projectId: string;
  role: string;
  onSignOut?: () => void;
}

export function AgentWorkbench({ token, projectId, role, onSignOut }: AgentWorkbenchProps) {
  const [tab, setTab] = useState<WorkbenchTab>('spec-factory');
  const [specs, setSpecs] = useState<SpecificationTaskItem[]>([]);
  const [impls, setImpls] = useState<ImplementationTaskItem[]>([]);
  const [agents, setAgents] = useState<AgentRecordItem[]>([]);
  const [handoffSpecId, setHandoffSpecId] = useState<string>('');
  const [loading, setLoading] = useState<boolean>(true);
  const [error, setError] = useState<string | null>(null);

  const normalizedRole = role.toLowerCase();
  const canEdit = normalizedRole === 'admin' || normalizedRole === 'editor';
  const isAdmin = normalizedRole === 'admin';

  const refreshAll = useCallback(async () => {
    setLoading(true);
    try {
      setError(null);
      const [s, i, a] = await Promise.all([
        agentWorkbenchApi.listSpecs(token),
        agentWorkbenchApi.listImpls(token),
        agentWorkbenchApi.listAgents(token),
      ]);
      setSpecs(s);
      setImpls(i);
      setAgents(a);
    } catch (err) {
      if (onSignOut && err instanceof Error && err.message.includes('401')) onSignOut();
      setError(err instanceof Error ? err.message : 'Failed to load Agent Workbench data.');
    } finally {
      setLoading(false);
    }
  }, [onSignOut, token]);

  useEffect(() => {
    void refreshAll();
  }, [refreshAll]);

  return (
    <div style={{ display: 'grid', gap: '16px' }}>
      <PageHeader
        eyebrow="AGENT ORCHESTRATION"
        title="Agent Workbench"
        description="Unified Specification Factory, Implementation Factory, and Agent Management backed by PostgreSQL."
      />
      <div
        aria-label="Unified Agent Lifecycle"
        style={{
          display: 'flex',
          gap: '6px',
          flexWrap: 'wrap',
          padding: '8px 12px',
          borderRadius: '8px',
          border: '1px solid var(--bf-color-border)',
          fontSize: '11px',
        }}
      >
        {LIFECYCLE_STAGES.map((stage, idx) => (
          <span key={stage}>
            <strong>{stage}</strong>
            {idx < LIFECYCLE_STAGES.length - 1 ? ' → ' : ''}
          </span>
        ))}
      </div>

      {error && <StatusMessage kind="error" message={error} />}

      <Tabs
        idBase="agent-workbench-tabs"
        label="Agent Workbench Sections"
        activeId={tab}
        items={[
          { id: 'spec-factory', label: `Specification Factory (${specs.length})` },
          { id: 'impl-factory', label: `Implementation Factory (${impls.length})` },
          { id: 'agents', label: `Agent Management (${agents.length})` },
        ]}
        onChange={setTab}
      />

      {tab === 'spec-factory' && (
        <SpecificationFactoryPanel
          token={token}
          projectId={projectId}
          specs={specs}
          canEdit={canEdit}
          isAdmin={isAdmin}
          onRefresh={refreshAll}
          onHandoffToImpl={id => {
            setHandoffSpecId(id);
            setTab('impl-factory');
          }}
        />
      )}

      {tab === 'impl-factory' && (
        <ImplementationFactoryPanel
          token={token}
          specs={specs}
          impls={impls}
          agents={agents}
          loading={loading}
          loadError={error}
          canEdit={canEdit}
          isAdmin={isAdmin}
          initialSpecId={handoffSpecId}
          onRefresh={refreshAll}
        />
      )}

      {tab === 'agents' && (
        <AgentManagementPanel token={token} agents={agents} canEdit={canEdit} onRefresh={refreshAll} />
      )}
    </div>
  );
}
