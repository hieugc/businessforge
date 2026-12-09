import {useCallback,useState} from 'react';
import type {Session} from '../shared/api/session-api';
import {SignIn} from '../features/auth/SignIn';
import {WorkspaceDashboard} from './shell/WorkspaceDashboard';
export function App() {
  // Keep bearer in memory only; refresh requires a fresh login.
  const [session, setSession] = useState<Session | null>(null);
  const signOut = useCallback(() => setSession(null), []);
  return <main><header><div className="brand">BF / BusinessForge</div>
    <span className="subtitle">Business compiler · Studio</span>
    {session && <button onClick={signOut}>Đăng xuất</button>}</header>
    {session ? <WorkspaceDashboard session={session} onSignOut={signOut} /> : <SignIn onLogin={setSession} />}
    <footer>BusinessForge · scoped workspace catalog</footer>
  </main>;
}
