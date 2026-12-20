import type { GeneratedAppUiDesign, UiDesignLayout } from './generated-app-designer';

export type AppUiBlockId =
  | 'app-shell'
  | 'page-header'
  | 'tabs-bar'
  | 'kpi-row'
  | 'filter-bar'
  | 'data-table'
  | 'detail-card'
  | 'form-drawer'
  | 'status-alert'
  | 'empty-state'
  | 'storefront-header'
  | 'category-menu'
  | 'hero-banner'
  | 'product-grid';

export type AppComponentGroup = 'Layout & Shell' | 'Data Display' | 'Forms & Filters' | 'Feedback' | 'Storefront';

export type ComponentRegistrySource =
  | 'shadcn/ui'
  | 'Blocks.so'
  | 'Untitled UI'
  | 'Tremor'
  | 'Coss UI'
  | 'Shadcn Admin'
  | 'Refine';

export const COMPONENT_REGISTRIES: readonly ComponentRegistrySource[] = [
  'shadcn/ui',
  'Refine',
  'Tremor',
  'Blocks.so',
  'Shadcn Admin',
  'Untitled UI',
  'Coss UI',
];

export interface AppComponentCatalogItem {
  readonly id: AppUiBlockId;
  readonly group: AppComponentGroup;
  readonly groupVi: string;
  readonly registry: ComponentRegistrySource;
  readonly license: 'MIT' | 'Apache-2.0';
  readonly label: string;
  readonly labelVi: string;
  readonly description: string;
  readonly descriptionVi: string;
}

export const DEFAULT_STANDARD_REGIONS: readonly AppUiBlockId[] = [
  'app-shell',
  'page-header',
  'kpi-row',
  'filter-bar',
  'data-table',
  'form-drawer',
];

