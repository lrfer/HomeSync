import React, { useState, useEffect, useRef } from 'react';
import { dietApi, pantryApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { Recipe, PantryItem, DietEntry } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { calcRecipeMacros } from '../../utils/macroCalculator';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';

// R21-F8: prefill do OCR/dispensa — antes `any`.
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

  // Form states
  const [inputType, setInputType] = useState('manual');
  const [selectedRecipeId, setSelectedRecipeId] = useState('');
  const [selectedPantryId, setSelectedPantryId] = useState('');
  const [name, setName] = useState('');
  const [quantity, setQuantity] = useState('');
  const [unit, setUnit] = useState('g');
  const [hour, setHour] = useState('08:00');
  const [calories, setCalories] = useState('');
  const [carbs, setCarbs] = useState('');
  const [proteins, setProteins] = useState('');
  const [fats, setFats] = useState('');
  const [ocrLoading, setOcrLoading] = useState(false);
  const [deductFromPantry, setDeductFromPantry] = useState(false);

  // Sync prefill values
  useEffect(() => {
    if (prefillValues) {
      setInputType(prefillValues.inputType || 'manual');
      setName(prefillValues.name || '');
      setQuantity(prefillValues.quantity || '');
      setUnit(prefillValues.unit || 'g');
      setHour(prefillValues.hour || '08:00');
      setCalories(prefillValues.calories || '');
      setCarbs(prefillValues.carbs || '');
      setProteins(prefillValues.proteins || '');
      setFats(prefillValues.fats || '');
    }
  }, [prefillValues]);

  // R21-F9: recipes/pantryItems em ref — antes estavam nas deps do efeito e um reload em background
  // (o DietPage refaz loadSearchData no mount/troca de perfil) re-executava o prefill e sobrescrevia
  // a quantidade/macros que o usuário tinha editado. Agora o prefill dispara SÓ na troca de seleção.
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
        setName(r.title);
        setUnit('porção');
        setQuantity('1');
        const macros = calcRecipeMacros(r.ingredients || [], r.servings || 1, 1);
        setCalories(String(macros.calories));
        setCarbs(String(macros.carbs));
        setProteins(String(macros.protein));
        setFats(String(macros.fat));
      }
    } else if (inputType === 'dispensa' && selectedPantryId) {
      const p = pantryRef.current.find(x => x.id === selectedPantryId);
      if (p) {
        setName(p.name);
        setUnit(p.unit);
        setQuantity('100');
        if (p.macrosPer100) {
          setCalories(String(p.macrosPer100.calories));
          setCarbs(String(p.macrosPer100.carbs));
          setProteins(String(p.macrosPer100.proteins ?? ''));
          setFats(String(p.macrosPer100.fats ?? ''));
        }
      }
    }
  }, [inputType, selectedRecipeId, selectedPantryId]);

  async function handleAddEntry(e: React.FormEvent) {
    e.preventDefault();
    if (!name || !quantity) return;

    let factor = 1;
    if (inputType === 'dispensa') factor = parseFloat(quantity) / 100;
    else if (inputType === 'receita') factor = parseFloat(quantity);

    const newEntry: DietEntry = {
      entryType: inputType === 'receita' ? 'recipe' : 'product',
      recipeId: inputType === 'receita' ? selectedRecipeId : null,
      title: name,
      quantity: parseFloat(quantity),
      unit,
      time: hour,
      macros: {
        calories: Math.round((parseFloat(calories) || 0) * (inputType !== 'manual' ? factor : 1)),
        carbs:    Math.round((parseFloat(carbs)    || 0) * (inputType !== 'manual' ? factor : 1)),
        proteins: Math.round((parseFloat(proteins) || 0) * (inputType !== 'manual' ? factor : 1)),
        fats:     Math.round((parseFloat(fats)     || 0) * (inputType !== 'manual' ? factor : 1))
      }
    };

    try {
      await dietApi.addEntry(date, newEntry);
      if (inputType === 'dispensa' && deductFromPantry && selectedPantryId) {
        await pantryApi.deduct(selectedPantryId, parseFloat(quantity));
      }
      onEntryAdded();
      setName(''); setQuantity(''); setCalories(''); setCarbs(''); setProteins(''); setFats('');
      setSelectedRecipeId(''); setSelectedPantryId('');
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
        setName(n || ''); setUnit(u || 'g'); setQuantity('100');
        setCalories(String(macros.calories || ''));
        setCarbs(String(macros.carbs || ''));
        setProteins(String(macros.proteins || ''));
        setFats(String(macros.fats || ''));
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
          <Button key={type} type="button" variant={inputType === type ? 'primary' : 'secondary'} className="u-flex-1" onClick={() => setInputType(type)}>
            {type === 'manual' ? t('form.typeManual') : type === 'receita' ? t('form.typeRecipe') : t('form.typePantry')}
          </Button>
        ))}
      </div>
      <form onSubmit={handleAddEntry} className="flex flex-col gap-sm">
        {inputType === 'receita' && (
          <div>
            <label className="form-label">{t('form.selectRecipeLabel')}</label>
            <select value={selectedRecipeId} onChange={(e) => setSelectedRecipeId(e.target.value)} required>
              <option value="">{t('form.selectRecipeOption')}</option>
              {recipes.map(r => <option key={r.id} value={r.id}>{r.title}</option>)}
            </select>
          </div>
        )}
        {inputType === 'dispensa' && (
          <div>
            <label className="form-label">{t('form.selectPantryLabel')}</label>
            <select value={selectedPantryId} onChange={(e) => setSelectedPantryId(e.target.value)} required>
              <option value="">{t('form.selectPantryOption')}</option>
              {pantryItems.map(p => <option key={p.id} value={p.id}>{p.name} ({p.quantity} {p.unit})</option>)}
            </select>
          </div>
        )}
        <div>
          <label className="form-label">{t('form.nameLabel')}</label>
          <input type="text" placeholder={t('form.namePlaceholder')} value={name} onChange={(e) => setName(e.target.value)} required disabled={inputType !== 'manual'} />
        </div>
        <div className="grid grid-3 u-gap-sm">
          <div><label className="form-label">{t('form.qtyLabel')}</label><input type="number" placeholder="100" value={quantity} onChange={(e) => setQuantity(e.target.value)} required /></div>
          <div><label className="form-label">{t('form.unitLabel')}</label><input type="text" value={unit} onChange={(e) => setUnit(e.target.value)} required disabled={inputType !== 'manual'} /></div>
          <div><label className="form-label">{t('form.timeLabel')}</label><input type="time" value={hour} onChange={(e) => setHour(e.target.value)} required /></div>
        </div>
        <div className="grid grid-4 u-gap-xs">
          <div><label className="form-label u-text-xs">{t('form.kcal')}</label><input type="number" value={calories} onChange={(e) => setCalories(e.target.value)} required disabled={inputType !== 'manual'} /></div>
          <div><label className="form-label u-text-xs">{t('form.carbs')}</label><input type="number" value={carbs} onChange={(e) => setCarbs(e.target.value)} required disabled={inputType !== 'manual'} /></div>
          <div><label className="form-label u-text-xs">{t('form.proteins')}</label><input type="number" value={proteins} onChange={(e) => setProteins(e.target.value)} required disabled={inputType !== 'manual'} /></div>
          <div><label className="form-label u-text-xs">{t('form.fats')}</label><input type="number" value={fats} onChange={(e) => setFats(e.target.value)} required disabled={inputType !== 'manual'} /></div>
        </div>
        {inputType === 'dispensa' && (
          <label className="u-flex u-items-center u-gap-2 u-text-base u-cursor-pointer u-margin-top-5">
            <input type="checkbox" checked={deductFromPantry} onChange={(e) => setDeductFromPantry(e.target.checked)} />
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
