import React, { useState } from 'react';
import { Button, Dialog, FormField } from '../ui';
import { useTranslation } from 'react-i18next';
import { shoppingApi, mealPlanApi } from '../../services/api';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { startOfWeekString } from '../../utils/localDate';

interface ImportFromMealPlanModalProps {
  isOpen: boolean;
  onClose: () => void;
  profileId?: string | null;
  /** Escopo atual — o lote importado cai no mesmo caminho de tag em que a pessoa está. */
  scopeTagId: string | null;
  onSuccess: () => void;
}

export const ImportFromMealPlanModal: React.FC<ImportFromMealPlanModalProps> = ({
  isOpen,
  onClose,
  profileId,
  scopeTagId,
  onSuccess
}) => {
  const { t } = useTranslation(['shopping', 'common']);
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [importDate, setImportDate] = useState(() => startOfWeekString());
  const [importing, setImporting] = useState(false);

  const handleImportFromMealPlan = async () => {
    setImporting(true);
    try {
      const raw = await mealPlanApi.getShoppingList(importDate);
      if (!raw?.length) {
        alert(t('importModal.emptyWarning'));
        setImporting(false);
        onClose();
        return;
      }
      await shoppingApi.createBatch(raw.map(x => ({
        name: x.name, quantity: x.needed, unit: x.unit,
        price: x.estimatedCost > 0 ? x.estimatedCost / x.needed : null,
        isChecked: false, tags: [],
        profileId: profileId || undefined, listName: 'Geral',
        tagId: scopeTagId ?? undefined,
      })));
      onSuccess();
      alert(t('list.importSuccess'));
    } catch (error) {
      const errMessage = error instanceof Error ? error.message : String(error);
      alert(t('list.importError') + errMessage);
    }
    setImporting(false);
  };

  return (
    <Dialog
      open={isOpen}
      onClose={onClose}
      title={t('importModal.title')}
      variant="center"
      footer={
        <div className="action-row">
          <Button type="button" variant="secondary" onClick={onClose} disabled={importing}>{t('common:action.cancel')}</Button>
          <Button type="button" variant="primary" onClick={handleImportFromMealPlan} disabled={importing}>
            {importing ? t('importModal.importing') : t('importModal.importBtn')}
          </Button>
        </div>
      }
    >
      <p className="text-sm text-secondary mb-md">{t('importModal.description')}</p>
      <FormField label={t('importModal.dateLabel')}>
        <input type="date" value={importDate} onChange={e => setImportDate(e.target.value)} />
      </FormField>
    </Dialog>
  );
};
