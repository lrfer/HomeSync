import React from 'react';
import { Dialog, DialogSize } from './ui/Dialog';

interface ModalProps {
  isOpen: boolean;
  onClose: () => void;
  title?: string;
  children: React.ReactNode;
  /** @deprecated use `size`. Mantido só para compatibilidade: >= 600 vira 'lg', <= 380 vira 'sm'. */
  maxWidth?: number;
  size?: DialogSize;
  center?: boolean;
  /** @deprecated a ordem de abertura já resolve a sobreposição (portal). Ignorado. */
  zIndex?: number;
  footer?: React.ReactNode;
  disableDismiss?: boolean;
}

/**
 * Compatibilidade: `Modal` é o `Dialog` em variante sheet (ou center). Novo código deve usar
 * `Dialog` direto.
 */
export function Modal({ isOpen, onClose, title, children, maxWidth, size, center = false, footer, disableDismiss }: ModalProps) {
  const resolvedSize: DialogSize = size ?? (maxWidth && maxWidth >= 600 ? 'lg' : maxWidth && maxWidth <= 380 ? 'sm' : 'md');
  return (
    <Dialog
      open={isOpen}
      onClose={onClose}
      title={title}
      variant={center ? 'center' : 'sheet'}
      size={resolvedSize}
      footer={footer}
      disableDismiss={disableDismiss}
    >
      {children}
    </Dialog>
  );
}
