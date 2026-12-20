import type { AppUiBlockId } from './app-component-library';
import type {
  GeneratedAppUiDesign,
  LayoutSpacingPreset,
  RegionSpan,
  UiDesignLayout,
  UiDesignRegionStyle,
  UiDesignTheme,
} from './generated-app-designer';

export interface ResolvedLayoutStyle {
  layoutMode: 'stack' | 'grid';
  columns: 1 | 2 | 3 | 4;
  gap: LayoutSpacingPreset;
  padding: LayoutSpacingPreset;
}

const GAP_PX: Record<LayoutSpacingPreset, number> = { compact: 8, normal: 14, spacious: 22 };
const PAD_PX: Record<LayoutSpacingPreset, number> = { compact: 10, normal: 16, spacious: 24 };
const RADIUS_PX: Record<NonNullable<UiDesignTheme['radius']>, number> = {
  sharp: 2,
  rounded: 8,
  pill: 16,
};

export function resolveLayoutStyle(layout: UiDesignLayout | undefined): ResolvedLayoutStyle {
  return {
    layoutMode: layout?.layoutMode ?? 'stack',
    columns: layout?.columns ?? 2,
    gap: layout?.gap ?? 'normal',
    padding: layout?.padding ?? 'normal',
  };
}

export function resolveRegionStyle(
  layout: UiDesignLayout | undefined,
  blockId: AppUiBlockId,
): Required<UiDesignRegionStyle> {
  const raw = layout?.regionStyles?.[blockId];
  return {
    span: raw?.span ?? 'full',
    hidden: raw?.hidden ?? false,
  };
}

export function updateLayoutStyle(
  design: GeneratedAppUiDesign,
  layoutId: string,
  patch: Partial<Pick<UiDesignLayout, 'layoutMode' | 'columns' | 'gap' | 'padding'>>,
): GeneratedAppUiDesign {
  const exists = design.layouts.some((l) => l.id === layoutId);
  const layouts = exists
    ? design.layouts.map((l) => (l.id === layoutId ? { ...l, ...patch } : l))
    : [...design.layouts, { id: layoutId, name: layoutId, shell: 'Sidebar' as const, regions: [], ...patch }];
  return { ...design, layouts };
}

export function updateRegionStyle(
  design: GeneratedAppUiDesign,
  layoutId: string,
  blockId: AppUiBlockId,
  patch: Partial<UiDesignRegionStyle>,
): GeneratedAppUiDesign {
  const layouts = design.layouts.map((l) => {
    if (l.id !== layoutId) return l;
    const prev = l.regionStyles?.[blockId] ?? {};
    return {
      ...l,
      regionStyles: {
        ...(l.regionStyles ?? {}),
        [blockId]: { ...prev, ...patch },
      },
    };
  });
  return { ...design, layouts };
}

export function updateThemeTokens(
  design: GeneratedAppUiDesign,
  patch: Partial<Pick<UiDesignTheme, 'radius' | 'density' | 'colorMode' | 'primaryColor' | 'brandName'>>,
): GeneratedAppUiDesign {
  const radiusPx = patch.radius ? RADIUS_PX[patch.radius] : design.theme.radiusPx;
  return {
    ...design,
    theme: {
      ...design.theme,
      ...patch,
      radiusPx,
    },
  };
}

export function layoutCssVars(layout: UiDesignLayout | undefined, theme: UiDesignTheme) {
  const style = resolveLayoutStyle(layout);
  return {
    gapPx: GAP_PX[style.gap],
    paddingPx: PAD_PX[style.padding],
    radiusPx: theme.radius ? RADIUS_PX[theme.radius] : theme.radiusPx,
    columns: style.layoutMode === 'grid' ? style.columns : 1,
  };
}

export function spanToGridColumn(span: RegionSpan, columns: number): string {
  if (columns <= 1 || span === 'full') return '1 / -1';
  if (span === 'half') return `span ${Math.max(1, Math.ceil(columns / 2))}`;
  return 'span 1';
}
