import { useEffect, useId, useRef, useState } from 'react';
import type { KeyboardEvent } from 'react';
import type { Locale } from '../../preferences/preferences';
import { FormField } from '../FormField';
import { Icon } from '../Icon';
import { Modal } from '../Modal';
import type { StudioDestination, StudioSection } from './StudioNavigation';

interface StudioCommandPaletteProps {
  open: boolean;
  destinations: readonly StudioDestination[];
  favorites: readonly StudioSection[];
  recent: readonly StudioSection[];
  locale: Locale;
  onClose: () => void;
  onNavigate: (id: StudioSection) => void;
}

export function StudioCommandPalette({
  open, destinations, favorites, recent, locale, onClose, onNavigate,
}: StudioCommandPaletteProps) {
  const isVi = locale === 'vi';
  const id = useId();
  const input = useRef<HTMLInputElement>(null);
  const [query, setQuery] = useState('');
  const [index, setIndex] = useState(0);
  const matching = destinations.filter(item => item.label.toLocaleLowerCase(locale).includes(query.trim().toLocaleLowerCase(locale)));
  const favoriteItems = matching.filter(item => favorites.includes(item.id));
  const recentItems = recent.flatMap(id => matching.filter(item => item.id === id && !favorites.includes(id)));
  const groups = [
    { id: 'favorites', label: isVi ? 'Yêu thích' : 'Favorites', items: favoriteItems },
    { id: 'recent', label: isVi ? 'Vừa mở' : 'Recent', items: recentItems },
    { id: 'destinations', label: isVi ? 'Màn hình' : 'Destinations',
      items: matching.filter(item => !favorites.includes(item.id) && !recent.includes(item.id)) },
  ];
  const entries = [...favoriteItems, ...recentItems, ...groups[2].items];
  const active = entries[Math.min(index, Math.max(0, entries.length - 1))];
  const listId = id + '-results';
  const optionId = (section: StudioSection) => id + '-' + section;

  useEffect(() => {
    if (!open) {
      setQuery('');
      setIndex(0);
      return;
    }
    const frame = requestAnimationFrame(() => input.current?.focus());
    return () => cancelAnimationFrame(frame);
  }, [open]);

  function choose(section: StudioSection) {
    onClose();
    onNavigate(section);
  }

  function handleKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    if (event.nativeEvent.isComposing) return;
    if (event.key === 'Escape') {
      event.preventDefault();
      onClose();
      return;
    }
    if (!active) return;
    const current = entries.indexOf(active);
    if (event.key === 'Enter') {
      event.preventDefault();
      choose(active.id);
      return;
    }
    const indices: Record<string, number> = {
      ArrowDown: (current + 1) % entries.length,
      ArrowUp: (current + entries.length - 1) % entries.length,
      Home: 0,
      End: entries.length - 1,
    };
    const next = indices[event.key];
    if (typeof next !== 'number') return;
    event.preventDefault();
    setIndex(next);
    document.getElementById(optionId(entries[next].id))?.scrollIntoView({ block: 'nearest' });
  }

  return (
    <Modal open={open} title={isVi ? 'Tìm nhanh' : 'Quick search'} onClose={onClose}>
      <FormField id={id} label={isVi ? 'Tên màn hình' : 'Screen name'}
        type="search" inputRef={input} value={query} onKeyDown={handleKeyDown}
        onValueChange={value => { setQuery(value); setIndex(0); }}
        combobox={{ listId, expanded: open, activeId: active && optionId(active.id) }}
      />
      <ul className="bf-command-results" id={listId} role="listbox" aria-label={isVi ? 'Kết quả' : 'Results'}>
        {groups.filter(group => group.items.length > 0).map(group => (
          <li key={group.id} role="presentation">
            <ul role="group" aria-label={group.label}>
              <li className="bf-command-group" role="presentation">{group.label}</li>
              {group.items.map(item => (
                <li key={item.id} id={optionId(item.id)} role="option" aria-selected={active?.id === item.id}
                  onMouseDown={event => event.preventDefault()} onClick={() => choose(item.id)}
                  onKeyDown={event => { if (event.key === 'Enter' || event.key === ' ') choose(item.id); }}>
                  <Icon name={item.icon} size={16} />{item.label}
                </li>
              ))}
            </ul>
          </li>
        ))}
      </ul>
      {!active && <p role="status">{isVi ? 'Không tìm thấy màn hình.' : 'No matching screen.'}</p>}
    </Modal>
  );
}
