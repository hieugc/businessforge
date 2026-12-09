import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { ApiError, login } from '../../shared/api/session-api';
import type { Session } from '../../shared/api/session-api';
import { BrandLogo } from '../../shared/ui/BrandLogo';
import { Button } from '../../shared/ui/Button';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { ThemePicker } from '../../shared/ui/ThemePicker';
import type { ThemeMode } from '../../shared/ui/theme';

export interface SignInProps {
  onLogin: (session: Session) => void;
  theme: ThemeMode;
  onThemeChange: (theme: ThemeMode) => void;
}

export function SignIn({ onLogin, theme, onThemeChange }: SignInProps) {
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
      if (!controller.signal.aborted) {
        setError(err instanceof ApiError && err.status === 401
          ? 'Tên đăng nhập hoặc mật khẩu không đúng.'
          : 'Không thể đăng nhập: ' + String(err));
      }
    } finally {
      if (!controller.signal.aborted) {
        setBusy(false);
        setPassword('');
      }
      request.current = null;
    }
  }

  return (
    <div className="bf-auth-page">
      <aside className="bf-auth-aside">
        <BrandLogo variant="inverse" size="lg" />
        <div className="bf-auth-aside__message">
          <p className="bf-eyebrow">ENTERPRISE APPLICATION FACTORY</p>
          <h1>Turn business ideas into working software.</h1>
          <p>Define your business, model your data and workflows, then generate a standalone application with a verifiable architecture.</p>
        </div>
        <img className="bf-auth-aside__art" src="/illustrations/empty-generation.svg" alt="" aria-hidden="true" />
        <div className="bf-auth-aside__footer">DEFINE · MODEL · GENERATE · DELIVER</div>
      </aside>

      <main className="bf-auth-main">
        <div className="bf-auth-topbar">
          <ThemePicker value={theme} onChange={onThemeChange} />
        </div>
        <section className="bf-auth-card" aria-labelledby="signin-title">
          <BrandLogo size="sm" />
          <p className="bf-eyebrow">WELCOME BACK</p>
          <h2 id="signin-title">Đăng nhập</h2>
          <p className="bf-auth-card__description">Truy cập các project và Business Definition thuộc workspace được cấp quyền.</p>
          <form className="bf-auth-form" onSubmit={submit} aria-busy={busy}>
            <label htmlFor="bf-username">
              Tên đăng nhập
              <input
                id="bf-username"
                name="username"
                autoComplete="username"
                autoFocus
                required
                value={username}
                onChange={event => setUsername(event.target.value)}
                placeholder="Nhập tên đăng nhập"
              />
            </label>
            <label htmlFor="bf-password">
              Mật khẩu
              <input
                id="bf-password"
                name="password"
                type="password"
                autoComplete="current-password"
                required
                value={password}
                onChange={event => setPassword(event.target.value)}
                placeholder="Nhập mật khẩu"
              />
            </label>
            <Button type="submit" label={busy ? 'Đang đăng nhập…' : 'Đăng nhập'} busy={busy} />
          </form>
          <StatusMessage kind="error" message={error} />
        </section>
      </main>
    </div>
  );
}
