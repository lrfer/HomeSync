import { useState, useEffect } from 'react';
import { AutocompleteInput } from '../AutocompleteInput';
import { conversions } from '../../services/conversions';
import { PantryItem } from '../../types';
import { matchPantryItem } from '../../utils/pantryMatcher';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';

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
  const { t } = useTranslation(['recipes']);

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
      alert(t('ingredient.validationError'));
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
      <h3 style={{ marginBottom: 'var(--space-md)' }}>{t('ingredient.title')}</h3>

      {ingredients.length > 0 && (
        <>
          <ul style={{ listStyle: 'none', padding: 0, marginBottom: 'var(--space-md)' }}>
            {ingredients.map((ing, idx) => (
              <li key={idx} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                <div>
                  <strong>{ing.quantity} {ing.unit}</strong> {ing.name}
                  {ing.estimatedCost! > 0 && <span style={{ color: 'var(--accent-success)', marginLeft: 8 }}>{t('ingredient.costVal', { cost: formatCurrency(ing.estimatedCost!) })}</span>}
                  {ing.substitutes && ing.substitutes.length > 0 && <span style={{ color: 'var(--text-secondary)', fontSize: '0.8rem', marginLeft: 8 }}>{t('ingredient.subVal', { subs: ing.substitutes.join(', ') })}</span>}
                </div>
                <Button type="button" variant="danger" size="sm" onClick={() => handleRemoveIngredient(idx)}>✕</Button>
              </li>
            ))}
          </ul>
          <div className="flex justify-between items-center" style={{ margin: 'var(--space-md) 0', padding: '10px 0', borderTop: '1px dashed var(--border-color)', fontWeight: 'bold' }}>
            <span>{t('ingredient.estimatedCost')}</span>
            <span style={{ color: 'var(--accent-success)', fontSize: '1.1rem' }}>{formatCurrency(getEstimatedRecipeCost())}</span>
          </div>
        </>
      )}

      <div className="flex flex-col gap-sm" style={{ background: 'var(--bg-secondary)', padding: 'var(--space-sm)', borderRadius: 'var(--border-radius-md)' }}>
        <div className="grid grid-3" style={{ gap: 'var(--space-sm)' }}>
          <div>
            <label className="form-label">{t('ingredient.nameLabel')}</label>
            <AutocompleteInput
              value={ingName}
              onChange={setIngName}
              onSelectSuggestion={(selectedName, predictedUnit) => {
                setIngName(selectedName);
                if (predictedUnit) {
                  setIngUnit(predictedUnit);
                }
              }}
              placeholder={t('ingredient.namePlaceholder')}
              context="recipe"
            />
          </div>
          <div>
            <label className="form-label">{t('ingredient.qtyLabel')}</label>
            <input
              type="number"
              placeholder="100"
              value={ingQty}
              onChange={(e) => setIngQty(e.target.value)}
            />
          </div>
          <div>
            <label className="form-label">{t('ingredient.unitLabel')}</label>
            <select value={ingUnit} onChange={(e) => setIngUnit(e.target.value)}>
              <option value="g">{t('ingredient.unitG')}</option>
              <option value="ml">{t('ingredient.unitMl')}</option>
              <option value="unidade">{t('ingredient.unitUnid')}</option>
              <option value="colher de sopa">{t('ingredient.unitSpoon')}</option>
              <option value="xícara">{t('ingredient.unitCup')}</option>
            </select>
          </div>
        </div>

        <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
          <div>
            <label className="form-label">{t('ingredient.costLabel')}</label>
            <input
              type="number"
              step="0.01"
              placeholder="0.00"
              value={ingCost}
              onChange={(e) => setIngCost(e.target.value)}
            />
          </div>
          <div>
            <label className="form-label">{t('ingredient.subsLabel')}</label>
            <input
              type="text"
              placeholder={t('ingredient.subsPlaceholder')}
              value={ingSubs}
              onChange={(e) => setIngSubs(e.target.value)}
            />
          </div>
        </div>

        {/* Macros Form */}
        <div>
          <Button type="button" variant="secondary" size="sm" onClick={() => setShowMacroForm(!showMacroForm)}>
            {showMacroForm ? t('ingredient.hideMacros') : t('ingredient.editMacros')}
          </Button>

          {(showMacroForm || ingMacros.calories > 0) && (
            <div className="grid grid-4" style={{ gap: 'var(--space-xs)', marginTop: 'var(--space-sm)' }}>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>{t('ingredient.kcal')}</label>
                <input
                  type="number"
                  value={ingMacros.calories}
                  onChange={(e) => setIngMacros({ ...ingMacros, calories: parseFloat(e.target.value) || 0 })}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>{t('ingredient.carbs')}</label>
                <input
                  type="number"
                  value={ingMacros.carbs}
                  onChange={(e) => setIngMacros({ ...ingMacros, carbs: parseFloat(e.target.value) || 0 })}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>{t('ingredient.proteins')}</label>
                <input
                  type="number"
                  value={ingMacros.proteins}
                  onChange={(e) => setIngMacros({ ...ingMacros, proteins: parseFloat(e.target.value) || 0 })}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.75rem' }}>{t('ingredient.fats')}</label>
                <input
                  type="number"
                  value={ingMacros.fats}
                  onChange={(e) => setIngMacros({ ...ingMacros, fats: parseFloat(e.target.value) || 0 })}
                />
              </div>
            </div>
          )}
        </div>

        <Button type="button" variant="primary" style={{ marginTop: 'var(--space-xs)' }} onClick={handleAddIngredient}>
          {t('ingredient.addBtn')}
        </Button>
      </div>
    </div>
  );
}
