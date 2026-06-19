import React from 'react';

export interface IconButtonProps extends React.ButtonHTMLAttributes<HTMLButtonElement> {
  variant?: 'primary' | 'secondary' | 'ghost' | 'danger' | 'success';
}

export function IconButton({ variant = 'ghost', className = '', children, ...props }: IconButtonProps) {
  const cls = ['btn', `btn-${variant}`, 'btn-icon', className].filter(Boolean).join(' ');
  return (
    <button className={cls} {...props}>
      {children}
    </button>
  );
}
