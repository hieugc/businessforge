import { memo, useState } from 'react';
import { Handle, Position, type NodeProps } from '@xyflow/react';
import { Badge } from '../../shared/ui/Badge';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import type { ErdNodeData } from './erd-layout';

/**
 * Custom ReactFlow node displaying a Business IR entity, primary key, scalar types,
 * inline field rename (double-click), quick-add field (+), and drag-connect handles.
 */
export const ErdNode = memo(function ErdNode({ data }: NodeProps) {
  const { entity, selected, canEdit, onRenameField, onQuickAddField } = data as ErdNodeData;
  const pk = entity.primaryKey ?? 'Id';
  const [editingField, setEditingField] = useState<string | null>(null);
  const [draftName, setDraftName] = useState('');

  function commitFieldRename(original: string) {
    const trimmed = draftName.trim();
    setEditingField(null);
    if (trimmed && trimmed !== original) {
      onRenameField?.(entity.name, original, trimmed);
    }
  }

  return (
    <div
      className={`bf-erd-node${selected ? ' is-selected' : ''}`}
      data-erd-entity={entity.name}
    >
      <Handle type="target" position={Position.Left} className="bf-erd-handle" />
      <div className="bf-erd-node__header">
        <strong>{entity.name}</strong>
        <div className="flex items-center gap-1.5">
          <Badge tone={selected ? 'info' : 'neutral'}>{entity.fields.length} fields</Badge>
          {canEdit && onQuickAddField && (
            <Button
              size="sm"
              variant="quiet"
              ariaLabel={`Thêm field vào ${entity.name}`}
              label="+"
              onActivate={() => onQuickAddField(entity.name)}
            />
          )}
        </div>
      </div>
      <ul className="bf-erd-node__fields">
        {entity.fields.map((field) => {
          const isPk = field.name === pk;
          const isEditing = editingField === field.name;
          return (
            <li key={field.id ?? field.name} className="bf-erd-node__field">
              {isEditing ? (
                <FormField
                  id={`inline-${entity.name}-${field.name}`}
                  label=""
                  className="min-w-0 flex-1"
                  value={draftName}
                  onValueChange={setDraftName}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter') {
                      e.preventDefault();
                      commitFieldRename(field.name);
                    } else if (e.key === 'Escape') {
                      setEditingField(null);
                    }
                  }}
                />
              ) : canEdit && !isPk && onRenameField ? (
                <span
                  className="bf-erd-node__fname cursor-text"
                  role="button"
                  tabIndex={0}
                  title="Double-click hoặc Enter để đổi tên"
                  onDoubleClick={() => {
                    setEditingField(field.name);
                    setDraftName(field.name);
                  }}
                  onKeyDown={(e) => {
                    if (e.key === 'Enter' || e.key === 'F2') {
                      e.preventDefault();
                      setEditingField(field.name);
                      setDraftName(field.name);
                    }
                  }}
                >
                  {field.name}
                </span>
              ) : (
                <span className="bf-erd-node__fname">
                  {isPk ? '🔑 ' : ''}
                  {field.name}
                </span>
              )}
              <span className="bf-erd-node__meta">
                <code>{field.type}</code>
                {field.required && <span className="bf-erd-flag">REQ</span>}
                {field.unique && <span className="bf-erd-flag is-unique">UQ</span>}
              </span>
            </li>
          );
        })}
      </ul>
      <Handle type="source" position={Position.Right} className="bf-erd-handle" />
    </div>
  );
});
