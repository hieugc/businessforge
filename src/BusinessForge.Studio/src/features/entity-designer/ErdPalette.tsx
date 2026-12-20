import { useEffect, useId, useState } from 'react';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { Icon } from '../../shared/ui/Icon';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { Tabs } from '../../shared/ui/Tabs';
import { ENTITY_TEMPLATES, FIELD_PRESETS, formatModelIdentifier, type ErdEntityTemplate, type ErdTemplateField } from './erd-layout';
import { ErdCodeEditor } from './ErdCodeEditor';
import { MERMAID_ERD_SAMPLES } from './erd-mermaid';
import type { Entity } from './model-draft';

export interface ErdPaletteProps {
  entities: readonly Entity[];
  selectedEntityName: string;
  canEdit: boolean;
  busy: boolean;
  mode?: 'drag' | 'code';
  onModeChange?: (mode: 'drag' | 'code') => void;
  mermaidCode?: string;
  jsonCode?: string;
  onSelectEntity: (name: string) => void;
  onAddTemplate: (template: ErdEntityTemplate) => void;
  onAddPresetField: (preset: ErdTemplateField) => void;
  onCreateEntity?: (name: string) => void;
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
  mode: controlledMode,
  onModeChange,
  mermaidCode = '',
  jsonCode = '',
  onSelectEntity,
  onAddTemplate,
  onAddPresetField,
  onCreateEntity,
  onAutoLayout,
  onApplyTechnicalCode,
}: ErdPaletteProps) {
  const id = useId();
  const [internalMode, setInternalMode] = useState<'drag' | 'code'>('drag');
  const mode = controlledMode ?? internalMode;
  const [codeLang, setCodeLang] = useState<'mermaid' | 'json'>('mermaid');
  const [codeText, setCodeText] = useState(mermaidCode);
  const [codeError, setCodeError] = useState('');
  const [search, setSearch] = useState('');
  const [newEntityRaw, setNewEntityRaw] = useState('');
  const formattedEntityPreview = formatModelIdentifier(newEntityRaw);
  const filtered = entities.filter((e) => e.name.toLowerCase().includes(search.trim().toLowerCase()));

  useEffect(() => {
    if (mode !== 'code') return;
    setCodeText(codeLang === 'mermaid' ? mermaidCode : jsonCode);
  }, [mode, codeLang, mermaidCode, jsonCode]);

  useEffect(() => {
    if (mode !== 'code' || codeLang !== 'mermaid' || !canEdit || busy || !onApplyTechnicalCode) return;
    if (codeText.trim() === mermaidCode.trim()) return;
    const timer = setTimeout(() => {
      const err = onApplyTechnicalCode('mermaid', codeText);
      setCodeError(err ?? '');
    }, 350);
    return () => clearTimeout(timer);
  }, [mode, codeLang, codeText, mermaidCode, canEdit, busy, onApplyTechnicalCode]);

  function switchMode(next: 'drag' | 'code') {
    setInternalMode(next);
    onModeChange?.(next);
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
    <aside className={mode === 'code' ? 'bf-erd-palette bf-erd-palette--code' : 'bf-erd-palette'} aria-label="ERD Palette">
      {onApplyTechnicalCode && (
        <Tabs
          label="Chế độ bảng công cụ"
          idBase={`${id}-mode`}
          activeId={mode}
          items={[
            { id: 'drag', label: 'Shapes' },
            { id: 'code', label: 'Mermaid Code' },
          ]}
          onChange={switchMode}
        />
      )}

      {mode === 'code' && onApplyTechnicalCode ? (
        <div className="bf-erd-palette__code-section">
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
          <ErdCodeEditor
            lang={codeLang}
            value={codeText}
            entityNames={entities.map((e) => e.name)}
            readOnly={!canEdit || busy}
            ariaLabel={codeLang === 'mermaid' ? 'Mã Mermaid erDiagram' : 'Mã Business IR JSON'}
            onChange={setCodeText}
          />
          {codeLang === 'mermaid' && canEdit && (
            <div className="flex flex-wrap gap-1.5">
              {MERMAID_ERD_SAMPLES.map((sample) => (
                <Button
                  key={sample.id}
                  size="sm"
                  variant="quiet"
                  label={sample.label}
                  onActivate={() => {
                    setCodeText(sample.code);
                    setCodeError('');
                  }}
                />
              ))}
            </div>
          )}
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
        {canEdit && onCreateEntity && (
          <form
            className="flex flex-col gap-1.5"
            onSubmit={(e) => {
              e.preventDefault();
              if (!formattedEntityPreview) return;
              onCreateEntity(formattedEntityPreview);
              setNewEntityRaw('');
            }}
          >
            <div className="flex items-end gap-1.5">
              <FormField
                id={`${id}-new-entity`}
                label="Tạo Entity mới"
                value={newEntityRaw}
                onValueChange={setNewEntityRaw}
                placeholder="vd: order_item → OrderItem"
              />
              <Button type="submit" size="sm" disabled={busy || !formattedEntityPreview} label="+ Entity" />
            </div>
            {newEntityRaw.trim() && formattedEntityPreview && newEntityRaw.trim() !== formattedEntityPreview && (
              <small className="text-[11px] text-[var(--bf-color-text-muted)]">
                Chuẩn hóa: <strong>{formattedEntityPreview}</strong>
              </small>
            )}
          </form>
        )}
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
