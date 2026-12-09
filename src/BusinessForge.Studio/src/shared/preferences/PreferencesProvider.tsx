import {createContext, useContext, useLayoutEffect, useState, useSyncExternalStore} from 'react';
import type {ReactNode} from 'react';
import {parsePreferences, preferencesKey, resolveTheme, systemDarkQuery} from './preferences';
import type {Locale, Preferences, ResolvedTheme, ThemePreference} from './preferences';
import {translate} from './messages';
import type {MessageKey} from './messages';

type PreferencesContextValue = Preferences & {
  resolvedTheme: ResolvedTheme;
  setLocale(value: Locale): void;
  setTheme(value: ThemePreference): void;
  t(key: MessageKey): string;
};
const PreferencesContext = createContext<PreferencesContextValue | null>(null);

function readPreferences(): Preferences {
  try {
    return parsePreferences(localStorage.getItem(preferencesKey));
  } catch {
    return parsePreferences(null);
  }
}

function getSystemDark(): boolean {
  return window.matchMedia(systemDarkQuery).matches;
}

function subscribeSystemDark(onChange: () => void): () => void {
  const query = window.matchMedia(systemDarkQuery);
  query.addEventListener('change', onChange);
  return () => query.removeEventListener('change', onChange);
}

export function PreferencesProvider({children}: {children: ReactNode}) {
  const [prefs, setPrefs] = useState(readPreferences);
  const systemDark = useSyncExternalStore(subscribeSystemDark, getSystemDark);
  const resolvedTheme = resolveTheme(prefs.theme, systemDark);
  useLayoutEffect(() => {
    // Set theme and document language before the next React paint.
    document.documentElement.lang = prefs.locale;
    document.documentElement.dataset.theme = resolvedTheme;
    try {
      localStorage.setItem(preferencesKey, JSON.stringify(prefs));
    } catch {
      // Current tab continues to work when storage is unavailable.
    }
  }, [prefs, resolvedTheme]);

  const context: PreferencesContextValue = {
    ...prefs, resolvedTheme, t: key => translate(prefs.locale, key),
    setLocale: locale => setPrefs(current => ({...current, locale})),
    setTheme: theme => setPrefs(current => ({...current, theme})),
  };
  return <PreferencesContext.Provider value={context}>{children}</PreferencesContext.Provider>;
}

export function usePreferences(): PreferencesContextValue {
  const preferences = useContext(PreferencesContext);
  if (!preferences) throw new Error('PreferencesProvider is required');
  return preferences;
}
