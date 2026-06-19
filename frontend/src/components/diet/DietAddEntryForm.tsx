import React, { useState, useEffect } from 'react';
import { dietApi, pantryApi } from '../../services/api';
import { Recipe, PantryItem, DietEntry } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { calcRecipeMacros } from '../../utils/macroCalculator';
import { Button } from '../ui';

interface DietAddEntryFormProps {
  recipes: Recipe[];
  pantryItems: PantryItem[];
  date: string;
  onEntryAdded: () => void;
  alert: (msg: string) => void;
  prefillValues?: any;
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

  // Pre-fill form when recipe/pantry item is selected
  useEffect(() => {
    if (inputType === 'receita' && selectedRecipeId) {
      const r = recipes.find(x => x.id === selectedRecipeId);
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
      const p = pantryItems.find(x => x.id === selectedPantryId);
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
  }, [inputType, selectedRecipeId, selectedPantryId, recipes, pantryItems]);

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
    } catch (err: any) {
      alert('Erro ao salvar refeição: ' + err.message);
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
        showSnackbar('Tabela nutricional escaneada! Revise os dados.', 'success');
      } else {
        showSnackbar('Não foi possível extrair dados da imagem.', 'warning');
      }
    } catch (err: any) {
      showSnackbar('Erro ao processar imagem: ' + err.message, 'error');
    }
    setOcrLoading(false);
    e.target.value = '';
  }

  return (
    <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
      <h3>＋ Registrar Alimento</h3>
      <div className="flex gap-sm" style={{ margin: 'var(--space-md) 0' }}>
        {(['manual', 'receita', 'dispensa'] as const).map(t => (
          <Button key={t} type="button" variant={inputType === t ? 'primary' : 'secondary'} style={{ flex: 1 }} onClick={() => setInputType(t)}>
            {t === 'manual' ? 'Manual' : t === 'receita' ? 'Receita' : 'Dispensa'}
          </Button>
        ))}
      </div>
      <form onSubmit={handleAddEntry} className="flex flex-col gap-sm">
        {inputType === 'receita' && (
          <div>
            <label className="form-label">Selecionar Receita</label>
            <select value={selectedRecipeId} onChange={(e) => setSelectedRecipeId(e.target.value)} required>
              <option value="">-- Escolha uma receita --</option>
              {recipes.map(r => <option key={r.id} value={r.id}>{r.title}</option>)}
            </select>
          </div>
        )}
        {inputType === 'dispensa' && (
          <div>
            <label className="form-label">Selecionar Item da Dispensa</label>
            <select value={selectedPantryId} onChange={(e) => setSelectedPantryId(e.target.value)} required>
              <option value="">-- Escolha um item --</option>
              {pantryItems.map(p => <option key={p.id} value={p.id}>{p.name} ({p.quantity} {p.unit})</option>)}
            </select>
          </div>
        )}
        <div>
          <label className="form-label">Nome do Alimento / Refeição</label>
          <input type="text" placeholder="Ex: Panqueca" value={name} onChange={(e) => setName(e.target.value)} required disabled={inputType !== 'manual'} />
        </div>
        <div className="grid grid-3" style={{ gap: 'var(--space-sm)' }}>
          <div><label className="form-label">Qtd</label><input type="number" placeholder="100" value={quantity} onChange={(e) => setQuantity(e.target.value)} required /></div>
          <div><label className="form-label">Unidade</label><input type="text" value={unit} onChange={(e) => setUnit(e.target.value)} required disabled={inputType !== 'manual'} /></div>
          <div><label className="form-label">Horário</label><input type="time" value={hour} onChange={(e) => setHour(e.target.value)} required /></div>
        </div>
        <div className="grid grid-4" style={{ gap: 'var(--space-xs)' }}>
          <div><label className="form-label" style={{ fontSize: '0.75rem' }}>kcal</label><input type="number" value={calories} onChange={(e) => setCalories(e.target.value)} required disabled={inputType !== 'manual'} /></div>
          <div><label className="form-label" style={{ fontSize: '0.75rem' }}>Carb (g)</label><input type="number" value={carbs} onChange={(e) => setCarbs(e.target.value)} required disabled={inputType !== 'manual'} /></div>
          <div><label className="form-label" style={{ fontSize: '0.75rem' }}>Prot (g)</label><input type="number" value={proteins} onChange={(e) => setProteins(e.target.value)} required disabled={inputType !== 'manual'} /></div>
          <div><label className="form-label" style={{ fontSize: '0.75rem' }}>Fat (g)</label><input type="number" value={fats} onChange={(e) => setFats(e.target.value)} required disabled={inputType !== 'manual'} /></div>
        </div>
        {inputType === 'dispensa' && (
          <label style={{ display: 'flex', alignItems: 'center', gap: 8, cursor: 'pointer', fontSize: '0.9rem', marginTop: 5 }}>
            <input type="checkbox" checked={deductFromPantry} onChange={(e) => setDeductFromPantry(e.target.checked)} />
            Dar baixa automaticamente na quantidade da dispensa
          </label>
        )}
        {inputType === 'manual' && (
          <div style={{ marginTop: 10, background: 'var(--bg-secondary)', padding: 'var(--space-sm)', borderRadius: 'var(--border-radius-md)' }}>
            <label className="form-label" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
              <span>📸 Escanear Tabela Nutricional (OCR)</span>
              {ocrLoading && <span style={{ fontSize: '0.8rem' }}>Processando...</span>}
            </label>
            <input type="file" accept="image/*" onChange={handleOcrUpload} disabled={ocrLoading} />
          </div>
        )}
        <Button type="submit" variant="primary" style={{ marginTop: 'var(--space-xs)' }}>Registrar na Dieta</Button>
      </form>
    </div>
  );
}
