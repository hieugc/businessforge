import React, { useState } from 'react';
import { ApiError, createApiClient } from './generated/api-client';
import { creates } from './generated/creates';

type FieldErrors = Record<string, readonly string[]>;

function problemErrors(body: unknown): FieldErrors {
  if (!body || typeof body !== 'object' || !('errors' in body) || !body.errors || typeof body.errors !== 'object') return {};
  return Object.fromEntries(Object.entries(body.errors).filter(([, messages]) =>
    Array.isArray(messages) && messages.every(message => typeof message === 'string')));
}

export function CreateForm({route, token, onCreated}: {route: string; token: string; onCreated: () => void}) {
  const [values, setValues] = useState<Record<string,string>>({});
  const [errors, setErrors] = useState<FieldErrors>({});
  const [status, setStatus] = useState('');
  const [busy, setBusy] = useState(false);
  const operation = creates.find(create => create.path === route);
  if (!operation) return null;

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    if (busy || !operation) return;
    setStatus('');
    const localErrors: FieldErrors = {};
    const input = Object.fromEntries(operation.fields.map(field => {
      const value = (values[field.wireName] ?? '').trim();
      if (field.required && !value) localErrors[field.wireName] = [field.name + ' is required.'];
      return [field.wireName, value || null];
    }));
    setErrors(localErrors);
    if (Object.keys(localErrors).length) return;
    setBusy(true);
    try {
      await createApiClient('', () => token).request(operation.path, {
        method: 'POST', headers: {'Content-Type': 'application/json'}, body: JSON.stringify(input),
      });
      setValues({});
      setStatus('Created successfully.');
      onCreated();
    } catch (error) {
      if (error instanceof ApiError && error.status === 400) {
        setErrors(problemErrors(error.body));
        setStatus('Check the fields and submit again.');
      } else {
        setStatus(error instanceof ApiError && error.status === 403 ? 'You do not have permission to create this record.' : 'Unable to create the record.');
      }
    } finally {
      setBusy(false);
    }
  }

  return <form noValidate onSubmit={submit}>
    <fieldset disabled={busy}>
      <legend>Create {operation.entity}</legend>
      {operation.fields.map(field => {
        const error = errors[field.wireName]?.join(' ');
        return <div key={field.wireName}>
          <label>{field.name} <input value={values[field.wireName] ?? ''} required={field.required}
            aria-invalid={Boolean(error)} aria-describedby={error ? 'create-error-' + field.wireName : undefined}
            onChange={event => setValues({...values,[field.wireName]:event.target.value})} /></label>
          {error && <p role="alert" id={'create-error-' + field.wireName}>{error}</p>}
        </div>;
      })}
      <button>{busy ? 'Saving…' : 'Create'}</button>
    </fieldset>
    {status && <p role="status">{status}</p>}
  </form>;
}
