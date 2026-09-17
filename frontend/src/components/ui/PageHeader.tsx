import React from 'react';

export interface PageHeaderProps {
  title: React.ReactNode;
  subtitle?: React.ReactNode;
  /** Botões da página. Ocupam espaço igual e quebram linha no celular. */
  actions?: React.ReactNode;
  /** Aplica o degradê da marca ao título (padrão). */
  gradient?: boolean;
  className?: string;
}

/** Cabeçalho padrão de página — antes havia cinco variações de título entre as telas. */
export function PageHeader({ title, subtitle, actions, gradient = true, className = '' }: PageHeaderProps) {
  return (
    <div className={['page-header', className].filter(Boolean).join(' ')}>
      <div className="page-header-text">
        <h1 className="page-title">
          {gradient ? <span className="text-gradient">{title}</span> : title}
        </h1>
        {subtitle && <p className="page-subtitle">{subtitle}</p>}
      </div>
      {actions && <div className="page-header-actions">{actions}</div>}
    </div>
  );
}
