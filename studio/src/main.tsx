import React, { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import './style.css';

type Project = { id: string; entityCount: number; file: string };

function App() {
  const [projects, setProjects] = useState<Project[]>([]);
  const [error, setError] = useState('');
  useEffect(() => {
    fetch('/api/projects').then(r => { if (!r.ok) throw new Error(`HTTP ${r.status}`); return r.json(); })
      .then(setProjects).catch(err => setError(String(err)));
  }, []);
  return <main>
    <header><div className="brand">BF / BusinessForge</div><span className="subtitle">Full-stack business compiler • bootstrap</span></header>
    <section className="hero"><p className="eyebrow">WORKSPACE OVERVIEW</p><h1>Projects</h1>
      <p>Quản lý mô hình nghiệp vụ và source code của nhiều ứng dụng. Đây là giao diện khởi tạo, chưa phải Business Designer hoàn chỉnh.</p></section>
    <section className="grid">
      {projects.map(project => <article key={project.id}><span className="icon">▣</span><h2>{project.id.toUpperCase()}</h2><p>{project.entityCount} entities defined</p><code>{project.file}</code></article>)}
    </section>
    {error && <p className="error">Chưa kết nối API: {error}. Chạy bash scripts/run-demo.sh.</p>}
    <footer>Generation: dotnet msbuild BusinessForge.Build.proj -t:GenerateModels</footer>
  </main>;
}

createRoot(document.getElementById('root')!).render(<React.StrictMode><App /></React.StrictMode>);
