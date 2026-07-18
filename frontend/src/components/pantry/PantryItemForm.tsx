import React, { useState, useEffect } from 'react';
import { AutocompleteInput } from '../AutocompleteInput';
import { pantryApi } from '../../services/api';
import { PantryItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { useForm, Controller } from 'react-hook-form';

interface PantryItemFormProps {
  onSubmit: (item: PantryItem) => Promise<void>;
  initialValues?: Partial<PantryItem> | null;
}

type PantryFormInputs = {
  name: string;
  quantity: string;
  unit: string;
  expirationDate: string;
  price: string;
  barcode: string;
  matchPatternsInput: string;
  type: 'Food' | 'Hygiene' | 'Cleaning' | 'Others';
  portionSize: string;
  calories: string;
  carbs: string;
  proteins: string;
  fats: string;
};

export function PantryItemForm({ onSubmit, initialValues }: PantryItemFormProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['pantry', 'common']);

  const [showMacros, setShowMacros] = useState(false);
  const [isGenericMacros, setIsGenericMacros] = useState(false);

  const { register, handleSubmit, control, setValue, getValues, reset, watch, formState: { errors } } = useForm<PantryFormInputs>({
    defaultValues: {
      name: '',
      quantity: '',
      unit: 'g',
      expirationDate: '',
      price: '',
      barcode: '',
      matchPatternsInput: '',
      type: 'Food',
      portionSize: '100',
      calories: '',
      carbs: '',
      proteins: '',
      fats: ''
    }
  });

  const watchUnit = watch('unit');
  const watchPortionSize = watch('portionSize');

  // Sync edits/OCR from parent initialValues
  useEffect(() => {
    if (initialValues) {
      reset({
        name: initialValues.name || '',
        barcode: initialValues.barcode || '',
        unit: initialValues.unit || 'g',
        quantity: initialValues.quantity != null ? String(initialValues.quantity) : '',
        price: initialValues.price != null ? String(initialValues.price) : '',
        expirationDate: initialValues.expirationDate || '',
        matchPatternsInput: initialValues.matchPatterns ? initialValues.matchPatterns.join(', ') : '',
        type: initialValues.type || 'Food',
        portionSize: '100',
        calories: initialValues.macrosPer100 ? String(initialValues.macrosPer100.calories || '') : '',
        carbs: initialValues.macrosPer100 ? String(initialValues.macrosPer100.carbs || '') : '',
        proteins: initialValues.macrosPer100 ? String(initialValues.macrosPer100.proteins || '') : '',
        fats: initialValues.macrosPer100 ? String(initialValues.macrosPer100.fats || '') : ''
      });
      
      if (initialValues.macrosPer100) {
        setShowMacros(true);
      }
      if (initialValues.isGenericMacros) {
        setIsGenericMacros(true);
      }
    }
  }, [initialValues, reset]);

  async function handleBarcodeBlur(e: React.FocusEvent<HTMLInputElement>) {
    const barcodeVal = e.target.value.trim();
    if (!barcodeVal) return;
    try {
      const currentName = getValues('name').trim();
      const result = await pantryApi.lookupNutrition(barcodeVal, currentName);
      if (result) {
        if (result.name && !currentName) setValue('name', result.name);
        setValue('calories', String(result.calories || ''));
        setValue('carbs', String(result.carbs || ''));
        setValue('proteins', String(result.proteins || ''));
        setValue('fats', String(result.fats || ''));
        setIsGenericMacros(result.isGeneric);
        setShowMacros(true);
        if (result.source !== 'GenericFallback') {
          showSnackbar(t('form.importedMacros', { source: result.source }), 'success');
        } else {
          showSnackbar(t('form.genericMacrosNotice'), 'info');
        }
      }
    } catch (err: unknown) {
      console.error('Erro ao consultar macros:', err);
    }
  }

  function handleFormSubmit(data: PantryFormInputs) {
    if (!data.name || !data.quantity) return;

    const payload: PantryItem = {
      name: data.name.trim(),
      quantity: parseFloat(data.quantity),
      unit: data.unit,
      expirationDate: data.expirationDate || null,
      price: data.price ? parseFloat(data.price) : null,
      barcode: data.barcode.trim() || undefined,
      matchPatterns: data.matchPatternsInput ? data.matchPatternsInput.split(',').map(x => x.trim().toLowerCase()).filter(Boolean) : [],
      type: data.type,
      macrosPer100: showMacros ? (() => {
        const portion = parseFloat(data.portionSize) || 100;
        const factor = 100 / portion;
        return {
          calories: Math.round((parseFloat(data.calories) || 0) * factor * 10) / 10,
          carbs: Math.round((parseFloat(data.carbs) || 0) * factor * 10) / 10,
          fats: Math.round((parseFloat(data.fats) || 0) * factor * 10) / 10,
          proteins: Math.round((parseFloat(data.proteins) || 0) * factor * 10) / 10,
        };
      })() : undefined,
      isGenericMacros: data.type === 'Food' ? isGenericMacros : false
    };

    onSubmit(payload);
  }

  return (
    <form onSubmit={handleSubmit(handleFormSubmit)} className="flex flex-col gap-sm u-mt-md">
      <div>
        <label className="form-label">{t('form.nameLabel')}</label>
        <Controller
          name="name"
          control={control}
          rules={{ required: true }}
          render={({ field }) => (
            <AutocompleteInput
              value={field.value}
              onChange={field.onChange}
              onSelectSuggestion={(selectedName, predictedUnit) => {
                field.onChange(selectedName);
                if (predictedUnit) {
                  setValue('unit', predictedUnit === 'un' ? 'unidade' : predictedUnit);
                }
              }}
              placeholder={t('form.namePlaceholder')}
              context="pantry"
              required
            />
          )}
        />
        {errors.name && <span className="u-text-accent u-font-size-0-72rem">{t('form.nameRequired', { defaultValue: 'Required' })}</span>}
      </div>

      <div className="grid grid-3 u-gap-sm">
        <div>
          <label className="form-label">{t('form.qtyLabel')}</label>
          <input type="number" step="any" placeholder={t('form.qtyPlaceholder')} {...register('quantity', { required: true })} />
          {errors.quantity && <span className="u-text-accent u-font-size-0-72rem">{t('form.qtyRequired', { defaultValue: 'Required' })}</span>}
        </div>
        <div>
          <label className="form-label">{t('form.unitLabel')}</label>
          <select {...register('unit')}>
            <option value="g">g</option>
            <option value="ml">ml</option>
            <option value="unidade">{t('form.unitUnits')}</option>
            <option value="kg">kg</option>
            <option value="L">L</option>
          </select>
        </div>
        <div>
          <label className="form-label">{t('form.typeLabel')}</label>
          <select {...register('type')}>
            <option value="Food">{t('form.typeFood')}</option>
            <option value="Hygiene">{t('form.typeHygiene')}</option>
            <option value="Cleaning">{t('form.typeCleaning')}</option>
            <option value="Others">{t('form.typeOthers')}</option>
          </select>
        </div>
      </div>

      <div className="grid grid-2 u-gap-sm">
        <div>
          <label className="form-label">{t('form.expirationLabel')}</label>
          <input type="date" {...register('expirationDate')} />
        </div>
        <div>
          <label className="form-label">{t('form.priceLabel')}</label>
          <input type="number" step="0.01" placeholder={t('form.pricePlaceholder')} {...register('price')} />
        </div>
      </div>

      <div className="grid grid-2 u-gap-sm">
        <div>
          <label className="form-label">{t('form.barcodeLabel')}</label>
          <input type="text" placeholder={t('form.barcodePlaceholder')} {...register('barcode')} onBlur={handleBarcodeBlur} />
        </div>
        <div>
          <label className="form-label">{t('form.keywordsLabel')}</label>
          <input type="text" placeholder={t('form.keywordsPlaceholder')} {...register('matchPatternsInput')} />
        </div>
      </div>

      <div>
        <Button type="button" variant="secondary" size="sm" onClick={() => setShowMacros(!showMacros)}>
          {showMacros ? t('form.hideMacros') : t('form.showMacros')}
        </Button>

        {showMacros && (
          <div className="u-mt-sm">
            <div className="u-mb-xs">
              <label className="form-label u-text-xs">
                {t('form.portionLabel')}
                <span className="u-text-secondary u-font-weight-normal u-margin-left-4">
                  {t('form.portionNote')}
                </span>
              </label>
              <input
                type="number"
                min="1"
                placeholder="100"
                {...register('portionSize')}
                className="u-max-width-120px"
              />
            </div>
            <div className="grid grid-4 u-gap-xs">
              <div>
                <label className="form-label u-text-xs">{t('form.kcal')}</label>
                <input type="number" step="any" {...register('calories')} />
              </div>
              <div>
                <label className="form-label u-text-xs">{t('form.carbs')}</label>
                <input type="number" step="any" {...register('carbs')} />
              </div>
              <div>
                <label className="form-label u-text-xs">{t('form.proteins')}</label>
                <input type="number" step="any" {...register('proteins')} />
              </div>
              <div>
                <label className="form-label u-text-xs">{t('form.fats')}</label>
                <input type="number" step="any" {...register('fats')} />
              </div>
            </div>
            {watchPortionSize !== '100' && watchPortionSize !== '' && (
              <p className="u-text-accent u-mt-1 u-font-size-0-72rem">
                {t('form.normalizeNote', { portion: watchPortionSize, unit: watchUnit === 'unidade' ? 'un' : watchUnit })}
              </p>
            )}
          </div>
        )}
      </div>

      <Button type="submit" variant="primary" className="u-mt-xs">
        {t('form.submitBtn')}
      </Button>
    </form>
  );
}
