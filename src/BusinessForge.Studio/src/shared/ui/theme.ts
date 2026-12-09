export type ThemeMode = 'light' | 'dark' | 'system';

const STORAGE_KEY = 'businessforge.theme';

export function getInitialTheme(): ThemeMode {
  try {
    const stored = window.localStorage.getItem(STORAGE_KEY);
    if (stored === 'light' || stored === 'dark' || stored === 'system') return stored;
  } catch {
    // Storage may be disabled by the browser; system remains the safe default.
  }
  return 'system';
}

export function applyTheme(mode: ThemeMode): void {
  const root = document.documentElement;
  root.dataset.theme = mode;
  root.style.colorScheme = mode === 'system' ? 'light dark' : mode;
  try {
    window.localStorage.setItem(STORAGE_KEY, mode);
  } catch {
    // The theme still applies for this session when storage is unavailable.
  }
}
