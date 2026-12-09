# Interface and Function Contract — BF-STUDIO-PREFS-01

## Boundary declaration
Proposed module: Studio shared/preferences. Types: Locale = 'vi' | 'en'; ThemePreference = 'light' | 'dark' | 'system'; ResolvedTheme = 'light' | 'dark'; Preferences = { locale: Locale; theme: ThemePreference }. MessageKey lấy từ catalog chuẩn; en phải đủ cùng tập khóa.

## Method inventory
- `parsePreferences(raw: string | null): Preferences`: parse kiểu, mặc định an toàn với input bất kỳ.
- `resolveTheme(theme: ThemePreference, systemIsDark: boolean): ResolvedTheme`: pure.
- `translate(locale: Locale, key: MessageKey): string`: pure, fallback vi.
- `usePreferences(): { locale: Locale; theme: ThemePreference; resolvedTheme: ResolvedTheme; setLocale(value: Locale): void; setTheme(value: ThemePreference): void; t(key: MessageKey): string }`: app wrapper.
- `authErrorMessageKey(error: unknown): MessageKey`: không dùng text từ server, mở rộng theo BF-API-RESPONSE-01 khi contract có sẵn.

## Function call graph
UI controls → setters → provider → storage và root attributes; matchMedia event → resolveTheme → data-theme; API error → authErrorMessageKey → translate → StatusMessage.

## Dependency rules
Không đưa domain hay workspace vào provider; auth API giữ xử lý HTTP và không import translation catalog.

## Compile and contract checks
Studio tsc/build, no package diff, fixtures cho typing, repeated toggle và fallback.
