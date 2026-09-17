import { useTranslation } from 'react-i18next';
import { Button } from './ui';
import { Dialog } from './ui/Dialog';

interface ConfirmDialogProps {
  title: string;
  message: string;
  confirmLabel?: string;
  cancelLabel?: string;
  danger?: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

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
    <Dialog
      open
      onClose={onCancel}
      title={title}
      variant="center"
      size="sm"
      showClose={false}
      centeredText
      footer={
        <div className="action-row">
          <Button variant="secondary" onClick={onCancel}>{finalCancelLabel}</Button>
          <Button variant={danger ? 'danger' : 'primary'} onClick={onConfirm}>{finalConfirmLabel}</Button>
        </div>
      }
    >
      <p className="text-secondary text-base m-0">{message}</p>
    </Dialog>
  );
}
