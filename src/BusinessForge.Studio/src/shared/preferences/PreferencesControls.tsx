import {usePreferences} from './PreferencesProvider';

export function PreferencesControls() {
  const {locale, theme, setLocale, setTheme, t} = usePreferences();
  return <div className="studio-preferences">
    <label><span>{t('language')}</span>
      <select value={locale} onChange={event => setLocale(event.target.value === 'en' ? 'en' : 'vi')}>
        <option value="vi">Tiếng Việt</option><option value="en">English</option>
      </select>
    </label>
    <label><span>{t('theme')}</span>
      <select value={theme} onChange={event => {
        const next = event.target.value;
        setTheme(next === 'light' || next === 'dark' ? next : 'system');
      }}>
        <option value="system">{t('system')}</option>
        <option value="light">{t('light')}</option>
        <option value="dark">{t('dark')}</option>
      </select>
    </label>
  </div>;
}
