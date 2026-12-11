import { useEffect, useState } from 'react';
import { DEFAULT_GUIDE_SECTIONS } from './default-guide-sections';
import {
  deleteGuideSection,
  exportGuideJson,
  importGuideJson,
  reorderGuideSections,
  upsertGuideSection,
} from './guide-schema';
import type { GuideSection, GuideStep } from './guide-schema';
import { startOnboardingTour } from './onboarding-tour';
import { GuideEditorPanel } from './GuideEditorPanel';

const STORAGE_KEY = 'businessforge.studio.userGuide.v1';

function loadInitialSections(): GuideSection[] {
  try {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) return DEFAULT_GUIDE_SECTIONS;
    const parsed = importGuideJson(raw);
    return parsed.ok ? parsed.sections : DEFAULT_GUIDE_SECTIONS;
  } catch {
    return DEFAULT_GUIDE_SECTIONS;
  }
}

export function UserGuideWorkbench({
  onBack,
  initialSectionId,
  onStepChange,
}: {
  onBack?: () => void;
  initialSectionId?: string;
  onStepChange?: (step: GuideStep | undefined) => void;
}) {
  const [sections, setSections] = useState<GuideSection[]>(loadInitialSections);
  const [selectedId, setSelectedId] = useState<string>(
    () => initialSectionId || sections[0]?.id || ''
  );
  const [activeStepIdx, setActiveStepIdx] = useState(0);
  const [editMode, setEditMode] = useState(false);
  const [importText, setImportText] = useState('');
  const [ioMessage, setIoMessage] = useState('');

  useEffect(() => {
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(sections));
    } catch {
      // Ignore storage quota errors in restricted browsers.
    }
  }, [sections]);

  const activeSection = sections.find((s) => s.id === selectedId) ?? sections[0];
  const activeStep = activeSection?.steps[activeStepIdx] ?? activeSection?.steps[0];

  useEffect(() => {
    onStepChange?.(activeStep);
  }, [activeStep, onStepChange]);

  function handleAddSection() {
    const newSec: GuideSection = {
      id: `section-${Date.now()}`,
      order: sections.length + 1,
      title: 'Mục hướng dẫn mới',
      category: 'Tuỳ chỉnh',
      summary: 'Mô tả ngắn cho mục hướng dẫn mới.',
      scenePreset: 'pipeline-stages',
      nodes: [
        { id: `n-${Date.now()}`, label: 'Start', color: '#38bdf8', position: [0, 0, 0], description: 'Điểm bắt đầu' },
      ],
      steps: [{ id: `s-${Date.now()}`, title: 'Bước 1', detail: 'Nhập nội dung hướng dẫn tại đây.' }],
    };
    const next = upsertGuideSection(sections, newSec);
    setSections(next);
    setSelectedId(newSec.id);
    setActiveStepIdx(0);
    setEditMode(true);
  }

  function handleExport() {
    setImportText(exportGuideJson(sections));
    setIoMessage('Đã xuất JSON bộ hướng dẫn vào ô bên dưới.');
  }

  function handleImport() {
    const res = importGuideJson(importText);
    if (!res.ok) {
      setIoMessage(`Lỗi import: ${res.error}`);
      return;
    }
    setSections(res.sections);
    setSelectedId(res.sections[0]?.id ?? '');
    setActiveStepIdx(0);
    setIoMessage('Đã import bộ hướng dẫn thành công.');
  }

  return (
    <div style={{ display: 'flex', flexDirection: 'column', gap: '16px', padding: '16px' }}>
      <header style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
        <div>
          <h2 style={{ margin: 0 }}>Hướng dẫn sử dụng BusinessForge Studio</h2>
          <small>Chọn mục hướng dẫn hoặc bật Chế độ chỉnh sửa để cập nhật nội dung.</small>
        </div>
        <div style={{ display: 'flex', gap: '8px', flexWrap: 'wrap' }}>
          <button type="button" className={editMode ? 'bf-button bf-button--primary bf-button--sm' : 'bf-button bf-button--secondary bf-button--sm'} onClick={() => setEditMode((v) => !v)}>
            {editMode ? 'Thoát Editor' : 'Chế độ chỉnh sửa'}
          </button>
          <button type="button" className="bf-button bf-button--secondary bf-button--sm" onClick={handleAddSection}>+ Thêm Section</button>
          <button
            type="button"
            className="bf-button bf-button--ghost bf-button--sm"
            onClick={() => {
              setSections(DEFAULT_GUIDE_SECTIONS);
              setSelectedId(DEFAULT_GUIDE_SECTIONS[0].id);
              setActiveStepIdx(0);
            }}
          >
            Khôi phục mặc định
          </button>
          {onBack && <button type="button" className="bf-button bf-button--secondary bf-button--sm" onClick={onBack}>Quay lại Workspace</button>}
        </div>
      </header>

      <div className="bf-guide-grid">
        <aside style={{ display: 'flex', flexDirection: 'column', gap: '6px', minWidth: 0 }}>
          {sections.map((sec, idx) => (
            <div
              key={sec.id}
              style={{
                display: 'flex',
                alignItems: 'center',
                gap: '4px',
                padding: '4px',
                borderRadius: '6px',
                border: sec.id === activeSection?.id ? '1px solid var(--bf-color-focus)' : '1px solid var(--bf-color-border)',
                background: sec.id === activeSection?.id ? 'var(--bf-color-selected)' : 'transparent',
              }}
            >
              <div
                role="button"
                tabIndex={0}
                onClick={() => {
                  setSelectedId(sec.id);
                  setActiveStepIdx(0);
                }}
                onKeyDown={(e) => {
                  if (e.key === 'Enter' || e.key === ' ') {
                    e.preventDefault();
                    setSelectedId(sec.id);
                    setActiveStepIdx(0);
                  }
                }}
                style={{
                  flex: 1,
                  textAlign: 'left',
                  padding: '4px',
                  cursor: 'pointer',
                }}
              >
                <div style={{ fontSize: '11px', opacity: 0.7 }}>{sec.category}</div>
                <div style={{ fontWeight: 600, fontSize: '13px' }}>{sec.order}. {sec.title}</div>
              </div>
              {editMode && (
                <div style={{ display: 'flex', flexDirection: 'column', gap: '2px' }}>
                  <button type="button" aria-label={`Di chuyển ${sec.title} lên`} disabled={idx === 0} onClick={() => setSections(reorderGuideSections(sections, idx, idx - 1))}>↑</button>
                  <button type="button" aria-label={`Di chuyển ${sec.title} xuống`} disabled={idx === sections.length - 1} onClick={() => setSections(reorderGuideSections(sections, idx, idx + 1))}>↓</button>
                </div>
              )}
            </div>
          ))}
        </aside>

        <section aria-label="Chi tiết hướng dẫn" style={{ display: 'flex', flexDirection: 'column', gap: '12px', minWidth: 0 }}>
          {activeSection && (
            <>
              <div>
                <h3 style={{ margin: '0 0 4px 0' }}>{activeSection.title}</h3>
                <p style={{ margin: 0, opacity: 0.85 }}>{activeSection.summary}</p>
              </div>

              <div
                style={{
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'space-between',
                  gap: '12px',
                  padding: '14px 16px',
                  borderRadius: '10px',
                  border: '1px solid var(--bf-color-border, #334155)',
                  background: 'var(--bf-color-selected, rgba(56, 189, 248, 0.08))',
                }}
              >
                <div>
                  <strong>User Onboarding Tour (Driver.js)</strong>
                  <p style={{ margin: '4px 0 0 0', fontSize: '13px', opacity: 0.85 }}>
                    Khởi chạy hướng dẫn từng bước trực tiếp trên giao diện Studio (Projects, Workbench, Entity Designer, Graph / ERD, Generation).
                  </p>
                </div>
                <button
                  type="button"
                  className="bf-button bf-button--primary bf-button--sm"
                  onClick={() => {
                    onBack?.();
                    setTimeout(() => startOnboardingTour(document.documentElement.lang === 'en' ? 'en' : 'vi'), 50);
                  }}
                >
                  Bắt đầu Tour
                </button>
              </div>

              {editMode ? (
                <GuideEditorPanel
                  key={activeSection.id}
                  section={activeSection}
                  onSave={(updated) => setSections((prev) => upsertGuideSection(prev, updated))}
                  onDelete={(id) => {
                    const next = deleteGuideSection(sections, id);
                    setSections(next);
                    setSelectedId(next[0]?.id ?? '');
                  }}
                />
              ) : (
                <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))', gap: '10px' }}>
                  {activeSection.steps.map((step, idx) => (
                    <div
                      key={step.id}
                      role="button"
                      tabIndex={0}
                      onClick={() => setActiveStepIdx(idx)}
                      onKeyDown={(e) => {
                        if (e.key === 'Enter' || e.key === ' ') {
                          e.preventDefault();
                          setActiveStepIdx(idx);
                        }
                      }}
                      style={{
                        textAlign: 'left',
                        padding: '10px',
                        borderRadius: '8px',
                        border: idx === activeStepIdx ? '1px solid var(--bf-color-focus)' : '1px solid var(--bf-color-border)',
                        cursor: 'pointer',
                      }}
                    >
                      <strong>{idx + 1}. {step.title}</strong>
                      <p style={{ margin: '6px 0 0 0', fontSize: '13px', opacity: 0.85 }}>{step.detail}</p>
                    </div>
                  ))}
                </div>
              )}

              {editMode && (
                <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', marginTop: '8px' }}>
                  <div style={{ display: 'flex', gap: '8px' }}>
                    <button type="button" onClick={handleExport}>Export JSON</button>
                    <button type="button" onClick={handleImport}>Import JSON</button>
                    {ioMessage && <span style={{ fontSize: '12px' }}>{ioMessage}</span>}
                  </div>
                  <textarea
                    aria-label="JSON bộ hướng dẫn"
                    rows={4}
                    placeholder="Dán JSON bộ hướng dẫn để Import hoặc bấm Export JSON..."
                    value={importText}
                    onChange={(e) => setImportText(e.target.value)}
                  />
                </div>
              )}
            </>
          )}
        </section>
      </div>
    </div>
  );
}