export const APP_COMPONENT_LIBRARY: readonly AppComponentCatalogItem[] = [
  {
    id: 'app-shell',
    group: 'Layout & Shell',
    groupVi: 'Bố cục & Khung',
    registry: 'Shadcn Admin',
    license: 'MIT',
    label: 'App Shell (Nav)',
    labelVi: 'Khung điều hướng (Shell)',
    description: 'Topbar + Sidebar navigation frame',
    descriptionVi: 'Thanh điều hướng trên & bên trái',
  },
  {
    id: 'page-header',
    group: 'Layout & Shell',
    groupVi: 'Bố cục & Khung',
    registry: 'Blocks.so',
    license: 'MIT',
    label: 'Page Header & CTA',
    labelVi: 'Tiêu đề & Nút chính',
    description: 'Title, route breadcrumb, primary button',
    descriptionVi: 'Tiêu đề trang, breadcrumb & nút tạo',
  },
  {
    id: 'tabs-bar',
    group: 'Layout & Shell',
    groupVi: 'Bố cục & Khung',
    registry: 'Coss UI',
    license: 'MIT',
    label: 'Section Tabs',
    labelVi: 'Thanh Tab phân mục',
    description: 'Horizontal sub-view tabs',
    descriptionVi: 'Chuyển nhanh các góc nhìn con',
  },
  {
    id: 'kpi-row',
    group: 'Data Display',
    groupVi: 'Hiển thị dữ liệu',
    registry: 'Tremor',
    license: 'Apache-2.0',
    label: 'KPI Stats Row',
    labelVi: 'Dải thẻ KPI',
    description: 'Summary metrics row',
    descriptionVi: 'Hàng thẻ chỉ số tổng hợp',
  },
  {
    id: 'data-table',
    group: 'Data Display',
    groupVi: 'Hiển thị dữ liệu',
    registry: 'Refine',
    license: 'MIT',
    label: 'Data Table',
    labelVi: 'Bảng dữ liệu',
    description: 'Columns, sample rows & status badges',
    descriptionVi: 'Bảng chuẩn kèm cột, dòng & trạng thái',
  },
  {
    id: 'detail-card',
    group: 'Data Display',
    groupVi: 'Hiển thị dữ liệu',
    registry: 'Untitled UI',
    license: 'MIT',
    label: 'Detail Summary Card',
    labelVi: 'Thẻ chi tiết bản ghi',
    description: 'Key-value record summary card',
    descriptionVi: 'Hiển thị thông tin chi tiết 2 cột',
  },
  {
    id: 'filter-bar',
    group: 'Forms & Filters',
    groupVi: 'Biểu mẫu & Lọc',
    registry: 'shadcn/ui',
    license: 'MIT',
    label: 'Search & Filter Bar',
    labelVi: 'Thanh tìm kiếm & lọc',
    description: 'Search input, status filter & sort',
    descriptionVi: 'Ô tìm kiếm, lọc trạng thái & sắp xếp',
  },
  {
    id: 'form-drawer',
    group: 'Forms & Filters',
    groupVi: 'Biểu mẫu & Lọc',
    registry: 'shadcn/ui',
    license: 'MIT',
    label: 'Create / Edit Form',
    labelVi: 'Form Tạo / Chỉnh sửa',
    description: '2-column form inputs & submit bar',
    descriptionVi: 'Biểu mẫu nhập liệu 2 cột & nút lưu',
  },
  {
    id: 'status-alert',
    group: 'Feedback',
    groupVi: 'Phản hồi & Trạng thái',
    registry: 'shadcn/ui',
    license: 'MIT',
    label: 'Status Banner',
    labelVi: 'Thanh thông báo',
    description: 'Validation or sync status banner',
    descriptionVi: 'Thông báo trạng thái / cảnh báo',
  },
  {
    id: 'empty-state',
    group: 'Feedback',
    groupVi: 'Phản hồi & Trạng thái',
    registry: 'Untitled UI',
    license: 'MIT',
    label: 'Empty State',
    labelVi: 'Trạng thái rỗng',
    description: 'Zero-data illustration & CTA',
    descriptionVi: 'Màn hình khi chưa có dữ liệu',
  },
  {
    id: 'storefront-header',
    group: 'Storefront',
    groupVi: 'Cửa hàng (Storefront)',
    registry: 'Blocks.so',
    license: 'MIT',
    label: 'Storefront Header',
    labelVi: 'Header Cửa hàng',
    description: 'Logo, categories, search bar, cart & login',
    descriptionVi: 'Logo, nút danh mục, tìm kiếm, giỏ hàng & đăng nhập',
  },
  {
    id: 'category-menu',
    group: 'Storefront',
    groupVi: 'Cửa hàng (Storefront)',
    registry: 'shadcn/ui',
    license: 'MIT',
    label: 'Category Mega Menu',
    labelVi: 'Menu Danh mục trái',
    description: 'Vertical product category navigation',
    descriptionVi: 'Danh mục ngành hàng bên trái',
  },
  {
    id: 'hero-banner',
    group: 'Storefront',
    groupVi: 'Cửa hàng (Storefront)',
    registry: 'Blocks.so',
    license: 'MIT',
    label: 'Hero Carousel Banner',
    labelVi: 'Banner Khuyến mãi chính',
    description: 'Hero slider + featured product tabs',
    descriptionVi: 'Banner lớn & tab sản phẩm nổi bật',
  },
  {
    id: 'product-grid',
    group: 'Storefront',
    groupVi: 'Cửa hàng (Storefront)',
    registry: 'Untitled UI',
    license: 'MIT',
    label: 'Product Grid / Deals',
    labelVi: 'Lưới Sản phẩm / Flash Sale',
    description: 'Product cards with price, badge & CTA',
    descriptionVi: 'Thẻ sản phẩm kèm giá, badge giảm giá & nút mua',
  },
];

const VALID_BLOCK_IDS = new Set<string>(APP_COMPONENT_LIBRARY.map((item) => item.id));

export function resolveLayoutRegions(design: GeneratedAppUiDesign, layoutId: string): AppUiBlockId[] {
  const layout = design.layouts.find((item) => item.id === layoutId);
  const valid = (layout?.regions ?? []).filter((r): r is AppUiBlockId => VALID_BLOCK_IDS.has(r));
  return valid.length > 0 ? valid : [...DEFAULT_STANDARD_REGIONS];
}

