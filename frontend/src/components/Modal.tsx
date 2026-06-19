import React from 'react';

interface ModalProps {
  isOpen: boolean;
  onClose: () => void;
  title?: string;
  children: React.ReactNode;
  maxWidth?: number;
  center?: boolean;
  zIndex?: number;
}

export function Modal({
  isOpen,
  onClose,
  title,
  children,
  maxWidth = 450,
  center = false,
  zIndex,
}: ModalProps) {
  if (!isOpen) return null;
  const overlayClass = `modal-overlay${center ? ' modal-overlay-center' : ''}`;
  const contentClass = `modal-content${center ? ' modal-content-center' : ''}`;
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
