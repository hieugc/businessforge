import { useCallback, useEffect, useState } from 'react';
import type { Session } from '../shared/api/session-api';
import { SignIn } from '../features/auth/SignIn';
import { WorkspaceDashboard } from './shell/WorkspaceDashboard';
import { applyTheme, getInitialTheme } from '../shared/ui/theme';
import type { ThemeMode } from '../shared/ui/theme';

export function App() {
  // Keep the bearer in memory only; refresh requires a fresh login.
  const [session, setSession] = useState<Session | null>(null);
  const [theme, setTheme] = useState<ThemeMode>(getInitialTheme);
  const signOut = useCallback(() => setSession(null), []);

  useEffect(() => {
    applyTheme(theme);
  }, [theme]);

  return session ? (
    <WorkspaceDashboard session={session} onSignOut={signOut} theme={theme} onThemeChange={setTheme} />
  ) : (
    <SignIn onLogin={setSession} theme={theme} onThemeChange={setTheme} />
  );
}
