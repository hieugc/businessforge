import React, { useCallback, useEffect, useRef, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { ApiError, login, listProjects, createProject } from '../shared/session-api';
import type { Project, Session } from '../shared/session-api';
import './style.css';
import { GenerationExplorer } from '../features/generation/GenerationExplorer';
import { FactoryViewsInventory } from '../features/factory-views/FactoryViewsInventory';
import { TemplateCatalogPanel } from '../features/template-catalog/TemplateCatalogPanel';
import { ProjectWorkbench } from '../features/business-definition/ProjectWorkbench';

function SignIn({ onLogin }: { onLogin: (session: Session) => void }) {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const request = useRef<AbortController | null>(null);
  useEffect(() => () => request.current?.abort(), []);
  async function submit(event: React.FormEvent) {
    event.preventDefault();
    if (request.current) return;
    const controller = new AbortController();
    request.current = controller;
    setBusy(true);
    setError('');
    try {
      const session = await login(username.trim(), password, controller.signal);
      if (!controller.signal.aborted) onLogin(session);
    } catch (err) {
      if (!controller.signal.aborted) setError(err instanceof ApiError && err.status === 401
        ? 'Tên đăng nhập hoặc mật khẩu không đúng.' : 'Không thể đăng nhập: ' + String(err));
    } finally {
      if (!controller.signal.aborted) { setBusy(false); setPassword(''); }
      request.current = null;
    }
  }
  return <section className="panel login-panel">
    <h1>Đăng nhập</h1><p>Truy cập project thuộc workspace được cấp quyền.</p>
    <form onSubmit={submit}>
      <label>Tên đăng nhập<input autoComplete="username" required value={username} onChange={e => setUsername(e.target.value)} /></label>
      <label>Mật khẩu<input type="password" autoComplete="current-password" required value={password} onChange={e => setPassword(e.target.value)} /></label>
      <button disabled={busy}>{busy ? 'Đang đăng nhập…' : 'Đăng nhập'}</button>
    </form>
    {error && <p role="alert" className="error">{error}</p>}
  </section>;
}

function Dashboard({ session, onSignOut }: { session: Session; onSignOut: () => void }) {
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
  async function submit(event: React.FormEvent) {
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
    {loading && <p role="status">Đang tải project…</p>}
    {error && <p role="alert" className="error">{error}</p>}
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
      </form>{createError && <p role="alert" className="error">{createError}</p>}
    </section>}
    <TemplateCatalogPanel token={session.token} />
    <FactoryViewsInventory />
    <GenerationExplorer session={session} onSignOut={onSignOut} />
  </>;
}

function App() {
  // Keep bearer in memory only; refresh requires a fresh login.
  const [session, setSession] = useState<Session | null>(null);
  const signOut = useCallback(() => setSession(null), []);
  return <main><header><div className="brand">BF / BusinessForge</div>
    <span className="subtitle">Business compiler · Studio</span>
    {session && <button onClick={signOut}>Đăng xuất</button>}</header>
    {session ? <Dashboard session={session} onSignOut={signOut} /> : <SignIn onLogin={setSession} />}
    <footer>BusinessForge · scoped workspace catalog</footer>
  </main>;
}

createRoot(document.getElementById('root')!).render(<React.StrictMode><App /></React.StrictMode>);
