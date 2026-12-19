import { useState } from 'react';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import type { GuideNode3D, GuideScenePreset, GuideSection, GuideStep } from './guide-schema';
import { validateGuideSection } from './guide-schema';

interface GuideEditorPanelProps {
  section: GuideSection;
  onSave: (updated: GuideSection) => void;
  onDelete: (id: string) => void;
}

const PRESETS: GuideScenePreset[] = [
  'architecture-layers',
  'entity-flow',
  'pipeline-stages',
  'workspace-hub',
];

export function GuideEditorPanel({ section, onSave, onDelete }: GuideEditorPanelProps) {
  const [draft, setDraft] = useState<GuideSection>(section);
  const [errors, setErrors] = useState<string[]>([]);
  const [savedMsg, setSavedMsg] = useState('');

  function updateStep(idx: number, patch: Partial<GuideStep>) {
    setDraft((prev) => ({
      ...prev,
      steps: prev.steps.map((s, i) => (i === idx ? { ...s, ...patch } : s)),
    }));
  }

  function addStep() {
    setDraft((prev) => ({
      ...prev,
      steps: [
        ...prev.steps,
        { id: `step-${Date.now()}`, title: 'Bước mới', detail: 'Mô tả chi tiết bước hướng dẫn.' },
      ],
    }));
  }

  function removeStep(idx: number) {
    setDraft((prev) => ({
      ...prev,
      steps: prev.steps.filter((_, i) => i !== idx),
    }));
  }

  function addNode() {
    const idx = draft.nodes.length;
    const node: GuideNode3D = {
      id: `node-${Date.now()}`,
      label: `Node ${idx + 1}`,
      color: '#38bdf8',
      position: [idx * 1.6 - 1.6, 0, 0],
      description: 'Mô tả node 3D',
    };
    setDraft((prev) => ({ ...prev, nodes: [...prev.nodes, node] }));
  }

  function updateNode(idx: number, patch: Partial<GuideNode3D>) {
    setDraft((prev) => ({
      ...prev,
      nodes: prev.nodes.map((n, i) => (i === idx ? { ...n, ...patch } : n)),
    }));
  }

  function removeNode(idx: number) {
    setDraft((prev) => ({ ...prev, nodes: prev.nodes.filter((_, i) => i !== idx) }));
  }

  function handleSave() {
    const check = validateGuideSection(draft);
    if (!check.valid) {
      setErrors(check.errors);
      setSavedMsg('');
      return;
    }
    setErrors([]);
    onSave(draft);
    setSavedMsg('Đã lưu thay đổi section.');
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '12px', padding: '12px', border: '1px solid var(--bf-color-border)', borderRadius: '8px', background: 'var(--bf-color-surface)', color: 'var(--bf-color-text)' }}>
      <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
        <strong>Chỉnh sửa Section: {draft.title || '(Chưa đặt tên)'}</strong>
        <div className="flex gap-2">
          <Button size="sm" variant="primary" label="Lưu Section" onActivate={handleSave} />
          <Button size="sm" variant="secondary" label="Xoá Section" onActivate={() => onDelete(draft.id)} />
        </div>
      </div>

      {errors.length > 0 && (
        <div style={{ color: 'var(--bf-color-error)', fontSize: '13px' }}>{errors.join(' ')}</div>
      )}
      {savedMsg && <div style={{ color: 'var(--bf-color-success)', fontSize: '13px' }}>{savedMsg}</div>}

      <div className="grid grid-cols-1 md:grid-cols-3 gap-2">
        <FormField id={`guide-title-${draft.id}`} label="Tiêu đề" value={draft.title} onValueChange={(v) => setDraft({ ...draft, title: v })} />
        <FormField id={`guide-cat-${draft.id}`} label="Danh mục" value={draft.category} onValueChange={(v) => setDraft({ ...draft, category: v })} />
        <label className="flex flex-col gap-1.5 text-sm">
          <span className="font-medium">3D Scene Preset</span>
          <select
            className="w-full rounded-lg border px-3 py-2 text-sm"
            value={draft.scenePreset}
            onChange={(e) => setDraft({ ...draft, scenePreset: e.target.value as GuideScenePreset })}
          >
            {PRESETS.map((p) => (
              <option key={p} value={p}>{p}</option>
            ))}
          </select>
        </label>
      </div>

      <label style={{ display: 'flex', flexDirection: 'column', gap: '4px', fontSize: '12px' }}>
        Tóm tắt hướng dẫn
        <textarea rows={2} value={draft.summary} onChange={(e) => setDraft({ ...draft, summary: e.target.value })} />
      </label>

      <div>
        <div className="flex justify-between items-center mb-1.5">
          <strong className="text-[13px]">Các bước hướng dẫn ({draft.steps.length})</strong>
          <Button size="sm" variant="secondary" label="+ Thêm bước" onActivate={addStep} />
        </div>
        {draft.steps.map((step, idx) => (
          <div key={step.id} className="grid grid-cols-1 md:grid-cols-[1fr_2fr_1fr_auto] gap-2 mb-2 items-end">
            <FormField
              id={`guide-step-title-${idx}`}
              label={`Tiêu đề bước ${idx + 1}`}
              placeholder="Tiêu đề bước"
              value={step.title}
              onValueChange={(v) => updateStep(idx, { title: v })}
            />
            <FormField
              id={`guide-step-detail-${idx}`}
              label={`Nội dung bước ${idx + 1}`}
              placeholder="Nội dung chi tiết"
              value={step.detail}
              onValueChange={(v) => updateStep(idx, { detail: v })}
            />
            <select
              aria-label={`Node focus bước ${idx + 1}`}
              className="rounded-lg border px-2 py-2 text-sm"
              value={step.focusNodeId ?? ''}
              onChange={(e) => updateStep(idx, { focusNodeId: e.target.value || undefined })}
            >
              <option value="">-- Không focus node --</option>
              {draft.nodes.map((n) => (
                <option key={n.id} value={n.id}>{n.label}</option>
              ))}
            </select>
            <Button size="sm" variant="quiet" label="Xoá" onActivate={() => removeStep(idx)} />
          </div>
        ))}
      </div>

      <div>
        <div className="flex justify-between items-center mb-1.5">
          <strong className="text-[13px]">3D Nodes ({draft.nodes.length})</strong>
          <Button size="sm" variant="secondary" label="+ Thêm Node 3D" onActivate={addNode} />
        </div>
        {draft.nodes.map((node, idx) => (
          <div key={node.id} className="grid grid-cols-1 md:grid-cols-[1fr_100px_1fr_auto] gap-2 mb-2 items-end">
            <FormField
              id={`guide-node-label-${idx}`}
              label={`Tên node ${idx + 1}`}
              placeholder="Label"
              value={node.label}
              onValueChange={(v) => updateNode(idx, { label: v })}
            />
            <FormField
              id={`guide-node-color-${idx}`}
              label={`Màu node ${idx + 1}`}
              type="color"
              value={node.color}
              onValueChange={(v) => updateNode(idx, { color: v })}
            />
            <FormField
              id={`guide-node-desc-${idx}`}
              label={`Mô tả node ${idx + 1}`}
              placeholder="Mô tả"
              value={node.description}
              onValueChange={(v) => updateNode(idx, { description: v })}
            />
            <Button size="sm" variant="quiet" label="Xoá" onActivate={() => removeNode(idx)} />
          </div>
        ))}
      </div>
    </div>
  );
}
