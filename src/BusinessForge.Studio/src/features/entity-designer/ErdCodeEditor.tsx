import { useRef, useState, type KeyboardEvent } from 'react';
import { Button } from '../../shared/ui/Button';
import {
  applyErdSuggestion,
  getErdCodeSuggestions,
  type CodeSuggestion,
} from './erd-autocomplete';

export interface ErdCodeEditorProps {
  lang: 'mermaid' | 'json';
  value: string;
  entityNames: readonly string[];
  readOnly: boolean;
  ariaLabel: string;
  onChange: (nextValue: string) => void;
}

export function ErdCodeEditor({
  lang,
  value,
  entityNames,
  readOnly,
  ariaLabel,
  onChange,
}: ErdCodeEditorProps) {
  const textareaRef = useRef<HTMLTextAreaElement>(null);
  const [cursor, setCursor] = useState(0);
  const [open, setOpen] = useState(false);
  const [forceOpen, setForceOpen] = useState(false);
  const [activeIndex, setActiveIndex] = useState(0);

  const query = open
    ? getErdCodeSuggestions(lang, value, cursor, entityNames, forceOpen)
    : { prefix: '', items: [] as readonly CodeSuggestion[] };
  const items = query.items;
  const safeIndex = items.length > 0 ? Math.min(activeIndex, items.length - 1) : 0;

  function acceptSuggestion(item: CodeSuggestion) {
    const applied = applyErdSuggestion(value, cursor, query.prefix, item);
    onChange(applied.nextText);
    setOpen(false);
    setForceOpen(false);
    setActiveIndex(0);
    window.requestAnimationFrame(() => {
      const el = textareaRef.current;
      if (el) {
        el.focus();
        el.setSelectionRange(applied.nextCursor, applied.nextCursor);
      }
    });
  }

  function handleKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if ((event.ctrlKey || event.metaKey) && event.key === ' ') {
      event.preventDefault();
      setCursor(event.currentTarget.selectionStart ?? value.length);
      setForceOpen(true);
      setOpen(true);
      setActiveIndex(0);
      return;
    }
    if (!open || items.length === 0) return;

    if (event.key === 'ArrowDown') {
      event.preventDefault();
      setActiveIndex((i) => (i + 1) % items.length);
    } else if (event.key === 'ArrowUp') {
      event.preventDefault();
      setActiveIndex((i) => (i - 1 + items.length) % items.length);
    } else if (event.key === 'Enter' || event.key === 'Tab') {
      event.preventDefault();
      acceptSuggestion(items[safeIndex]);
    } else if (event.key === 'Escape') {
      event.preventDefault();
      setOpen(false);
      setForceOpen(false);
    }
  }

  return (
    <div className="bf-code-editor">
      <textarea
        ref={textareaRef}
        aria-label={ariaLabel}
        className="w-full flex-1 min-h-[280px] resize-none rounded-md border border-[var(--bf-color-border)] bg-[var(--bf-color-bg)] p-2 font-mono text-xs text-[var(--bf-color-text)]"
        value={value}
        readOnly={readOnly}
        spellCheck={false}
        onChange={(e) => {
          onChange(e.target.value);
          setCursor(e.target.selectionStart ?? e.target.value.length);
          setForceOpen(false);
          setOpen(true);
          setActiveIndex(0);
        }}
        onKeyDown={handleKeyDown}
        onBlur={() => {
          window.setTimeout(() => {
            setOpen(false);
            setForceOpen(false);
          }, 150);
        }}
      />
      {!readOnly && open && items.length > 0 && (
        <div className="bf-code-autocomplete" role="listbox" aria-label="Gợi ý cú pháp">
          {items.map((item, idx) => (
            <Button
              key={item.label}
              unstyled
              size="sm"
              className={`bf-code-autocomplete__item${idx === safeIndex ? ' is-active' : ''}`}
              label={`${item.label} — ${item.hint}`}
              onActivate={() => acceptSuggestion(item)}
            />
          ))}
        </div>
      )}
    </div>
  );
}
