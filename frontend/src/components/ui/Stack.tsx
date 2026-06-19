import React from 'react';

export interface StackProps extends React.HTMLAttributes<HTMLDivElement> {
  /** Eixo principal. Padrão: 'column' (vertical). */
  direction?: 'row' | 'column';
  /** Espaçamento entre filhos (CSS `gap`). Aceita `var(--space-*)` ou px. */
  gap?: string | number;
  /** `align-items`. */
  align?: React.CSSProperties['alignItems'];
  /** `justify-content`. */
  justify?: React.CSSProperties['justifyContent'];
  /** Habilita `flex-wrap: wrap`. */
  wrap?: boolean;
  /** Usa `inline-flex` em vez de `flex`. */
  inline?: boolean;
}

/**
 * Primitivo de layout flex. Encapsula o padrão repetido
 * `className="u-flex" style={{ flexDirection, gap, alignItems, justifyContent }}`.
 * Estilos adicionais passados em `style` são mesclados (têm precedência),
 * de modo que a saída visual é idêntica ao inline-style equivalente.
 */
export function Stack({
  direction = 'column',
  gap,
  align,
  justify,
  wrap,
  inline,
  style,
  children,
  ...props
}: StackProps) {
  return (
    <div
      style={{
        display: inline ? 'inline-flex' : 'flex',
        flexDirection: direction,
        gap,
        alignItems: align,
        justifyContent: justify,
        flexWrap: wrap ? 'wrap' : undefined,
        ...style,
      }}
      {...props}
    >
      {children}
    </div>
  );
}
