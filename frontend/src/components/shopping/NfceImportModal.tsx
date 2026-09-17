import React, { useState } from 'react';
import { shoppingApi, pantryApi } from '../../services/api';
import { ShoppingItem, PantryItem, NfceOcrItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { matchPantryItem } from '../../utils/pantryMatcher';
import { Button, Dialog, FormField, NumberInput } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { parseDecimal } from '../../utils/number';
import { toLocalDateString } from '../../utils/localDate';

interface NfceImportModalProps {
  isOpen: boolean;
  onClose: () => void;
  profileId: string | null;
  selectedListName: string;
  onReload: () => void;
}

/** Linha editável da nota: quantidade e preço ficam como TEXTO enquanto a pessoa edita. */
interface EditableNfceItem extends Omit<NfceOcrItem, 'quantity' | 'price'> {
  quantity: string;
  price: string;
  originalName?: string;
  mappedFrom?: string;
}

function lineTotal(it: EditableNfceItem): number {
  return (parseDecimal(it.price) ?? 0) * (parseDecimal(it.quantity) ?? 0);
}

export function NfceImportModal({
  isOpen,
  onClose,
  profileId,
  selectedListName,
  onReload,
}: NfceImportModalProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['shopping', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [nfceItems, setNfceItems] = useState<EditableNfceItem[]>([]);
  const [isNfceLoading, setIsNfceLoading] = useState(false);
  const [selectedNfceItems, setSelectedNfceItems] = useState<Record<number, boolean>>({});
  const [purchaseDate, setPurchaseDate] = useState(() => toLocalDateString());
  const [ocrLoading, setOcrLoading] = useState(false);

  const nfceTotal = nfceItems.reduce((sum, it, i) => selectedNfceItems[i] ? sum + lineTotal(it) : sum, 0);

  function handleClose() {
    setNfceItems([]);
    setPurchaseDate(toLocalDateString());
    setSelectedNfceItems({});
    onClose();
  }

  function updateItem(idx: number, patch: Partial<EditableNfceItem>) {
    setNfceItems(prev => prev.map((it, i) => i === idx ? { ...it, ...patch } : it));
  }

  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    setOcrLoading(true);
    try {
      const result = await shoppingApi.parseReceiptOcr(file);
      if (result.success && result.items?.length > 0) {
        let itemsList: EditableNfceItem[] = result.items.map(it => ({
          ...it,
          quantity: String(it.quantity ?? ''),
          price: String(it.price ?? ''),
        }));
        try {
          const pantryItems = await pantryApi.getAll();
          itemsList = itemsList.map(it => {
            const matched = matchPantryItem(it.name, pantryItems);
            if (matched) {
              return { ...it, originalName: it.name, name: matched.name, unit: matched.unit || it.unit, mappedFrom: matched.name };
            }
            return it;
          });
        } catch (err) {
          console.error('Erro ao cruzar com a dispensa:', err);
        }

        setNfceItems(itemsList);
        const checks: Record<number, boolean> = {};
        itemsList.forEach((_, idx) => { checks[idx] = true; });
        setSelectedNfceItems(checks);
      } else {
        alert(t('nfce.extractError'));
      }
    } catch (err: unknown) {
      alert(t('nfce.ocrError') + (err instanceof Error ? err.message : String(err)));
    }
    setOcrLoading(false);
    e.target.value = '';
  }

  async function handleConfirmNfceImport() {
    const itemsToImport = nfceItems.filter((_, idx) => selectedNfceItems[idx]);
    if (itemsToImport.length === 0) {
      alert(t('nfce.selectOneError'));
      return;
    }

    setIsNfceLoading(true);
    try {
      const currentPantry = await pantryApi.getAll();
      const importDateTime = new Date(purchaseDate + 'T12:00:00Z').toISOString();

      for (const item of itemsToImport) {
        const parsedQty = parseDecimal(item.quantity) ?? 0;
        const parsedPrice = parseDecimal(item.price) ?? 0;

        const existing = currentPantry.find(p => p.name.toLowerCase().trim() === item.name.toLowerCase().trim());
        if (existing && existing.id) {
          await pantryApi.update(existing.id, {
            ...existing,
            quantity: existing.quantity + parsedQty,
            price: parsedPrice || existing.price,
            updatedAt: new Date().toISOString()
          });
        } else {
          const newItem: PantryItem = {
            name: item.name,
            quantity: parsedQty,
            unit: item.unit,
            price: parsedPrice || null,
            profileId: profileId || undefined,
            expirationDate: null
          };
          await pantryApi.create(newItem);
        }

        const shoppingPayload: ShoppingItem = {
          name: item.name.toLowerCase(),
          quantity: parsedQty,
          unit: item.unit,
          price: parsedPrice || null,
          isChecked: true,
          checkedAt: importDateTime,
          tags: item.tags?.length > 0 ? item.tags : ['geral'],
          profileId: profileId || undefined,
          listName: selectedListName
        };
        await shoppingApi.create(shoppingPayload);
      }

      alert(t('nfce.importSuccess'));
      handleClose();
      onReload();
    } catch (err: unknown) {
      alert(t('nfce.importError') + (err instanceof Error ? err.message : String(err)));
    }
    setIsNfceLoading(false);
  }

  const hasItems = nfceItems.length > 0;

  return (
    <Dialog
      open={isOpen}
      onClose={handleClose}
      title={t('nfce.modalTitle')}
      variant="sheet"
      size="lg"
      disableDismiss={isNfceLoading || ocrLoading}
      footer={
        hasItems ? (
          <div className="stack">
            <div className="row row--between">
              <strong className="text-base">{t('nfce.totalSelected')}</strong>
              <strong className="text-success text-lg">{formatCurrency(nfceTotal)}</strong>
            </div>
            <div className="action-row">
              <Button type="button" variant="secondary" onClick={handleClose} disabled={isNfceLoading}>{t('common:action.cancel')}</Button>
              <Button type="button" variant="primary" onClick={handleConfirmNfceImport} disabled={isNfceLoading}>
                {isNfceLoading ? t('nfce.importingBtn') : t('nfce.confirmBtn')}
              </Button>
            </div>
          </div>
        ) : !ocrLoading ? (
          <div className="action-row">
            <Button type="button" variant="secondary" onClick={handleClose}>{t('common:action.cancel')}</Button>
          </div>
        ) : undefined
      }
    >
      {ocrLoading ? (
        <div className="loading-block">
          <div className="skeleton loading-block-spinner" />
          <span className="font-semibold text-accent">{t('nfce.processing')}</span>
          <span className="text-sm text-secondary">{t('nfce.waitGemini')}</span>
        </div>
      ) : hasItems ? (
        <div className="stack stack--md">
          <h4 className="m-0">{t('nfce.confirmTitle')}</h4>

          <FormField label={t('nfce.purchaseDate')}>
            <input type="date" value={purchaseDate} onChange={(e) => setPurchaseDate(e.target.value)} />
          </FormField>

          <div className="stack">
            {nfceItems.map((item, idx) => (
              <div
                key={idx}
                className={`p-sm ${item.requiresManualReview ? 'notice notice--danger' : 'list-row--card'}`}
                style={{ borderRadius: 'var(--border-radius-md)' }}
              >
                {item.requiresManualReview && (
                  <div className="text-xs font-bold mb-xs">{t('nfce.manualReviewWarning')}</div>
                )}
                <div className="row">
                  <input
                    type="checkbox"
                    checked={!!selectedNfceItems[idx]}
                    onChange={() => setSelectedNfceItems(prev => ({ ...prev, [idx]: !prev[idx] }))}
                    aria-label={item.name}
                  />
                  <input
                    type="text"
                    value={item.name}
                    onChange={(e) => updateItem(idx, { name: e.target.value })}
                    placeholder={t('nfce.productNamePlaceholder')}
                    className="control-sm grow"
                  />
                </div>
                {item.mappedFrom && (
                  <div className="text-xs text-success font-semibold mt-xs">
                    {t('nfce.mappedFrom', { name: item.mappedFrom })}
                  </div>
                )}

                <div className="form-row form-row--3 mt-sm" style={{ gridTemplateColumns: 'repeat(3, minmax(0, 1fr))' }}>
                  <FormField label={t('nfce.qty')}>
                    <NumberInput
                      value={item.quantity}
                      onChange={(e) => updateItem(idx, { quantity: e.target.value })}
                      className="control-sm"
                    />
                  </FormField>
                  <FormField label={t('nfce.unit')}>
                    <input
                      type="text"
                      value={item.unit}
                      onChange={(e) => updateItem(idx, { unit: e.target.value })}
                      className="control-sm"
                    />
                  </FormField>
                  <FormField label={t('nfce.unitPrice')}>
                    <NumberInput
                      value={item.price}
                      onChange={(e) => updateItem(idx, { price: e.target.value })}
                      className="control-sm"
                    />
                  </FormField>
                </div>
              </div>
            ))}
          </div>
        </div>
      ) : (
        <div className="stack stack--md">
          <p className="text-sm text-secondary m-0">{t('nfce.description')}</p>
          <label className="btn btn-primary btn-lg file-button w-full">
            {t('nfce.takePhotoBtn')}
            <input type="file" accept="image/*" capture="environment" onChange={handleOcrUpload} />
          </label>
        </div>
      )}
    </Dialog>
  );
}
