import React, { useState, useCallback, useEffect } from 'react';
import { Button, Chip, Dialog, FormField, NumberInput } from '../ui';
import { AutocompleteInput } from '../AutocompleteInput';
import { useTranslation } from 'react-i18next';
import { shoppingApi } from '../../services/api';
import { ShoppingItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { useForm, Controller } from 'react-hook-form';
import { useVoiceDictation } from '../../hooks/useVoiceDictation';
import { parseDecimal, decimalSeparator } from '../../utils/number';

interface AddItemModalProps {
  isOpen: boolean;
  onClose: () => void;
  profileId?: string | null;
  /** Escopo atual — o item novo herda o caminho de tag em que a pessoa já está. */
  scopeTagId: string | null;
  onSuccess: () => void;
}

type AddItemInputs = {
  name: string;
  quantity: string;
  unit: string;
  price: string;
  tagPath: string;
};

const CATEGORY_SHORTCUTS = ['Hortifruti', 'Açougue', 'Laticínios', 'Limpeza', 'Mercearia', 'Padaria'];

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

  const [measureSys] = useState(() => localStorage.getItem('measureSystem') || 'metric');
  const baseUnits = measureSys === 'metric' ? ['un', 'g', 'ml', 'kg', 'L'] : ['un', 'oz', 'fl oz', 'lb', 'gal'];
  const sep = decimalSeparator();

  useEffect(() => {
    if (isOpen) {
      reset({ name: '', quantity: '1', unit: 'un', price: '', tagPath: '' });
      setShowFinancialDetails(false);
      setShowCategory(false);
    }
  }, [isOpen, reset]);

  const { isRecording, startVoiceRecognition } = useVoiceDictation((text) => {
    // Basic parse logic for things like "2 kg de carne"
    const match = text.match(/^([\d,.]+)\s*(kg|g|ml|l|un|xícara|colher|litro|litros)\s+(?:de\s+)?(.*)$/i);
    if (match) {
      setValue('quantity', match[1]);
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
      quantity: parseDecimal(data.quantity) ?? 1,
      unit: data.unit,
      price: parseDecimal(data.price),
      isChecked: false,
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

  const formId = 'add-shopping-item-form';

  return (
    <Dialog
      open={isOpen}
      onClose={onClose}
      title={t('newItemModal.title')}
      variant="sheet"
      footer={
        <div className="action-row">
          <Button type="button" variant="secondary" onClick={onClose} disabled={isSubmitting}>{t('common:action.close')}</Button>
          <Button type="submit" form={formId} variant="primary" disabled={isSubmitting}>
            {isSubmitting ? t('common:action.saving') : t('common:action.add')}
          </Button>
        </div>
      }
    >
      <form id={formId} onSubmit={handleSubmit(handleAddItem)} className="stack" noValidate>
        <FormField
          label={t('newItemModal.nameLabel', 'Item')}
          required
          error={errors.name ? (errors.name.message || t('common:validation.required')) : undefined}
        >
          <div className="input-group">
            <div className="input-group-grow">
              <Controller
                name="name"
                control={control}
                rules={{ required: true }}
                render={({ field }) => (
                  <AutocompleteInput
                    value={field.value} onChange={field.onChange}
                    onSelectSuggestion={handleSelectSuggestion}
                    placeholder={t('newItemModal.placeholder')} context="shopping"
                  />
                )}
              />
            </div>
            <Button
              type="button"
              variant="secondary"
              className={`btn-icon ${isRecording ? 'text-danger' : ''}`}
              onClick={startVoiceRecognition}
              aria-label={t('newItemModal.voiceBtn', 'Ditar por voz')}
            >
              🎤
            </Button>
          </div>
        </FormField>

        <div className="form-row form-row--2-always">
          <FormField
            label={t('newItemModal.quantity', 'Qtd')}
            required
            error={errors.quantity ? t('common:validation.required') : undefined}
          >
            <NumberInput placeholder={sep === ',' ? '1,5' : '1.5'} {...register('quantity', { required: true })} />
          </FormField>
          <FormField label={t('newItemModal.unitLabel', 'Unidade')}>
            <select {...register('unit')}>
              <option value="un">un</option>
              <option value="g">g</option>
              <option value="ml">ml</option>
              <option value="kg">kg</option>
              <option value="L">L</option>
              <option value="colher de sopa">{t('units.spoon')}</option>
              <option value="xícara">{t('units.cup')}</option>
            </select>
          </FormField>
        </div>

        <div className="row row--wrap" style={{ gap: 'var(--space-xs)' }}>
          {baseUnits.map(u => (
            <Chip key={u} variant="option" selected={watchUnit === u} type="button" onClick={() => setValue('unit', u)}>
              {u}
            </Chip>
          ))}
        </div>

        <button
          type="button"
          onClick={() => setShowCategory(v => !v)}
          className="btn btn-secondary w-full"
          style={{ justifyContent: 'space-between' }}
        >
          <span className="text-truncate">
            {t('newItemModal.tags')}
            <strong className="text-capitalize">{watchTagPath || t('newItemModal.inheritsScope')}</strong>
          </span>
          <span className="text-secondary text-xs">{showCategory ? '▲' : '▼'}</span>
        </button>
        {showCategory && (
          <div className="stack stack--xs">
            {/* Texto livre: "mercado/carne" cria os dois níveis. Nunca bloqueia o Adicionar. */}
            <input
              type="text"
              {...register('tagPath')}
              placeholder={t('newItemModal.tagPathPlaceholder')}
            />
            <div className="row row--wrap" style={{ gap: 'var(--space-xs)' }}>
              {CATEGORY_SHORTCUTS.map(c => (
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
          size="sm"
          onClick={() => setShowFinancialDetails(v => !v)}
          style={{ justifyContent: 'flex-start', paddingLeft: 0 }}
        >
          {showFinancialDetails ? t('newItemModal.hidePrice') : t('newItemModal.showPrice')}
        </Button>
        {showFinancialDetails && (
          <FormField label={t('newItemModal.priceLabel', 'Preço unitário')}>
            <NumberInput
              placeholder={sep === ',' ? 'Ex: 5,50' : 'Ex: 5.50'}
              {...register('price')}
            />
          </FormField>
        )}
      </form>
    </Dialog>
  );
};
