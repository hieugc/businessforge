export type UiTone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';
export type UiButtonVariant = 'primary' | 'secondary' | 'quiet' | 'danger';
export type UiSize = 'sm' | 'md';

export const SHARED_UI_PRIMITIVES = [
  'AppShell',
  'Badge',
  'BrandLogo',
  'Button',
  'DataTable',
  'EmptyState',
  'FormField',
  'Icon',
  'Modal',
  'PageHeader',
  'Panel',
  'StatusMessage',
  'Tabs',
  'ThemePicker',
] as const;
