import { nextTabIndex } from './ui-primitives';
import type { TabsProps } from './ui-primitives';

export function Tabs<Id extends string>({ idBase, label, activeId, items, onChange }: TabsProps<Id>) {
  return (
    <div className="tabs" role="tablist" aria-label={label}>
      {items.map((item, idx) => {
        const selected = item.id === activeId;
        return (
          <button
            key={item.id}
            type="button"
            id={`${idBase}-tab-${item.id}`}
            role="tab"
            aria-controls={`${idBase}-panel-${item.id}`}
            className={`tab${selected ? ' active' : ''}`}
            aria-selected={selected}
            disabled={item.disabled}
            tabIndex={selected ? 0 : -1}
            onClick={() => {
              if (!item.disabled) onChange(item.id);
            }}
            onKeyDown={(e) => {
              if (!['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(e.key)) return;
              e.preventDefault();
              const targetIdx = nextTabIndex(items, idx, e.key);
              const target = items[targetIdx];
              if (targetIdx === idx || !target || target.disabled) return;
              // Changing selected state alone does not move the browser's focus.
              e.currentTarget.closest('[role="tablist"]')
                ?.querySelectorAll<HTMLButtonElement>('button[role="tab"]')[targetIdx]?.focus();
              onChange(target.id);
            }}
          >
            {item.label}
          </button>
        );
      })}
    </div>
  );
}
