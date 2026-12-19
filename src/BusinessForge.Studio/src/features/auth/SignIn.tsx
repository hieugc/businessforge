import {featureTours} from '../../shared/ui/feature-tour-steps';
import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { login } from '../../shared/api/session-api';
import type { Session } from '../../shared/api/session-api';
import { BrandLogo } from '../../shared/ui/BrandLogo';
import { Button } from '../../shared/ui/Button';
import { FormField } from '../../shared/ui/FormField';
import { StatusMessage } from '../../shared/ui/StatusMessage';
import { PreferencesControls } from '../../shared/preferences/PreferencesControls';
import { usePreferences } from '../../shared/preferences/PreferencesProvider';
import { authErrorMessageKey } from '../../shared/preferences/messages';
import type { ThemeMode } from '../../shared/ui/theme';

export interface SignInProps {
  onLogin: (session: Session) => void;
  theme?: ThemeMode;
  onThemeChange?: (theme: ThemeMode) => void;
}

export function SignIn({ onLogin }: SignInProps) {
  const { t, locale } = usePreferences();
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
        setError(t(authErrorMessageKey(err)));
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
          <h2>{locale==='vi'?'Từ đặc tả nghiệp vụ đến ứng dụng':'From business definition to application'}</h2>
          <p>{locale==='vi'?'Mô hình hóa dữ liệu, quy tắc và luồng xử lý. Sinh ứng dụng độc lập từ revision đã lưu.':'Model data, rules and workflows. Generate a standalone application from a saved revision.'}</p>
        </div>
        <img className="bf-auth-aside__art" src="/illustrations/empty-generation.svg" alt="" aria-hidden="true" />
      </aside>

      <main className="bf-auth-main">
        <div className="bf-auth-topbar">
          <PreferencesControls />
        </div>
        <section className="bf-auth-card" aria-labelledby="signin-title" data-tour="sign-in">
          <BrandLogo size="sm" />
          <h1 id="signin-title">{t('signIn')}</h1>
          <p className="bf-auth-card__description">{t('signInIntro')}</p>
          <form className="bf-auth-form" onSubmit={submit} aria-busy={busy}>
            <FormField
              id="bf-username"
              label={t('username')}
              autoComplete="username"
              required
              value={username}
              onValueChange={setUsername}
              placeholder={t('username')}
            />
            <FormField
              id="bf-password"
              label={t('password')}
              type="password"
              autoComplete="current-password"
              required
              value={password}
              onValueChange={setPassword}
              placeholder={t('password')}
            />
            <details><summary>{locale==='en'?'User Onboarding Tour':'Hướng dẫn đăng nhập'}</summary>
              <p>{locale==='en'?featureTours.auth[0][2]:featureTours.auth[0][1]}</p>
            </details>
            <Button type="submit" label={busy ? t('signingIn') : t('signIn')} busy={busy} />
          </form>
          <StatusMessage kind="error" message={error} />
        </section>
      </main>
    </div>
  );
}
