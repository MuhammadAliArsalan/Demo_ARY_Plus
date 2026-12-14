import { useEffect, useId, useMemo, useRef, useState } from 'react';
import type { KeyboardEvent } from 'react';
import type { ShowListItem } from '../api/types';
import styles from './ShowPicker.module.css';

interface ShowPickerProps {
  shows: ShowListItem[];
  /** ID of the show currently selected; its name is shown when the input is not being edited. */
  selectedId?: string | null;
  onSelect: (id: string) => void;
  label: string;
  /** Hide the label visually (it stays available to screen readers). */
  hideLabel?: boolean;
  placeholder?: string;
  disabled?: boolean;
  compact?: boolean;
}

/**
 * Searchable show picker following the WAI-ARIA combobox pattern (editable input + listbox popup).
 * Typing filters case-insensitively; ArrowUp/ArrowDown move the highlight, Enter selects, Escape closes.
 */
export function ShowPicker({
  shows,
  selectedId = null,
  onSelect,
  label,
  hideLabel = false,
  placeholder = 'Search shows…',
  disabled = false,
  compact = false,
}: ShowPickerProps) {
  const baseId = useId();
  const inputId = `${baseId}-input`;
  const listboxId = `${baseId}-listbox`;
  const optionId = (index: number) => `${baseId}-option-${index}`;

  const inputRef = useRef<HTMLInputElement>(null);
  const [open, setOpen] = useState(false);
  // null = not editing: the input shows the selected show's name and the list is unfiltered.
  const [query, setQuery] = useState<string | null>(null);
  const [activeIndex, setActiveIndex] = useState(-1);

  const selectedName = shows.find((show) => show.id === selectedId)?.name ?? '';
  const filterText = (query ?? '').trim().toLowerCase();

  const filtered = useMemo(
    () => (filterText ? shows.filter((show) => show.name.toLowerCase().includes(filterText)) : shows),
    [shows, filterText],
  );

  const activeOption = open && activeIndex >= 0 ? filtered[activeIndex] : undefined;

  useEffect(() => {
    if (open && activeIndex >= 0) {
      document.getElementById(optionId(activeIndex))?.scrollIntoView({ block: 'nearest' });
    }
    // optionId only depends on baseId, which is stable.
  }, [open, activeIndex]);

  function openList(highlight: 'selected' | 'first' | 'last' = 'selected') {
    const selectedIndex = filtered.findIndex((show) => show.id === selectedId);
    const index =
      highlight === 'last' ? filtered.length - 1 : highlight === 'first' || selectedIndex < 0 ? 0 : selectedIndex;
    setOpen(true);
    setActiveIndex(filtered.length > 0 ? index : -1);
  }

  function close() {
    setOpen(false);
    setQuery(null);
    setActiveIndex(-1);
  }

  function choose(show: ShowListItem) {
    close();
    if (show.id !== selectedId) {
      onSelect(show.id);
    }
  }

  function handleKeyDown(event: KeyboardEvent<HTMLInputElement>) {
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        if (!open) {
          openList();
        } else if (filtered.length > 0) {
          setActiveIndex((index) => (index + 1) % filtered.length);
        }
        break;
      case 'ArrowUp':
        event.preventDefault();
        if (!open) {
          openList('last');
        } else if (filtered.length > 0) {
          setActiveIndex((index) => (index <= 0 ? filtered.length - 1 : index - 1));
        }
        break;
      case 'Home':
      case 'End':
        if (open && filtered.length > 0) {
          event.preventDefault();
          setActiveIndex(event.key === 'Home' ? 0 : filtered.length - 1);
        }
        break;
      case 'Enter':
        if (open && activeOption) {
          event.preventDefault();
          choose(activeOption);
        }
        break;
      case 'Escape':
        if (open || query !== null) {
          event.preventDefault();
          close();
        }
        break;
      case 'Tab':
        close();
        break;
      default:
        break;
    }
  }

  return (
    <div className={`${styles.picker} ${compact ? styles.compact : ''}`}>
      <label htmlFor={inputId} className={hideLabel ? 'visually-hidden' : styles.label}>
        {label}
      </label>
      <div className={styles.field}>
        <input
          ref={inputRef}
          id={inputId}
          type="text"
          role="combobox"
          className={styles.input}
          value={query ?? selectedName}
          placeholder={placeholder}
          disabled={disabled}
          autoComplete="off"
          spellCheck={false}
          aria-autocomplete="list"
          aria-expanded={open}
          aria-controls={listboxId}
          aria-activedescendant={activeOption ? optionId(activeIndex) : undefined}
          onChange={(event) => {
            setQuery(event.target.value);
            setOpen(true);
            setActiveIndex(event.target.value.trim() ? 0 : -1);
          }}
          onFocus={(event) => event.target.select()}
          onClick={() => {
            if (!open) openList();
          }}
          onKeyDown={handleKeyDown}
          onBlur={close}
        />
        <button
          type="button"
          className={styles.toggle}
          tabIndex={-1}
          aria-label={open ? 'Close show list' : 'Open show list'}
          disabled={disabled}
          // Keep focus in the input so its blur handler doesn't close the list first.
          onMouseDown={(event) => event.preventDefault()}
          onClick={() => {
            if (open) {
              close();
            } else {
              inputRef.current?.focus();
              openList();
            }
          }}
        >
          <span aria-hidden="true">▾</span>
        </button>
      </div>

      <ul id={listboxId} role="listbox" aria-label={label} className={styles.listbox} hidden={!open}>
        {filtered.map((show, index) => (
          <li
            key={show.id}
            id={optionId(index)}
            role="option"
            // Per the APG combobox pattern, aria-selected marks the highlighted option (the aria-activedescendant target).
            aria-selected={index === activeIndex}
            className={`${styles.option} ${index === activeIndex ? styles.active : ''}`}
            onMouseDown={(event) => event.preventDefault()}
            onMouseEnter={() => setActiveIndex(index)}
            onClick={() => choose(show)}
          >
            <span>{show.name}</span>
            {show.id === selectedId && (
              <span className={styles.current}>
                <span aria-hidden="true">✓</span>
                <span className="visually-hidden">(current)</span>
              </span>
            )}
          </li>
        ))}
      </ul>
      {open && filtered.length === 0 && (
        <p className={styles.noMatch} role="status">
          No shows match “{query?.trim()}”.
        </p>
      )}
    </div>
  );
}
