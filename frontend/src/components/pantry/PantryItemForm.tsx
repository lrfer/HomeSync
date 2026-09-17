import React, { useState, useEffect } from 'react';
import { AutocompleteInput } from '../AutocompleteInput';
import { pantryApi } from '../../services/api';
import { PantryItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { Button, FormField, NumberInput } from '../ui';
import { useTranslation } from 'react-i18next';
import { useForm, Controller } from 'react-hook-form';
import { parseDecimal, formatDecimalInput } from '../../utils/number';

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

const num = (v: string) => parseDecimal(v) ?? 0;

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
        quantity: initialValues.quantity != null ? formatDecimalInput(initialValues.quantity) : '',
        price: initialValues.price != null ? formatDecimalInput(initialValues.price) : '',
        expirationDate: initialValues.expirationDate ? initialValues.expirationDate.slice(0, 10) : '',
        matchPatternsInput: initialValues.matchPatterns ? initialValues.matchPatterns.join(', ') : '',
        type: initialValues.type || 'Food',
        portionSize: '100',
        calories: initialValues.macrosPer100 ? formatDecimalInput(initialValues.macrosPer100.calories) : '',
        carbs: initialValues.macrosPer100 ? formatDecimalInput(initialValues.macrosPer100.carbs) : '',
        proteins: initialValues.macrosPer100 ? formatDecimalInput(initialValues.macrosPer100.proteins ?? null) : '',
        fats: initialValues.macrosPer100 ? formatDecimalInput(initialValues.macrosPer100.fats ?? null) : ''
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
        setValue('calories', formatDecimalInput(result.calories ?? null));
        setValue('carbs', formatDecimalInput(result.carbs ?? null));
        setValue('proteins', formatDecimalInput(result.proteins ?? null));
        setValue('fats', formatDecimalInput(result.fats ?? null));
        setIsGenericMacros(!!result.isGeneric);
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
      quantity: num(data.quantity),
      unit: data.unit,
      expirationDate: data.expirationDate || null,
      price: parseDecimal(data.price),
      barcode: data.barcode.trim() || undefined,
      matchPatterns: data.matchPatternsInput ? data.matchPatternsInput.split(',').map(x => x.trim().toLowerCase()).filter(Boolean) : [],
      type: data.type,
      macrosPer100: showMacros ? (() => {
        const portion = num(data.portionSize) || 100;
        const factor = 100 / portion;
        return {
          calories: Math.round(num(data.calories) * factor * 10) / 10,
          carbs: Math.round(num(data.carbs) * factor * 10) / 10,
          fats: Math.round(num(data.fats) * factor * 10) / 10,
          proteins: Math.round(num(data.proteins) * factor * 10) / 10,
        };
      })() : undefined,
      isGenericMacros: data.type === 'Food' ? isGenericMacros : false
    };

    onSubmit(payload);
  }

  return (
    <form onSubmit={handleSubmit(handleFormSubmit)} className="stack mt-md" noValidate>
      <FormField
        label={t('form.nameLabel')}
        required
        error={errors.name ? t('form.nameRequired', { defaultValue: t('common:validation.required') }) : undefined}
      >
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
            />
          )}
        />
      </FormField>

      <div className="form-row form-row--3">
        <FormField
          label={t('form.qtyLabel')}
          required
          error={errors.quantity ? t('form.qtyRequired', { defaultValue: t('common:validation.required') }) : undefined}
        >
          <NumberInput placeholder={t('form.qtyPlaceholder')} {...register('quantity', { required: true })} />
        </FormField>
        <FormField label={t('form.unitLabel')}>
          <select {...register('unit')}>
            <option value="g">g</option>
            <option value="ml">ml</option>
            <option value="unidade">{t('form.unitUnits')}</option>
            <option value="kg">kg</option>
            <option value="L">L</option>
          </select>
        </FormField>
        <FormField label={t('form.typeLabel')}>
          <select {...register('type')}>
            <option value="Food">{t('form.typeFood')}</option>
            <option value="Hygiene">{t('form.typeHygiene')}</option>
            <option value="Cleaning">{t('form.typeCleaning')}</option>
            <option value="Others">{t('form.typeOthers')}</option>
          </select>
        </FormField>
      </div>

      <div className="form-row form-row--2">
        <FormField label={t('form.expirationLabel')}>
          <input type="date" {...register('expirationDate')} />
        </FormField>
        <FormField label={t('form.priceLabel')}>
          <NumberInput placeholder={t('form.pricePlaceholder')} {...register('price')} />
        </FormField>
      </div>

      <div className="form-row form-row--2">
        <FormField label={t('form.barcodeLabel')}>
          <input type="text" inputMode="numeric" placeholder={t('form.barcodePlaceholder')} {...register('barcode')} onBlur={handleBarcodeBlur} />
        </FormField>
        <FormField label={t('form.keywordsLabel')}>
          <input type="text" placeholder={t('form.keywordsPlaceholder')} {...register('matchPatternsInput')} />
        </FormField>
      </div>

      <div>
        <Button type="button" variant="secondary" size="sm" onClick={() => setShowMacros(!showMacros)}>
          {showMacros ? t('form.hideMacros') : t('form.showMacros')}
        </Button>

        {showMacros && (
          <div className="stack mt-sm">
            <FormField
              label={t('form.portionLabel')}
              hint={t('form.portionNote')}
            >
              <NumberInput placeholder="100" {...register('portionSize')} style={{ maxWidth: 160 }} />
            </FormField>
            <div className="form-row form-row--4" style={{ gridTemplateColumns: 'repeat(2, minmax(0, 1fr))' }}>
              <FormField label={t('form.kcal')}>
                <NumberInput {...register('calories')} />
              </FormField>
              <FormField label={t('form.carbs')}>
                <NumberInput {...register('carbs')} />
              </FormField>
              <FormField label={t('form.proteins')}>
                <NumberInput {...register('proteins')} />
              </FormField>
              <FormField label={t('form.fats')}>
                <NumberInput {...register('fats')} />
              </FormField>
            </div>
            {watchPortionSize !== '100' && watchPortionSize !== '' && (
              <p className="notice notice--info m-0">
                {t('form.normalizeNote', { portion: watchPortionSize, unit: watchUnit === 'unidade' ? 'un' : watchUnit })}
              </p>
            )}
          </div>
        )}
      </div>

      <Button type="submit" variant="primary" className="mt-xs">
        {t('form.submitBtn')}
      </Button>
    </form>
  );
}
