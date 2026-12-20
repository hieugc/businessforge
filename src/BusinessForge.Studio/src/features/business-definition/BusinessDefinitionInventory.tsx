import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { DataTable } from '../../shared/ui/DataTable';
import { Panel } from '../../shared/ui/Panel';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import type { ManifestDraft } from '../entity-designer/model-draft';
import { compareDeclaredPermissions } from '../review/permission-diff';

export function BusinessRuleInventory({
  rules = [],
  onSelectRule,
}: {
  rules?: readonly unknown[];
  onSelectRule?: (rule: Record<string, unknown>) => void;
}) {
  return <Panel heading="Business rules">
    {rules.length === 0 && <p>No business rules declared.</p>}
    <div className="bf-business-rules">
      {rules.map((value, index) => {
        if (!value || typeof value !== 'object') return null;
        const rule = value as Record<string, unknown>;
        const id = typeof rule.id === 'string' ? rule.id : '';
        if (!id) return null;
        const target = [rule.entityId, rule.fieldId].filter(part => typeof part === 'string').join('.');
        return <article className="bf-business-rule" key={id + ':' + index}>
          <div className="bf-business-rule__heading">
            <h3>{id}</h3>
            <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
              {typeof rule.kind === 'string' && <Badge tone="info">{rule.kind}</Badge>}
              {onSelectRule && <Button size="sm" variant="quiet" label="Edit" onActivate={() => onSelectRule(rule)} />}
            </div>
          </div>
          {target && <code>{target}</code>}
          {typeof rule.message === 'string' && <p>{rule.message}</p>}
        </article>;
      })}
    </div>
  </Panel>;
}

export function DeclaredPermissionInventory({ model }: { model: ManifestDraft }) {
  const result = compareDeclaredPermissions({ project: model.project }, model);
  return <Panel heading="Declared permissions">
    {!result.ok ? <StatusMessage kind="error" message={result.diagnostics.map(item => item.message).join(' ')} /> :
      <DataTable caption="Grants declared in the Business Definition"
        rows={result.value.flatMap(change => change.after ? [change.after] : [])}
        rowKey={grant => JSON.stringify([grant.roleId, grant.featureId, grant.action])}
        emptyMessage="No permissions declared."
        columns={[
          { key: 'role', header: 'Role', render: grant => grant.roleId },
          { key: 'feature', header: 'Feature', render: grant => grant.featureId },
          { key: 'action', header: 'Action', render: grant => grant.action },
          { key: 'scope', header: 'Scope', render: grant => grant.scopeKind === 'owner' ? grant.scopeFieldId : grant.scopeKind },
        ]} />}
  </Panel>;
}
