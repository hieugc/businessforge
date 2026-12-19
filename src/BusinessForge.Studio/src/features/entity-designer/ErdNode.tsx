import { memo } from 'react';
import { Handle, Position, type NodeProps } from '@xyflow/react';
import { Badge } from '../../shared/ui/Badge';
import type { ErdNodeData } from './erd-layout';

/**
 * Custom ReactFlow node displaying a Business IR entity, primary key, scalar types, and unique/required flags.
 */
export const ErdNode = memo(function ErdNode({ data }: NodeProps) {
  const { entity, selected } = data as ErdNodeData;
  const pk = entity.primaryKey ?? 'Id';

  return (
    <div
      className={`bf-erd-node${selected ? ' is-selected' : ''}`}
      data-erd-entity={entity.name}
    >
      <Handle type="target" position={Position.Left} className="bf-erd-handle" />
      <div className="bf-erd-node__header">
        <strong>{entity.name}</strong>
        <Badge tone={selected ? 'info' : 'neutral'}>{entity.fields.length} fields</Badge>
      </div>
      <ul className="bf-erd-node__fields">
        {entity.fields.map((field) => (
          <li key={field.id ?? field.name} className="bf-erd-node__field">
            <span className="bf-erd-node__fname">
              {field.name === pk ? '🔑 ' : ''}
              {field.name}
            </span>
            <span className="bf-erd-node__meta">
              <code>{field.type}</code>
              {field.required && <span className="bf-erd-flag">REQ</span>}
              {field.unique && <span className="bf-erd-flag is-unique">UQ</span>}
            </span>
          </li>
        ))}
      </ul>
      <Handle type="source" position={Position.Right} className="bf-erd-handle" />
    </div>
  );
});
