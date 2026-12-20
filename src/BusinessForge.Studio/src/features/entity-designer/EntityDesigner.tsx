import React, { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import '@xyflow/react/dist/style.css';
import './erd-designer.css';
import { Background, Controls, MiniMap, ReactFlow, useNodesState, type Connection, type Node, type OnNodesChange } from '@xyflow/react';
import { Button } from '../../shared/ui/Button';
import { useToast } from '../../shared/ui/ToastProvider';
import {
  ENTITY_TEMPLATES,
  computeErdAutoLayout,
  ensureUniqueEntityName,
  formatModelIdentifier,
  suggestRelationshipDraft,
  toErdNodesAndEdges,
  type ErdEntityTemplate,
  type ErdNodeData,
  type ErdPositionMap,
  type ErdTemplateField,
} from './erd-layout';
import { ErdInspector, type FieldRename } from './ErdInspector';
import { ErdNode } from './ErdNode';
import { ErdPalette } from './ErdPalette';
import { applyMermaidErdToManifest, manifestToMermaidErd } from './erd-mermaid';
import { parseDraft, type FieldCommand, type ManifestDraft, type ModelEdit, type Relationship } from './model-draft';

export type { FieldRename };

export interface EntityDesignerProps {
  model: ManifestDraft | null;
  visible: boolean;
  canEdit: boolean;
  busy: boolean;
  renaming: FieldRename | null;
  setRenaming: (value: FieldRename | null) => void;
  onEdit: (command: ModelEdit) => boolean;
  onApplyDraft?: (nextJson: string) => void;
}

const NODE_TYPES = { erdEntity: ErdNode };

/**
 * Interactive 3-pane Entity & ERD Designer:
 * - Left: draggable entity templates & quick field presets
 * - Center: @xyflow/react ERD canvas (drag-drop to create, drag nodes to position, connect handles for relationships)
 * - Right: selected entity field & relationship inspector
 */
export function EntityDesigner({
  model,
  visible,
  canEdit,
  busy,
  renaming,
  setRenaming,
  onEdit,
  onApplyDraft,
}: EntityDesignerProps) {
  const { showToast } = useToast();
  const canvasWrapRef = useRef<HTMLDivElement>(null);
  const relationshipNameInput = useRef<HTMLInputElement>(null);

  const [selectedEntityName, setSelectedEntityName] = useState('');
  const [positions, setPositions] = useState<ErdPositionMap>({});
  const [fieldName, setFieldName] = useState('');
  const [fieldType, setFieldType] = useState('string');
  const [fieldRequired, setFieldRequired] = useState(false);
  const [fieldUnique, setFieldUnique] = useState(false);
  const [relationshipName, setRelationshipName] = useState('');
  const [relationshipFrom, setRelationshipFrom] = useState('');
  const [relationshipTo, setRelationshipTo] = useState('');
  const [relationshipCardinality, setRelationshipCardinality] = useState<Relationship['cardinality']>('oneToMany');
  const [relationshipForeignKey, setRelationshipForeignKey] = useState('');
  const [relationshipJoinTable, setRelationshipJoinTable] = useState('');
  const [inverseName, setInverseName] = useState('');
  const [showGrid, setShowGrid] = useState(true);
  const [leftOpen, setLeftOpen] = useState(true);
  const [rightOpen, setRightOpen] = useState(true);
  const [paletteMode, setPaletteMode] = useState<'drag' | 'code'>('drag');

  const entities = useMemo(() => model?.entities ?? [], [model?.entities]);
  const relationships = useMemo(() => model?.relationships ?? [], [model?.relationships]);
  const activeEntityName = entities.some((e) => e.name === selectedEntityName)
    ? selectedEntityName
    : (entities[0]?.name ?? '');
  const selectedEntity = entities.find((e) => e.name === activeEntityName);

  const edges = useMemo(
    () => toErdNodesAndEdges(entities, relationships, {}, '').edges,
    [entities, relationships],
  );
  const [flowNodes, setFlowNodes, onFlowNodesChange] = useNodesState<Node<ErdNodeData>>([]);

  const handleInlineRenameField = useCallback((targetEntity: string, targetField: string, nextName: string) => {
    if (!canEdit || busy) return;
    onEdit({ kind: 'changeField', entity: targetEntity, field: targetField, command: { kind: 'rename', name: nextName } });
  }, [canEdit, busy, onEdit]);

  const handleQuickAddField = useCallback((targetEntity: string) => {
    if (!canEdit || busy) return;
    const target = entities.find((e) => e.name === targetEntity);
    let idx = (target?.fields.length ?? 0) + 1;
    let candidate = `Field${idx}`;
    while (target?.fields.some((f) => f.name.toLowerCase() === candidate.toLowerCase())) {
      idx += 1;
      candidate = `Field${idx}`;
    }
    onEdit({ kind: 'addField', entity: targetEntity, name: candidate, type: 'string', required: false });
    setSelectedEntityName(targetEntity);
  }, [canEdit, busy, entities, onEdit]);

  useEffect(() => {
    const computed = toErdNodesAndEdges(entities, relationships, positions, activeEntityName).nodes;
    setFlowNodes((prev) => {
      const prevMap = new Map(prev.map((n) => [n.id, n]));
      return computed.map((node) => {
        const existing = prevMap.get(node.id);
        const enriched = {
          ...node,
          data: {
            ...node.data,
            canEdit: canEdit && !busy,
            onRenameField: handleInlineRenameField,
            onQuickAddField: handleQuickAddField,
          },
        };
        return existing?.measured ? { ...enriched, measured: existing.measured } : enriched;
      });
    });
  }, [entities, relationships, positions, activeEntityName, canEdit, busy, handleInlineRenameField, handleQuickAddField, setFlowNodes]);

  const handleNodesChange: OnNodesChange<Node<ErdNodeData>> = useCallback((changes) => {
    onFlowNodesChange(changes);
    setPositions((prev) => {
      let next = prev;
      for (const c of changes) {
        if (c.type === 'position' && c.position && c.dragging === false) {
          if (next === prev) next = { ...prev };
          next[c.id] = c.position;
        }
      }
      return next;
    });
  }, [onFlowNodesChange]);

  const mermaidCode = useMemo(() => manifestToMermaidErd(entities, relationships), [entities, relationships]);
  const jsonCode = useMemo(() => (model ? JSON.stringify(model, null, 2) : ''), [model]);

  if (!visible || !model) return null;

  const relationshipFromValue = relationshipFrom || entities[0]?.name || '';
  const relationshipToValue = relationshipTo || entities[1]?.name || '';

  function addFromTemplate(template: ErdEntityTemplate, dropPos?: { x: number; y: number }) {
    if (!canEdit || busy) return;
    const uniqueName = ensureUniqueEntityName(template.defaultName, entities);
    if (onEdit({ kind: 'addEntity', name: uniqueName, fields: [...template.fields] })) {
      setSelectedEntityName(uniqueName);
      if (dropPos) setPositions((prev) => ({ ...prev, [uniqueName]: dropPos }));
    }
  }

  function addPresetField(preset: ErdTemplateField) {
    if (!canEdit || busy || !activeEntityName) return;
    onEdit({ kind: 'addField', entity: activeEntityName, name: preset.name, type: preset.type, required: preset.required, unique: preset.unique });
  }

  function createEntityByName(rawName: string) {
    if (!canEdit || busy) return;
    const formatted = formatModelIdentifier(rawName);
    if (!formatted) return;
    if (onEdit({ kind: 'addEntity', name: formatted })) {
      setSelectedEntityName(formatted);
      showToast({ kind: 'success', message: `Đã tạo Entity ${formatted}` });
    }
  }

  function addField(event: React.FormEvent) {
    event.preventDefault();
    if (!activeEntityName) return;
    const formatted = formatModelIdentifier(fieldName);
    if (!formatted) return;
    if (onEdit({ kind: 'addField', entity: activeEntityName, name: formatted, type: fieldType, required: fieldRequired, unique: fieldUnique })) {
      setFieldName('');
      setFieldUnique(false);
    }
  }

  function applyFieldEdit(entity: string, field: string, command: FieldCommand) {
    if (command.kind === 'rename') {
      const formatted = formatModelIdentifier(command.name);
      if (!formatted) return;
      onEdit({ kind: 'changeField', entity, field, command: { kind: 'rename', name: formatted } });
      return;
    }
    onEdit({ kind: 'changeField', entity, field, command });
  }

  function handleConnect(conn: Connection) {
    if (!canEdit || busy || !conn.source || !conn.target || conn.source === conn.target) return;
    const from = conn.source;
    const to = conn.target;
    const targetEntity = entities.find((e) => e.name === to);
    const suggested = suggestRelationshipDraft(from, to, targetEntity);
    let relName = suggested.name;
    let suffix = 2;
    while (relationships.some((r) => r.name.toLowerCase() === relName.toLowerCase())) {
      relName = `${suggested.name}${suffix}`;
      suffix += 1;
    }
    if (targetEntity && !targetEntity.fields.some((f) => f.name === suggested.foreignKey)) {
      const addedFk = onEdit({
        kind: 'addField',
        entity: to,
        name: suggested.foreignKey,
        type: 'uuid',
        required: true,
        unique: false,
      });
      if (!addedFk) return;
    }
    const created = onEdit({
      kind: 'addRelationship',
      relationship: {
        name: relName,
        from,
        to,
        cardinality: 'oneToMany',
        foreignKey: suggested.foreignKey,
        inverseName: suggested.inverseName,
      },
    });
    if (created) {
      showToast({ kind: 'success', message: `Đã nối ${from} → ${to} (${relName})` });
    }
  }

  function handleDrop(event: React.DragEvent) {
    event.preventDefault();
    event.stopPropagation();
    const tplId = event.dataTransfer.getData('application/bf-erd-template');
    const tpl = ENTITY_TEMPLATES.find((t) => t.id === tplId);
    if (!tpl) return;
    const rect = canvasWrapRef.current?.getBoundingClientRect();
    const dropPos = rect
      ? { x: Math.max(20, Math.round(event.clientX - rect.left - 110)), y: Math.max(20, Math.round(event.clientY - rect.top - 30)) }
      : undefined;
    addFromTemplate(tpl, dropPos);
  }

  function addRelationship(event: React.FormEvent) {
    event.preventDefault();
    if (
      onEdit({
        kind: 'addRelationship',
        relationship: {
          name: relationshipName,
          from: relationshipFromValue,
          to: relationshipToValue,
          cardinality: relationshipCardinality,
          foreignKey: relationshipForeignKey,
          joinTable: relationshipJoinTable,
          inverseName,
        },
      })
    ) {
      setRelationshipName('');
      setRelationshipForeignKey('');
      setRelationshipJoinTable('');
      setInverseName('');
    }
  }

  function handleApplyTechnicalCode(lang: 'mermaid' | 'json', code: string): string | null {
    if (!model || !onApplyDraft || !canEdit || busy) return 'Không thể chỉnh sửa lúc này.';
    if (lang === 'json') {
      const next = parseDraft(code);
      if (!next) return 'JSON không hợp lệ hoặc thiếu mảng entities.';
      onApplyDraft(JSON.stringify(next, null, 2));
      return null;
    }
    const parsedMermaid = applyMermaidErdToManifest(model, code);
    if (!parsedMermaid.ok) return parsedMermaid.error;
    onApplyDraft(JSON.stringify(parsedMermaid.value, null, 2));
    return null;
  }

  function downloadMermaid() {
    const blob = new Blob([mermaidCode], { type: 'text/plain;charset=utf-8' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = 'erd-diagram.mmd';
    a.click();
    URL.revokeObjectURL(url);
  }

  const erdWorkbench = (
    <div className="bf-erd-workbench" data-tour="erd-workbench">
      <div
        className="bf-erd-three-pane"
        data-left-open={leftOpen ? 'true' : 'false'}
        data-right-open={rightOpen ? 'true' : 'false'}
      >
        {leftOpen && (
          <ErdPalette
            entities={entities}
            selectedEntityName={activeEntityName}
            canEdit={canEdit}
            busy={busy}
            mode={paletteMode}
            onModeChange={setPaletteMode}
            mermaidCode={mermaidCode}
            jsonCode={jsonCode}
            onSelectEntity={setSelectedEntityName}
            onCreateEntity={createEntityByName}
            onAddTemplate={(tpl) => addFromTemplate(tpl)}
            onAddPresetField={addPresetField}
            onAutoLayout={() => setPositions(computeErdAutoLayout(entities, {}))}
            onApplyTechnicalCode={onApplyDraft ? handleApplyTechnicalCode : undefined}
          />
        )}

        <div
          ref={canvasWrapRef}
          role="application"
          className={`bf-erd-canvas-wrap${showGrid ? ' bf-canvas-grid' : ''}`}
          aria-label="Interactive ERD Canvas"
          onDragOver={(e) => { e.preventDefault(); e.dataTransfer.dropEffect = 'copy'; }}
          onDrop={handleDrop}
        >
          <div className="bf-erd-floating-bar" role="toolbar" aria-label="Canvas tools">
            <Button
              size="sm"
              variant={leftOpen ? 'primary' : 'secondary'}
              label={leftOpen ? 'Ẩn Trái' : '+ Trái'}
              onActivate={() => setLeftOpen((v) => !v)}
            />
            <Button
              size="sm"
              variant={rightOpen ? 'primary' : 'secondary'}
              label={rightOpen ? 'Inspector' : '+ Inspector'}
              onActivate={() => setRightOpen((v) => !v)}
            />
            <Button
              size="sm"
              variant={showGrid ? 'primary' : 'secondary'}
              label={showGrid ? '# Grid' : 'Grid Off'}
              onActivate={() => setShowGrid((v) => !v)}
            />
            <Button
              size="sm"
              variant="secondary"
              label="Auto-Layout"
              onActivate={() => setPositions(computeErdAutoLayout(entities, {}))}
            />
            <Button
              size="sm"
              variant="quiet"
              label="Export .mmd"
              onActivate={downloadMermaid}
            />
          </div>
          <ReactFlow
            nodes={flowNodes}
            edges={edges}
            nodeTypes={NODE_TYPES}
            nodesDraggable
            nodesConnectable={canEdit && !busy}
            snapToGrid={showGrid}
            snapGrid={[18, 18]}
            onNodesChange={handleNodesChange}
            onNodeClick={(_, node) => setSelectedEntityName(node.id)}
            onConnect={handleConnect}
            fitView
          >
            {showGrid && <Background gap={18} size={1} />}
            <Controls />
            <MiniMap pannable zoomable />
          </ReactFlow>
        </div>

        {rightOpen && (
          <ErdInspector
            entities={entities}
            selectedEntity={selectedEntity}
            relationships={relationships}
            canEdit={canEdit}
            busy={busy}
            renaming={renaming}
            setRenaming={setRenaming}
            onApplyFieldEdit={applyFieldEdit}
            fieldName={fieldName}
            setFieldName={setFieldName}
            fieldType={fieldType}
            setFieldType={setFieldType}
            fieldRequired={fieldRequired}
            setFieldRequired={setFieldRequired}
            fieldUnique={fieldUnique}
            setFieldUnique={setFieldUnique}
            onAddField={addField}
            relationshipName={relationshipName}
            setRelationshipName={setRelationshipName}
            relationshipFrom={relationshipFromValue}
            setRelationshipFrom={setRelationshipFrom}
            relationshipTo={relationshipToValue}
            setRelationshipTo={setRelationshipTo}
            relationshipCardinality={relationshipCardinality}
            setRelationshipCardinality={setRelationshipCardinality}
            relationshipForeignKey={relationshipForeignKey}
            setRelationshipForeignKey={setRelationshipForeignKey}
            relationshipJoinTable={relationshipJoinTable}
            setRelationshipJoinTable={setRelationshipJoinTable}
            inverseName={inverseName}
            setInverseName={setInverseName}
            relationshipNameInput={relationshipNameInput}
            onAddRelationship={addRelationship}
            onRemoveRelationship={(name) => onEdit({ kind: 'removeRelationship', name })}
            onOpenMermaidCode={() => { setLeftOpen(true); setPaletteMode('code'); }}
          />
        )}
      </div>
    </div>
  );

  return erdWorkbench;
}
