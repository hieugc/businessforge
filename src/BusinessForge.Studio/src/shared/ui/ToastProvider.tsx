import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from 'react';
import { Button } from './Button';
import { Icon } from './Icon';
import { dismissToastItem, enqueueToast, type ToastInput, type ToastItem } from './toast-store';
import './toast.css';

export type { ToastInput, ToastItem, ToastKind } from './toast-store';

interface ToastContextValue {
  showToast: (input: ToastInput) => void;
  dismissToast: (id: string) => void;
}

const noopToastContext: ToastContextValue = {
  showToast: () => {},
  dismissToast: () => {},
};

const ToastContext = createContext<ToastContextValue>(noopToastContext);

export function ToastProvider({ children }: { children: ReactNode }) {
  const [items, setItems] = useState<readonly ToastItem[]>([]);

  const showToast = useCallback((input: ToastInput) => {
    setItems((current) => enqueueToast(current, input));
  }, []);

  const dismissToast = useCallback((id: string) => {
    setItems((current) => dismissToastItem(current, id));
  }, []);

  useEffect(() => {
    if (items.length === 0) return;
    const timers = items.map((item) => {
      const remaining = Math.max(250, item.durationMs - (Date.now() - item.createdAt));
      return window.setTimeout(() => {
        setItems((current) => dismissToastItem(current, item.id));
      }, remaining);
    });
    return () => {
      for (const timer of timers) window.clearTimeout(timer);
    };
  }, [items]);

  const value = useMemo(() => ({ showToast, dismissToast }), [showToast, dismissToast]);

  return (
    <ToastContext.Provider value={value}>
      {children}
      <ToastViewport items={items} onDismiss={dismissToast} />
    </ToastContext.Provider>
  );
}

export function useToast(): ToastContextValue {
  return useContext(ToastContext);
}

function ToastViewport({
  items,
  onDismiss,
}: {
  items: readonly ToastItem[];
  onDismiss: (id: string) => void;
}) {
  if (items.length === 0) return null;

  return (
    <div className="bf-toast-viewport" aria-label="Thông báo hệ thống">
      {items.map((item) => (
        <div
          key={item.id}
          className={`bf-toast bf-toast--${item.kind}`}
          role={item.kind === 'error' ? 'alert' : 'status'}
          aria-live={item.kind === 'error' ? 'assertive' : 'polite'}
        >
          <span className="bf-toast__icon" aria-hidden="true">
            {item.kind === 'success' ? (
              <Icon name="check-circle" size={16} />
            ) : item.kind === 'error' ? (
              <Icon name="alert-triangle" size={16} />
            ) : (
              <Icon name="info" size={16} />
            )}
          </span>
          <p className="bf-toast__message">{item.message}</p>
          <div className="bf-toast__close">
            <Button
              variant="quiet"
              size="sm"
              label="×"
              ariaLabel="Đóng thông báo"
              onActivate={() => onDismiss(item.id)}
            />
          </div>
        </div>
      ))}
    </div>
  );
}