function updateLayout(
  design: GeneratedAppUiDesign,
  layoutId: string,
  updater: (current: UiDesignLayout) => UiDesignLayout,
): GeneratedAppUiDesign {
  const exists = design.layouts.some((item) => item.id === layoutId);
  const layouts = exists
    ? design.layouts.map((item) => (item.id === layoutId ? updater(item) : item))
    : [
        ...design.layouts,
        updater({
          id: layoutId,
          name: layoutId,
          shell: 'Sidebar',
          regions: [...DEFAULT_STANDARD_REGIONS],
        }),
      ];
  return { ...design, layouts };
}

export function addLayoutRegion(
  design: GeneratedAppUiDesign,
  layoutId: string,
  blockId: AppUiBlockId,
): GeneratedAppUiDesign {
  const current = resolveLayoutRegions(design, layoutId);
  if (current.includes(blockId)) return design;
  return updateLayout(design, layoutId, (layout) => ({
    ...layout,
    regions: [...current, blockId],
  }));
}

export function removeLayoutRegion(
  design: GeneratedAppUiDesign,
  layoutId: string,
  blockId: AppUiBlockId,
): GeneratedAppUiDesign {
  const current = resolveLayoutRegions(design, layoutId);
  const next = current.filter((item) => item !== blockId);
  return updateLayout(design, layoutId, (layout) => ({
    ...layout,
    regions: next,
  }));
}

export function moveLayoutRegion(
  design: GeneratedAppUiDesign,
  layoutId: string,
  blockId: AppUiBlockId,
  direction: 'up' | 'down',
): GeneratedAppUiDesign {
  const current = [...resolveLayoutRegions(design, layoutId)];
  const index = current.indexOf(blockId);
  if (index === -1) return design;
  const target = direction === 'up' ? index - 1 : index + 1;
  if (target < 0 || target >= current.length) return design;
  const [moved] = current.splice(index, 1);
  current.splice(target, 0, moved);
  return updateLayout(design, layoutId, (layout) => ({
    ...layout,
    regions: current,
  }));
}

export function setLayoutShell(
  design: GeneratedAppUiDesign,
  layoutId: string,
  shell: UiDesignLayout['shell'],
): GeneratedAppUiDesign {
  return updateLayout(design, layoutId, (layout) => ({ ...layout, shell }));
}

export function addPageCustomSlot(
  design: GeneratedAppUiDesign,
  pageId: string,
  slotId: string,
): GeneratedAppUiDesign {
  const clean = slotId.trim();
  if (!clean) return design;
  const pages = design.pages.map((p) => {
    if (p.id !== pageId) return p;
    const current = p.customSlots ?? [];
    if (current.includes(clean)) return p;
    return { ...p, customSlots: [...current, clean] };
  });
  const preservedSlots = design.preservedSlots.includes(clean)
    ? design.preservedSlots
    : [...design.preservedSlots, clean];
  return { ...design, pages, preservedSlots };
}

export function removePageCustomSlot(
  design: GeneratedAppUiDesign,
  pageId: string,
  slotId: string,
): GeneratedAppUiDesign {
  const pages = design.pages.map((p) => {
    if (p.id !== pageId) return p;
    const current = p.customSlots ?? [];
    return { ...p, customSlots: current.filter((s) => s !== slotId) };
  });
  return { ...design, pages };
}

export function movePageCustomSlot(
  design: GeneratedAppUiDesign,
  pageId: string,
  slotId: string,
  direction: 'up' | 'down',
): GeneratedAppUiDesign {
  const pages = design.pages.map((p) => {
    if (p.id !== pageId) return p;
    const current = [...(p.customSlots ?? [])];
    const idx = current.indexOf(slotId);
    if (idx === -1) return p;
    const target = direction === 'up' ? idx - 1 : idx + 1;
    if (target < 0 || target >= current.length) return p;
    const [moved] = current.splice(idx, 1);
    current.splice(target, 0, moved);
    return { ...p, customSlots: current };
  });
  return { ...design, pages };
}

export function duplicateLayoutRegion(
  design: GeneratedAppUiDesign,
  layoutId: string,
  blockId: AppUiBlockId,
): GeneratedAppUiDesign {
  const current = [...resolveLayoutRegions(design, layoutId)];
  const index = current.indexOf(blockId);
  if (index === -1) return design;
  current.splice(index + 1, 0, blockId);
  return updateLayout(design, layoutId, (layout) => ({
    ...layout,
    regions: current,
  }));
}
