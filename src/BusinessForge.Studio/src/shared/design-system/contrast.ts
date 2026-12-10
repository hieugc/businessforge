export type ThemeMode = 'light' | 'dark' | 'system';
export type ResolvedTheme = 'light' | 'dark';

export interface Rgb {
  r: number;
  g: number;
  b: number;
}

export interface Rgba extends Rgb {
  a: number;
}

export interface ContrastPair {
  id: string;
  foreground: string;
  background: string;
  minRatio: number;
  reason: string;
}

export interface ContrastFinding {
  pairId: string;
  theme: ResolvedTheme;
  route: string;
  selector: string;
  state: string;
  foreground: string;
  background: string;
  ratio: number;
  minRatio: number;
  result: 'pass' | 'fail' | 'manual-required' | 'not-run';
}

function linearizeChannel(channel: number): number {
  const srgb = channel / 255;
  return srgb <= 0.04045 ? srgb / 12.92 : ((srgb + 0.055) / 1.055) ** 2.4;
}

/** Computes WCAG 2.2 relative luminance for an sRGB color. */
export function relativeLuminance(rgb: Rgb): number {
  const r = linearizeChannel(rgb.r);
  const g = linearizeChannel(rgb.g);
  const b = linearizeChannel(rgb.b);
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

/** Computes exact unrounded contrast ratio between two sRGB colors. */
export function contrastRatio(fg: Rgb, bg: Rgb): number {
  const l1 = relativeLuminance(fg);
  const l2 = relativeLuminance(bg);
  const lighter = Math.max(l1, l2);
  const darker = Math.min(l1, l2);
  return (lighter + 0.05) / (darker + 0.05);
}

/** Composites an RGBA foreground over an opaque RGB background. */
export function composite(fg: Rgba, bg: Rgb): Rgb {
  const alpha = Math.max(0, Math.min(1, fg.a));
  return {
    r: Math.round(fg.r * alpha + bg.r * (1 - alpha)),
    g: Math.round(fg.g * alpha + bg.g * (1 - alpha)),
    b: Math.round(fg.b * alpha + bg.b * (1 - alpha)),
  };
}

/** Parses #RRGGBB, rgb(...), or rgba(...) into RGBA; returns null for unsupported syntax. */
export function parseCssColor(value: string): Rgba | null {
  const trimmed = value.trim();
  const hex = trimmed.match(/^#([0-9a-fA-F]{6})$/);
  if (hex) {
    const n = Number.parseInt(hex[1], 16);
    return { r: (n >> 16) & 255, g: (n >> 8) & 255, b: n & 255, a: 1 };
  }
  const rgb = trimmed.match(/^rgba?\(\s*([\d.]+)\s*,\s*([\d.]+)\s*,\s*([\d.]+)(?:\s*,\s*([\d.]+))?\s*\)$/);
  if (rgb) {
    return {
      r: Number(rgb[1]),
      g: Number(rgb[2]),
      b: Number(rgb[3]),
      a: rgb[4] === undefined ? 1 : Number(rgb[4]),
    };
  }
  return null;
}

/** Evaluates contrast pairs without rounding threshold comparisons. */
export function checkPairs(
  theme: ResolvedTheme,
  pairs: readonly ContrastPair[],
  route = 'tokens',
): ContrastFinding[] {
  return pairs.map((pair) => {
    const fg = parseCssColor(pair.foreground);
    const bg = parseCssColor(pair.background);
    if (!fg || !bg || bg.a < 1) {
      return {
        pairId: pair.id,
        theme,
        route,
        selector: pair.id,
        state: 'default',
        foreground: pair.foreground,
        background: pair.background,
        ratio: 0,
        minRatio: pair.minRatio,
        result: 'manual-required',
      };
    }
    const effectiveFg = fg.a < 1 ? composite(fg, bg) : fg;
    const ratio = contrastRatio(effectiveFg, bg);
    return {
      pairId: pair.id,
      theme,
      route,
      selector: pair.id,
      state: 'default',
      foreground: pair.foreground,
      background: pair.background,
      ratio,
      minRatio: pair.minRatio,
      result: ratio >= pair.minRatio ? 'pass' : 'fail',
    };
  });
}
