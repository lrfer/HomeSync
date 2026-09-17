import React from 'react';

export interface FormFieldProps {
  label?: React.ReactNode;
  htmlFor?: string;
  /** Mensagem de erro (em vermelho). Tem precedência sobre `hint`. */
  error?: React.ReactNode;
  hint?: React.ReactNode;
  required?: boolean;
  /** Conteúdo à direita do rótulo (ex.: botão de ditado). */
  labelAction?: React.ReactNode;
  className?: string;
  children: React.ReactNode;
}

/**
 * Rótulo + controle + erro/dica com o mesmo ritmo em todos os formulários.
 * Antes cada tela repetia `<label className="form-label">` e o erro em roxo.
 */
export function FormField({
  label,
  htmlFor,
  error,
  hint,
  required,
  labelAction,
  className = '',
  children,
}: FormFieldProps) {
  return (
    <div className={['field', className].filter(Boolean).join(' ')}>
      {(label || labelAction) && (
        <label className="field-label" htmlFor={htmlFor}>
          <span>
            {label}
            {required && <span className="field-required" aria-hidden="true">*</span>}
          </span>
          {labelAction}
        </label>
      )}
      {children}
      {error ? (
        <span className="field-error" role="alert">{error}</span>
      ) : hint ? (
        <span className="field-hint">{hint}</span>
      ) : null}
    </div>
  );
}
