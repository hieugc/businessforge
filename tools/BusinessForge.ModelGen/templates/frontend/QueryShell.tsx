import React, { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { resources } from './generated/resources';
import { queries } from './generated/queries';

type Page = {items: Record<string,unknown>[]; total:number; page:number; pageSize:number};
function App() {
  const [token,setToken] = useState('');
  const [draft,setDraft] = useState('');
  const [selected,setSelected] = useState(queries[0]?.featureId ?? '');
  const [page,setPage] = useState(1);
  const [data,setData] = useState<Page|null>(null);
  const [error,setError] = useState('');
  const [busy,setBusy] = useState(false);
  const query = queries.find(q => q.featureId === selected);
  useEffect(() => {
    setData(null); setError(''); setBusy(false);
    if (!token || !query) return;
    const controller = new AbortController();
    setBusy(true);
    fetch(query.path+'?page='+page+'&pageSize=25', {
      headers:{Authorization:'Bearer '+token}, signal:controller.signal, cache:'no-store',
      redirect:'error'
    }).then(async r => {
      if (r.status === 401) {setToken(''); throw new Error('Session expired');}
      if (r.status === 403) throw new Error('Permission denied');
      if (!r.ok) throw new Error('HTTP '+r.status);
      return await r.json() as Page;
    }).then(result => {if(!controller.signal.aborted) setData(result);})
      .catch(err => {if(!controller.signal.aborted) setError(String(err));})
      .finally(() => {if(!controller.signal.aborted) setBusy(false);});
    return () => controller.abort();
  },[token,query,page]);
  const columns = query?.fields ?? [];
  function cell(value:unknown) {
    if (value == null) return '—';
    return typeof value === 'object' ? JSON.stringify(value) : String(value);
  }
  return <main style={{fontFamily:'system-ui',maxWidth:1100,margin:'40px auto',padding:'0 20px'}}>
    <h1>Application resources</h1>
    <p>Read-only business query starter. Mutations are not enabled.</p>
    {queries.length>0 && <section>
      {token ? <button onClick={()=>{setToken('');setData(null);}}>Sign out</button> :
      <form onSubmit={e=>{e.preventDefault();setToken(draft.trim());setDraft('');setPage(1);}}>
        <label>Access token from configured identity provider <input type="password" value={draft} onChange={e=>setDraft(e.target.value)} required autoComplete="off"/></label>
        <button>Connect</button>
      </form>}
      <label>Query <select value={selected} onChange={e=>{setSelected(e.target.value);setPage(1);}}>
        {queries.map(q=><option key={q.featureId} value={q.featureId}>{q.name}</option>)}
      </select></label>
      {busy && <p role="status">Loading…</p>}
      {error && <p role="alert">{error}</p>}
      {data && <section><p>{data.total} records</p>
        <div style={{overflowX:'auto'}}><table cellPadding={8}><thead><tr>{columns.map(c=><th key={c}>{c}</th>)}</tr></thead>
          <tbody>{data.items.map((row,i)=><tr key={i}>{columns.map(c=><td key={c}>{cell(row[c[0].toLowerCase()+c.slice(1)])}</td>)}</tr>)}</tbody>
        </table></div>
        <button disabled={page<=1} onClick={()=>setPage(n=>n-1)}>Previous</button>
        <span> Page {page} </span>
        <button disabled={page*25>=data.total} onClick={()=>setPage(n=>n+1)}>Next</button>
      </section>}
    </section>}
    <h2>Declared entities</h2>
    <section style={{display:'grid',gridTemplateColumns:'repeat(auto-fit,minmax(220px,1fr))',gap:16}}>
      {resources.map(resource=><article key={resource.id} style={{border:'1px solid #ccc',padding:16,borderRadius:8}}>
        <h3>{resource.name}</h3><ul>{resource.fields.map(field=><li key={field}>{field}</li>)}</ul></article>)}
    </section>
  </main>;
}
createRoot(document.getElementById('root')!).render(<App />);
