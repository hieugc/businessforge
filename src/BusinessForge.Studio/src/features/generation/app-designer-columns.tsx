import { Badge } from '../../shared/ui/Badge';
import type { DataTableColumn } from '../../shared/ui/DataTable';
import type {
  UiDesignApiBinding,
  UiDesignDashboardWidget,
  UiDesignFormField,
  UiDesignLayout,
  UiDesignPage,
  UiDesignTableColumn,
} from './generated-app-designer';

/**
 * Column definitions for AP-01..AP-08 DataTables in AppDesignerHubView.
 */
export function buildAppDesignerColumns(isVi: boolean) {
  const pageColumns: DataTableColumn<UiDesignPage>[] = [
    { key: 'id', header: 'ID', render: r => <code>{r.id}</code> },
    { key: 'title', header: isVi ? 'Tiêu đề' : 'Title', render: r => r.title },
    { key: 'route', header: 'Route', render: r => <code>{r.route}</code> },
    { key: 'resource', header: 'Resource', render: r => r.resourceId },
  ];

  const layoutColumns: DataTableColumn<UiDesignLayout>[] = [
    { key: 'id', header: 'ID', render: r => <code>{r.id}</code> },
    { key: 'name', header: isVi ? 'Tên layout' : 'Name', render: r => r.name },
    { key: 'shell', header: 'Shell', render: r => <Badge tone="neutral">{r.shell}</Badge> },
    { key: 'regions', header: 'Regions', render: r => r.regions.join(', ') },
  ];

  const fieldColumns: DataTableColumn<UiDesignFormField>[] = [
    { key: 'resource', header: 'Resource', render: r => r.resourceId },
    { key: 'key', header: 'Field', render: r => <code>{r.fieldKey}</code> },
    { key: 'label', header: 'Label', render: r => r.label },
    { key: 'control', header: 'Control', render: r => <Badge tone="info">{r.control}</Badge> },
  ];

  const tableColumnsMeta: DataTableColumn<UiDesignTableColumn>[] = [
    { key: 'resource', header: 'Resource', render: r => r.resourceId },
    { key: 'key', header: 'Field', render: r => <code>{r.fieldKey}</code> },
    { key: 'header', header: 'Header', render: r => r.header },
    { key: 'flags', header: 'Capabilities', render: r => `${r.sortable ? 'Sort ' : ''}${r.filterable ? 'Filter' : ''}` },
  ];

  const widgetColumns: DataTableColumn<UiDesignDashboardWidget>[] = [
    { key: 'id', header: 'ID', render: r => <code>{r.id}</code> },
    { key: 'title', header: 'Title', render: r => r.title },
    { key: 'kind', header: 'Kind', render: r => <Badge tone="info">{r.kind}</Badge> },
    { key: 'resource', header: 'Resource', render: r => r.resourceId },
  ];

  const bindingColumns: DataTableColumn<UiDesignApiBinding>[] = [
    { key: 'resource', header: 'Resource', render: r => r.resourceId },
    { key: 'method', header: 'Method', render: r => <Badge tone="neutral">{r.method}</Badge> },
    { key: 'path', header: 'Path', render: r => <code>{r.path}</code> },
    { key: 'perm', header: 'Permission', render: r => <code>{r.permission}</code> },
  ];

  return { pageColumns, layoutColumns, fieldColumns, tableColumnsMeta, widgetColumns, bindingColumns };
}
