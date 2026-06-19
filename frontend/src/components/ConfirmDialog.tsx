import { Button } from './ui';

interface ConfirmDialogProps {
  title: string;
  message: string;
  confirmLabel?: string;
  cancelLabel?: string;
  danger?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}
import { useTranslation } from 'react-i18next';

export function ConfirmDialog({
  title,
  message,
  confirmLabel,
  cancelLabel,
  danger = false,
  onConfirm,
  onCancel,
}: ConfirmDialogProps) {
  const { t } = useTranslation('common');
  const finalConfirmLabel = confirmLabel || t('action.confirm');
  const finalCancelLabel = cancelLabel || t('action.cancel');

  return (
    <div className="modal-overlay modal-overlay-center" onClick={onCancel}>
      <div className="modal-content modal-content-center" onClick={e => e.stopPropagation()}>
        <div className="modal-handle" />
        <h3 style={{ marginBottom: 'var(--space-sm)' }}>{title}</h3>
        <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-lg)', fontSize: '0.9rem', lineHeight: 1.5 }}>
          {message}
        </p>
        <div className="flex gap-md">
          <Button variant="secondary" style={{ flex: 1 }} onClick={onCancel}>
            {finalCancelLabel}
          </Button>
          <Button variant={danger ? 'danger' : 'primary'} style={{ flex: 1 }} onClick={onConfirm}>
            {finalConfirmLabel}
          </Button>
        </div>
      </div>
    </div>
  );
}
