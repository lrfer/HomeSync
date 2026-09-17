import React from 'react';

export type NumberInputProps = Omit<React.InputHTMLAttributes<HTMLInputElement>, 'type' | 'inputMode'>;

/**
 * Campo numérico do app. É um input de TEXTO com teclado decimal: aceita vírgula ou ponto
 * conforme a preferência da pessoa (o parse é feito com `parseDecimal`), não mostra spinners
 * e tem a mesma altura dos demais controles. `type="number"` rejeitava "5,50" e ficava com
 * altura diferente em alguns navegadores.
 */
export const NumberInput = React.forwardRef<HTMLInputElement, NumberInputProps>(
  function NumberInput({ className = '', ...props }, ref) {
    return (
      <input
        ref={ref}
        type="text"
        inputMode="decimal"
        autoComplete="off"
        className={className}
        {...props}
      />
    );
  }
);
