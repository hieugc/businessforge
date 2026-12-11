import type { ReactNode } from 'react';

export interface DataTableColumn<T> {
  key: string;
  header: string;
  render: (row: T) => ReactNode;
}

export interface DataTableProps<T> {
  caption: string;
  columns: readonly DataTableColumn<T>[];
  rows: readonly T[];
  rowKey: (row: T) => string;
  emptyMessage?: string;
  hideCaption?: boolean;
}

export function DataTable<T>({
  caption,
  columns,
  rows,
  rowKey,
  emptyMessage = 'Chưa có dữ liệu.',
  hideCaption = false,
}: DataTableProps<T>) {
  if (rows.length === 0) {
    return <p className="muted" role="status">{emptyMessage}</p>;
  }

  return (
    <div style={{ overflowX: 'auto' }}>
      <table aria-label={hideCaption ? caption : undefined} style={{ width: '100%', borderCollapse: 'collapse', fontSize: '14px' }}>
        {!hideCaption && <caption style={{ textAlign: 'left', fontWeight: 600, marginBottom: '8px' }}>{caption}</caption>}
        <thead>
          <tr>
            {columns.map((col) => (
              <th
                key={col.key}
                scope="col"
                style={{ textAlign: 'left', padding: '8px', borderBottom: '1px solid var(--bf-color-border, #dfe5ee)' }}
              >
                {col.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {rows.map((row) => (
            <tr key={rowKey(row)}>
              {columns.map((col) => (
                <td
                  key={col.key}
                  style={{ padding: '8px', borderBottom: '1px solid var(--bf-color-border, #dfe5ee)' }}
                >
                  {col.render(row)}
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}
