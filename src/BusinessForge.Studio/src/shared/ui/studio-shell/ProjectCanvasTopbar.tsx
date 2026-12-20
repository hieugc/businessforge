import { useEffect, useRef, useState } from 'react';
import type { Locale } from '../../preferences/preferences';
import { PreferencesControls } from '../../preferences/PreferencesControls';
import { Badge } from '../Badge';
import { Button } from '../Button';
import type { StudioSection } from './StudioNavigation';

export type ProjectCanvasMode = 'data' | 'rules' | 'flows' | 'ui-api' | 'verify' | 'build-release';

export interface ProjectCanvasTopbarProps {
  projectName: string;
  revisionId?: string | null;
  isDirty: boolean;
  canEdit: boolean;
  busy: boolean;
  loading: boolean;
  canUndo: boolean;
  canRedo: boolean;
  hasParseError: boolean;
  locale: Locale;
  activeMode: ProjectCanvasMode;
  activeSecondarySection?: StudioSection | null;
  jsonOpen?: boolean;
  onBack: () => void;
  onModeChange: (mode: ProjectCanvasMode) => void;
  onOpenJson?: () => void;
  onUndo: () => void;
  onRedo: () => void;
  onReload: () => void;
  onSave: () => void;
  onOpenPalette: () => void;
  onOpenSecondary: (section: StudioSection) => void;
}

const MODES: readonly { id: ProjectCanvasMode; vi: string; en: string }[] = [
  { id: 'data', vi: '1. Dữ liệu', en: '1. Data' },
  { id: 'rules', vi: '2. Tính năng & Luật', en: '2. Features & Rules' },
  { id: 'flows', vi: '3. Luồng & Vòng đời', en: '3. Flows & Lifecycle' },
  { id: 'ui-api', vi: '4. UI & API', en: '4. UI & API' },
  { id: 'verify', vi: '5. Kiểm thử', en: '5. Test & Review' },
  { id: 'build-release', vi: '6. Phát hành', en: '6. Build & Release' },
];

const SECONDARY_TOOLS: readonly { groupVi: string; groupEn: string; items: readonly { id: StudioSection; vi: string; en: string }[] }[] = [
  {
    groupVi: 'Xưởng & Agent',
    groupEn: 'Factory & Agents',
    items: [
      { id: 'spec-factory', vi: 'Xưởng đặc tả', en: 'Specification Factory' },
      { id: 'impl-factory', vi: 'Xưởng triển khai', en: 'Implementation Factory' },
      { id: 'agent-workbench', vi: 'Điều phối Agent', en: 'Agent Workbench' },
      { id: 'agent-evaluation', vi: 'Đánh giá Agent', en: 'Agent Evaluation' },
    ],
  },
  {
    groupVi: 'Kiến trúc & Giao diện',
    groupEn: 'Architecture & UI',
    items: [
      { id: 'architecture-profiles', vi: 'Hồ sơ kiến trúc', en: 'Architecture Profiles' },
      { id: 'templates', vi: 'Mẫu (Templates)', en: 'Template Catalog' },
      { id: 'component-catalog', vi: 'Danh mục Component', en: 'Component Catalog' },
      { id: 'design-system', vi: 'Hệ thiết kế', en: 'Design System' },
    ],
  },
  {
    groupVi: 'Vận hành & Mở rộng',
    groupEn: 'Operations & Surfaces',
    items: [
      { id: 'operations', vi: 'Vận hành & Giám sát', en: 'Operations' },
      { id: 'mcp-host', vi: 'MCP Host', en: 'MCP Host' },
      { id: 'factory', vi: 'Danh mục nhà máy', en: 'Factory Inventory' },
    ],
  },
];

