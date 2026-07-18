import React, { useState, useCallback } from 'react';
import { Modal } from '../Modal';
import { Button, Chip } from '../ui';
import { AutocompleteInput } from '../AutocompleteInput';
import { useTranslation } from 'react-i18next';
import { shoppingApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';

interface AddItemModalProps {
  isOpen: boolean;
  onClose: () => void;
  profileId?: string | null;
  /** Escopo atual — o item novo herda o caminho de tag em que a pessoa já está. */
  scopeTagId: string | null;
  onSuccess: () => void;
}

export const AddItemModal: React.FC<AddItemModalProps> = ({
  isOpen,
  onClose,
  profileId,
  scopeTagId,
  onSuccess
}) => {
  const { t } = useTranslation(['shopping', 'common']);
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [isSubmitting, setIsSubmitting] = useState(false);
  const [name, setName] = useState('');
  const [quantity, setQuantity] = useState('1');
  const [unit, setUnit] = useState('un');
  const [price, setPrice] = useState('');
  // Caminho de tag digitado inline ("mercado/carne"); vazio = herda o escopo atual (Fase 5.4).
  const [tagPath, setTagPath] = useState('');
  const [lastPriceHint, setLastPriceHint] = useState<number | null>(null);
  const [showFinancialDetails, setShowFinancialDetails] = useState(false);
  const [showCategory, setShowCategory] = useState(false);

  const handleAddItem = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!name.trim() || isSubmitting) return;
    setIsSubmitting(true);
    const payload: ShoppingItem = {
      name: name.trim().toLowerCase(),
      quantity: parseFloat(String(quantity).replace(',', '.')) || 1,
      unit,
      price: price ? parseFloat(String(price).replace(',', '.')) : null,
      isChecked: false,
      tags: [],
      profileId: profileId || undefined,
      listName: 'Geral',
      // Caminho digitado tem precedência; sem ele, o item cai no escopo atual (ou na Geral).
      tagPath: tagPath.trim() || undefined,
      tagId: tagPath.trim() ? undefined : scopeTagId ?? undefined,
    };
    try {
      await shoppingApi.create(payload);
      alert(t('list.addItemSuccess'));
      setName(''); setQuantity('1'); setUnit('un'); setPrice(''); setTagPath('');
      setLastPriceHint(null); setShowFinancialDetails(false); setShowCategory(false);
      onSuccess();
    } catch (error) {
      const errMessage = error instanceof Error ? error.message : String(error);
      alert(t('list.addItemError') + errMessage);
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleSelectSuggestion = useCallback((n: string, u?: string) => {
    setName(n);
    if (u) setUnit(u);
  }, []);

  return (
    <Modal isOpen={isOpen} onClose={onClose} title={t('newItemModal.title')} center>
      <form onSubmit={handleAddItem} className="flex flex-col gap-sm">
        <AutocompleteInput
          value={name} onChange={setName}
          onSelectSuggestion={handleSelectSuggestion}
          placeholder={t('newItemModal.placeholder')} context="shopping" required
        />
        {lastPriceHint !== null && (
          <span className="u-text-xs u-color-success u-margin-top--4 u-display-block">
            {t('newItemModal.lastPrice', { price: lastPriceHint.toFixed(2).replace('.', ',') })}
          </span>
        )}
        <div className="u-flex u-gap-2 u-items-center">
          <input type="text" inputMode="decimal" placeholder={t('newItemModal.quantity', 'Qtd')} value={quantity} onChange={e => setQuantity(e.target.value)} required className="u-width-64" />
          <select value={unit} onChange={e => setUnit(e.target.value)} className="u-flex-1">
            <option value="un">un</option>
            <option value="g">g</option>
            <option value="ml">ml</option>
            <option value="kg">kg</option>
            <option value="L">L</option>
            <option value="colher de sopa">{t('units.spoon')}</option>
            <option value="xícara">{t('units.cup')}</option>
          </select>
        </div>
        <div className="u-flex u-gap-1 u-flex-wrap">
          {['un', 'g', 'ml', 'kg', 'L'].map(u => (
            <Chip key={u} variant="option" selected={unit === u} type="button" onClick={() => setUnit(u)}>
              {u}
            </Chip>
          ))}
        </div>
        <button
          type="button"
          onClick={() => setShowCategory(v => !v)}
          className="btn btn-secondary u-flex u-justify-between u-items-center"
        >
          <span>{t('newItemModal.tags')}<strong className="u-text-transform-capitalize">{tagPath || t('newItemModal.inheritsScope')}</strong></span>
          <span className="u-text-secondary u-font-size-0-7rem">{showCategory ? '▲' : '▼'}</span>
        </button>
        {showCategory && (
          <div className="u-flex u-flex-col u-gap-1 u-padding-4px-0">
            {/* Texto livre: "mercado/carne" cria os dois níveis. Nunca bloqueia o Adicionar. */}
            <input
              type="text"
              value={tagPath}
              onChange={e => setTagPath(e.target.value)}
              placeholder={t('newItemModal.tagPathPlaceholder')}
            />
            <div className="u-flex u-flex-wrap u-gap-1">
              {['Hortifruti', 'Açougue', 'Laticínios', 'Limpeza', 'Mercearia', 'Padaria'].map(c => (
                <Chip
                  key={c}
                  variant="option"
                  selected={tagPath.toLowerCase() === c.toLowerCase()}
                  type="button"
                  onClick={() => { setTagPath(c.toLowerCase()); setShowCategory(false); }}
                >
                  {c}
                </Chip>
              ))}
            </div>
          </div>
        )}
        <Button
          type="button"
          variant="ghost"
          onClick={() => setShowFinancialDetails(v => !v)}
          className="u-font-semibold u-padding-2px-0 u-text-align-left u-justify-content-flex-start"
        >
          {showFinancialDetails ? t('newItemModal.hidePrice') : t('newItemModal.showPrice')}
        </Button>
        {showFinancialDetails && (
          <input type="text" inputMode="decimal" placeholder={t('newItemModal.pricePlaceholder')} value={price} onChange={e => setPrice(e.target.value)} />
        )}
        <div className="flex gap-md u-mt-1">
          <Button type="button" variant="secondary" className="u-flex-1" onClick={onClose} disabled={isSubmitting}>{t('common:action.close')}</Button>
          <Button type="submit" variant="primary" className="u-flex-1" disabled={isSubmitting}>
            {isSubmitting ? 'Salvando...' : t('common:action.add')}
          </Button>
        </div>
      </form>
    </Modal>
  );
};
