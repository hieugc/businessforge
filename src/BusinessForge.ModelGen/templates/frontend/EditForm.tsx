import React, {useEffect, useRef, useState} from 'react';
import {ApiError, createApiClient} from './generated/api-client';

type Field = {name:string;wireName:string;required:boolean};
type Props = {
  fields:readonly Field[]; path:string; row:Record<string,unknown>; etag:string; token:string;
  onUpdated:()=>void; onReload:()=>void; onSessionExpired:()=>void;
};
type FieldErrors = Record<string,readonly string[]>;
function readErrors(body:unknown):FieldErrors {
  if (!body || typeof body !== 'object' || !('errors' in body) || !body.errors || typeof body.errors !== 'object') return {};
  return Object.fromEntries(Object.entries(body.errors).filter(([,messages]) =>
    Array.isArray(messages) && messages.every(message=>typeof message === 'string')));
}

export function EditForm({fields,path,row,etag,token,onUpdated,onReload,onSessionExpired}:Props) {
  const [values,setValues] = useState<Record<string,string>>(()=>Object.fromEntries(fields.map(field=>{
    const value = row[field.wireName];
    return [field.wireName, typeof value === 'string' ? value : ''];
  })));
  const [errors,setErrors] = useState<FieldErrors>({});
  const [error,setError] = useState('');
  const [busy,setBusy] = useState(false);
  const [blocked,setBlocked] = useState(false);
  const [reloadRequired,setReloadRequired] = useState(false);
  const pending = useRef<AbortController|null>(null);
  useEffect(()=>()=>pending.current?.abort(),[]);

  async function submit(event:React.FormEvent) {
    event.preventDefault();
    if (pending.current || blocked) return;
    setError('');
    const localErrors:Record<string,string[]> = {};
    const input = Object.fromEntries(fields.map(field=>{
      const value = (values[field.wireName] ?? '').trim();
      if (field.required && !value) localErrors[field.wireName] = [field.name + ' is required.'];
      return [field.wireName, value || null];
    }));
    setErrors(localErrors);
    if (Object.keys(localErrors).length) return;
    const controller = new AbortController();
    pending.current = controller;
    setBusy(true);
    try {
      await createApiClient('',()=>token).request(path,{
        method:'PUT', headers:{'Content-Type':'application/json','If-Match':etag}, body:JSON.stringify(input)
      },controller.signal);
      if (!controller.signal.aborted) onUpdated();
    } catch (exception) {
      if (controller.signal.aborted) return;
      const status = exception instanceof ApiError ? exception.status : 0;
      if (status === 401) onSessionExpired();
      else if (status === 400 && exception instanceof ApiError) {
        setErrors(readErrors(exception.body));
        setError('Check the fields and submit again.');
      } else if (status === 412 || status === 428) {
        setBlocked(true);
        setReloadRequired(true);
        setError('The record changed or its version is no longer valid. Your draft is still here. Reloading will replace it with the latest values.');
      } else if (status === 403 || status === 404) {
        setBlocked(true);
        setError(status === 403 ? 'You no longer have permission to edit this record.' : 'This record no longer exists.');
      } else setError('Unable to update the record.');
    } finally {
      pending.current = null;
      if (!controller.signal.aborted) setBusy(false);
    }
  }

  return <form noValidate onSubmit={submit}>
    <fieldset disabled={busy}>
      <legend>Edit fields</legend>
      {fields.map(field=>{
        const message = errors[field.wireName]?.join(' ');
        const errorId = 'edit-error-'+field.wireName;
        return <div key={field.wireName}>
          <label>{field.name} <input value={values[field.wireName] ?? ''} required={field.required}
            aria-invalid={Boolean(message)} aria-describedby={message ? errorId : undefined}
            onChange={event=>setValues({...values,[field.wireName]:event.target.value})} /></label>
          {message && <p id={errorId} role="alert">{message}</p>}
        </div>;
      })}
      <button disabled={blocked}>{busy ? 'Saving…' : 'Save changes'}</button>
    </fieldset>
    {error && <p role="alert">{error}</p>}
    {reloadRequired && <button type="button" onClick={onReload}>Discard draft and reload</button>}
  </form>;
}
