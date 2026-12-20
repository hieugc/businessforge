import { useCallback, useEffect, useId, useMemo, useState } from 'react';
import type { FormEvent } from 'react';
import '@xyflow/react/dist/style.css';
import './app-designer-canvas.css';
import './app-designer-inspector-preview.css';
import {
  Background, Controls, MarkerType, MiniMap, ReactFlow, useNodesState,
  type Connection, type Edge, type Node, type OnNodesChange,
} from '@xyflow/react';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { Button } from '../../shared/ui/Button';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { AppArtboardNode, type AppArtboardNodeData } from './AppArtboardNode';
import { AppDesignerFocusCanvas, type DeviceViewport } from './AppDesignerFocusCanvas';
import { AppDesignerInspector, type InspectorTab } from './AppDesignerInspector';
import { AppDesignerLeftRail, type LeftRailTab } from './AppDesignerLeftRail';
import { AppPrototypeModal } from './AppPrototypeModal';
import { ComponentGalleryView } from './ComponentGalleryView';
import {
  addLayoutRegion,
  addPageCustomSlot,
  duplicateLayoutRegion,
  moveLayoutRegion,
  movePageCustomSlot,
  removeLayoutRegion,
  removePageCustomSlot,
  resolveLayoutRegions,
  type AppUiBlockId,
  type ComponentRegistrySource,
} from './app-component-library';
import { resolveRegionStyle, updateRegionStyle } from './app-layout-styles';
import {
  deriveDefaultScreenflows, deriveDefaultUiDesign,
  removeUiDesignScreenflow,
  upsertUiDesignFormField, upsertUiDesignPage,
  upsertUiDesignScreenflow, upsertUiDesignTableColumn, withUpdatedUiDesign,
  type GeneratedAppUiDesign,
} from './generated-app-designer';

const NODE_TYPES = { appArtboard: AppArtboardNode };

