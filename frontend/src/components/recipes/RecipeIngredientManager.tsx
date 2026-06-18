import { useState, useEffect } from 'react';
import { AutocompleteInput } from '../AutocompleteInput';
import { conversions } from '../../services/conversions';
import { PantryItem } from '../../types';
import { matchPantryItem } from '../../utils/pantryMatcher';

interface RecipeIngredient {
  name: string;
  quantity: number;
  unit: string;
  estimatedCost?: number;
  substitutes?: string[];
  macros?: { calories: number; carbs: number; proteins: number; fats: number };
  macrosPer100?: { calories?: number; carbs?: number; proteins?: number; fats?: number };
}

interface RecipeIngredientManagerProps {
  ingredients: RecipeIngredient[];
  setIngredients: (ings: RecipeIngredient[]) => void;
  pantryItems: PantryItem[];
  alert: (msg: string) => void;
}

export function RecipeIngredientManager({
  ingredients,
  setIngredients,
  pantryItems,
  alert,
}: RecipeIngredientManagerProps) {
  const [ingName, setIngName] = useState('');
  const [ingQty, setIngQty] = useState('');
  const [ingUnit, setIngUnit] = useState('g');
  const [ingCost, setIngCost] = useState('');
  const [ingSubs, setIngSubs] = useState('');
  const [ingMacros, setIngMacros] = useState({ calories: 0, carbs: 0, proteins: 0, fats: 0 });
  const [showMacroForm, setShowMacroForm] = useState(false);

  // Preenche macros base do ingrediente de acordo com conversões pré-definidas se disponível
  useEffect(() => {
    const cleanName = ingName.toLowerCase().trim();
    if (conversions[cleanName]) {
      const info = conversions[cleanName];
      setIngUnit(info.baseUnit);
      if ((info as any).macrosPer100g) {
        setIngMacros((info as any).macrosPer100g);
      }
    }
  }, [ingName]);

  function handleAddIngredient() {
    if (!ingName || !ingQty) {
      alert('Preencha pelo menos Nome e Quantidade do ingrediente.');
      return;
    }

    const newIng = {
      name: ingName.trim(),
      quantity: parseFloat(ingQty),
      unit: ingUnit,
      estimatedCost: ingCost ? parseFloat(ingCost) : 0,
      substitutes: ingSubs ? ingSubs.split(',').map(s => s.trim()).filter(Boolean) : [],
      macros: showMacroForm ? {
        calories: parseFloat(ingMacros.calories as any) || 0,
        carbs: parseFloat(ingMacros.carbs as any) || 0,
        proteins: parseFloat(ingMacros.proteins as any) || 0,
        fats: parseFloat(ingMacros.fats as any) || 0
      } : { ...ingMacros }
    };

    setIngredients([...ingredients, newIng]);
    setIngName('');
    setIngQty('');
    setIngCost('');
    setIngSubs('');
    setIngMacros({ calories: 0, carbs: 0, proteins: 0, fats: 0 });
    setShowMacroForm(false);
  }

  function handleRemoveIngredient(index: number) {
    setIngredients(ingredients.filter((_, i) => i !== index));
  }

  function getEstimatedRecipeCost() {
    let total = 0;
    ingredients.forEach(ing => {
      if (ing.estimatedCost! > 0) {
        total += ing.estimatedCost!;
      } else {
        const matchPantry = matchPantryItem(ing.name || '', pantryItems);
        const priceVal = matchPantry && matchPantry.price;
        const qtyVal = matchPantry && matchPantry.quantity;
        if (matchPantry && priceVal && qtyVal && qtyVal > 0) {
          const unitPrice = priceVal / qtyVal;
          total += ing.quantity * unitPrice;
        }
      }
    });
    return total;
  }

  return (
    <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
      <h3 style={{ marginBottom: 'var(--space-md)' }}>Ingredientes</h3>

      {ingredients.length > 0 && (
        <>
          <ul style={{ listStyle: 'none', padding: 0, marginBottom: 'var(--space-md)' }}>
            {ingredients.map((ing, idx) => (
              <li key={idx} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                <div>
                  <strong>{ing.quantity} {ing.unit}</strong> {ing.name}
                  {ing.estimatedCost! > 0 && <span style={{ color: 'var(--accent-success)', marginLeft: 8 }}>(R$ {ing.estimatedCost!.toFixed(2).replace('.', ',')})</span>}
                  {ing.substitutes && ing.substitutes.length > 0 && <span style={{ color: 'var(--text-secondary)', fontSize: '0.8rem', marginLeft: 8 }}>(Sub: {ing.substitutes.join(', ')})</span>}
                </div>
                <button type="button" className="btn btn-danger" style={{ padding: '4px 8px' }} onClick={() => handleRemoveIngredient(idx)}>✕</button>
              </li>
            ))}
          </ul>
          <div className="flex justify-between items-center" style={{ margin: 'var(--space-md) 0', padding: '10px 0', borderTop: '1px dashed var(--border-color)', fontWeight: 'bold' }}>
            <span>Custo Estimado da Receita:</span>
            <span style={{ color: 'var(--accent-success)', fontSize: '1.1rem' }}>R$ {getEstimatedRecipeCost().toFixed(2).replace('.', ',')}</span>
          </div>
        </>
      )}

      <div className="flex flex-col gap-sm" style={{ background: 'var(--bg-secondary)', padding: 'var(--space-sm)', borderRadius: 'var(--border-radius-md)' }}>
        <div className="grid grid-3" style={{ gap: 'var(--space-sm)' }}>
          <div>
            <label className="form-label">Nome do Ingrediente</label>
            <AutocompleteInput
              value={ingName}
              onChange={setIngName}
              onSelectSuggestion={(selectedName, predictedUnit) => {
                setIngName(selectedName);
                if (predictedUnit) {
                  setIngUnit(predictedUnit);
                }
              }}
              placeholder="Ex: Leite"
              context="recipe"
            />
          </div>
          <div>
            <label className="form-label">Qtd</label>
            <input
              type="number"
              placeholder="100"
              value={ingQty}
              onChange={(e) => setIngQty(e.target.value)}
            />
          </div>
          <div>
            <label className="form-label">Unidade</label>
            <select value={ingUnit} onChange={(e) => setIngUnit(e.target.value)}>
              <option value="g">g</option>
              <option value="ml">ml</option>
              <option value="unidade">unidade(s)</option>
              <option value="colher de sopa">colher(es) de sopa</option>
              <option value="xícara">xícara(s)</option>
            </select>
          </div>
        </div>

        <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
          <div>
            <label className="form-label">Custo Estimado (R$)</label>
            <input
              type="number"
              step="0.01"
              placeholder="0.00"
              value={ingCost}
              onChange={(e) => setIngCost(e.target.value)}
            />
          </div>
          <div>
            <label className="form-label">Substitutos (vírgula)</label>
            <input
              type="text"
              placeholder="Ex: Bebida de soja, Aveia"
              value={ingSubs}
              onChange={(e) => setIngSubs(e.target.value)}
            />
          </div>
        </div>

        {/* Macros Form */}
        <div>
          <button
            type="button"
            className="btn btn-secondary"
            style={{ fontSize: '0.8rem', padding: '4px 8px' }}
            onClick={() => setShowMacroForm(!showMacroForm)}
          >
            {showMacroForm ? 'Ocultar Macros' : 'Editar Macros (por 100g / 100ml / unid)'}
          </button>

          {(showMacroForm || ingMacros.calories > 0) && (
            <div className="grid grid-4" style={{ gap: 'var(--space-xs)', marginTop: 'var(--space-sm)' }}>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>kcal</label>
                <input
                  type="number"
                  value={ingMacros.calories}
                  onChange={(e) => setIngMacros({ ...ingMacros, calories: parseFloat(e.target.value) || 0 })}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>Carbos (g)</label>
                <input
                  type="number"
                  value={ingMacros.carbs}
                  onChange={(e) => setIngMacros({ ...ingMacros, carbs: parseFloat(e.target.value) || 0 })}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>Proteínas (g)</label>
                <input
                  type="number"
                  value={ingMacros.proteins}
                  onChange={(e) => setIngMacros({ ...ingMacros, proteins: parseFloat(e.target.value) || 0 })}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>Gorduras (g)</label>
                <input
                  type="number"
                  value={ingMacros.fats}
                  onChange={(e) => setIngMacros({ ...ingMacros, fats: parseFloat(e.target.value) || 0 })}
                />
              </div>
            </div>
          )}
        </div>

        <button
          type="button"
          className="btn btn-primary"
          style={{ marginTop: 'var(--space-xs)' }}
          onClick={handleAddIngredient}
        >
          ＋ Adicionar Ingrediente
        </button>
      </div>
    </div>
  );
}
