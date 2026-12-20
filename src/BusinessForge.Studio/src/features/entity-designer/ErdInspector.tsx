import React, { useId } from 'react';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { formatModelIdentifier, suggestRelationshipDraft } from './erd-layout';
import { dependentEntity } from './model-draft';
import type { Entity, FieldCommand, Relationship } from './model-draft';

export type FieldRename = { entity: string; field: string; next: string };

export interface ErdInspectorProps {
  entities: readonly Entity[];
  selectedEntity: Entity | undefined;
  relationships: readonly Relationship[];
  canEdit: boolean;
  busy: boolean;
  renaming: FieldRename | null;
  setRenaming: (value: FieldRename | null) => void;
  onApplyFieldEdit: (entity: string, field: string, command: FieldCommand) => void;
  fieldName: string;
  setFieldName: (v: string) => void;
  fieldType: string;
  setFieldType: (v: string) => void;
  fieldRequired: boolean;
  setFieldRequired: (v: boolean) => void;
  fieldUnique: boolean;
  setFieldUnique: (v: boolean) => void;
  onAddField: (event: React.FormEvent) => void;
  relationshipName: string;
  setRelationshipName: (v: string) => void;
  relationshipFrom: string;
  setRelationshipFrom: (v: string) => void;
  relationshipTo: string;
  setRelationshipTo: (v: string) => void;
  relationshipCardinality: Relationship['cardinality'];
  setRelationshipCardinality: (v: Relationship['cardinality']) => void;
  relationshipForeignKey: string;
  setRelationshipForeignKey: (v: string) => void;
  relationshipJoinTable: string;
  setRelationshipJoinTable: (v: string) => void;
  inverseName: string;
  setInverseName: (v: string) => void;
  relationshipNameInput: React.RefObject<HTMLInputElement | null>;
  onAddRelationship: (event: React.FormEvent) => void;
  onRemoveRelationship?: (name: string) => void;
  onOpenMermaidCode?: () => void;
}