export function ProjectCanvasTopbar({
  projectName,
  revisionId,
  isDirty,
  canEdit,
  busy,
  loading,
  canUndo,
  canRedo,
  hasParseError,
  locale,
  activeMode,
  activeSecondarySection,
  jsonOpen = false,
  onBack,
  onModeChange,
  onOpenJson,
  onUndo,
  onRedo,
  onReload,
  onSave,
  onOpenPalette,
  onOpenSecondary,
}: ProjectCanvasTopbarProps) {
  const isVi = locale === 'vi';
  const [toolsOpen, setToolsOpen] = useState(false);
  const toolsRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!toolsOpen) return;
    function onDocClick(event: MouseEvent) {
      if (toolsRef.current && !toolsRef.current.contains(event.target as Node)) {
        setToolsOpen(false);
      }
    }
    window.addEventListener('mousedown', onDocClick);
    return () => window.removeEventListener('mousedown', onDocClick);
  }, [toolsOpen]);

  return (
    <header className="bf-canvas-topbar" data-tour="project-topbar">
      <div className="bf-canvas-topbar__group">
        <Button
          size="sm"
          variant="quiet"
          icon="arrow-left"
          disabled={busy || loading}
          label="Projects"
          onActivate={onBack}
        />
        <span className="bf-canvas-topbar__sep" aria-hidden="true" />
        <span className="bf-canvas-topbar__project" title={projectName}>{projectName}</span>
        {revisionId && (
          <Badge tone="neutral">{revisionId.slice(0, 8)}</Badge>
        )}
        <Badge tone={isDirty ? 'warning' : 'success'}>
          {isDirty ? (isVi ? 'Chưa lưu' : 'Unsaved') : (isVi ? 'Đã lưu' : 'Saved')}
        </Badge>
      </div>

      <nav className="bf-canvas-seg" aria-label={isVi ? 'Chế độ thiết kế Project' : 'Project workspace modes'}>
        {MODES.map((mode) => {
          const isActive = !activeSecondarySection && activeMode === mode.id;
          return (
            <Button
              key={mode.id}
              size="sm"
              variant={isActive ? 'primary' : 'quiet'}
              className="bf-canvas-seg__btn"
              aria-current={isActive ? 'page' : undefined}
              label={isVi ? mode.vi : mode.en}
              onActivate={() => onModeChange(mode.id)}
            />
          );
        })}
      </nav>

      <div className="bf-canvas-topbar__group">
        <Button
          size="sm"
          variant="quiet"
          icon="search"
          ariaLabel={isVi ? 'Tìm nhanh (⌘K)' : 'Quick search (⌘K)'}
          label=""
          onActivate={onOpenPalette}
        />
        <Button
          size="sm"
          variant="quiet"
          icon="refresh"
          disabled={busy || loading}
          ariaLabel="Reload"
          label=""
          onActivate={onReload}
        />
        {canEdit && (
          <>
            <Button
              size="sm"
              variant="quiet"
              disabled={busy || !canUndo}
              label="↶"
              ariaLabel={isVi ? 'Hoàn tác' : 'Undo'}
              onActivate={onUndo}
            />
            <Button
              size="sm"
              variant="quiet"
              disabled={busy || !canRedo}
              label="↷"
              ariaLabel={isVi ? 'Làm lại' : 'Redo'}
              onActivate={onRedo}
            />
            <Button
              size="sm"
              variant="primary"
              disabled={busy || !isDirty || hasParseError}
              label={isVi ? 'Lưu' : 'Save'}
              onActivate={onSave}
            />
          </>
        )}
        {onOpenJson && (
          <Button
            size="sm"
            variant={jsonOpen ? 'primary' : 'secondary'}
            ariaLabel={isVi ? 'Mở trình sửa JSON' : 'Open JSON source'}
            label="JSON"
            onActivate={onOpenJson}
          />
        )}
        <div className="bf-canvas-tools-anchor" ref={toolsRef}>
          <Button
            size="sm"
            variant={activeSecondarySection ? 'primary' : 'secondary'}
            ariaLabel={isVi ? 'Công cụ mở rộng' : 'More tools'}
            label="⋯"
            onActivate={() => setToolsOpen((prev) => !prev)}
          />
          {toolsOpen && (
            <div className="bf-canvas-tools-popover" role="menu">
              {SECONDARY_TOOLS.map((group) => (
                <div key={group.groupEn}>
                  <div className="bf-canvas-tools-popover__label">
                    {isVi ? group.groupVi : group.groupEn}
                  </div>
                  {group.items.map((item) => (
                    <Button
                      key={item.id}
                      size="sm"
                      variant={activeSecondarySection === item.id ? 'primary' : 'quiet'}
                      className="bf-canvas-tools-popover__item"
                      label={isVi ? item.vi : item.en}
                      onActivate={() => {
                        setToolsOpen(false);
                        onOpenSecondary(item.id);
                      }}
                    />
                  ))}
                </div>
              ))}
              <div className="bf-canvas-tools-popover__prefs">
                <div className="bf-canvas-tools-popover__label">
                  {isVi ? 'Ngôn ngữ & Giao diện' : 'Language & Theme'}
                </div>
                <PreferencesControls />
              </div>
            </div>
          )}
        </div>
      </div>
    </header>
  );
}
