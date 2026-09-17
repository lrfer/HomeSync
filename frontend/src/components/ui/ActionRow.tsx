import React from 'react';

export interface ActionRowProps extends React.HTMLAttributes<HTMLDivElement> {
  /** Botões não esticam: ficam do tamanho do conteúdo. */
  fit?: boolean;
  /** Alinha à direita (usado em rodapés de formulário no desktop). */
  end?: boolean;
  /** Base menor por botão (mais botões por linha). */
  compact?: boolean;
}

/**
 * Fila de botões que ocupa a largura disponível e QUEBRA linha quando não cabe.
 * Substitui o padrão `u-flex-1 u-white-space-nowrap`, que espremia os botões em 375px.
 */
export function ActionRow({ fit, end, compact, className = '', children, ...props }: ActionRowProps) {
  const cls = [
    'action-row',
    fit ? 'action-row--fit' : '',
    end ? 'action-row--end' : '',
    compact ? 'action-row--compact' : '',
    className,
  ].filter(Boolean).join(' ');
  return (
    <div className={cls} {...props}>
      {children}
    </div>
  );
}
