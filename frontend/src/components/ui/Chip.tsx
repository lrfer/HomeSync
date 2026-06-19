import React from 'react';

export interface ChipProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  selected?: boolean;
  /** 'filter' usa .tag/.tag-category (filtros de tag); 'option' usa .chip/.chip.selected (seletores de opção) */
  variant?: 'filter' | 'option';
}

export function Chip({ selected = false, variant = 'filter', className = '', children, ...props }: ChipProps) {
  let cls: string;
  if (variant === 'filter') {
    cls = ['tag', selected ? 'tag-category' : '', className].filter(Boolean).join(' ');
  } else {
    cls = ['chip', selected ? 'selected' : '', className].filter(Boolean).join(' ');
  }
  return (
    <button className={cls} {...props}>
      {children}
    </button>
  );
}
