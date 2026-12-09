import { useEffect, useRef, useState } from 'react';
import type { FormEvent, RefObject } from 'react';
import { ApiError, createProject } from '../../shared/api/session-api';
import { StatusMessage } from '../../shared/ui/StatusMessage';

export interface ProjectCreateFormProps {
  token: string;
  workspaceId: string;
  slugInputRef?: RefObject<HTMLInputElement | null>;
  onCreated: (signal: AbortSignal) => Promise<void>;
  onSignOut: () => void;
}

export function ProjectCreateForm({
  token,
  workspaceId,
  slugInputRef,
  onCreated,
  onSignOut,
}: ProjectCreateFormProps) {
  const [creating, setCreating] = useState(false);
  const [createError, setCreateError] = useState('');
  const [slug, setSlug] = useState('');
  const [name, setName] = useState('');
  const [description, setDescription] = useState('');
  const mutation = useRef<AbortController | null>(null);

  useEffect(() => {
    setCreateError('');
  }, [workspaceId]);

  useEffect(() => () => mutation.current?.abort(), []);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (mutation.current) return;
    const controller = new AbortController();
    mutation.current = controller;
    setCreating(true);
    setCreateError('');
    try {
      await createProject(token, { slug: slug.trim(), name: name.trim(), description }, controller.signal);
      if (!controller.signal.aborted) {
        setSlug('');
        setName('');
        setDescription('');
        await onCreated(controller.signal);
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

  return (
    <section className="panel">
      <h2>Tạo project</h2>
      <form onSubmit={submit}>
        <label>
          Slug
          <input
            ref={slugInputRef}
            required
            pattern="[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?"
            maxLength={63}
            value={slug}
            onChange={(e) => setSlug(e.target.value)}
          />
        </label>
        <label>
          Tên project
          <input
            required
            minLength={2}
            maxLength={80}
            value={name}
            onChange={(e) => setName(e.target.value)}
          />
        </label>
        <label>
          Mô tả
          <textarea
            maxLength={500}
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </label>
        <button disabled={creating}>{creating ? 'Đang tạo…' : 'Tạo project'}</button>
      </form>
      <StatusMessage kind="error" message={createError} />
    </section>
  );
}
