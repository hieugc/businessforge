import React, { useEffect, useState } from 'react';
import { ApiError, createApiClient, type Forge_template_validationTemplate, type Page } from './generated/api-client';
import { queries } from './generated/queries';
import { CreateForm } from './CreateForm';
import { Button } from '../../shared/ui/Button';

export function TemplateCatalogPanel({token}: {token: string}) {
  const [open, setOpen] = useState(false);
  return <details className="panel" onToggle={event => setOpen(event.currentTarget.open)}>
    <summary>Danh mục Template</summary>
    {open && <Catalog key={token} token={token} />}
  </details>;
}

function Catalog({token}: {token: string}) {
  const [page, setPage] = useState<Page<Forge_template_validationTemplate> | null>(null);
  const [number, setNumber] = useState(1);
  const [refresh, setRefresh] = useState(0);
  const [busy, setBusy] = useState(true);
  const [message, setMessage] = useState('');
  const query = queries.find(item => item.entity === 'Template');
  useEffect(() => {
    if (!query) return;
    const ctrl = new AbortController();
    setBusy(true);
    setMessage('');
    createApiClient('', () => token)
      .request<Page<Forge_template_validationTemplate>>(query.path + '?page=' + number, {}, ctrl.signal)
      .then(data => { if (!ctrl.signal.aborted) setPage(data); })
      .catch(error => {
        if (ctrl.signal.aborted) return;
        setPage(null);
        setMessage(error instanceof ApiError && error.status === 404 ? 'Danh mục Template chưa được bật cho môi trường này.' :
          error instanceof ApiError && error.status === 403 ? 'Danh mục không thuộc workspace hiện tại.' :
          'Không tải được Danh mục Template.');
      })
      .finally(() => { if (!ctrl.signal.aborted) setBusy(false); });
    return () => ctrl.abort();
  }, [token, query, number, refresh]);

  if (!query) return <p>Không có định nghĩa Danh mục Template.</p>;
  return <section>
    <h2>Template</h2>
    {busy && <p role="status">Đang tải…</p>}
    {message && <p role="alert">{message}</p>}
    {page?.canCreate && <CreateForm route={query.path} token={token} onCreated={() => setRefresh(n => n + 1)} />}
    {page && <>
      {page.items.length > 0 ? <ul aria-label="Danh sách Template">
        {page.items.map(item => <li key={item.id}><strong>{item.name}</strong> · {item.version}
          {item.description && <p>{item.description}</p>}</li>)}
      </ul> : <p>Chưa có Template.</p>}
      <p>Trang {page.page} · {page.total} Template</p>
      <div className="flex items-center gap-2 mt-2">
        <Button variant="secondary" size="sm" disabled={busy || number <= 1} label="Trang trước" onActivate={() => setNumber(n => n - 1)} />
        <Button variant="secondary" size="sm" disabled={busy || number * page.pageSize >= page.total} label="Trang sau" onActivate={() => setNumber(n => n + 1)} />
      </div>
    </>}
  </section>;
}
