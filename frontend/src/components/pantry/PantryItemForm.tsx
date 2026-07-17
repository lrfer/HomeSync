import React, { useState, useEffect } from 'react';
import { AutocompleteInput } from '../AutocompleteInput';
import { pantryApi } from '../../services/api';
import { PantryItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';

interface PantryItemFormProps {
  onSubmit: (item: PantryItem) => Promise<void>;
  initialValues?: Partial<PantryItem> | null;
}

export function PantryItemForm({ onSubmit, initialValues }: PantryItemFormProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['pantry', 'common']);

  const [name, setName] = useState('');
  const [quantity, setQuantity] = useState('');
  const [unit, setUnit] = useState('g');
  const [expirationDate, setExpirationDate] = useState('');
  const [price, setPrice] = useState('');
  const [calories, setCalories] = useState('');
  const [carbs, setCarbs] = useState('');
  const [proteins, setProteins] = useState('');
  const [fats, setFats] = useState('');
  const [barcode, setBarcode] = useState('');
  const [matchPatternsInput, setMatchPatternsInput] = useState('');
  const [type, setType] = useState<'Food' | 'Hygiene' | 'Cleaning' | 'Others'>('Food');
  const [portionSize, setPortionSize] = useState('100');
  const [showMacros, setShowMacros] = useState(false);
  const [isGenericMacros, setIsGenericMacros] = useState(false);

  // Sync edits/OCR from parent initialValues
  useEffect(() => {
    if (initialValues) {
      setName(initialValues.name || '');
      setBarcode(initialValues.barcode || '');
      setUnit(initialValues.unit || 'g');
      // Preserva quantidade/preço/validade na correção de macros (R22-F1);
      // sem isto o item atualizado perderia esses campos.
      setQuantity(initialValues.quantity != null ? String(initialValues.quantity) : '');
      setPrice(initialValues.price != null ? String(initialValues.price) : '');
      setExpirationDate(initialValues.expirationDate || '');
      if (initialValues.matchPatterns) {
        setMatchPatternsInput(initialValues.matchPatterns.join(', '));
      }
      if (initialValues.type) {
        setType(initialValues.type);
      }
      if (initialValues.macrosPer100) {
        setCalories(String(initialValues.macrosPer100.calories || ''));
        setCarbs(String(initialValues.macrosPer100.carbs || ''));
        setProteins(String(initialValues.macrosPer100.proteins || ''));
        setFats(String(initialValues.macrosPer100.fats || ''));
        setShowMacros(true);
      }
      if (initialValues.isGenericMacros) {
        setIsGenericMacros(true);
      }
    }
  }, [initialValues]);

  async function handleBarcodeBlur() {
    if (!barcode.trim()) return;
    try {
      const result = await pantryApi.lookupNutrition(barcode.trim(), name.trim());
      if (result) {
        if (result.name && !name) setName(result.name);
        setCalories(String(result.calories || ''));
        setCarbs(String(result.carbs || ''));
        setProteins(String(result.proteins || ''));
        setFats(String(result.fats || ''));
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

  function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!name || !quantity) return;

    const payload: PantryItem = {
      name: name.trim(),
      quantity: parseFloat(quantity),
      unit,
      expirationDate: expirationDate || null,
      price: price ? parseFloat(price) : null,
      barcode: barcode.trim() || undefined,
      matchPatterns: matchPatternsInput ? matchPatternsInput.split(',').map(x => x.trim().toLowerCase()).filter(Boolean) : [],
      type: type,
      macrosPer100: showMacros ? (() => {
        const portion = parseFloat(portionSize) || 100;
        const factor = 100 / portion;
        return {
          calories: Math.round((parseFloat(calories) || 0) * factor * 10) / 10,
          carbs: Math.round((parseFloat(carbs) || 0) * factor * 10) / 10,
          fats: Math.round((parseFloat(fats) || 0) * factor * 10) / 10,
          proteins: Math.round((parseFloat(proteins) || 0) * factor * 10) / 10,
        };
      })() : undefined,
      isGenericMacros: type === 'Food' ? isGenericMacros : false
    };

    onSubmit(payload);
  }

  return (
    <form onSubmit={handleSubmit} className="flex flex-col gap-sm u-mt-md">
      <div>
        <label className="form-label">{t('form.nameLabel')}</label>
        <AutocompleteInput
          value={name}
          onChange={setName}
          onSelectSuggestion={(selectedName, predictedUnit) => {
            setName(selectedName);
            if (predictedUnit) {
              if (predictedUnit === 'un') {
                setUnit('unidade');
              } else {
                setUnit(predictedUnit);
              }
            }
          }}
          placeholder={t('form.namePlaceholder')}
          context="pantry"
          required
        />
      </div>

      <div className="grid grid-3 u-gap-sm">
        <div>
          <label className="form-label">{t('form.qtyLabel')}</label>
          <input type="number" placeholder={t('form.qtyPlaceholder')} value={quantity} onChange={(e) => setQuantity(e.target.value)} required />
        </div>
        <div>
          <label className="form-label">{t('form.unitLabel')}</label>
          <select value={unit} onChange={(e) => setUnit(e.target.value)}>
            <option value="g">g</option>
            <option value="ml">ml</option>
            <option value="unidade">{t('form.unitUnits')}</option>
            <option value="kg">kg</option>
            <option value="L">L</option>
          </select>
        </div>
        <div>
          <label className="form-label">{t('form.typeLabel')}</label>
          <select value={type} onChange={(e) => setType(e.target.value as any)}>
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
          <input type="date" value={expirationDate} onChange={(e) => setExpirationDate(e.target.value)} />
        </div>
        <div>
          <label className="form-label">{t('form.priceLabel')}</label>
          <input type="number" step="0.01" placeholder={t('form.pricePlaceholder')} value={price} onChange={(e) => setPrice(e.target.value)} />
        </div>
      </div>

      <div className="grid grid-2 u-gap-sm">
        <div>
          <label className="form-label">{t('form.barcodeLabel')}</label>
          <input type="text" placeholder={t('form.barcodePlaceholder')} value={barcode} onChange={(e) => setBarcode(e.target.value)} onBlur={handleBarcodeBlur} />
        </div>
        <div>
          <label className="form-label">{t('form.keywordsLabel')}</label>
          <input type="text" placeholder={t('form.keywordsPlaceholder')} value={matchPatternsInput} onChange={(e) => setMatchPatternsInput(e.target.value)} />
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
                value={portionSize}
                onChange={(e) => setPortionSize(e.target.value)}
                className="u-max-width-120px"
              />
            </div>
            <div className="grid grid-4 u-gap-xs">
              <div>
                <label className="form-label u-text-xs">{t('form.kcal')}</label>
                <input type="number" value={calories} onChange={(e) => setCalories(e.target.value)} />
              </div>
              <div>
                <label className="form-label u-text-xs">{t('form.carbs')}</label>
                <input type="number" value={carbs} onChange={(e) => setCarbs(e.target.value)} />
              </div>
              <div>
                <label className="form-label u-text-xs">{t('form.proteins')}</label>
                <input type="number" value={proteins} onChange={(e) => setProteins(e.target.value)} />
              </div>
              <div>
                <label className="form-label u-text-xs">{t('form.fats')}</label>
                <input type="number" value={fats} onChange={(e) => setFats(e.target.value)} />
              </div>
            </div>
            {portionSize !== '100' && portionSize !== '' && (
              <p className="u-text-accent u-mt-1 u-font-size-0-72rem">
                {t('form.normalizeNote', { portion: portionSize, unit: unit === 'unidade' ? 'un' : unit })}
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
