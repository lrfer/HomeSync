import React, { useEffect, useRef } from 'react';
import { createPortal } from 'react-dom';

export type DialogVariant = 'sheet' | 'center' | 'drawer';
export type DialogSize = 'sm' | 'md' | 'lg';

export interface DialogProps {
  open: boolean;
  onClose: () => void;
  title?: React.ReactNode;
  /**
   * sheet  — sobe do rodapé no celular e vira cartão centralizado no desktop (formulários).
   * center — cartão centralizado em qualquer tela (confirmações, avisos curtos).
   * drawer — painel lateral de altura cheia (configurações).
   */
  variant?: DialogVariant;
  size?: DialogSize;
  /** Rodapé fixo (botões). Fica fora da área rolável, sempre visível. */
  footer?: React.ReactNode;
  /** Mostra o botão ✕ no cabeçalho. Padrão: true para drawer e center, false para sheet. */
  showClose?: boolean;
  closeLabel?: string;
  /** Centraliza título e corpo (diálogos de confirmação). */
  centeredText?: boolean;
  /** Impede fechar clicando fora / Esc (ex.: operação em andamento). */
  disableDismiss?: boolean;
  className?: string;
  'aria-label'?: string;
  children: React.ReactNode;
}

// Contagem de diálogos abertos: a classe `has-dialog` só sai do body quando o ÚLTIMO fecha.
// Ela não trava mais a rolagem de .main-content (ver o comentário em index.css): o portal fica
// fora dela, e trocar o overflow repintava a página inteira no celular.
let openCount = 0;

function lockScroll() {
  openCount += 1;
  document.body.classList.add('has-dialog');
}

function unlockScroll() {
  openCount = Math.max(0, openCount - 1);
  if (openCount === 0) document.body.classList.remove('has-dialog');
}

const FOCUSABLE = 'a[href], button:not([disabled]), input:not([disabled]):not([type="hidden"]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';

/**
 * Sobreposição única do app. Modal, ConfirmDialog e os drawers de configurações são
 * variantes deste componente — antes eram três CSS e três comportamentos diferentes
 * (nenhum fechava com Esc nem travava a rolagem por trás).
 */
export function Dialog({
  open,
  onClose,
  title,
  variant = 'sheet',
  size = 'md',
  footer,
  showClose,
  closeLabel = 'Fechar',
  centeredText = false,
  disableDismiss = false,
  className = '',
  children,
  ...rest
}: DialogProps) {
  const panelRef = useRef<HTMLDivElement>(null);
  const previouslyFocused = useRef<Element | null>(null);
  // Refs lidas pelo listener de teclado (registrado uma vez por abertura) — atualizadas em
  // efeito, nunca durante o render.
  const onCloseRef = useRef(onClose);
  const disableDismissRef = useRef(disableDismiss);
  useEffect(() => {
    onCloseRef.current = onClose;
    disableDismissRef.current = disableDismiss;
  });

  useEffect(() => {
    if (!open) return;

    previouslyFocused.current = document.activeElement;
    lockScroll();

    // Foco inicial no primeiro controle do painel — ou no próprio painel.
    const panel = panelRef.current;
    const first = panel?.querySelector<HTMLElement>(FOCUSABLE);
    (first ?? panel)?.focus?.({ preventScroll: true });

    const onKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'Escape' && !disableDismissRef.current) {
        e.stopPropagation();
        onCloseRef.current();
        return;
      }
      // Foco preso dentro do painel enquanto aberto.
      if (e.key === 'Tab' && panel) {
        const focusables = Array.from(panel.querySelectorAll<HTMLElement>(FOCUSABLE))
          .filter(el => el.offsetParent !== null);
        if (focusables.length === 0) {
          e.preventDefault();
          return;
        }
        const firstEl = focusables[0];
        const lastEl = focusables[focusables.length - 1];
        if (e.shiftKey && document.activeElement === firstEl) {
          e.preventDefault();
          lastEl.focus();
        } else if (!e.shiftKey && document.activeElement === lastEl) {
          e.preventDefault();
          firstEl.focus();
        }
      }
    };
    document.addEventListener('keydown', onKeyDown);

    return () => {
      document.removeEventListener('keydown', onKeyDown);
      unlockScroll();
      const prev = previouslyFocused.current as HTMLElement | null;
      if (prev && typeof prev.focus === 'function' && document.contains(prev)) {
        prev.focus({ preventScroll: true });
      }
    };
  }, [open]);

  if (!open) return null;

  const resolvedShowClose = showClose ?? variant !== 'sheet';
  const hasHeader = Boolean(title) || resolvedShowClose;

  const overlayCls = ['dialog-overlay', `dialog-overlay--${variant}`, className].filter(Boolean).join(' ');
  const panelCls = [
    'dialog-panel',
    `dialog-panel--${variant}`,
    size !== 'md' ? `dialog-panel--${size}` : '',
    centeredText ? 'dialog--centered-text' : '',
  ].filter(Boolean).join(' ');

  const content = (
    <div
      className={overlayCls}
      onMouseDown={(e) => {
        // Só fecha quando o clique COMEÇA no overlay — arrastar de dentro do painel para fora
        // (ao selecionar texto) não deve fechar.
        if (e.target === e.currentTarget && !disableDismiss) onClose();
      }}
    >
      <div
        ref={panelRef}
        className={panelCls}
        role="dialog"
        aria-modal="true"
        aria-label={rest['aria-label']}
        tabIndex={-1}
      >
        {variant === 'sheet' && <div className="dialog-handle" />}
        {hasHeader && (
          <div className={`dialog-header ${variant === 'drawer' ? 'dialog-header--bordered' : ''}`}>
            {title ? <h3 className="dialog-title">{title}</h3> : <span />}
            {resolvedShowClose && (
              <button
                type="button"
                className="btn btn-ghost btn-icon btn-sm"
                onClick={onClose}
                aria-label={closeLabel}
              >
                ✕
              </button>
            )}
          </div>
        )}
        <div className={`dialog-body ${hasHeader ? '' : 'dialog-body--flush'}`}>
          {children}
        </div>
        {footer && <div className="dialog-footer">{footer}</div>}
      </div>
    </div>
  );

  return createPortal(content, document.body);
}
