import { useId, useState } from 'react';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { Icon } from '../../shared/ui/Icon';
import { ENTITY_TEMPLATES, FIELD_PRESETS, type ErdEntityTemplate, type ErdTemplateField } from './erd-layout';
import type { Entity } from './model-draft';

export interface ErdPaletteProps {
  entities: readonly Entity[];
  selectedEntityName: string;
  canEdit: boolean;
  busy: boolean;
  onSelectEntity: (name: string) => void;
  onAddTemplate: (template: ErdEntityTemplate) => void;
  onAddPresetField: (preset: ErdTemplateField) => void;
  onAutoLayout: () => void;
}

/**
 * Left-hand ERD palette supporting drag-and-drop entity templates onto the canvas,
 * entity selection, quick field presets, and auto-layout.
 */
export function ErdPalette({
  entities,
  selectedEntityName,
  canEdit,
  busy,
  onSelectEntity,
  onAddTemplate,
  onAddPresetField,
  onAutoLayout,
}: ErdPaletteProps) {
  const id = useId();
  const [search, setSearch] = useState('');
  const filtered = entities.filter((e) => e.name.toLowerCase().includes(search.trim().toLowerCase()));

  return (
    <aside className="bf-erd-palette" aria-label="ERD Palette">
      <div className="bf-erd-palette__section">
        <div className="bf-erd-palette__heading">
          <strong>Thực thể ({entities.length})</strong>
          <Button type="button" size="sm" variant="secondary" label="Sắp xếp" onActivate={onAutoLayout} />
        </div>
        <FormField id={`${id}-search`} label="Tìm entity" value={search} onValueChange={setSearch} placeholder="Lọc theo tên…" />
        <div className="bf-erd-entity-pills">
          {filtered.map((entity) => (
            <Button
              key={entity.name}
              type="button"
              size="sm"
              variant={entity.name === selectedEntityName ? 'primary' : 'secondary'}
              label={`${entity.name} (${entity.fields.length})`}
              onActivate={() => onSelectEntity(entity.name)}
            />
          ))}
        </div>
      </div>

      {canEdit && (
        <div className="bf-erd-palette__section">
          <strong>Kéo thả mẫu Entity vào canvas</strong>
          <div className="bf-erd-template-list">
            {ENTITY_TEMPLATES.map((tpl) => (
              <div
                key={tpl.id}
                role="group"
                aria-label={tpl.label}
                className="bf-erd-template-card"
                draggable={!busy}
                onDragStart={(e) => {
                  e.dataTransfer.setData('application/bf-erd-template', tpl.id);
                  e.dataTransfer.effectAllowed = 'copy';
                }}
              >
                <div className="bf-erd-template-card__copy">
                  <Icon name="layers" size={16} />
                  <div>
                    <strong>{tpl.label}</strong>
                    <small>{tpl.description}</small>
                  </div>
                </div>
                <Button
                  type="button"
                  size="sm"
                  variant="secondary"
                  disabled={busy}
                  label="+ Thêm"
                  onActivate={() => onAddTemplate(tpl)}
                />
              </div>
            ))}
          </div>
        </div>
      )}

      {canEdit && selectedEntityName && (
        <div className="bf-erd-palette__section">
          <strong>Thêm nhanh trường vào {selectedEntityName}</strong>
          <div className="bf-erd-entity-pills">
            {FIELD_PRESETS.map((preset) => (
              <Button
                key={preset.name}
                type="button"
                size="sm"
                variant="secondary"
                disabled={busy}
                label={`+ ${preset.name}`}
                onActivate={() => onAddPresetField(preset)}
              />
            ))}
          </div>
        </div>
      )}
    </aside>
  );
}
