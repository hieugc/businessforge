import {StatusMessage} from '../shared/ui/StatusMessage';
import {useEffect,useRef,useState} from 'react';
import type {FormEvent} from 'react';
import {ApiError,createProject} from '../shared/session-api';
import type {Project,Session} from '../shared/session-api';
import {GenerationExplorer} from '../features/generation/GenerationExplorer';
import {FactoryViewsInventory} from '../features/factory-views/FactoryViewsInventory';
import {TemplateCatalogPanel} from '../features/template-catalog/TemplateCatalogPanel';
import {ProjectWorkbench} from '../features/business-definition/ProjectWorkbench';
import {describeRepositoryBinding} from '../features/projects/project-catalog';
import {useProjectCatalog} from '../features/projects/useProjectCatalog';

export function WorkspaceDashboard({ session, onSignOut }: { session: Session; onSignOut: () => void }) {
  const { projects, loading, error, reload } = useProjectCatalog(session, onSignOut);
  const [selectedProject, setSelectedProject] = useState<Project | null>(null);
  const [creating, setCreating] = useState(false);
  const [createError, setCreateError] = useState('');
  const [slug, setSlug] = useState('');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const mutation = useRef<AbortController | null>(null);
  const slugInputRef = useRef<HTMLInputElement | null>(null);
  const canCreate = ['admin', 'editor'].includes(session.role.toLowerCase());

  useEffect(() => {
    setSelectedProject(null);
    setCreateError('');
  }, [session.workspaceId]);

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
        setSlug(''); setName(''); setDescription('');
        await reload(controller.signal);
      }
    } catch (err) {
      if (controller.signal.aborted) return;
      if (err instanceof ApiError && err.status === 401) onSignOut();
      else setCreateError(err instanceof ApiError && err.status === 409 ? err.message : String(err));
    } finally {
      if (!controller.signal.aborted) setCreating(false);
      mutation.current = null;
    }
  }

  if (selectedProject) return <ProjectWorkbench
    session={session} project={selectedProject} onBack={() => setSelectedProject(null)} onSignOut={onSignOut}
  />;

  const bindingStatus = describeRepositoryBinding(null);

  return <>
    <section className="hero"><p className="eyebrow">WORKSPACE OVERVIEW</p><h1>Projects</h1>
      <p>Workspace: {session.workspaceId} · {session.role}</p>
      <button onClick={() => void reload()} disabled={loading}>Làm mới</button></section>
    <StatusMessage kind="status" message={loading?'Đang tải project…':''} />
    {error && <div className="panel">
      <StatusMessage kind="error" message={error.message} />
      <button type="button" className="button-secondary" onClick={() => void reload()} disabled={loading}>Thử lại</button>
    </div>}
    {!loading && !error && projects.length === 0 && <div className="panel">
      <p>Workspace chưa có project.</p>
      {canCreate && <button type="button" onClick={() => slugInputRef.current?.focus()}>Create project</button>}
    </div>}
    <section className="grid">
      {projects.map(project => <article key={project.id}><span className="icon">BF</span>
        <h2>{project.name || project.id}</h2><p>{project.description}</p><p>{project.entityCount} entities defined</p>
        <p className="muted">{bindingStatus.configured ? bindingStatus.binding.value.remoteUrl : bindingStatus.message}</p>
        <code>{project.id}</code>
        <button className="button-secondary" onClick={() => setSelectedProject(project)}>Open Studio</button>
      </article>)}
    </section>
    {canCreate && <section className="panel"><h2>Tạo project</h2>
      <form onSubmit={submit}>
        <label>Slug<input ref={slugInputRef} required pattern="[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?" maxLength={63} value={slug} onChange={e => setSlug(e.target.value)} /></label>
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
