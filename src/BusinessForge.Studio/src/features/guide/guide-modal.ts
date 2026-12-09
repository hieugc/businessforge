import type { GuideSection } from './guide-schema';

export interface TargetRect {
  top: number;
  left: number;
  width: number;
  height: number;
  bottom: number;
  right: number;
}

export interface CalloutPlacement {
  mode: 'centered' | 'anchored';
  top: number;
  left: number;
  arrowDirection: 'none' | 'up' | 'down';
  arrowLeft: number;
}

export function shouldCloseOnBackdropClick(target: unknown, dialog: unknown): boolean {
  return Boolean(dialog && target && target === dialog);
}

export function resolveInitialSectionId(
  sections: readonly GuideSection[],
  contextTab?: string
): string {
  if (sections.length === 0) return '';
  if (contextTab) {
    const matched = sections.find((s) => s.targetTab === contextTab);
    if (matched) return matched.id;
  }
  return sections[0].id;
}

export function computeCalloutPosition(
  targetRect: TargetRect | null,
  viewport: { width: number; height: number },
  calloutSize: { width: number; height: number } = { width: 420, height: 220 }
): CalloutPlacement {
  if (!targetRect) {
    return {
      mode: 'centered',
      top: Math.max(16, Math.round((viewport.height - calloutSize.height) / 2)),
      left: Math.max(16, Math.round((viewport.width - calloutSize.width) / 2)),
      arrowDirection: 'none',
      arrowLeft: 0,
    };
  }

  const gap = 14;
  const maxLeft = Math.max(16, viewport.width - calloutSize.width - 16);
  const targetCenterX = targetRect.left + targetRect.width / 2;
  const left = Math.min(maxLeft, Math.max(16, Math.round(targetCenterX - calloutSize.width / 2)));
  const arrowLeft = Math.min(calloutSize.width - 24, Math.max(16, Math.round(targetCenterX - left)));

  const spaceBelow = viewport.height - targetRect.bottom;
  if (spaceBelow >= calloutSize.height + gap + 16) {
    return {
      mode: 'anchored',
      top: Math.round(targetRect.bottom + gap),
      left,
      arrowDirection: 'up',
      arrowLeft,
    };
  }

  return {
    mode: 'anchored',
    top: Math.max(16, Math.round(targetRect.top - calloutSize.height - gap)),
    left,
    arrowDirection: 'down',
    arrowLeft,
  };
}
