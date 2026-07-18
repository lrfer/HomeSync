import React, { useState } from 'react';
import { Modal } from '../Modal';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { shoppingApi, mealPlanApi } from '../../services/api';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';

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

  const [importDate, setImportDate] = useState(() => {
    const today = new Date();
    const diff = today.getDate() - today.getDay();
    const start = new Date(today.setDate(diff));
    return start.toISOString().split('T')[0];
  });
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
    <Modal isOpen={isOpen} onClose={onClose} title={t('importModal.title')} center>
      <p className="u-text-sm u-text-secondary u-mb-md">
        {t('importModal.description')}
      </p>
      <div className="flex flex-col gap-md">
        <div>
          <label className="form-label">{t('importModal.dateLabel')}</label>
          <input type="date" value={importDate} onChange={e => setImportDate(e.target.value)} />
        </div>
        <div className="flex gap-md">
          <Button type="button" variant="secondary" className="u-flex-1" onClick={onClose}>{t('common:action.cancel')}</Button>
          <Button type="button" variant="primary" className="u-flex-1" onClick={handleImportFromMealPlan} disabled={importing}>
            {importing ? t('importModal.importing') : t('importModal.importBtn')}
          </Button>
        </div>
      </div>
    </Modal>
  );
};
