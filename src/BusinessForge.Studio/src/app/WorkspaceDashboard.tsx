import {StatusMessage} from '../shared/ui/StatusMessage';
import {useEffect,useRef,useState} from 'react';
import type {FormEvent} from 'react';
import {ApiError,listProjects,createProject} from '../shared/session-api';
import type {Project,Session} from '../shared/session-api';
import {GenerationExplorer} from '../features/generation/GenerationExplorer';
import {FactoryViewsInventory} from '../features/factory-views/FactoryViewsInventory';
import {TemplateCatalogPanel} from '../features/template-catalog/TemplateCatalogPanel';
import {ProjectWorkbench} from '../features/business-definition/ProjectWorkbench';
export function WorkspaceDashboard({ session, onSignOut }: { session: Session; onSignOut: () => void }) {
  const [projects, setProjects] = useState<Project[]>([]);
  const [selectedProject, setSelectedProject] = useState<Project | null>(null);
  const [error, setError] = useState('');
  const [loading, setLoading] = useState(true);
  const [refresh, setRefresh] = useState(0);
  const [creating, setCreating] = useState(false);
  const [createError, setCreateError] = useState('');
  const [slug, setSlug] = useState('');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const mutation = useRef<AbortController | null>(null);
  const canCreate = ['admin', 'editor'].includes(session.role.toLowerCase());
  useEffect(() => {
    const controller = new AbortController();
    setLoading(true); setError(''); setProjects([]);
    listProjects(session.token, controller.signal).then(rows => {
      if (!controller.signal.aborted) setProjects(rows);
    }).catch(err => {
      if (controller.signal.aborted) return;
      if (err instanceof ApiError && err.status === 401) onSignOut();
      else setError(err instanceof ApiError && err.status === 403 ? 'Bạn không có quyền xem project.' : String(err));
    }).finally(() => { if (!controller.signal.aborted) setLoading(false); });
    return () => controller.abort();
  }, [session, refresh, onSignOut]);
  useEffect(() => () => mutation.current?.abort(), []);
  async function submit(event: FormEvent) {
    event.preventDefault();
    if (!canCreate || mutation.current) return;
    const controller = new AbortController();
    mutation.current = controller;
    setCreating(true); setCreateError('');
    try {
      await createProject(session.token, {slug:slug.trim(), name:name.trim(), description}, controller.signal);
      if (!controller.signal.aborted) {
        setSlug(''); setName(''); setDescription(''); setRefresh(n => n + 1);
      }
    } catch (err) {
      if (controller.signal.aborted) return;
      if (err instanceof ApiError && err.status === 401) onSignOut();
      else setCreateError(String(err));
    } finally {
      if (!controller.signal.aborted) setCreating(false);
      mutation.current = null;
    }
  }
  if (selectedProject) return <ProjectWorkbench
    session={session} project={selectedProject} onBack={() => setSelectedProject(null)} onSignOut={onSignOut}
  />;
  return <>
    <section className="hero"><p className="eyebrow">WORKSPACE OVERVIEW</p><h1>Projects</h1>
      <p>Workspace: {session.workspaceId} · {session.role}</p>
      <button onClick={() => setRefresh(n => n + 1)} disabled={loading}>Làm mới</button></section>
    <StatusMessage kind="status" message={loading?'Đang tải project…':''} />
    <StatusMessage kind="error" message={error} />
    {!loading && !error && projects.length === 0 && <p>Workspace chưa có project.</p>}
    <section className="grid">
      {projects.map(project => <article key={project.id}><span className="icon">BF</span>
        <h2>{project.name || project.id}</h2><p>{project.description}</p><p>{project.entityCount} entities defined</p>
        <code>{project.id}</code>
        <button className="button-secondary" onClick={() => setSelectedProject(project)}>Open Studio</button>
      </article>)}
    </section>
    {canCreate && <section className="panel"><h2>Tạo project</h2>
      <form onSubmit={submit}>
        <label>Slug<input required pattern="[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?" maxLength={63} value={slug} onChange={e => setSlug(e.target.value)} /></label>
        <label>Tên project<input required minLength={2} maxLength={80} value={name} onChange={e => setName(e.target.value)} /></label>
        <label>Mô tả<textarea maxLength={500} value={description} onChange={e => setDescription(e.target.value)} /></label>
        <button disabled={creating}>{creating ? 'Đang tạo…' : 'Tạo project'}</button>
      </form><StatusMessage kind="error" message={createError} />
    </section>}
    <TemplateCatalogPanel token={session.token} />
    <FactoryViewsInventory />
    <GenerationExplorer session={session} onSignOut={onSignOut} />
  </>;
}
