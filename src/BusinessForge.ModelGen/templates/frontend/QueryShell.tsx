import React, { useEffect, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { resources } from './generated/resources';
import { queries } from './generated/queries';
import { details } from './generated/details';
import { ApiError, createApiClient, type Page as ApiPage } from './generated/api-client';
import { extensionBindings } from './generated/extension-bindings';
import { resolveExtension } from './extension-contracts';
import { ExtensionBoundary } from './extensionRegistry';

type Page = ApiPage<Record<string,unknown>>;
type Route = { featureId: string; id?: string; create?: true; edit?: true };
const createPaths: readonly string[] = [];
type EditOperation = {readFeatureId:string;fields:readonly {name:string;wireName:string;required:boolean}[]};
const editOperations: readonly EditOperation[] = [];
function readRoute(): Route | null {
  const hash = window.location.hash;
  if (!hash || hash === '#/') return {featureId:queries[0]?.featureId ?? ''};
  const match = /^#\/resources\/([^/]+)(?:\/([^/]+)(\/edit)?)?$/.exec(hash);
  if (!match) return null;
  try {
    const featureId = decodeURIComponent(match[1]);
    const id = match[2] ? decodeURIComponent(match[2]) : undefined;
    if (id === 'new' && !match[3]) return {featureId, create:true};
    if (id !== undefined && !/^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/i.test(id)) return null;
    return {featureId, id, edit:match[3] ? true : undefined};
  } catch { return null; }
}
function resourceUrl(featureId:string,id?:string, edit=false) {
  return '#/resources/'+encodeURIComponent(featureId)+(id === undefined ? '' : '/'+encodeURIComponent(id)+(edit ? '/edit' : ''));
}
function App() {
  const [token,setToken] = useState('');
  const [draft,setDraft] = useState('');
  const [route,setRoute] = useState(readRoute);
  const menu = useRef<HTMLDialogElement>(null);
  const menuButton = useRef<HTMLButtonElement>(null);
  useEffect(() => {
    const onNavigation = () => setRoute(readRoute());
    window.addEventListener('hashchange',onNavigation);
    return () => window.removeEventListener('hashchange',onNavigation);
  },[]);
  const [page,setPage] = useState(1);
  const [listResult,setListResult] = useState<{featureId:string;page:number;data:Page}|null>(null);
  const [error,setError] = useState('');
  const [detailResult,setDetailResult] = useState<{featureId:string;id:string;data:Record<string,unknown>;etag:string|null;canUpdate:boolean}|null>(null);
  const [detailError,setDetailError] = useState('');
  const [detailBusy,setDetailBusy] = useState(false);
  const [busy,setBusy] = useState(false);
  const query = queries.find(q => q.featureId === route?.featureId);
  const detailForEntity = details.find(d => d.entity === query?.entity);
  const detail = route?.id === undefined ? undefined : detailForEntity;
  const id = route?.id;
  const data = listResult && listResult.featureId === query?.featureId && listResult.page === page ? listResult.data : null;
  const activeDetail = detailResult && detailResult.featureId === detail?.featureId && detailResult.id === id ? detailResult : null;
  const detailData = activeDetail?.data;
  const editing = route?.edit === true;
  const editOperation = editOperations.find(operation => operation.readFeatureId === detail?.featureId);
  const creating = route?.create === true;
  const supportsCreate = !!query && createPaths.includes(query.path);
  const notFound = !route || (!!route.featureId && (!query || (id !== undefined && !detail) || (creating && !supportsCreate) || (editing && !editOperation)));
  useEffect(() => setPage(1),[route?.featureId]);
  useEffect(() => {
    setListResult(null); setError(''); setBusy(false);
    if (!token || !query || notFound || id !== undefined) return;
    const controller = new AbortController();
    setBusy(true);
    const client = createApiClient('', () => token);
    client.request<Page>(query.path+'?page='+page+'&pageSize=25', {method:'GET'}, controller.signal)
      .then(result => {if(!controller.signal.aborted) setListResult({featureId:query.featureId,page,data:result});})
      .catch(err => {if(!controller.signal.aborted) { if (err instanceof ApiError && err.status === 401) setToken(''); setError(String(err)); }})
      .finally(() => {if(!controller.signal.aborted) setBusy(false);});
    return () => controller.abort();
  },[token,query,page,id,notFound]);
  useEffect(() => {
    setDetailResult(null); setDetailError(''); setDetailBusy(false);
    if (!token || id === undefined || !detail || notFound) return;
    const controller = new AbortController();
    setDetailBusy(true);
    const path = detail.path.replace('{' + detail.routeParameter + '}', encodeURIComponent(id));
    let etag: string|null = null;
    let canUpdate = false;
    const client = createApiClient('', () => token, async (input, init) => {
      const response = await fetch(input, init);
      etag = response.headers.get('etag');
      canUpdate = response.headers.get('x-businessforge-can-update') === 'true';
      return response;
    });
    client.request<Record<string,unknown>>(path, {method:'GET'}, controller.signal)
      .then(result => {if(!controller.signal.aborted) setDetailResult({featureId:detail.featureId,id,data:result,etag,canUpdate});})
      .catch(err => {if(!controller.signal.aborted) { if (err instanceof ApiError && err.status === 401) setToken(''); setDetailError(String(err)); }})
      .finally(() => {if(!controller.signal.aborted) setDetailBusy(false);});
    return () => controller.abort();
  },[token,id,detail,notFound]);
  const columns = query?.fields ?? [];
  function cell(value:unknown) {
    if (value == null) return '—';
    return typeof value === 'object' ? JSON.stringify(value) : String(value);
  }
  const ListExtension = query ? resolveExtension(extensionBindings,query.featureId,'list') : undefined;
  const DetailExtension = detail ? resolveExtension(extensionBindings,detail.featureId,'detail') : undefined;
  const defaultDetail = detailData && <dl>{Object.entries(detailData).map(([key,value])=>
    <div key={key}><dt>{key}</dt><dd>{cell(value)}</dd></div>)}</dl>;
  const defaultList = data && <section><p>{data.total} records</p>
        <div style={{overflowX:'auto'}}><table cellPadding={8}><thead><tr>{columns.map(c=><th key={c}>{c}</th>)}{detailForEntity && <th>Actions</th>}</tr></thead>
          <tbody>{data.items.map((row,i)=><tr key={i}>{columns.map(c=><td key={c}>{cell(row[c[0].toLowerCase()+c.slice(1)])}</td>)}{detailForEntity && query && <td>{row[detailForEntity.primaryKey[0].toLowerCase()+detailForEntity.primaryKey.slice(1)] != null &&
            <a href={resourceUrl(query.featureId,String(row[detailForEntity.primaryKey[0].toLowerCase()+detailForEntity.primaryKey.slice(1)]))}>View</a>}</td>}</tr>)}</tbody>
        </table></div>
      </section>;
  const links = (onNavigate?:()=>void) => queries.map(q=><a key={q.featureId} href={resourceUrl(q.featureId)}
    aria-current={query===q ? 'page' : undefined} onClick={onNavigate}>{q.name}</a>);
  return <div className="bf-query-shell">
    <style>{`
      .bf-query-shell {font: 14px/1.5 Inter,system-ui,sans-serif; color:#162239; background:#f5f7fb; min-height:100vh;}
      .bf-query-shell header {padding:12px 20px; border-bottom:1px solid #dfe5ee; background:white;}
      .bf-query-layout {display:grid;grid-template-columns:232px minmax(0,1fr);}
      .bf-query-layout main {padding:20px;}
      .bf-query-shell nav {display:grid; gap:4px; padding:12px; align-content:start;}
      .bf-query-shell nav a {padding:8px; color:#3157a7; border-radius:4px;}
      .bf-query-shell nav a[aria-current] {background:#eaf1ff;font-weight:600;}
      .bf-query-shell :focus-visible {outline:2px solid #3157a7; outline-offset:2px;}
      .bf-query-menu {display:none;}
      .bf-query-shell dialog {border:1px solid #dfe5ee; width:min(320px, 90vw);}
      .bf-query-shell dialog::backdrop {background:#16223966;}
      @media(max-width:767px) {
        .bf-query-layout {grid-template-columns:minmax(0,1fr);}
        .bf-query-layout>.bf-query-desktop-nav {display:none;}
        .bf-query-menu {display:inline-block;margin-right:12px;}
      }
    `}</style>
    <header><button className="bf-query-menu" ref={menuButton} type="button" aria-haspopup="dialog"
      onClick={()=>menu.current?.showModal()}>Menu</button><strong>Application resources</strong></header>
    <dialog ref={menu} aria-label="Resource menu" onClose={()=>menuButton.current?.focus()}>
      <button type="button" onClick={()=>menu.current?.close()}>Close menu</button>
      <nav aria-label="Resources">{links(()=>menu.current?.close())}</nav>
    </dialog>
    <div className="bf-query-layout">
    <nav className="bf-query-desktop-nav" aria-label="Resources">{links()}</nav>
    <main>
    <h1>Application resources</h1>
    <p>Read-only business query starter. Mutations are not enabled.</p>
    {notFound && <section><h2>Resource not found</h2><a href="#/">Back to resources</a></section>}
    {queries.length>0 && <section>
      {token ? <button onClick={()=>{setToken('');setListResult(null);}}>Sign out</button> :
      <form onSubmit={e=>{e.preventDefault();setToken(draft.trim());setDraft('');setPage(1);}}>
        <label>Access token from configured identity provider <input type="password" value={draft} onChange={e=>setDraft(e.target.value)} required autoComplete="off"/></label>
        <button>Connect</button>
      </form>}
      {/* generated creation surface */}
      {busy && <p role="status">Loading…</p>}
      {error && <p role="alert">{error}</p>}
      {token && !notFound && id !== undefined && detail && query && <section>
        <a href={resourceUrl(query.featureId)}>Back to results</a><h2>{editing ? 'Edit record' : detail.name}</h2>
        {detailBusy && <p role="status">Loading detail…</p>}{detailError && <p role="alert">{detailError}</p>}
        {/* generated edit surface */}
        {!editing && detailData && (DetailExtension ?
          <ExtensionBoundary key={detail.featureId+':'+id} fallback={defaultDetail}>
            <DetailExtension resource={detail.entity} id={id} row={detailData} />
          </ExtensionBoundary> : defaultDetail)}
      </section>}
      {token && data && query && id === undefined && !creating && (ListExtension ?
        <ExtensionBoundary key={query.featureId+':'+data.page} fallback={defaultList}>
          <ListExtension resource={query.entity} columns={columns} rows={data.items} total={data.total}
            page={data.page} pageSize={data.pageSize} />
        </ExtensionBoundary> : defaultList)}
      {token && data && id === undefined && !creating && <>
        <button disabled={page<=1} onClick={()=>setPage(n=>n-1)}>Previous</button>
        <span> Page {page} </span>
        <button disabled={page*25>=data.total} onClick={()=>setPage(n=>n+1)}>Next</button>
      </>}
    </section>}
    <h2>Declared entities</h2>
    <section style={{display:'grid',gridTemplateColumns:'repeat(auto-fit,minmax(220px,1fr))',gap:16}}>
      {resources.map(resource=><article key={resource.id} style={{border:'1px solid #ccc',padding:16,borderRadius:8}}>
        <h3>{resource.name}</h3><ul>{resource.fields.map(field=><li key={field}>{field}</li>)}</ul></article>)}
    </section>
  </main></div></div>;
}
createRoot(document.getElementById('root')!).render(<App />);