export function ErdInspector({
  entities,
  selectedEntity,
  relationships,
  canEdit,
  busy,
  renaming,
  setRenaming,
  onApplyFieldEdit,
  relationshipName,
  setRelationshipName,
  relationshipFrom,
  setRelationshipFrom,
  relationshipTo,
  setRelationshipTo,
  relationshipCardinality,
  setRelationshipCardinality,
  relationshipForeignKey,
  setRelationshipForeignKey,
  onAddRelationship,
  onRemoveRelationship,
  onOpenMermaidCode,
}: ErdInspectorProps) {
  const id = useId();

  return (
    <aside className="bf-erd-inspector" aria-label="ERD Inspector">
      {selectedEntity ? (
        <section className="panel designer-panel">
          <div className="entity-title">
            <strong>{selectedEntity.name}</strong>
            <span>{selectedEntity.fields.length} fields</span>
          </div>
          <div className="field-list">
            {selectedEntity.fields.map((field) => (
              <div className="field-row" key={field.id ?? field.name} aria-label={`${selectedEntity.name}.${field.name}`}>
                <span>{field.name}</span>
                <code>{field.type}</code>
                <small>
                  {field.required ? 'Required' : 'Optional'}
                  {field.unique ? ' · Unique' : ''}
                </small>
                {canEdit && renaming?.entity === selectedEntity.name && renaming.field === field.name ? (
                  <form
                    onSubmit={(event) => {
                      event.preventDefault();
                      onApplyFieldEdit(selectedEntity.name, field.name, { kind: 'rename', name: renaming.next });
                    }}
                  >
                    <FormField
                      id={`${id}-rename`}
                      label="Tên field mới"
                      required
                      value={renaming.next}
                      onValueChange={(next) => setRenaming({ ...renaming, next })}
                    />
                    {renaming.next.trim() && formatModelIdentifier(renaming.next) && renaming.next.trim() !== formatModelIdentifier(renaming.next) && (
                      <small className="text-[11px] text-[var(--bf-color-text-muted)]">
                        Chuẩn hóa: <strong>{formatModelIdentifier(renaming.next)}</strong>
                      </small>
                    )}
                    <Button type="submit" disabled={busy} label="Lưu tên" />
                    <Button type="button" onActivate={() => setRenaming(null)} variant="secondary" size="sm" label="Hủy" />
                  </form>
                ) : (
                  canEdit && (
                    <>
                      <Button
                        type="button"
                        disabled={busy}
                        ariaLabel={`Đổi tên ${selectedEntity.name}.${field.name}`}
                        onActivate={() => setRenaming({ entity: selectedEntity.name, field: field.name, next: field.name })}
                        variant="secondary"
                        size="sm"
                        label="Đổi tên"
                      />
                      {(selectedEntity.primaryKey ?? 'Id') !== field.name && (
                        <Button
                          type="button"
                          disabled={busy}
                          ariaLabel={`Đổi Unique ${selectedEntity.name}.${field.name}`}
                          onActivate={() => onApplyFieldEdit(selectedEntity.name, field.name, { kind: 'toggleUnique' })}
                          variant="secondary"
                          size="sm"
                          label={field.unique ? 'Bỏ Unique' : 'Unique'}
                        />
                      )}
                      <Button
                        type="button"
                        disabled={busy}
                        ariaLabel={`Xóa ${selectedEntity.name}.${field.name}`}
                        onActivate={() => onApplyFieldEdit(selectedEntity.name, field.name, { kind: 'remove' })}
                        variant="secondary"
                        size="sm"
                        label="Xóa"
                      />
                    </>
                  )
                )}
              </div>
            ))}
          </div>
        </section>
      ) : null}

      <section className="panel designer-panel">
        <div className="entity-title">
          <h2>Relationships ({relationships.length})</h2>
          {onOpenMermaidCode && (
            <Button size="sm" variant="secondary" label="Mở Mermaid Code" onActivate={onOpenMermaidCode} />
          )}
        </div>
        <div className="relationship-list">
          {relationships.map((item) => (
            <div className="relationship-row" key={item.name}>
              <strong>{item.name}</strong>
              <span>{item.from} → {item.to}</span>
              <code>{item.cardinality}</code>
              {item.foreignKey && <span>FK: {dependentEntity(item)}.{item.foreignKey}</span>}
              {item.inverseName && <span>Inverse: {item.inverseName}</span>}
              {canEdit && onRemoveRelationship && (
                <Button
                  size="sm"
                  variant="quiet"
                  disabled={busy}
                  ariaLabel={`Xóa ${item.name}`}
                  label="Xóa"
                  onActivate={() => onRemoveRelationship(item.name)}
                />
              )}
            </div>
          ))}
        </div>
        {canEdit && entities.length >= 2 && (
          <details className="mt-2">
            <summary className="cursor-pointer text-xs font-semibold">+ Relationship</summary>
            <form className="mt-2 grid gap-2" onSubmit={onAddRelationship}>
              <label className="grid gap-1 text-xs">
                <span>From</span>
                <select
                  className="h-8 rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-surface)] px-2 text-xs"
                  value={relationshipFrom}
                  onChange={(e) => {
                    const nextFrom = e.target.value;
                    setRelationshipFrom(nextFrom);
                    const target = entities.find((item) => item.name === relationshipTo);
                    const suggested = suggestRelationshipDraft(nextFrom, relationshipTo, target);
                    setRelationshipName(suggested.name);
                    setRelationshipForeignKey(suggested.foreignKey);
                  }}
                >
                  {entities.map((item) => <option key={item.name} value={item.name}>{item.name}</option>)}
                </select>
              </label>
              <label className="grid gap-1 text-xs">
                <span>To</span>
                <select
                  className="h-8 rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-surface)] px-2 text-xs"
                  value={relationshipTo}
                  onChange={(e) => {
                    const nextTo = e.target.value;
                    setRelationshipTo(nextTo);
                    const target = entities.find((item) => item.name === nextTo);
                    const suggested = suggestRelationshipDraft(relationshipFrom, nextTo, target);
                    setRelationshipName(suggested.name);
                    setRelationshipForeignKey(suggested.foreignKey);
                  }}
                >
                  {entities.map((item) => <option key={item.name} value={item.name}>{item.name}</option>)}
                </select>
              </label>
              <label className="grid gap-1 text-xs">
                <span>Cardinality</span>
                <select
                  className="h-8 rounded border border-[var(--bf-color-border)] bg-[var(--bf-color-surface)] px-2 text-xs"
                  value={relationshipCardinality}
                  onChange={(e) => setRelationshipCardinality(e.target.value as Relationship['cardinality'])}
                >
                  <option value="oneToMany">oneToMany (1-N)</option>
                  <option value="oneToOne">oneToOne (1-1)</option>
                  <option value="manyToOne">manyToOne (N-1)</option>
                  <option value="manyToMany">manyToMany (N-N)</option>
                </select>
              </label>
              <FormField id={`${id}-rel-name`} label="Tên quan hệ" value={relationshipName} onValueChange={setRelationshipName} placeholder="OrderItems" required />
              <FormField id={`${id}-rel-fk`} label="Foreign Key" value={relationshipForeignKey} onValueChange={setRelationshipForeignKey} placeholder="OrderId" />
              <Button type="submit" size="sm" disabled={busy} label="Tạo quan hệ" />
            </form>
          </details>
        )}
      </section>
    </aside>
  );
}
