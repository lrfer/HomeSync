import React, { useState, useEffect, useRef } from 'react';
import { dietApi, pantryApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { Recipe, PantryItem, DietEntry } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { calcRecipeMacros } from '../../utils/macroCalculator';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { useForm } from 'react-hook-form';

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
        setValue('calories', String(macros.calories));
        setValue('carbs', String(macros.carbs));
        setValue('proteins', String(macros.protein));
        setValue('fats', String(macros.fat));
      }
    } else if (inputType === 'dispensa' && selectedPantryId) {
      const p = pantryRef.current.find(x => x.id === selectedPantryId);
      if (p) {
        setValue('name', p.name);
        setValue('unit', p.unit);
        setValue('quantity', '100');
        if (p.macrosPer100) {
          setValue('calories', String(p.macrosPer100.calories));
          setValue('carbs', String(p.macrosPer100.carbs));
          setValue('proteins', String(p.macrosPer100.proteins ?? ''));
          setValue('fats', String(p.macrosPer100.fats ?? ''));
        }
      }
    }
  }, [inputType, selectedRecipeId, selectedPantryId, setValue]);

  async function handleAddEntry(data: DietEntryInputs) {
    if (!data.name || !data.quantity) return;

    let factor = 1;
    if (data.inputType === 'dispensa') factor = parseFloat(data.quantity) / 100;
    else if (data.inputType === 'receita') factor = parseFloat(data.quantity);

    const newEntry: DietEntry = {
      entryType: data.inputType === 'receita' ? 'recipe' : 'product',
      recipeId: data.inputType === 'receita' ? data.selectedRecipeId : null,
      title: data.name,
      quantity: parseFloat(data.quantity),
      unit: data.unit,
      time: data.hour,
      macros: {
        calories: Math.round((parseFloat(data.calories) || 0) * (data.inputType !== 'manual' ? factor : 1)),
        carbs:    Math.round((parseFloat(data.carbs)    || 0) * (data.inputType !== 'manual' ? factor : 1)),
        proteins: Math.round((parseFloat(data.proteins) || 0) * (data.inputType !== 'manual' ? factor : 1)),
        fats:     Math.round((parseFloat(data.fats)     || 0) * (data.inputType !== 'manual' ? factor : 1))
      }
    };

    try {
      await dietApi.addEntry(date, newEntry);
      if (data.inputType === 'dispensa' && data.deductFromPantry && data.selectedPantryId) {
        await pantryApi.deduct(data.selectedPantryId, parseFloat(data.quantity));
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
        setValue('calories', String(macros.calories || ''));
        setValue('carbs', String(macros.carbs || ''));
        setValue('proteins', String(macros.proteins || ''));
        setValue('fats', String(macros.fats || ''));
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

  return (
    <div className="glass-card u-p-md">
      <h3>{t('form.title')}</h3>
      <div className="flex gap-sm u-margin-space-md-0">
        {(['manual', 'receita', 'dispensa'] as const).map(type => (
          <Button key={type} type="button" variant={inputType === type ? 'primary' : 'secondary'} className="u-flex-1" onClick={() => setValue('inputType', type)}>
            {type === 'manual' ? t('form.typeManual') : type === 'receita' ? t('form.typeRecipe') : t('form.typePantry')}
          </Button>
        ))}
      </div>
      <form onSubmit={handleSubmit(handleAddEntry)} className="flex flex-col gap-sm">
        {inputType === 'receita' && (
          <div>
            <label className="form-label">{t('form.selectRecipeLabel')}</label>
            <select {...register('selectedRecipeId', { required: true })}>
              <option value="">{t('form.selectRecipeOption')}</option>
              {recipes.map(r => <option key={r.id} value={r.id}>{r.title}</option>)}
            </select>
          </div>
        )}
        {inputType === 'dispensa' && (
          <div>
            <label className="form-label">{t('form.selectPantryLabel')}</label>
            <select {...register('selectedPantryId', { required: true })}>
              <option value="">{t('form.selectPantryOption')}</option>
              {pantryItems.map(p => <option key={p.id} value={p.id}>{p.name} ({p.quantity} {p.unit})</option>)}
            </select>
          </div>
        )}
        <div>
          <label className="form-label">{t('form.nameLabel')}</label>
          <input type="text" placeholder={t('form.namePlaceholder')} {...register('name', { required: isManual })} disabled={!isManual} />
        </div>
        <div className="grid grid-3 u-gap-sm">
          <div><label className="form-label">{t('form.qtyLabel')}</label><input type="number" step="any" placeholder="100" {...register('quantity', { required: true })} /></div>
          <div><label className="form-label">{t('form.unitLabel')}</label><input type="text" {...register('unit', { required: isManual })} disabled={!isManual} /></div>
          <div><label className="form-label">{t('form.timeLabel')}</label><input type="time" {...register('hour', { required: true })} /></div>
        </div>
        <div className="grid grid-4 u-gap-xs">
          <div><label className="form-label u-text-xs">{t('form.kcal')}</label><input type="number" step="any" {...register('calories', { required: isManual })} disabled={!isManual} /></div>
          <div><label className="form-label u-text-xs">{t('form.carbs')}</label><input type="number" step="any" {...register('carbs', { required: isManual })} disabled={!isManual} /></div>
          <div><label className="form-label u-text-xs">{t('form.proteins')}</label><input type="number" step="any" {...register('proteins', { required: isManual })} disabled={!isManual} /></div>
          <div><label className="form-label u-text-xs">{t('form.fats')}</label><input type="number" step="any" {...register('fats', { required: isManual })} disabled={!isManual} /></div>
        </div>
        {inputType === 'dispensa' && (
          <label className="u-flex u-items-center u-gap-2 u-text-base u-cursor-pointer u-margin-top-5">
            <input type="checkbox" {...register('deductFromPantry')} />
            {t('form.deductPantryLabel')}
          </label>
        )}
        {inputType === 'manual' && (
          <div className="u-p-sm u-margin-top-10 u-background-bg-secondary u-border-radius-border-radius-md">
            <label className="form-label u-flex u-justify-between u-items-center">
              <span>{t('form.ocrLabel')}</span>
              {ocrLoading && <span className="u-text-sm">{t('form.ocrProcessing')}</span>}
            </label>
            <input type="file" accept="image/*" onChange={handleOcrUpload} disabled={ocrLoading} />
          </div>
        )}
        <Button type="submit" variant="primary" className="u-mt-xs">{t('form.submitBtn')}</Button>
      </form>
    </div>
  );
}
