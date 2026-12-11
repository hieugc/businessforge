import { useState } from 'react';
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
        <div style={{ display: 'flex', gap: '8px' }}>
          <button type="button" onClick={handleSave}>Lưu Section</button>
          <button type="button" onClick={() => onDelete(draft.id)}>Xoá Section</button>
        </div>
      </div>

      {errors.length > 0 && (
        <div style={{ color: 'var(--bf-color-error)', fontSize: '13px' }}>{errors.join(' ')}</div>
      )}
      {savedMsg && <div style={{ color: 'var(--bf-color-success)', fontSize: '13px' }}>{savedMsg}</div>}

      <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr 1fr', gap: '8px' }}>
        <label style={{ display: 'flex', flexDirection: 'column', gap: '4px', fontSize: '12px' }}>
          Tiêu đề
          <input value={draft.title} onChange={(e) => setDraft({ ...draft, title: e.target.value })} />
        </label>
        <label style={{ display: 'flex', flexDirection: 'column', gap: '4px', fontSize: '12px' }}>
          Danh mục
          <input value={draft.category} onChange={(e) => setDraft({ ...draft, category: e.target.value })} />
        </label>
        <label style={{ display: 'flex', flexDirection: 'column', gap: '4px', fontSize: '12px' }}>
          3D Scene Preset
          <select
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
        <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '6px' }}>
          <strong style={{ fontSize: '13px' }}>Các bước hướng dẫn ({draft.steps.length})</strong>
          <button type="button" onClick={addStep}>+ Thêm bước</button>
        </div>
        {draft.steps.map((step, idx) => (
          <div key={step.id} style={{ display: 'grid', gridTemplateColumns: '1fr 2fr 1fr auto', gap: '6px', marginBottom: '6px' }}>
            <input
              aria-label={`Tiêu đề bước ${idx + 1}`}
              placeholder="Tiêu đề bước"
              value={step.title}
              onChange={(e) => updateStep(idx, { title: e.target.value })}
            />
            <input
              aria-label={`Nội dung bước ${idx + 1}`}
              placeholder="Nội dung chi tiết"
              value={step.detail}
              onChange={(e) => updateStep(idx, { detail: e.target.value })}
            />
            <select
              aria-label={`Node focus bước ${idx + 1}`}
              value={step.focusNodeId ?? ''}
              onChange={(e) => updateStep(idx, { focusNodeId: e.target.value || undefined })}
            >
              <option value="">-- Không focus node --</option>
              {draft.nodes.map((n) => (
                <option key={n.id} value={n.id}>{n.label}</option>
              ))}
            </select>
            <button type="button" onClick={() => removeStep(idx)}>Xoá</button>
          </div>
        ))}
      </div>

      <div>
        <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '6px' }}>
          <strong style={{ fontSize: '13px' }}>3D Nodes ({draft.nodes.length})</strong>
          <button type="button" onClick={addNode}>+ Thêm Node 3D</button>
        </div>
        {draft.nodes.map((node, idx) => (
          <div key={node.id} style={{ display: 'grid', gridTemplateColumns: '1fr 90px 1fr auto', gap: '6px', marginBottom: '6px' }}>
            <input
              aria-label={`Tên node ${idx + 1}`}
              placeholder="Label"
              value={node.label}
              onChange={(e) => updateNode(idx, { label: e.target.value })}
            />
            <input
              aria-label={`Màu node ${idx + 1}`}
              type="color"
              value={node.color}
              onChange={(e) => updateNode(idx, { color: e.target.value })}
            />
            <input
              aria-label={`Mô tả node ${idx + 1}`}
              placeholder="Mô tả"
              value={node.description}
              onChange={(e) => updateNode(idx, { description: e.target.value })}
            />
            <button type="button" onClick={() => removeNode(idx)}>Xoá</button>
          </div>
        ))}
      </div>
    </div>
  );
}
