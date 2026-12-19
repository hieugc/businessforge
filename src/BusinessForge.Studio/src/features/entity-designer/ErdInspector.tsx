import React, { useId } from 'react';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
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
}

const SCALAR_TYPES = ['uuid', 'string', 'bool', 'byte', 'short', 'int', 'long', 'float', 'double', 'decimal', 'date', 'time', 'datetime', 'bytes'];

export function ErdInspector({
  entities,
  selectedEntity,
  relationships,
  canEdit,
  busy,
  renaming,
  setRenaming,
  onApplyFieldEdit,
  fieldName,
  setFieldName,
  fieldType,
  setFieldType,
  fieldRequired,
  setFieldRequired,
  fieldUnique,
  setFieldUnique,
  onAddField,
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
  relationshipJoinTable,
  setRelationshipJoinTable,
  inverseName,
  setInverseName,
  relationshipNameInput,
  onAddRelationship,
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

          {canEdit && (
            <form className="inline-form field-form" onSubmit={onAddField}>
              <FormField id={`${id}-field`} label="Field" value={fieldName} onValueChange={setFieldName} placeholder="e.g. Email" required />
              <label>
                Type
                <select value={fieldType} onChange={(e) => setFieldType(e.target.value)}>
                  {SCALAR_TYPES.map((type) => (
                    <option key={type}>{type}</option>
                  ))}
                </select>
              </label>
              <label className="check-label">
                <input type="checkbox" checked={fieldRequired} onChange={(e) => setFieldRequired(e.target.checked)} />
                Required
              </label>
              <label className="check-label">
                <input type="checkbox" checked={fieldUnique} onChange={(e) => setFieldUnique(e.target.checked)} />
                Unique
              </label>
              <Button type="submit" disabled={busy || !entities.length} label="Add field" />
            </form>
          )}
        </section>
      ) : null}

      <section className="panel designer-panel">
        <h2>Relationships ({relationships.length})</h2>
        <div className="relationship-list">
          {relationships.map((item) => (
            <div className="relationship-row" key={item.name}>
              <strong>{item.name}</strong>
              <span>{item.from} → {item.to}</span>
              <code>{item.cardinality}</code>
              {item.foreignKey && <span>FK: {dependentEntity(item)}.{item.foreignKey}</span>}
              {item.inverseName && <span>Inverse: {item.inverseName}</span>}
            </div>
          ))}
        </div>
        {canEdit && (
          <form className="relationship-form" onSubmit={onAddRelationship}>
            <FormField
              id={`${id}-relationship`}
              label="Name"
              inputRef={relationshipNameInput}
              value={relationshipName}
              onValueChange={setRelationshipName}
              placeholder="e.g. LeadContacts"
              required
            />
            <div className="form-two">
              <label>
                From
                <select aria-label="From" value={relationshipFrom} onChange={(e) => setRelationshipFrom(e.target.value)} required>
                  {entities.map((entity) => (
                    <option key={entity.name}>{entity.name}</option>
                  ))}
                </select>
              </label>
              <label>
                To
                <select aria-label="To" value={relationshipTo} onChange={(e) => setRelationshipTo(e.target.value)} required>
                  {entities.map((entity) => (
                    <option key={entity.name}>{entity.name}</option>
                  ))}
                </select>
              </label>
            </div>
            <label>
              Cardinality
              <select value={relationshipCardinality} onChange={(e) => setRelationshipCardinality(e.target.value as Relationship['cardinality'])}>
                <option value="oneToOne">One to one</option>
                <option value="oneToMany">One to many</option>
                <option value="manyToOne">Many to one</option>
                <option value="manyToMany">Many to many</option>
              </select>
            </label>
            {relationshipCardinality === 'manyToMany' ? (
              <FormField id={`${id}-join-table`} label="Join table" value={relationshipJoinTable} onValueChange={setRelationshipJoinTable} required />
            ) : (
              <FormField id={`${id}-foreign-key`} label="Foreign key" value={relationshipForeignKey} onValueChange={setRelationshipForeignKey} placeholder="e.g. LeadId" required />
            )}
            <FormField id={`${id}-inverse`} label="Inverse name" value={inverseName} onValueChange={setInverseName} />
            <Button type="submit" disabled={busy || entities.length < 2} label="Add relationship" />
          </form>
        )}
      </section>
    </aside>
  );
}
