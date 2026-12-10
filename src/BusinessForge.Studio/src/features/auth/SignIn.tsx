import {featureTours} from '../../shared/ui/feature-tour-steps';
import { useEffect, useRef, useState } from 'react';
import type { FormEvent } from 'react';
import { login } from '../../shared/api/session-api';
import type { Session } from '../../shared/api/session-api';
import { BrandLogo } from '../../shared/ui/BrandLogo';
import { Button } from '../../shared/ui/Button';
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
          <p className="bf-eyebrow">ENTERPRISE APPLICATION FACTORY</p>
          <h1>Turn business ideas into working software.</h1>
          <p>Define your business, model your data and workflows, then generate a standalone application with a verifiable architecture.</p>
        </div>
        <img className="bf-auth-aside__art" src="/illustrations/empty-generation.svg" alt="" aria-hidden="true" />
        <div className="bf-auth-aside__footer">DEFINE · MODEL · GENERATE · DELIVER</div>
      </aside>

      <main className="bf-auth-main">
        <div className="bf-auth-topbar">
          <PreferencesControls />
        </div>
        <section className="bf-auth-card" aria-labelledby="signin-title" data-tour="sign-in">
          <BrandLogo size="sm" />
          <p className="bf-eyebrow">WELCOME BACK</p>
          <h2 id="signin-title">{t('signIn')}</h2>
          <p className="bf-auth-card__description">{t('signInIntro')}</p>
          <form className="bf-auth-form" onSubmit={submit} aria-busy={busy}>
            <label htmlFor="bf-username">
              {t('username')}
              <input
                id="bf-username"
                name="username"
                autoComplete="username"
                autoFocus
                required
                value={username}
                onChange={event => setUsername(event.target.value)}
                placeholder={t('username')}
              />
            </label>
            <label htmlFor="bf-password">
              {t('password')}
              <input
                id="bf-password"
                name="password"
                type="password"
                autoComplete="current-password"
                required
                value={password}
                onChange={event => setPassword(event.target.value)}
                placeholder={t('password')}
              />
            </label>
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
