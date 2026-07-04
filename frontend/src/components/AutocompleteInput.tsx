import React, { useState, useEffect, useRef } from 'react';
import { shoppingApi } from '../services/api';

interface AutocompleteInputProps {
  value: string;
  onChange: (value: string) => void;
  onSelectSuggestion?: (name: string, predictedUnit?: string) => void;
  placeholder?: string;
  className?: string;
  context: 'recipe' | 'shopping' | 'pantry';
  id?: string;
  required?: boolean;
}

// Prediction rules for units
const predictUnit = (name: string, context: 'recipe' | 'shopping' | 'pantry'): string => {
  const norm = name.toLowerCase().trim();

  // Leite (Milk)
  if (norm === 'leite' || norm.startsWith('leite ') || norm.endsWith(' leite')) {
    return context === 'recipe' ? 'ml' : 'L';
  }

  // Presunto (Ham), Mussarela (Mozzarella), Queijo (Cheese)
  if (
    norm.includes('presunto') ||
    norm.includes('mussarela') ||
    norm.includes('mozarela') ||
    norm.includes('queijo')
  ) {
    return 'g';
  }

  // Carne (Meat), Frango (Chicken), Arroz (Rice), Feijão (Beans)
  if (
    norm.includes('carne') ||
    norm.includes('frango') ||
    norm.includes('arroz') ||
    norm.includes('feijão') ||
    norm.includes('feijao')
  ) {
    return 'kg';
  }

  return ''; // No prediction
};

// In-memory client-side cache for suggestions: query -> suggestions list
const suggestionsCache: Record<string, { name: string; unit?: string }[]> = {};

export const AutocompleteInput: React.FC<AutocompleteInputProps> = ({
  value,
  onChange,
  onSelectSuggestion,
  placeholder = '',
  className = '',
  context,
  id,
  required = false,
}) => {
  const [suggestions, setSuggestions] = useState<{ name: string; unit?: string }[]>([]);
  const [isOpen, setIsOpen] = useState(false);
  const [highlightedIndex, setHighlightedIndex] = useState(-1);
  const containerRef = useRef<HTMLDivElement>(null);
  const debounceTimerRef = useRef<number | null>(null);

  // Close dropdown when clicking outside
  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setIsOpen(false);
      }
    };
    document.addEventListener('mousedown', handleClickOutside);
    return () => {
      document.removeEventListener('mousedown', handleClickOutside);
    };
  }, []);

  // Limpa qualquer debounce pendente ao desmontar (evita setState em componente desmontado).
  useEffect(() => {
    return () => {
      if (debounceTimerRef.current) {
        window.clearTimeout(debounceTimerRef.current);
      }
    };
  }, []);

  // Fetch suggestions with debounce and cache
  const fetchSuggestions = (query: string) => {
    if (debounceTimerRef.current) {
      window.clearTimeout(debounceTimerRef.current);
    }

    const trimmed = query.trim();
    if (trimmed.length < 2) {
      setSuggestions([]);
      return;
    }

    // Check cache first
    const cacheKey = trimmed.toLowerCase();
    if (suggestionsCache[cacheKey]) {
      setSuggestions(suggestionsCache[cacheKey]);
      setIsOpen(suggestionsCache[cacheKey].length > 0);
      return;
    }

    // Debounce API call
    debounceTimerRef.current = window.setTimeout(async () => {
      try {
        const results = await shoppingApi.getSuggestions(trimmed);
        suggestionsCache[cacheKey] = results;
        setSuggestions(results);
        setIsOpen(results.length > 0);
      } catch (err) {
        console.error('Error fetching autocomplete suggestions:', err);
      }
    }, 300);
  };

  const handleInputChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const val = e.target.value;
    onChange(val);
    fetchSuggestions(val);
    setHighlightedIndex(-1);
  };

  const selectOption = (selectedName: string, selectedUnit?: string) => {
    onChange(selectedName);
    setIsOpen(false);
    const unit = selectedUnit || predictUnit(selectedName, context);
    if (onSelectSuggestion) {
      onSelectSuggestion(selectedName, unit || undefined);
    }
  };

  const handleKeyDown = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (!isOpen) {
      if (e.key === 'ArrowDown') {
        setIsOpen(true);
      }
      return;
    }

    switch (e.key) {
      case 'ArrowDown':
        e.preventDefault();
        setHighlightedIndex((prev) => (prev + 1) % suggestions.length);
        break;
      case 'ArrowUp':
        e.preventDefault();
        setHighlightedIndex((prev) => (prev - 1 + suggestions.length) % suggestions.length);
        break;
      case 'Enter':
      case 'Tab':
        if (isOpen && suggestions.length > 0) {
          e.preventDefault();
          const indexToSelect = highlightedIndex >= 0 && highlightedIndex < suggestions.length ? highlightedIndex : 0;
          const selected = suggestions[indexToSelect];
          selectOption(selected.name, selected.unit);
        }
        break;
      case 'Escape':
        setIsOpen(false);
        break;
      default:
        break;
    }
  };

  const highlightMatch = (text: string, query: string) => {
    if (!query) return <span>{text}</span>;
    const cleanQuery = query.trim().toLowerCase();
    const index = text.toLowerCase().indexOf(cleanQuery);
    if (index === -1) return <span>{text}</span>;
    
    const before = text.substring(0, index);
    const match = text.substring(index, index + cleanQuery.length);
    const after = text.substring(index + cleanQuery.length);
    
    return (
      <span>
        {before}
        <span className="autocomplete-match">{match}</span>
        {after}
      </span>
    );
  };

  return (
    <div ref={containerRef} className="u-w-full u-position-relative">
      <input
        type="text"
        id={id}
        value={value}
        onChange={handleInputChange}
        onKeyDown={handleKeyDown}
        onFocus={() => {
          if (value.trim().length >= 2 && suggestions.length > 0) {
            setIsOpen(true);
          }
        }}
        placeholder={placeholder}
        className={className}
        required={required}
        autoComplete="off"
      />
      {isOpen && suggestions.length > 0 && (
        <ul className="autocomplete-dropdown">
          {suggestions.map((suggestion, index) => {
            const isHighlighted = index === highlightedIndex;
            const predictedUnit = suggestion.unit || predictUnit(suggestion.name, context);
            
            return (
              <li
                key={index}
                onClick={() => selectOption(suggestion.name, suggestion.unit)}
                onMouseEnter={() => setHighlightedIndex(index)}
                className={`autocomplete-item ${isHighlighted ? 'highlighted' : ''}`}
              >
                <div className="u-flex u-align-items-baseline">
                  {highlightMatch(suggestion.name, value)}
                  {predictedUnit && (
                    <span className="autocomplete-predicted-unit">
                      ({predictedUnit})
                    </span>
                  )}
                </div>
                
                {/* Keyboard selection indicator */}
                {isHighlighted && (
                  <span className="autocomplete-badge">
                    Tab ⇥
                  </span>
                )}
              </li>
            );
          })}
        </ul>
      )}
    </div>
  );
};
