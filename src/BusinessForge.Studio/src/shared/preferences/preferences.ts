export type Locale = 'vi' | 'en';
export type ThemePreference = 'light' | 'dark' | 'system';
export type ResolvedTheme = 'light' | 'dark';
export type Preferences = { locale: Locale; theme: ThemePreference };

export const preferencesKey = 'businessforge.studio.preferences.v1';
export const systemDarkQuery = '(prefers-color-scheme: dark)';

export function parsePreferences(raw: string | null): Preferences {
  try {
    const value = raw ? JSON.parse(raw) : null;
    return {
      locale: value?.locale === 'en' ? 'en' : 'vi',
      theme: value?.theme === 'dark' || value?.theme === 'light' ? value.theme : 'system',
    };
  } catch {
    return {locale:'vi', theme:'system'};
  }
}

export function resolveTheme(theme: ThemePreference, systemIsDark: boolean): ResolvedTheme {
  return theme === 'system' ? (systemIsDark ? 'dark' : 'light') : theme;
}
