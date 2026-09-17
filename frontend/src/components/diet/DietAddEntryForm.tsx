import React, { useState, useEffect, useRef } from 'react';
import { dietApi, pantryApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { Recipe, PantryItem, DietEntry } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { calcRecipeMacros } from '../../utils/macroCalculator';
import { ActionRow, Button, FormField, NumberInput } from '../ui';
import { useTranslation } from 'react-i18next';
import { useForm } from 'react-hook-form';
import { parseDecimal, formatDecimalInput } from '../../utils/number';

export interface DietPrefillValues {
  inputType?: string;
  name?: string;
  quantity?: string;
  unit?: string;
  hour?: string;
  calories?: string;
  carbs?: string;
  proteins?: string;
  fats?: string;
}

interface DietAddEntryFormProps {
  recipes: Recipe[];
  pantryItems: PantryItem[];
  date: string;
  onEntryAdded: () => void;
  alert: (msg: string) => void;
  prefillValues?: DietPrefillValues;
}

type DietEntryInputs = {
  inputType: 'manual' | 'receita' | 'dispensa';
  selectedRecipeId: string;
  selectedPantryId: string;
  name: string;
  quantity: string;
  unit: string;
  hour: string;
  calories: string;
  carbs: string;
  proteins: string;
  fats: string;
  deductFromPantry: boolean;
};

const num = (v: string) => parseDecimal(v) ?? 0;

export function DietAddEntryForm({
  recipes,
  pantryItems,
  date,
  onEntryAdded,
  alert,
  prefillValues,
}: DietAddEntryFormProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['diet', 'common']);

  const [ocrLoading, setOcrLoading] = useState(false);

  const { register, handleSubmit, watch, setValue, reset, formState: { errors } } = useForm<DietEntryInputs>({
    defaultValues: {
      inputType: 'manual',
      selectedRecipeId: '',
      selectedPantryId: '',
      name: '',
      quantity: '',
      unit: 'g',
      hour: '08:00',
      calories: '',
      carbs: '',
      proteins: '',
      fats: '',
      deductFromPantry: false
    }
  });

  const inputType = watch('inputType');
  const selectedRecipeId = watch('selectedRecipeId');
  const selectedPantryId = watch('selectedPantryId');
  // Fora do modo manual os campos são preenchidos pela receita/dispensa e ficam
  // desabilitados. O `disabled` nativo isenta da validação do HTML, mas NÃO da do
  // react-hook-form — exigir aqui trava o submit em silêncio (item sem macros).
  const isManual = inputType === 'manual';

  useEffect(() => {
    if (prefillValues) {
      if (prefillValues.inputType) setValue('inputType', prefillValues.inputType as any);
      if (prefillValues.name) setValue('name', prefillValues.name);
      if (prefillValues.quantity) setValue('quantity', prefillValues.quantity);
      if (prefillValues.unit) setValue('unit', prefillValues.unit);
      if (prefillValues.hour) setValue('hour', prefillValues.hour);
      if (prefillValues.calories) setValue('calories', prefillValues.calories);
      if (prefillValues.carbs) setValue('carbs', prefillValues.carbs);
      if (prefillValues.proteins) setValue('proteins', prefillValues.proteins);
      if (prefillValues.fats) setValue('fats', prefillValues.fats);
    }
  }, [prefillValues, setValue]);

  const recipesRef = useRef(recipes);
  const pantryRef = useRef(pantryItems);
  useEffect(() => {
    recipesRef.current = recipes;
    pantryRef.current = pantryItems;
  });

  useEffect(() => {
    if (inputType === 'receita' && selectedRecipeId) {
      const r = recipesRef.current.find(x => x.id === selectedRecipeId);
      if (r) {
        setValue('name', r.title);
        setValue('unit', 'porção');
        setValue('quantity', '1');
        const macros = calcRecipeMacros(r.ingredients || [], r.servings || 1, 1);
        setValue('calories', formatDecimalInput(macros.calories));
        setValue('carbs', formatDecimalInput(macros.carbs));
        setValue('proteins', formatDecimalInput(macros.protein));
        setValue('fats', formatDecimalInput(macros.fat));
      }
    } else if (inputType === 'dispensa' && selectedPantryId) {
      const p = pantryRef.current.find(x => x.id === selectedPantryId);
      if (p) {
        setValue('name', p.name);
        setValue('unit', p.unit);
        setValue('quantity', '100');
        if (p.macrosPer100) {
          setValue('calories', formatDecimalInput(p.macrosPer100.calories));
          setValue('carbs', formatDecimalInput(p.macrosPer100.carbs));
          setValue('proteins', formatDecimalInput(p.macrosPer100.proteins ?? null));
          setValue('fats', formatDecimalInput(p.macrosPer100.fats ?? null));
        }
      }
    }
  }, [inputType, selectedRecipeId, selectedPantryId, setValue]);

  async function handleAddEntry(data: DietEntryInputs) {
    if (!data.name || !data.quantity) return;

    const quantity = num(data.quantity);
    let factor = 1;
    if (data.inputType === 'dispensa') factor = quantity / 100;
    else if (data.inputType === 'receita') factor = quantity;
    const scale = data.inputType !== 'manual' ? factor : 1;

    const newEntry: DietEntry = {
      entryType: data.inputType === 'receita' ? 'recipe' : 'product',
      recipeId: data.inputType === 'receita' ? data.selectedRecipeId : null,
      title: data.name,
      quantity,
      unit: data.unit,
      time: data.hour,
      macros: {
        calories: Math.round(num(data.calories) * scale),
        carbs:    Math.round(num(data.carbs)    * scale),
        proteins: Math.round(num(data.proteins) * scale),
        fats:     Math.round(num(data.fats)     * scale)
      }
    };

    try {
      await dietApi.addEntry(date, newEntry);
      if (data.inputType === 'dispensa' && data.deductFromPantry && data.selectedPantryId) {
        await pantryApi.deduct(data.selectedPantryId, quantity);
      }
      onEntryAdded();
      reset({
        inputType: data.inputType,
        selectedRecipeId: '',
        selectedPantryId: '',
        name: '',
        quantity: '',
        calories: '',
        carbs: '',
        proteins: '',
        fats: '',
        unit: 'g',
        hour: '08:00',
        deductFromPantry: false
      });
    } catch (err: unknown) {
      alert(t('form.saveError') + getErrorMessage(err));
    }
  }

  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    setOcrLoading(true);
    try {
      const result = await dietApi.ocrNutrition(file);
      if (result.success && result.data) {
        const { name: n, unit: u, macros } = result.data;
        setValue('name', n || '');
        setValue('unit', u || 'g');
        setValue('quantity', '100');
        setValue('calories', formatDecimalInput(macros.calories ?? null));
        setValue('carbs', formatDecimalInput(macros.carbs ?? null));
        setValue('proteins', formatDecimalInput(macros.proteins ?? null));
        setValue('fats', formatDecimalInput(macros.fats ?? null));
        showSnackbar(t('form.ocrSuccess'), 'success');
      } else {
        showSnackbar(t('form.ocrWarning'), 'warning');
      }
    } catch (err: unknown) {
      showSnackbar(t('form.ocrError') + getErrorMessage(err), 'error');
    }
    setOcrLoading(false);
    e.target.value = '';
  }

  const required = t('common:validation.required');

  return (
    <div className="glass-card p-md">
      <h3>{t('form.title')}</h3>
      <ActionRow compact className="mt-sm mb-md">
        {(['manual', 'receita', 'dispensa'] as const).map(type => (
          <Button key={type} type="button" variant={inputType === type ? 'primary' : 'secondary'} onClick={() => setValue('inputType', type)}>
            {type === 'manual' ? t('form.typeManual') : type === 'receita' ? t('form.typeRecipe') : t('form.typePantry')}
          </Button>
        ))}
      </ActionRow>
      <form onSubmit={handleSubmit(handleAddEntry)} className="stack" noValidate>
        {inputType === 'receita' && (
          <FormField label={t('form.selectRecipeLabel')} error={errors.selectedRecipeId ? required : undefined}>
            <select {...register('selectedRecipeId', { required: true })}>
              <option value="">{t('form.selectRecipeOption')}</option>
              {recipes.map(r => <option key={r.id} value={r.id}>{r.title}</option>)}
            </select>
          </FormField>
        )}
        {inputType === 'dispensa' && (
          <FormField label={t('form.selectPantryLabel')} error={errors.selectedPantryId ? required : undefined}>
            <select {...register('selectedPantryId', { required: true })}>
              <option value="">{t('form.selectPantryOption')}</option>
              {pantryItems.map(p => <option key={p.id} value={p.id}>{p.name} ({p.quantity} {p.unit})</option>)}
            </select>
          </FormField>
        )}
        <FormField label={t('form.nameLabel')} error={errors.name ? required : undefined}>
          <input type="text" placeholder={t('form.namePlaceholder')} {...register('name', { required: isManual })} disabled={!isManual} />
        </FormField>
        <div className="form-row form-row--3">
          <FormField label={t('form.qtyLabel')} error={errors.quantity ? required : undefined}>
            <NumberInput placeholder="100" {...register('quantity', { required: true })} />
          </FormField>
          <FormField label={t('form.unitLabel')} error={errors.unit ? required : undefined}>
            <input type="text" {...register('unit', { required: isManual })} disabled={!isManual} />
          </FormField>
          <FormField label={t('form.timeLabel')} error={errors.hour ? required : undefined}>
            <input type="time" {...register('hour', { required: true })} />
          </FormField>
        </div>
        <div className="form-row form-row--4" style={{ gridTemplateColumns: 'repeat(2, minmax(0, 1fr))' }}>
          <FormField label={t('form.kcal')} error={errors.calories ? required : undefined}>
            <NumberInput {...register('calories', { required: isManual })} disabled={!isManual} />
          </FormField>
          <FormField label={t('form.carbs')} error={errors.carbs ? required : undefined}>
            <NumberInput {...register('carbs', { required: isManual })} disabled={!isManual} />
          </FormField>
          <FormField label={t('form.proteins')} error={errors.proteins ? required : undefined}>
            <NumberInput {...register('proteins', { required: isManual })} disabled={!isManual} />
          </FormField>
          <FormField label={t('form.fats')} error={errors.fats ? required : undefined}>
            <NumberInput {...register('fats', { required: isManual })} disabled={!isManual} />
          </FormField>
        </div>
        {inputType === 'dispensa' && (
          <label className="custom-checkbox-container">
            <input type="checkbox" {...register('deductFromPantry')} />
            <span className="custom-checkbox-indicator" />
            <span>{t('form.deductPantryLabel')}</span>
          </label>
        )}
        {inputType === 'manual' && (
          <FormField
            label={t('form.ocrLabel')}
            labelAction={ocrLoading ? <span className="text-xs text-secondary">{t('form.ocrProcessing')}</span> : undefined}
          >
            <label className="btn btn-secondary file-button w-full">
              📷 {t('form.ocrLabel')}
              <input type="file" accept="image/*" onChange={handleOcrUpload} disabled={ocrLoading} />
            </label>
          </FormField>
        )}
        <Button type="submit" variant="primary" className="mt-xs">{t('form.submitBtn')}</Button>
      </form>
    </div>
  );
}