export function AppDesignerHubView({
  model, canEdit, busy, onApplyDraft,
}: {
  model: Record<string, unknown> | null;
  canEdit: boolean;
  busy: boolean;
  onApplyDraft: (nextJson: string) => void;
}) {
  const { locale } = usePreferences();
  const isVi = locale === 'vi';
  const tabsId = useId();
  const design = useMemo(() => deriveDefaultUiDesign(model), [model]);
  const screenflows = useMemo(
    () => design.screenflows ?? deriveDefaultScreenflows(design.pages),
    [design.screenflows, design.pages],
  );

  const [leftOpen, setLeftOpen] = useState(true);
  const [railTab, setRailTab] = useState<LeftRailTab>('pages');
  const [rightOpen, setRightOpen] = useState(true);
  const [canvasView, setCanvasView] = useState<'overview' | 'focus' | 'gallery'>('focus');
  const [device, setDevice] = useState<DeviceViewport>('desktop');
  const [fullscreen, setFullscreen] = useState(false);
  const [showFlow, setShowFlow] = useState(true);
  const [prototypeOpen, setPrototypeOpen] = useState(false);
  const [inspectorTab, setInspectorTab] = useState<InspectorTab>('styles');
  const [selectedPageId, setSelectedPageId] = useState(design.pages[0]?.id ?? '');
  const [selectedBlock, setSelectedBlock] = useState<AppUiBlockId | null>(null);
  const [registryFilter, setRegistryFilter] = useState<'all' | ComponentRegistrySource>('all');
  const [status, setStatus] = useState('');
  const [error, setError] = useState('');

  const [pageTitle, setPageTitle] = useState('');
  const [pageRoute, setPageRoute] = useState('');
  const [fieldLabel, setFieldLabel] = useState('');
  const [colHeader, setColHeader] = useState('');
  const [slotName, setSlotName] = useState('');
  const [brandName, setBrandName] = useState(design.theme.brandName ?? '');
  const [primaryColor, setPrimaryColor] = useState(design.theme.primaryColor);

  const activePage = design.pages.find((p) => p.id === selectedPageId) ?? design.pages[0];
  const activeLayout = activePage ? design.layouts.find((l) => l.id === activePage.layoutId) : undefined;
  const activeRegions = useMemo(
    () => (activePage ? resolveLayoutRegions(design, activePage.layoutId) : []),
    [design, activePage],
  );
  const [flowNodes, setFlowNodes, onFlowNodesChange] = useNodesState<Node<AppArtboardNodeData>>([]);

  const commitDesign = useCallback((next: GeneratedAppUiDesign, msg?: string) => {
    if (!model) return;
    setError('');
    if (msg) setStatus(msg);
    onApplyDraft(JSON.stringify(withUpdatedUiDesign(model, next), null, 2));
  }, [model, onApplyDraft]);

  const handleDropComponent = useCallback((targetPageId: string, blockId: AppUiBlockId) => {
    if (!canEdit || busy) return;
    const page = design.pages.find((p) => p.id === targetPageId) ?? activePage;
    if (!page) return;
    setSelectedPageId(page.id);
    setSelectedBlock(blockId);
    commitDesign(addLayoutRegion(design, page.layoutId, blockId), `Added ${blockId} to ${page.title}`);
  }, [canEdit, busy, design, activePage, commitDesign]);

  const handleDropCustomSlot = useCallback((targetPageId: string, slotId: string) => {
    if (!canEdit || busy) return;
    const page = design.pages.find((p) => p.id === targetPageId) ?? activePage;
    if (!page) return;
    setSelectedPageId(page.id);
    commitDesign(addPageCustomSlot(design, page.id, slotId), `Added ${slotId} to ${page.title}`);
  }, [canEdit, busy, design, activePage, commitDesign]);

  useEffect(() => {
    const posMap = design.artboardPositions ?? {};
    const computed: Node<AppArtboardNodeData>[] = design.pages.map((page, idx) => {
      const layout = design.layouts.find((l) => l.id === page.layoutId);
      return {
        id: page.id,
        type: 'appArtboard',
        position: posMap[page.id] ?? { x: 48 + (idx % 3) * 440, y: 64 + Math.floor(idx / 3) * 420 },
        selected: page.id === activePage?.id,
        data: {
          page,
          shell: layout?.shell ?? 'Sidebar',
          regions: resolveLayoutRegions(design, page.layoutId),
          selected: page.id === activePage?.id,
          selectedBlock: page.id === activePage?.id ? selectedBlock : null,
          mobileFrame: device === 'mobile',
          brandColor: design.theme.primaryColor,
          widgets: design.dashboardWidgets.filter((w) => !page.resourceId || w.resourceId === page.resourceId),
          columns: design.tableColumns.filter((c) => !page.resourceId || c.resourceId === page.resourceId),
          fields: design.formFields.filter((f) => !page.resourceId || f.resourceId === page.resourceId),
          canEdit: canEdit && !busy,
          onSelectBlock: (pid, bid) => {
            setSelectedPageId(pid);
            setSelectedBlock(bid);
          },
          onDropComponent: handleDropComponent,
          onDropCustomSlot: handleDropCustomSlot,
          onMoveCustomSlot: (pid, sid, dir) => commitDesign(movePageCustomSlot(design, pid, sid, dir)),
          onRemoveCustomSlot: (pid, sid) => commitDesign(removePageCustomSlot(design, pid, sid)),
        },
      };
    });
    setFlowNodes((prev) => {
      const prevMap = new Map(prev.map((n) => [n.id, n]));
      return computed.map((n) => (prevMap.get(n.id)?.measured ? { ...n, measured: prevMap.get(n.id)!.measured } : n));
    });
  }, [design, activePage?.id, selectedBlock, device, canEdit, busy, handleDropComponent, handleDropCustomSlot, commitDesign, setFlowNodes]);

  const flowEdges: Edge[] = useMemo(() => {
    if (!showFlow) return [];
    return screenflows.map((sf) => ({
      id: sf.id,
      source: sf.fromPageId,
      target: sf.toPageId,
      label: sf.label || sf.trigger,
      animated: sf.fromPageId === activePage?.id,
      markerEnd: { type: MarkerType.ArrowClosed, color: design.theme.primaryColor },
      style: { stroke: design.theme.primaryColor, strokeWidth: 2 },
      labelStyle: { fontSize: 11, fontWeight: 600, fill: '#0f172a' },
      labelBgStyle: { fill: '#f8fafc', fillOpacity: 0.92 },
      labelBgPadding: [4, 2] as [number, number],
      labelBgBorderRadius: 4,
    }));
  }, [showFlow, screenflows, activePage?.id, design.theme.primaryColor]);

  const handleNodesChange: OnNodesChange<Node<AppArtboardNodeData>> = useCallback((changes) => {
    onFlowNodesChange(changes);
    if (!canEdit || busy) return;
    let nextPos: Record<string, { x: number; y: number }> | null = null;
    for (const c of changes) {
      if (c.type === 'position' && c.position && c.dragging === false) {
        nextPos ??= { ...(design.artboardPositions ?? {}) };
        nextPos[c.id] = c.position;
      }
    }
    if (nextPos) commitDesign({ ...design, artboardPositions: nextPos });
  }, [onFlowNodesChange, canEdit, busy, design, commitDesign]);

  function handleConnect(conn: Connection) {
    if (!canEdit || busy || !conn.source || !conn.target) return;
    const targetPage = design.pages.find((p) => p.id === conn.target);
    const res = upsertUiDesignScreenflow(design, {
      id: `sf-${conn.source}-${conn.target}`,
      fromPageId: conn.source,
      toPageId: conn.target,
      trigger: 'onNavigate',
      label: targetPage ? `→ ${targetPage.title}` : 'Navigate',
    });
    if (!res.ok) { setError(res.error); return; }
    commitDesign(res.design, `Connected Screenflow: ${conn.source} → ${conn.target}`);
  }

  function handleAddPage(e: FormEvent) {
    e.preventDefault();
    if (!canEdit || busy) return;
    const title = pageTitle.trim() || `Screen ${design.pages.length + 1}`;
    const id = `page-${Date.now().toString(36).slice(-4)}`;
    const route = pageRoute.trim() || `/${title.toLowerCase().replace(/[^a-z0-9]+/g, '-')}`;
    const res = upsertUiDesignPage(design, {
      id, title, route, resourceId: activePage?.resourceId ?? '',
      layoutId: design.layouts[0]?.id ?? 'main', actions: [],
    });
    if (!res.ok) { setError(res.error); return; }
    setPageTitle(''); setPageRoute(''); setSelectedPageId(id);
    commitDesign(res.design, `Added Artboard "${title}"`);
  }

  function handleAddField(e: FormEvent) {
    e.preventDefault();
    if (!canEdit || busy || !fieldLabel.trim()) return;
    const key = fieldLabel.trim().toLowerCase().replace(/[^a-z0-9]+/g, '_');
    const res = upsertUiDesignFormField(design, {
      id: `fld-${Date.now().toString(36).slice(-4)}`,
      resourceId: activePage?.resourceId ?? 'Item',
      fieldKey: key, label: fieldLabel.trim(), control: 'Text', required: false,
    });
    if (!res.ok) { setError(res.error); return; }
    setFieldLabel('');
    commitDesign(res.design, 'Added form field.');
  }

  function handleAddColumn(e: FormEvent) {
    e.preventDefault();
    if (!canEdit || busy || !colHeader.trim()) return;
    const key = colHeader.trim().toLowerCase().replace(/[^a-z0-9]+/g, '_');
    const res = upsertUiDesignTableColumn(design, {
      id: `col-${Date.now().toString(36).slice(-4)}`,
      resourceId: activePage?.resourceId ?? 'Item',
      fieldKey: key, header: colHeader.trim(), sortable: true, filterable: false,
    });
    if (!res.ok) { setError(res.error); return; }
    setColHeader('');
    commitDesign(res.design, 'Added table column.');
  }

  if (!model) {
    return (
      <div className="p-6">
        <StatusMessage kind="error" message={isVi ? 'JSON chưa hợp lệ, chưa thể dựng UI Canvas.' : 'Invalid manifest JSON.'} />
      </div>
    );
  }

  return (
    <div className={`bf-app-figma ${fullscreen ? 'is-fullscreen' : ''}`} data-tour="app-designer-figma">
      <div className="bf-app-top-toolbar" role="toolbar" aria-label="App UI Studio Toolbar">
        <div className="bf-app-toolbar-group">
          <Button size="sm" variant={canvasView === 'focus' ? 'primary' : 'quiet'} label={isVi ? 'Page builder' : 'Page builder'} onActivate={() => setCanvasView('focus')} />
          <Button size="sm" variant={canvasView === 'gallery' ? 'primary' : 'quiet'} label="Component gallery" onActivate={() => setCanvasView('gallery')} />
          <Button size="sm" variant={canvasView === 'overview' ? 'primary' : 'quiet'} label={isVi ? 'Tổng quan (Artboards)' : 'Overview'} onActivate={() => setCanvasView('overview')} />
        </div>
        <div className="bf-app-toolbar-group">
          <Button size="sm" variant={device === 'desktop' ? 'primary' : 'quiet'} label="Desktop" onActivate={() => setDevice('desktop')} />
          <Button size="sm" variant={device === 'tablet' ? 'primary' : 'quiet'} label="Tablet" onActivate={() => setDevice('tablet')} />
          <Button size="sm" variant={device === 'mobile' ? 'primary' : 'quiet'} label="Mobile" onActivate={() => setDevice('mobile')} />
        </div>
        <div className="bf-app-toolbar-group">
          {canvasView === 'overview' && (
            <Button size="sm" variant={showFlow ? 'primary' : 'quiet'} label={showFlow ? 'Screenflow: On' : 'Screenflow: Off'} onActivate={() => setShowFlow((v) => !v)} />
          )}
          <Button size="sm" variant="primary" icon="play" label="Play Prototype" onActivate={() => setPrototypeOpen(true)} />
          <Button size="sm" variant={rightOpen ? 'primary' : 'secondary'} label="Inspector" onActivate={() => setRightOpen((v) => !v)} />
          <Button size="sm" variant={fullscreen ? 'primary' : 'secondary'} label={fullscreen ? (isVi ? 'Thu gọn' : 'Exit Fullscreen') : (isVi ? 'Toàn màn hình' : 'Fullscreen')} onActivate={() => setFullscreen((v) => !v)} />
        </div>
      </div>

      {canvasView === 'gallery' ? (
        <ComponentGalleryView
          isVi={isVi}
          canEdit={canEdit && !busy}
          activePageTitle={activePage?.title ?? 'Page'}
          onAddSlot={(slotId) => {
            if (!activePage) return;
            handleDropCustomSlot(activePage.id, slotId);
            setCanvasView('focus');
          }}
        />
      ) : (
      <div className="bf-app-figma__three-pane">
        <AppDesignerLeftRail
          isVi={isVi} canEdit={canEdit} busy={busy} open={leftOpen} railTab={railTab}
          design={design} activePage={activePage} activeLayout={activeLayout}
          activeRegions={activeRegions} selectedBlock={selectedBlock} registryFilter={registryFilter}
          onSelectRailTab={setRailTab} onToggleOpen={() => setLeftOpen((v) => !v)}
          onSelectPage={(pid) => setSelectedPageId(pid)}
          onEnterFocus={(pid) => { setSelectedPageId(pid); setCanvasView('focus'); }}
          onSelectBlock={(bid) => setSelectedBlock(bid)}
          onAddComponent={(bid) => activePage && handleDropComponent(activePage.id, bid)}
          onAddCustomSlot={(slotId) => activePage && handleDropCustomSlot(activePage.id, slotId)}
          onToggleRegionHidden={(bid) => {
            if (!activePage) return;
            const cur = resolveRegionStyle(activeLayout, bid);
            commitDesign(updateRegionStyle(design, activePage.layoutId, bid, { hidden: !cur.hidden }));
          }}
          onRegistryFilterChange={setRegistryFilter}
          onRemoveScreenflow={(edgeId) => commitDesign(removeUiDesignScreenflow(design, edgeId))}
        />

        <div className="bf-app-figma__canvas bf-canvas-grid" role="application" aria-label="App UI Canvas">
          {canvasView === 'focus' && activePage ? (
            <AppDesignerFocusCanvas
              isVi={isVi} canEdit={canEdit} busy={busy} design={design} page={activePage}
              layout={activeLayout} regions={activeRegions} selectedBlock={selectedBlock} device={device}
              onSelectBlock={(bid) => setSelectedBlock(bid)}
              onMoveBlock={(bid, dir) => commitDesign(moveLayoutRegion(design, activePage.layoutId, bid, dir))}
              onDuplicateBlock={(bid) => commitDesign(duplicateLayoutRegion(design, activePage.layoutId, bid))}
              onRemoveBlock={(bid) => { commitDesign(removeLayoutRegion(design, activePage.layoutId, bid)); setSelectedBlock(null); }}
              onDropComponent={(bid) => handleDropComponent(activePage.id, bid)}
              onDropCustomSlot={(slotId) => handleDropCustomSlot(activePage.id, slotId)}
              onMoveCustomSlot={(slotId, dir) => commitDesign(movePageCustomSlot(design, activePage.id, slotId, dir))}
              onRemoveCustomSlot={(slotId) => commitDesign(removePageCustomSlot(design, activePage.id, slotId))}
            />
          ) : (
            <ReactFlow
              nodes={flowNodes} edges={flowEdges} nodeTypes={NODE_TYPES}
              nodesDraggable nodesConnectable={canEdit && !busy}
              onNodesChange={handleNodesChange}
              onNodeClick={(_, node) => setSelectedPageId(node.id)}
              onNodeDoubleClick={(_, node) => { setSelectedPageId(node.id); setCanvasView('focus'); }}
              onConnect={handleConnect} fitView
            >
              <Background gap={18} size={1} />
              <Controls />
              <MiniMap pannable zoomable />
            </ReactFlow>
          )}
        </div>

        {rightOpen && (
          <AppDesignerInspector
            tabsId={tabsId} isVi={isVi} canEdit={canEdit} design={design}
            activePage={activePage} selectedBlock={selectedBlock} inspectorTab={inspectorTab}
            error={error} status={status} pageTitle={pageTitle} pageRoute={pageRoute}
            fieldLabel={fieldLabel} colHeader={colHeader} brandName={brandName}
            primaryColor={primaryColor} slotName={slotName}
            onInspectorTabChange={setInspectorTab} onClearSelectedBlock={() => setSelectedBlock(null)}
            onPageTitleChange={setPageTitle} onPageRouteChange={setPageRoute}
            onFieldLabelChange={setFieldLabel} onColHeaderChange={setColHeader}
            onBrandNameChange={setBrandName} onPrimaryColorChange={setPrimaryColor}
            onSlotNameChange={setSlotName} onAddPage={handleAddPage}
            onAddField={handleAddField} onAddColumn={handleAddColumn}
            onCommitDesign={commitDesign}
          />
        )}
      </div>
      )}

      <AppPrototypeModal
        open={prototypeOpen} design={design} screenflows={screenflows}
        initialPageId={activePage?.id} isVi={isVi} onClose={() => setPrototypeOpen(false)}
      />
    </div>
  );
}
