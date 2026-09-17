import { useState, useEffect } from 'react';
import { AutocompleteInput } from '../AutocompleteInput';
import { conversions } from '../../services/conversions';
import { PantryItem } from '../../types';
import { matchPantryItem } from '../../utils/pantryMatcher';
import { Button, FormField, NumberInput } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { parseDecimal, formatDecimalInput } from '../../utils/number';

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

type MacroFields = { calories: string; carbs: string; proteins: string; fats: string };
const EMPTY_MACROS: MacroFields = { calories: '', carbs: '', proteins: '', fats: '' };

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
  const [ingMacros, setIngMacros] = useState<MacroFields>(EMPTY_MACROS);
  const [showMacroForm, setShowMacroForm] = useState(false);
  const { t } = useTranslation(['recipes']);

  // Preenche macros base do ingrediente de acordo com conversões pré-definidas se disponível
  useEffect(() => {
    const cleanName = ingName.toLowerCase().trim();
    if (conversions[cleanName]) {
      const info = conversions[cleanName];
      setIngUnit(info.baseUnit);
      const m = (info as any).macrosPer100g;
      if (m) {
        setIngMacros({
          calories: formatDecimalInput(m.calories),
          carbs: formatDecimalInput(m.carbs),
          proteins: formatDecimalInput(m.proteins),
          fats: formatDecimalInput(m.fats),
        });
      }
    }
  }, [ingName]);

  const macrosAsNumbers = () => ({
    calories: parseDecimal(ingMacros.calories) ?? 0,
    carbs: parseDecimal(ingMacros.carbs) ?? 0,
    proteins: parseDecimal(ingMacros.proteins) ?? 0,
    fats: parseDecimal(ingMacros.fats) ?? 0,
  });

  function handleAddIngredient() {
    const qty = parseDecimal(ingQty);
    if (!ingName || qty === null) {
      alert(t('ingredient.validationError'));
      return;
    }

    const newIng: RecipeIngredient = {
      name: ingName.trim(),
      quantity: qty,
      unit: ingUnit,
      estimatedCost: parseDecimal(ingCost) ?? 0,
      substitutes: ingSubs ? ingSubs.split(',').map(s => s.trim()).filter(Boolean) : [],
      macros: macrosAsNumbers(),
    };

    setIngredients([...ingredients, newIng]);
    setIngName('');
    setIngQty('');
    setIngCost('');
    setIngSubs('');
    setIngMacros(EMPTY_MACROS);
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

  const hasMacros = (parseDecimal(ingMacros.calories) ?? 0) > 0;

  return (
    <div className="glass-card p-md">
      <h3 className="mb-md">{t('ingredient.title')}</h3>

      {ingredients.length > 0 && (
        <>
          <ul className="mb-md u-list-style-none u-padding-0">
            {ingredients.map((ing, idx) => (
              <li key={idx} className="list-row">
                <div className="list-row-main text-wrap">
                  <strong>{ing.quantity} {ing.unit}</strong> {ing.name}
                  {ing.estimatedCost! > 0 && <span className="text-success text-sm" style={{ marginLeft: 8 }}>{t('ingredient.costVal', { cost: formatCurrency(ing.estimatedCost!) })}</span>}
                  {ing.substitutes && ing.substitutes.length > 0 && <span className="text-secondary text-sm" style={{ marginLeft: 8 }}>{t('ingredient.subVal', { subs: ing.substitutes.join(', ') })}</span>}
                </div>
                <Button type="button" variant="danger" size="sm" className="btn-icon" onClick={() => handleRemoveIngredient(idx)} aria-label="✕">✕</Button>
              </li>
            ))}
          </ul>
          <div className="row row--between font-bold mb-md" style={{ padding: '10px 0', borderTop: '1px dashed var(--border-color)' }}>
            <span>{t('ingredient.estimatedCost')}</span>
            <span className="text-success text-lg">{formatCurrency(getEstimatedRecipeCost())}</span>
          </div>
        </>
      )}

      <div className="stack p-sm" style={{ background: 'var(--bg-secondary)', borderRadius: 'var(--border-radius-md)' }}>
        <FormField label={t('ingredient.nameLabel')}>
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
        </FormField>
        <div className="form-row form-row--2-always">
          <FormField label={t('ingredient.qtyLabel')}>
            <NumberInput
              placeholder="100"
              value={ingQty}
              onChange={(e) => setIngQty(e.target.value)}
            />
          </FormField>
          <FormField label={t('ingredient.unitLabel')}>
            <select value={ingUnit} onChange={(e) => setIngUnit(e.target.value)}>
              <option value="g">{t('ingredient.unitG')}</option>
              <option value="ml">{t('ingredient.unitMl')}</option>
              <option value="unidade">{t('ingredient.unitUnid')}</option>
              <option value="colher de sopa">{t('ingredient.unitSpoon')}</option>
              <option value="xícara">{t('ingredient.unitCup')}</option>
            </select>
          </FormField>
        </div>

        <div className="form-row form-row--2">
          <FormField label={t('ingredient.costLabel')}>
            <NumberInput
              placeholder="0,00"
              value={ingCost}
              onChange={(e) => setIngCost(e.target.value)}
            />
          </FormField>
          <FormField label={t('ingredient.subsLabel')}>
            <input
              type="text"
              placeholder={t('ingredient.subsPlaceholder')}
              value={ingSubs}
              onChange={(e) => setIngSubs(e.target.value)}
            />
          </FormField>
        </div>

        {/* Macros Form */}
        <div>
          <Button type="button" variant="secondary" size="sm" onClick={() => setShowMacroForm(!showMacroForm)}>
            {showMacroForm ? t('ingredient.hideMacros') : t('ingredient.editMacros')}
          </Button>

          {(showMacroForm || hasMacros) && (
            <div className="form-row form-row--4 mt-sm" style={{ gridTemplateColumns: 'repeat(2, minmax(0, 1fr))' }}>
              {(['calories', 'carbs', 'proteins', 'fats'] as const).map(key => (
                <FormField key={key} label={t(`ingredient.${key === 'calories' ? 'kcal' : key}`)}>
                  <NumberInput
                    value={ingMacros[key]}
                    onChange={(e) => setIngMacros({ ...ingMacros, [key]: e.target.value })}
                  />
                </FormField>
              ))}
            </div>
          )}
        </div>

        <Button type="button" variant="primary" className="mt-xs" onClick={handleAddIngredient}>
          {t('ingredient.addBtn')}
        </Button>
      </div>
    </div>
  );
}
