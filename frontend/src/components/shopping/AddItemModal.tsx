import React, { useState, useCallback, useEffect } from 'react';
import { Modal } from '../Modal';
import { Button, Chip } from '../ui';
import { AutocompleteInput } from '../AutocompleteInput';
import { useTranslation } from 'react-i18next';
import { shoppingApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { useForm, Controller } from 'react-hook-form';
import { useVoiceDictation } from '../../hooks/useVoiceDictation';

interface AddItemModalProps {
  isOpen: boolean;
  onClose: () => void;
  profileId?: string | null;
  /** Escopo atual — o item novo herda o caminho de tag em que a pessoa já está. */
  scopeTagId: string | null;
  autoMarkPurchased?: boolean;
  onSuccess: () => void;
}

type AddItemInputs = {
  name: string;
  quantity: string;
  unit: string;
  price: string;
  tagPath: string;
};

export const AddItemModal: React.FC<AddItemModalProps> = ({
  isOpen,
  onClose,
  profileId,
  scopeTagId,
  autoMarkPurchased,
  onSuccess
}) => {
  const { t } = useTranslation(['shopping', 'common']);
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [isSubmitting, setIsSubmitting] = useState(false);
  const [lastPriceHint, setLastPriceHint] = useState<number | null>(null);
  const [showFinancialDetails, setShowFinancialDetails] = useState(false);
  const [showCategory, setShowCategory] = useState(false);

  const { register, handleSubmit, control, setValue, reset, watch, formState: { errors }, setError } = useForm<AddItemInputs>({
    defaultValues: {
      name: '',
      quantity: '1',
      unit: 'un',
      price: '',
      tagPath: ''
    }
  });

  const watchUnit = watch('unit');
  const watchTagPath = watch('tagPath');

  const measureSys = localStorage.getItem('measureSystem') || 'metric';
  const numberFmt = localStorage.getItem('numberFormat') || 'comma';
  const baseUnits = measureSys === 'metric' ? ['un', 'g', 'ml', 'kg', 'L'] : ['un', 'oz', 'fl oz', 'lb', 'gal'];

  useEffect(() => {
    if (isOpen) {
      reset({ name: '', quantity: '1', unit: 'un', price: '', tagPath: '' });
      setLastPriceHint(null);
      setShowFinancialDetails(false);
      setShowCategory(false);
    }
  }, [isOpen, reset]);

  const { isRecording, startVoiceRecognition } = useVoiceDictation((text) => {
    // Basic parse logic for things like "2 kg de carne"
    const match = text.match(/^([\d,.]+)\s*(kg|g|ml|l|un|xícara|colher|litro|litros)\s+(?:de\s+)?(.*)$/i);
    if (match) {
      setValue('quantity', match[1].replace(',', '.'));
      let u = match[2].toLowerCase();
      if (u === 'litro' || u === 'litros') u = 'L';
      else if (u === 'colher') u = 'colher de sopa';
      setValue('unit', u);
      setValue('name', match[3].trim());
    } else {
      setValue('name', text.trim());
    }
    showSnackbar(t('newItemModal.voiceRecognized', 'Voz reconhecida!'), 'success');
  });

  const handleAddItem = async (data: AddItemInputs) => {
    if (!data.name.trim() || isSubmitting) return;
    setIsSubmitting(true);
    const payload: ShoppingItem = {
      name: data.name.trim().toLowerCase(),
      quantity: parseFloat(data.quantity.replace(',', '.')) || 1,
      unit: data.unit,
      price: data.price ? parseFloat(data.price.replace(',', '.')) : null,
      isChecked: autoMarkPurchased || false,
      tags: [],
      profileId: profileId || undefined,
      listName: 'Geral',
      // Caminho digitado tem precedência; sem ele, o item cai no escopo atual (ou na Geral).
      tagPath: data.tagPath.trim() || undefined,
      tagId: data.tagPath.trim() ? undefined : scopeTagId ?? undefined,
    };
    try {
      await shoppingApi.create(payload);
      alert(t('list.addItemSuccess'));
      reset();
      setLastPriceHint(null); 
      setShowFinancialDetails(false); 
      setShowCategory(false);
      onSuccess();
    } catch (error: any) {
      if (error.errors) {
        Object.keys(error.errors).forEach(key => {
          const fieldName = key.charAt(0).toLowerCase() + key.slice(1);
          setError(fieldName as keyof AddItemInputs, { type: 'server', message: error.errors[key][0] });
        });
      } else {
        const errMessage = error instanceof Error ? error.message : String(error);
        alert(t('list.addItemError') + errMessage);
      }
    } finally {
      setIsSubmitting(false);
    }
  };

  const handleSelectSuggestion = useCallback((n: string, u?: string) => {
    setValue('name', n);
    if (u) setValue('unit', u);
  }, [setValue]);

  return (
    <Modal isOpen={isOpen} onClose={onClose} title={t('newItemModal.title')} center>
      <form onSubmit={handleSubmit(handleAddItem)} className="flex flex-col gap-sm">
        <div className="flex gap-xs items-center">
          <div className="u-flex-1">
            <Controller
              name="name"
              control={control}
              rules={{ required: true }}
              render={({ field }) => (
                <AutocompleteInput
                  value={field.value} onChange={field.onChange}
                  onSelectSuggestion={handleSelectSuggestion}
                  placeholder={t('newItemModal.placeholder')} context="shopping" required
                />
              )}
            />
            {errors.name && <span className="u-text-accent u-font-size-0-72rem">{t('common:validation.required', { defaultValue: 'Required' })}</span>}
          </div>
          <Button
            type="button"
            variant="secondary"
            onClick={startVoiceRecognition}
            className={`u-padding-12px ${isRecording ? 'u-color-accent u-animation-pulse' : ''}`}
            aria-label="Voice dictation"
          >
            🎤
          </Button>
        </div>

        {lastPriceHint !== null && (
          <span className="u-text-xs u-color-success u-margin-top--4 u-display-block">
            {t('newItemModal.lastPrice', { price: lastPriceHint.toFixed(2).replace('.', numberFmt === 'comma' ? ',' : '.') })}
          </span>
        )}
        <div className="u-flex u-gap-2 u-items-center">
          <input type="text" inputMode="decimal" placeholder={t('newItemModal.quantity', 'Qtd')} {...register('quantity', { required: true })} className="u-width-64" />
          <select {...register('unit')} className="u-flex-1">
            <option value="un">un</option>
            <option value="g">g</option>
            <option value="ml">ml</option>
            <option value="kg">kg</option>
            <option value="L">L</option>
            <option value="colher de sopa">{t('units.spoon')}</option>
            <option value="xícara">{t('units.cup')}</option>
          </select>
        </div>
        {errors.quantity && <span className="u-text-accent u-font-size-0-72rem">{t('common:validation.required', { defaultValue: 'Required' })}</span>}

        <div className="u-flex u-gap-1 u-flex-wrap">
          {baseUnits.map(u => (
            <Chip key={u} variant="option" selected={watchUnit === u} type="button" onClick={() => setValue('unit', u)}>
              {u}
            </Chip>
          ))}
        </div>
        <button
          type="button"
          onClick={() => setShowCategory(v => !v)}
          className="btn btn-secondary u-flex u-justify-between u-items-center"
        >
          <span>{t('newItemModal.tags')}<strong className="u-text-transform-capitalize">{watchTagPath || t('newItemModal.inheritsScope')}</strong></span>
          <span className="u-text-secondary u-font-size-0-7rem">{showCategory ? '▲' : '▼'}</span>
        </button>
        {showCategory && (
          <div className="u-flex u-flex-col u-gap-1 u-padding-4px-0">
            {/* Texto livre: "mercado/carne" cria os dois níveis. Nunca bloqueia o Adicionar. */}
            <input
              type="text"
              {...register('tagPath')}
              placeholder={t('newItemModal.tagPathPlaceholder')}
            />
            <div className="u-flex u-flex-wrap u-gap-1">
              {['Hortifruti', 'Açougue', 'Laticínios', 'Limpeza', 'Mercearia', 'Padaria'].map(c => (
                <Chip
                  key={c}
                  variant="option"
                  selected={watchTagPath.toLowerCase() === c.toLowerCase()}
                  type="button"
                  onClick={() => { setValue('tagPath', c.toLowerCase()); setShowCategory(false); }}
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
          <input type="text" inputMode="decimal" placeholder={numberFmt === 'comma' ? t('newItemModal.pricePlaceholder', { defaultValue: 'Ex: 5,50' }).replace('.', ',') : t('newItemModal.pricePlaceholder', { defaultValue: 'Ex: 5.50' }).replace(',', '.')} {...register('price')} />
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
