import { Icon } from './Icon';
import type { ThemeMode } from './theme';

export interface ThemePickerProps {
  value: ThemeMode;
  onChange: (value: ThemeMode) => void;
}

export function ThemePicker({ value, onChange }: ThemePickerProps) {
  const icon = value === 'dark' ? 'moon' : value === 'light' ? 'sun' : 'monitor';
  return (
    <label className="bf-theme-picker">
      <Icon name={icon} size={17} />
      <span className="bf-sr-only">Giao diện</span>
      <select aria-label="Giao diện" value={value} onChange={event => onChange(event.target.value as ThemeMode)}>
        <option value="system">Theo hệ thống</option>
        <option value="light">Sáng</option>
        <option value="dark">Tối</option>
      </select>
    </label>
  );
}
