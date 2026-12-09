import React, { useEffect, useRef, useState } from 'react';
import { ApiError, createApiClient } from './generated/api-client';
import { creates } from './generated/creates';

type FieldErrors = Record<string, readonly string[]>;

function problemErrors(body: unknown): FieldErrors {
  if (!body || typeof body !== 'object' || !('errors' in body) || !body.errors || typeof body.errors !== 'object') return {};
  return Object.fromEntries(Object.entries(body.errors).filter(([, messages]) =>
    Array.isArray(messages) && messages.every(message => typeof message === 'string')));
}

export function CreateForm({route, token, onCreated, onSessionExpired}: {
  route: string; token: string; onCreated: () => void; onSessionExpired?: () => void;
}) {
  const [values, setValues] = useState<Record<string,string>>({});
  const [errors, setErrors] = useState<FieldErrors>({});
  const [status, setStatus] = useState('');
  const [busy, setBusy] = useState(false);
  const pending = useRef<AbortController|null>(null);
  useEffect(() => () => pending.current?.abort(), []);
  const operation = creates.find(create => create.path === route);
  if (!operation) return null;

  async function submit(event: React.FormEvent) {
    event.preventDefault();
    if (pending.current || !operation) return;
    setStatus('');
    const localErrors: FieldErrors = {};
    const input = operation.fields.map(field => {
      const value = (values[field.wireName] ?? '').trim();
      if (field.required && !value) localErrors[field.wireName] = [field.name + ' is required.'];
      if (value && field.inputKind === 'number' && !/^-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?$/.test(value))
        localErrors[field.wireName] = [field.name + ' must be a decimal number.'];
      if (value && field.choices && !field.choices.includes(value))
        localErrors[field.wireName] = [field.name + ' must be one of the listed values.'];
      // Send a validated JSON number literal unchanged: Number(value) would round decimal(18,2).
      const encoded = value && field.inputKind === 'number' ? value : JSON.stringify(value || null);
      return JSON.stringify(field.wireName) + ':' + encoded;
    });
    setErrors(localErrors);
    if (Object.keys(localErrors).length) return;
    const controller = new AbortController();
    pending.current = controller;
    setBusy(true);
    try {
      await createApiClient('', () => token).request(operation.path, {
        method: 'POST', headers: {'Content-Type': 'application/json'}, body: '{' + input.join(',') + '}',
      }, controller.signal);
      if (!controller.signal.aborted) {
        setValues({});
        setStatus('Created successfully.');
        onCreated();
      }
    } catch (error) {
      if (controller.signal.aborted) return;
      if (error instanceof ApiError && error.status === 401 && onSessionExpired) {
        onSessionExpired();
      } else if (error instanceof ApiError && error.status === 400) {
        setErrors(problemErrors(error.body));
        setStatus('Check the fields and submit again.');
      } else {
        setStatus(error instanceof ApiError && error.status === 403 ? 'You do not have permission to create this record.' : 'Unable to create the record.');
      }
    } finally {
      pending.current = null;
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return <form noValidate onSubmit={submit}>
    <fieldset disabled={busy}>
      <legend>Create {operation.entity}</legend>
      {operation.fields.map(field => {
        const messages = errors[field.wireName] ?? Object.entries(errors).find(([key]) =>
          key.toLowerCase() === field.wireName.toLowerCase())?.[1];
        const error = messages?.join(' ');
        const id = 'create-field-' + field.wireName;
        const properties = {
          id,
          value: values[field.wireName] ?? '', required: field.required,
          'aria-invalid': Boolean(error), 'aria-describedby': error ? 'create-error-' + field.wireName : undefined,
          onChange: (event: React.ChangeEvent<HTMLInputElement | HTMLSelectElement>) =>
            setValues({...values,[field.wireName]:event.target.value}),
        };
        return <div key={field.wireName}>
          <label htmlFor={id}>{field.name}</label> {field.choices ? <select {...properties}>
            <option value="">Select {field.name}</option>
            {field.choices.map(choice => <option key={choice} value={choice}>{choice}</option>)}
          </select> : <input {...properties} inputMode={field.inputKind === 'number' ? 'decimal' : undefined} />}
          {error && <p role="alert" id={'create-error-' + field.wireName}>{error}</p>}
        </div>;
      })}
      <button>{busy ? 'Saving…' : 'Create'}</button>
    </fieldset>
    {status && <p role="status">{status}</p>}
  </form>;
}
