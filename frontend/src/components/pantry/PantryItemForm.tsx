import React, { useState, useEffect } from 'react';
import { AutocompleteInput } from '../AutocompleteInput';
import { pantryApi } from '../../services/api';
import { PantryItem } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';

interface PantryItemFormProps {
  onSubmit: (item: PantryItem) => Promise<void>;
  initialValues?: Partial<PantryItem> | null;
}

export function PantryItemForm({ onSubmit, initialValues }: PantryItemFormProps) {
  const { showSnackbar } = useSnackbar();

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
          showSnackbar(`Macronutrientes importados via ${result.source}!`, 'success');
        } else {
          showSnackbar('Usando macros estimados genéricos. Fotografar rótulo se desejar precisão.', 'info');
        }
      }
    } catch (err: any) {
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
    <form onSubmit={handleSubmit} className="flex flex-col gap-sm" style={{ marginTop: 'var(--space-md)' }}>
      <div>
        <label className="form-label">Nome do Produto</label>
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
          placeholder="Ex: Leite Integral"
          context="pantry"
          required
        />
      </div>

      <div className="grid grid-3" style={{ gap: 'var(--space-sm)' }}>
        <div>
          <label className="form-label">Quantidade</label>
          <input type="number" placeholder="Ex: 500" value={quantity} onChange={(e) => setQuantity(e.target.value)} required />
        </div>
        <div>
          <label className="form-label">Unidade</label>
          <select value={unit} onChange={(e) => setUnit(e.target.value)}>
            <option value="g">g</option>
            <option value="ml">ml</option>
            <option value="unidade">unidade(s)</option>
            <option value="kg">kg</option>
            <option value="L">L</option>
          </select>
        </div>
        <div>
          <label className="form-label">Tipo de Item</label>
          <select value={type} onChange={(e) => setType(e.target.value as any)}>
            <option value="Food">Alimento</option>
            <option value="Hygiene">Higiene</option>
            <option value="Cleaning">Limpeza</option>
            <option value="Others">Outros</option>
          </select>
        </div>
      </div>

      <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
        <div>
          <label className="form-label">Validade</label>
          <input type="date" value={expirationDate} onChange={(e) => setExpirationDate(e.target.value)} />
        </div>
        <div>
          <label className="form-label">Preço Pago (R$)</label>
          <input type="number" step="0.01" placeholder="Ex: 5.50" value={price} onChange={(e) => setPrice(e.target.value)} />
        </div>
      </div>

      <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
        <div>
          <label className="form-label">Código de Barras</label>
          <input type="text" placeholder="Ex: 7891234567890" value={barcode} onChange={(e) => setBarcode(e.target.value)} onBlur={handleBarcodeBlur} />
        </div>
        <div>
          <label className="form-label">Palavras-chave Mapeamento (Nota)</label>
          <input type="text" placeholder="Ex: acai tropical, mix balde" value={matchPatternsInput} onChange={(e) => setMatchPatternsInput(e.target.value)} />
        </div>
      </div>

      <div>
        <button type="button" className="btn btn-secondary" style={{ fontSize: '0.8rem', padding: '4px 8px' }} onClick={() => setShowMacros(!showMacros)}>
          {showMacros ? 'Ocultar Macros' : 'Informar Macros (Opcional)'}
        </button>

        {showMacros && (
          <div style={{ marginTop: 'var(--space-sm)' }}>
            <div style={{ marginBottom: 'var(--space-xs)' }}>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>
                Porção de Referência (g/ml)
                <span style={{ color: 'var(--text-secondary)', fontWeight: 'normal', marginLeft: 4 }}>
                  — padrão 100 (os valores abaixo referem-se a esta porção)
                </span>
              </label>
              <input
                type="number"
                min="1"
                placeholder="100"
                value={portionSize}
                onChange={(e) => setPortionSize(e.target.value)}
                style={{ maxWidth: '120px' }}
              />
            </div>
            <div className="grid grid-4" style={{ gap: 'var(--space-xs)' }}>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>kcal</label>
                <input type="number" value={calories} onChange={(e) => setCalories(e.target.value)} />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>Carb (g)</label>
                <input type="number" value={carbs} onChange={(e) => setCarbs(e.target.value)} />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>Prot (g)</label>
                <input type="number" value={proteins} onChange={(e) => setProteins(e.target.value)} />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>Fat (g)</label>
                <input type="number" value={fats} onChange={(e) => setFats(e.target.value)} />
              </div>
            </div>
            {portionSize !== '100' && portionSize !== '' && (
              <p style={{ fontSize: '0.72rem', color: 'var(--accent-primary)', marginTop: 4 }}>
                ℹ️ Macros serão normalizados para base 100g/ml antes de salvar. ({portionSize}g → 100g)
              </p>
            )}
          </div>
        )}
      </div>

      <button type="submit" className="btn btn-primary" style={{ marginTop: 'var(--space-xs)' }}>
        Adicionar à Dispensa
      </button>
    </form>
  );
}
