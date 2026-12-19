import { useEffect, useRef, useState } from 'react';
import type { FormEvent, RefObject } from 'react';
import { ApiError, createProject } from '../../shared/api/session-api';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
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
      <form onSubmit={submit} className="space-y-3">
        <FormField
          id="create-project-slug"
          label="Slug"
          inputRef={slugInputRef}
          required
          value={slug}
          onValueChange={setSlug}
        />
        <FormField
          id="create-project-name"
          label="Tên project"
          required
          value={name}
          onValueChange={setName}
        />
        <label className="flex flex-col gap-1.5">
          <span className="text-sm font-medium">Mô tả</span>
          <textarea
            maxLength={500}
            className="w-full rounded-lg border px-3 py-2 text-sm"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
        </label>
        <Button type="submit" busy={creating} label={creating ? 'Đang tạo…' : 'Tạo project'} />
      </form>
      <StatusMessage kind="error" message={createError} />
    </section>
  );
}
