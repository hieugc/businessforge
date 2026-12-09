import React, { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { resources } from './generated/resources';
import { queries } from './generated/queries';
import { details } from './generated/details';
import { ApiError, createApiClient, type Page as ApiPage } from './generated/api-client';
import { extensionBindings } from './generated/extension-bindings';
import { resolveExtension } from './extension-contracts';
import { ExtensionBoundary } from './extensionRegistry';

type Page = ApiPage<Record<string,unknown>>;
function App() {
  const [token,setToken] = useState('');
  const [draft,setDraft] = useState('');
  const [selected,setSelected] = useState(queries[0]?.featureId ?? '');
  const [page,setPage] = useState(1);
  const [data,setData] = useState<Page|null>(null);
  const [error,setError] = useState('');
  const [selectedDetail,setSelectedDetail] = useState<{featureId:string;id:string}|null>(null);
  const [detailData,setDetailData] = useState<Record<string,unknown>|null>(null);
  const [detailError,setDetailError] = useState('');
  const [detailBusy,setDetailBusy] = useState(false);
  const [busy,setBusy] = useState(false);
  const query = queries.find(q => q.featureId === selected);
  const detail = details.find(d => d.featureId === selectedDetail?.featureId);
  const detailForEntity = details.find(d => d.entity === query?.entity);
  useEffect(() => {
    setData(null); setError(''); setBusy(false);
    if (!token || !query) return;
    const controller = new AbortController();
    setBusy(true);
    const client = createApiClient('', () => token);
    client.request<Page>(query.path+'?page='+page+'&pageSize=25', {method:'GET'}, controller.signal)
      .then(result => {if(!controller.signal.aborted) setData(result);})
      .catch(err => {if(!controller.signal.aborted) { if (err instanceof ApiError && err.status === 401) setToken(''); setError(String(err)); }})
      .finally(() => {if(!controller.signal.aborted) setBusy(false);});
    return () => controller.abort();
  },[token,query,page]);
  useEffect(() => {
    setDetailData(null); setDetailError(''); setDetailBusy(false);
    if (!token || !selectedDetail || !detail) return;
    const controller = new AbortController();
    setDetailBusy(true);
    const path = detail.path.replace('{' + detail.routeParameter + '}', encodeURIComponent(selectedDetail.id));
    createApiClient('', () => token).request<Record<string,unknown>>(path, {method:'GET'}, controller.signal)
      .then(result => {if(!controller.signal.aborted) setDetailData(result);})
      .catch(err => {if(!controller.signal.aborted) { if (err instanceof ApiError && err.status === 401) setToken(''); setDetailError(String(err)); }})
      .finally(() => {if(!controller.signal.aborted) setDetailBusy(false);});
    return () => controller.abort();
  },[token,selectedDetail,detail]);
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
          <tbody>{data.items.map((row,i)=><tr key={i}>{columns.map(c=><td key={c}>{cell(row[c[0].toLowerCase()+c.slice(1)])}</td>)}{detailForEntity && <td><button onClick={()=>setSelectedDetail({featureId:detailForEntity.featureId,id:String(row[detailForEntity.primaryKey[0].toLowerCase()+detailForEntity.primaryKey.slice(1)])})}>View</button></td>}</tr>)}</tbody>
        </table></div>
      </section>;
  return <main style={{fontFamily:'system-ui',maxWidth:1100,margin:'40px auto',padding:'0 20px'}}>
    <h1>Application resources</h1>
    <p>Read-only business query starter. Mutations are not enabled.</p>
    {queries.length>0 && <section>
      {token ? <button onClick={()=>{setToken('');setData(null);setSelectedDetail(null);}}>Sign out</button> :
      <form onSubmit={e=>{e.preventDefault();setToken(draft.trim());setDraft('');setPage(1);}}>
        <label>Access token from configured identity provider <input type="password" value={draft} onChange={e=>setDraft(e.target.value)} required autoComplete="off"/></label>
        <button>Connect</button>
      </form>}
      <label>Query <select value={selected} onChange={e=>{setSelected(e.target.value);setPage(1);setSelectedDetail(null);}}>
        {queries.map(q=><option key={q.featureId} value={q.featureId}>{q.name}</option>)}
      </select></label>
      {busy && <p role="status">Loading…</p>}
      {error && <p role="alert">{error}</p>}
      {selectedDetail && detail && <section>
        <button onClick={()=>setSelectedDetail(null)}>Back to results</button><h2>{detail.name}</h2>
        {detailBusy && <p role="status">Loading detail…</p>}{detailError && <p role="alert">{detailError}</p>}
        {detailData && (DetailExtension ?
          <ExtensionBoundary key={detail.featureId+':'+selectedDetail.id} fallback={defaultDetail}>
            <DetailExtension resource={detail.entity} id={selectedDetail.id} row={detailData} />
          </ExtensionBoundary> : defaultDetail)}
      </section>}
      {data && query && !selectedDetail && (ListExtension ?
        <ExtensionBoundary key={query.featureId+':'+data.page} fallback={defaultList}>
          <ListExtension resource={query.entity} columns={columns} rows={data.items} total={data.total}
            page={data.page} pageSize={data.pageSize} />
        </ExtensionBoundary> : defaultList)}
      {data && !selectedDetail && <>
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
  </main>;
}
createRoot(document.getElementById('root')!).render(<App />);
