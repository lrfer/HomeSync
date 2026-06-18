import React from 'react';

interface ModalProps {
  isOpen: boolean;
  onClose: () => void;
  title?: string;
  children: React.ReactNode;
  maxWidth?: number;
  center?: boolean;
  /** Centraliza verticalmente o overlay sem afetar o alinhamento do conteúdo interno */
  vCenter?: boolean;
  zIndex?: number;
}

export function Modal({
  isOpen,
  onClose,
  title,
  children,
  maxWidth = 450,
  center = false,
  vCenter = false,
  zIndex,
}: ModalProps) {
  if (!isOpen) return null;
  const overlayClass = `modal-overlay${center ? ' modal-overlay-center' : ''}${vCenter ? ' modal-overlay-center' : ''}`;
  const contentClass = `modal-content${center ? ' modal-content-center' : ''}${vCenter ? ' modal-content-vcenter' : ''}`;
  return (
    <div
      className={overlayClass}
      style={zIndex !== undefined ? { zIndex } : undefined}
      onClick={onClose}
    >
      <div
        className={contentClass}
        style={{ maxWidth, width: '90%' }}
        onClick={(e) => e.stopPropagation()}
      >
        <div className="modal-handle" />
        {title && <h3 style={{ marginBottom: 'var(--space-md)' }}>{title}</h3>}
        {children}
      </div>
    </div>
  );
}
