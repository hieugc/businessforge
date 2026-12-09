import {StatusMessage} from '../../shared/ui/StatusMessage';
import {useEffect,useRef,useState} from 'react';
import type {FormEvent} from 'react';
import {ApiError,login} from '../../shared/api/session-api';
import type {Session} from '../../shared/api/session-api';
export function SignIn({ onLogin }: { onLogin: (session: Session) => void }) {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const request = useRef<AbortController | null>(null);
  useEffect(() => () => request.current?.abort(), []);
  async function submit(event: FormEvent) {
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
    <form onSubmit={submit} aria-busy={busy}>
      <label>Tên đăng nhập<input autoComplete="username" required value={username} onChange={e => setUsername(e.target.value)} /></label>
      <label>Mật khẩu<input type="password" autoComplete="current-password" required value={password} onChange={e => setPassword(e.target.value)} /></label>
      <button type="submit" disabled={busy}>{busy ? 'Đang đăng nhập…' : 'Đăng nhập'}</button>
    </form>
    <StatusMessage kind="error" message={error} />
  </section>;
}
