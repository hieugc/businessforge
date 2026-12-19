import { useId, useState } from 'react';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { Icon } from '../../shared/ui/Icon';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import { ENTITY_TEMPLATES, FIELD_PRESETS, type ErdEntityTemplate, type ErdTemplateField } from './erd-layout';
import type { Entity } from './model-draft';

export interface ErdPaletteProps {
  entities: readonly Entity[];
  selectedEntityName: string;
  canEdit: boolean;
  busy: boolean;
  mermaidCode?: string;
  jsonCode?: string;
  onSelectEntity: (name: string) => void;
  onAddTemplate: (template: ErdEntityTemplate) => void;
  onAddPresetField: (preset: ErdTemplateField) => void;
  onAutoLayout: () => void;
  onApplyTechnicalCode?: (lang: 'mermaid' | 'json', code: string) => string | null;
}

/**
 * Left-hand ERD palette supporting Draw.io drag-and-drop templates AND
 * Mermaid Live-style technical input (Mermaid erDiagram / Business IR JSON).
 */
export function ErdPalette({
  entities,
  selectedEntityName,
  canEdit,
  busy,
  mermaidCode = '',
  jsonCode = '',
  onSelectEntity,
  onAddTemplate,
  onAddPresetField,
  onAutoLayout,
  onApplyTechnicalCode,
}: ErdPaletteProps) {
  const id = useId();
  const [mode, setMode] = useState<'drag' | 'code'>('drag');
  const [codeLang, setCodeLang] = useState<'mermaid' | 'json'>('mermaid');
  const [codeText, setCodeText] = useState(mermaidCode);
  const [codeError, setCodeError] = useState('');
  const [search, setSearch] = useState('');
  const filtered = entities.filter((e) => e.name.toLowerCase().includes(search.trim().toLowerCase()));

  function switchMode(next: 'drag' | 'code') {
    setMode(next);
    if (next === 'code') {
      setCodeError('');
      setCodeText(codeLang === 'mermaid' ? mermaidCode : jsonCode);
    }
  }

  function switchLang(next: 'mermaid' | 'json') {
    setCodeLang(next);
    setCodeError('');
    setCodeText(next === 'mermaid' ? mermaidCode : jsonCode);
  }

  return (
    <aside className="bf-erd-palette" aria-label="ERD Palette">
      {onApplyTechnicalCode && (
        <Tabs
          label="Chế độ bảng công cụ"
          idBase={`${id}-mode`}
          activeId={mode}
          items={[
            { id: 'drag', label: 'Kéo thả' },
            { id: 'code', label: 'Mã kỹ thuật' },
          ]}
          onChange={switchMode}
        />
      )}

      {mode === 'code' && onApplyTechnicalCode ? (
        <div className="bf-erd-palette__section flex flex-col gap-2">
          <Tabs
            label="Ngôn ngữ kỹ thuật"
            idBase={`${id}-lang`}
            activeId={codeLang}
            items={[
              { id: 'mermaid', label: 'Mermaid ERD' },
              { id: 'json', label: 'IR JSON' },
            ]}
            onChange={switchLang}
          />
          <textarea
            aria-label={codeLang === 'mermaid' ? 'Mã Mermaid erDiagram' : 'Mã Business IR JSON'}
            className="w-full min-h-[260px] rounded-md border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] p-2 font-mono text-xs text-[var(--bf-color-text)]"
            value={codeText}
            onChange={(e) => setCodeText(e.target.value)}
            readOnly={!canEdit || busy}
          />
          <StatusMessage kind="error" message={codeError} />
          <div className="flex gap-2">
            <Button
              type="button"
              size="sm"
              variant="secondary"
              label="Sync Canvas"
              onActivate={() => {
                setCodeError('');
                setCodeText(codeLang === 'mermaid' ? mermaidCode : jsonCode);
              }}
            />
            {canEdit && (
              <Button
                type="button"
                size="sm"
                variant="primary"
                disabled={busy}
                label="Áp dụng"
                onActivate={() => {
                  const err = onApplyTechnicalCode(codeLang, codeText);
                  setCodeError(err ?? '');
                }}
              />
            )}
          </div>
        </div>
      ) : (
        <>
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
        </>
      )}
    </aside>
  );
}
