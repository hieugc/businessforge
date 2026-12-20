export type ToastKind = 'success' | 'info' | 'error';

export interface ToastInput {
  kind: ToastKind;
  message: string;
  durationMs?: number;
}

export interface ToastItem {
  id: string;
  kind: ToastKind;
  message: string;
  durationMs: number;
  createdAt: number;
}

const MAX_VISIBLE_TOASTS = 4;
const DEDUPE_WINDOW_MS = 1500;
let sequence = 0;

export function defaultToastDuration(kind: ToastKind): number {
  return kind === 'error' ? 8000 : 4000;
}

export function enqueueToast(
  items: readonly ToastItem[],
  input: ToastInput,
  now = Date.now()
): readonly ToastItem[] {
  const message = input.message.trim();
  if (!message) return items;

  const durationMs = input.durationMs ?? defaultToastDuration(input.kind);
  const existing = items.find(
    (item) => item.kind === input.kind && item.message === message && now - item.createdAt <= DEDUPE_WINDOW_MS
  );
  if (existing) {
    return items.map((item) =>
      item.id === existing.id ? { ...item, createdAt: now, durationMs } : item
    );
  }

  sequence += 1;
  const next: ToastItem = {
    id: `toast-${now}-${sequence}`,
    kind: input.kind,
    message,
    durationMs,
    createdAt: now,
  };
  return [...items, next].slice(-MAX_VISIBLE_TOASTS);
}

export function dismissToastItem(items: readonly ToastItem[], id: string): readonly ToastItem[] {
  return items.filter((item) => item.id !== id);
}
