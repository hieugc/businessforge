import { useCallback, useState } from 'react';
import type { Session } from '../shared/api/session-api';
import { SignIn } from '../features/auth/SignIn';
import { WorkspaceDashboard } from './shell/WorkspaceDashboard';
import { PreferencesProvider } from '../shared/preferences/PreferencesProvider';
import { ToastProvider } from '../shared/ui/ToastProvider';
import { getInitialTheme } from '../shared/ui/theme';
import type { ThemeMode } from '../shared/ui/theme';

const SESSION_STORAGE_KEY = 'bf.studio.session';

function loadStoredSession(): Session | null {
  try {
    const raw = window.sessionStorage.getItem(SESSION_STORAGE_KEY);
    if (!raw) return null;
    const parsed = JSON.parse(raw) as Partial<Session>;
    if (typeof parsed.token === 'string' && parsed.token && typeof parsed.userId === 'string') {
      return parsed as Session;
    }
    return null;
  } catch {
    return null;
  }
}

export function App() {
  const [session, setSession] = useState<Session | null>(loadStoredSession);
  const [theme, setTheme] = useState<ThemeMode>(getInitialTheme);

  const handleLogin = useCallback((nextSession: Session) => {
    try {
      window.sessionStorage.setItem(SESSION_STORAGE_KEY, JSON.stringify(nextSession));
    } catch {
      // Ignore storage quota errors; keep in-memory session active.
    }
    setSession(nextSession);
  }, []);

  const signOut = useCallback(() => {
    try {
      window.sessionStorage.removeItem(SESSION_STORAGE_KEY);
    } catch {
      // Ignore storage errors during sign-out.
    }
    setSession(null);
  }, []);

  return (
    <PreferencesProvider>
      <ToastProvider>
        {session ? (
          <WorkspaceDashboard session={session} onSessionChange={handleLogin} onSignOut={signOut} theme={theme} onThemeChange={setTheme} />
        ) : (
          <SignIn onLogin={handleLogin} theme={theme} onThemeChange={setTheme} />
        )}
      </ToastProvider>
    </PreferencesProvider>
  );
}
