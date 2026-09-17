import { useMemo, useState, useCallback } from 'react';
import { mealPlanApi } from '../../services/api';
import { MealPlan, MealPlanEntry, PlannerShoppingItem, Recipe } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { calcRecipeMacros } from '../../utils/macroCalculator';
import { mealTypeOptions, mealTypeLabel } from '../../utils/mealTypes';
import { ActionRow, Button, FormField, NumberInput, PageHeader } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';
import { parseDecimal } from '../../utils/number';

interface WeeklyMealPlanProps {
  weeklyPlan: MealPlan | null;
  plannerLoading: boolean;
  weekStart: string;
  setWeekStart: (d: string) => void;
  recipes: Recipe[];
  calorieGoal: number;
  profileId: string | null;
  aiGenerating: boolean;
  onGenerateAiPlan: () => void;
  onDeleteMeal: (dayIdx: number, mealType: string) => void;
  onClearPlan: () => void;
  onPlanChanged: () => void;
}

export function WeeklyMealPlan({
  weeklyPlan, plannerLoading, weekStart, setWeekStart,
  recipes, calorieGoal, profileId, aiGenerating,
  onGenerateAiPlan, onDeleteMeal, onClearPlan, onPlanChanged
}: WeeklyMealPlanProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['diet', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [plannerRecipeName, setPlannerRecipeName] = useState('');
  const [plannerPortions, setPlannerPortions] = useState('2');
  const [plannerDayIdx, setPlannerDayIdx] = useState(0);
  const [plannerMealType, setPlannerMealType] = useState('Almoço');
  const [showAddPlanForm, setShowAddPlanForm] = useState(false);

  const [plannerShoppingList, setPlannerShoppingList] = useState<PlannerShoppingItem[]>([]);
  const [loadingList, setLoadingList] = useState(false);
  const [shoppingListInfo, setShoppingListInfo] = useState<string | null>(null);

  // Índice título→receita (lower/trim) para lookup O(1) em vez de recipes.find por entrada.
  const recipeByTitle = useMemo(() => {
    const map = new Map<string, Recipe>();
    for (const rec of recipes) {
      map.set(rec.title.toLowerCase().trim(), rec);
    }
    return map;
  }, [recipes]);

  const getDayMacros = useCallback((dayEntries: MealPlanEntry[]) => {
    return dayEntries.reduce((acc, entry) => {
      const r = recipeByTitle.get(entry.recipeTitle.toLowerCase().trim());
      if (r) {
        const macros = calcRecipeMacros(r.ingredients || [], r.servings || 1, entry.servings);
        acc.calories += macros.calories;
        acc.carbs    += macros.carbs;
        acc.protein  += macros.protein;
        acc.fat      += macros.fat;
      }
      return acc;
    }, { calories: 0, carbs: 0, protein: 0, fat: 0 });
  }, [recipeByTitle]);

  const entriesByDay = useMemo(
    () => Array.from({ length: 7 }, (_, i) =>
      weeklyPlan?.entries?.filter((x) => x.dayOfWeek === i) || []
    ),
    [weeklyPlan]
  );

  // R21-F5: totais por dia memoizados — antes getDayMacros (reduce + calcRecipeMacros) rodava para
  // os 7 dias em TODA renderização (inclusive ao só abrir/fechar o formulário ou digitar).
  const dayMacrosByDay = useMemo(
    () => entriesByDay.map(getDayMacros),
    [entriesByDay, getDayMacros]
  );

  const DAYS_OF_WEEK = [
    t('common:days.sunday'),
    t('common:days.monday'),
    t('common:days.tuesday'),
    t('common:days.wednesday'),
    t('common:days.thursday'),
    t('common:days.friday'),
    t('common:days.saturday')
  ];

  const MEAL_TYPES = mealTypeOptions(t);

  async function handleAddMeal(e: React.FormEvent) {
    e.preventDefault();
    if (!plannerRecipeName) return;

    const currentEntries = weeklyPlan?.entries ? [...weeklyPlan.entries] : [];
    const newEntry: MealPlanEntry = {
      dayOfWeek: plannerDayIdx,
      mealType: plannerMealType,
      recipeTitle: plannerRecipeName,
      servings: Math.max(1, Math.round(parseDecimal(plannerPortions) ?? 2))
    };

    const filtered = currentEntries.filter((x) => !(x.dayOfWeek === newEntry.dayOfWeek && x.mealType === newEntry.mealType));
    filtered.push(newEntry);

    const payload: MealPlan = {
      id: weeklyPlan?.id || undefined,
      weekStartDate: weekStart,
      profileId: profileId || '',
      entries: filtered,
    };

    try {
      await mealPlanApi.upsert(payload);
      onPlanChanged();
      setPlannerRecipeName('');
      setShowAddPlanForm(false);
    } catch (err: unknown) {
      alert(t('planner.updateError') + (err instanceof Error ? err.message : String(err)));
    }
  }

  async function handleGenerateShoppingList() {
    setLoadingList(true);
    setShoppingListInfo(null);
    try {
      const data = await mealPlanApi.getShoppingList(weekStart);
      setPlannerShoppingList(data || []);
      if (!data || data.length === 0) {
        setShoppingListInfo(t('planner.shoppingListEmpty'));
      }
    } catch (err: unknown) {
      setPlannerShoppingList([]);
      alert(t('planner.shoppingListError') + (err instanceof Error ? err.message : String(err)));
    }
    setLoadingList(false);
  }

  return (
    <div className="animate-fade-in">
      <PageHeader title={t('planner.title')} />

      <div className="stack mb-lg">
        <FormField label={t('planner.weekStart')}>
          <input type="date" value={weekStart} onChange={(e) => setWeekStart(e.target.value)} style={{ maxWidth: 220 }} />
        </FormField>
        <ActionRow>
          <Button variant="primary" onClick={onGenerateAiPlan} disabled={aiGenerating}>
            {aiGenerating ? t('planner.aiGeneratingBtn') : t('planner.aiPlanBtn')}
          </Button>
          <Button variant="secondary" onClick={() => setShowAddPlanForm(!showAddPlanForm)}>
            {showAddPlanForm ? t('planner.closeBtn') : t('planner.addMealBtn')}
          </Button>
          {weeklyPlan?.id && (
            <Button variant="danger" onClick={onClearPlan}>{t('planner.clearWeekBtn')}</Button>
          )}
          <Button variant="secondary" onClick={handleGenerateShoppingList} disabled={loadingList}>
            {t('planner.generateListBtn')}<span className="hide-mobile">{t('planner.generateListMobileBtn')}</span>
          </Button>
        </ActionRow>
      </div>

      <div className={`${showAddPlanForm ? 'grid grid-3' : 'grid'} u-gap-lg u-items-start`}>
        {/* Add meal form */}
        {showAddPlanForm && (
          <div className="glass-card p-md">
            <h3>{t('planner.addMealTitle')}</h3>
            <form onSubmit={handleAddMeal} className="stack mt-md">
              <FormField label={t('planner.dayOfWeekLabel')}>
                <select value={plannerDayIdx} onChange={(e) => setPlannerDayIdx(parseInt(e.target.value) || 0)}>
                  {DAYS_OF_WEEK.map((d, idx) => <option key={idx} value={idx}>{d}</option>)}
                </select>
              </FormField>
              <FormField label={t('planner.mealLabel')}>
                <select value={plannerMealType} onChange={(e) => setPlannerMealType(e.target.value)}>
                  {MEAL_TYPES.map(mt => <option key={mt.value} value={mt.value}>{mt.label}</option>)}
                </select>
              </FormField>
              <FormField label={t('planner.selectRecipeLabel')}>
                <select value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)}>
                  <option value="">{t('planner.selectRecipeOption')}</option>
                  {recipes.map(r => <option key={r.id} value={r.title}>{r.title}</option>)}
                </select>
              </FormField>
              <FormField label={t('planner.orManualLabel')}>
                <input type="text" placeholder={t('planner.manualPlaceholder')} value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)} />
              </FormField>
              <FormField label={t('planner.portionsLabel')}>
                <NumberInput value={plannerPortions} onChange={(e) => setPlannerPortions(e.target.value)} required />
              </FormField>
              <Button type="submit" variant="primary" className="mt-xs">{t('planner.submitMealBtn')}</Button>
            </form>
          </div>
        )}

        {/* Weekly grid */}
        <div className="glass-card p-md" style={{ gridColumn: showAddPlanForm ? 'span 2' : 'span 3' }}>
          <h3>{t('planner.boardTitle')}</h3>
          {plannerLoading ? (
            <div className="skeleton w-full mt-md u-height-200" />
          ) : (
            <div className="mt-md grid-cards-auto" style={{ display: 'grid', gap: 'var(--space-md)' }}>
              {DAYS_OF_WEEK.map((dayName, idx) => {
                const dayEntries = entriesByDay[idx];
                const dayMacros = dayMacrosByDay[idx];
                return (
                  <div key={idx} className="glass-card p-md stack" style={{ justifyContent: 'space-between', minHeight: 200 }}>
                    <div>
                      <div className="row row--between mb-sm">
                        <h4 className="m-0 text-accent font-bold">{dayName}</h4>
                        {dayMacros.calories > 0 && (
                          <span className="tag">{dayMacros.calories} kcal</span>
                        )}
                      </div>
                      {dayMacros.calories > 0 && (
                        <div className="progress progress--thin mb-sm">
                          <div className="progress-bar" style={{ width: `${Math.min(100, (dayMacros.calories / calorieGoal) * 100)}%` }} />
                        </div>
                      )}
                      <div className="stack stack--xs mb-sm">
                        {dayEntries.length > 0 ? (
                          dayEntries.map((entry) => (
                            // R21-F7: chave estável por slot (dia+refeição) — refeições são removidas
                            // por mealType, então key por índice grudava estado/animação na linha errada.
                            <div key={`${entry.dayOfWeek}-${entry.mealType}`} className="row row--between text-sm p-sm" style={{ background: 'var(--bg-secondary)', borderRadius: 'var(--border-radius-sm)' }}>
                              <div className="grow text-wrap">
                                <strong className="u-color-accent-secondary">{mealTypeLabel(entry.mealType, t)}:</strong> {entry.recipeTitle}
                                <span className="text-secondary" style={{ marginLeft: 4 }}>{`(${entry.servings}p)`}</span>
                              </div>
                              <Button variant="danger" size="sm" className="btn-icon" onClick={() => onDeleteMeal(idx, entry.mealType)} aria-label="✕">✕</Button>
                            </div>
                          ))
                        ) : (
                          <span className="text-sm text-secondary italic">{t('planner.noMeal')}</span>
                        )}
                      </div>
                    </div>
                    {dayMacros.calories > 0 && (
                      <div className="text-xs text-secondary row" style={{ justifyContent: 'space-around', paddingTop: 8, borderTop: 'var(--border-subtle)' }}>
                        <span>🍞 {dayMacros.carbs}g</span>
                        <span>🥩 {dayMacros.protein}g</span>
                        <span>🥑 {dayMacros.fat}g</span>
                      </div>
                    )}
                  </div>
                );
              })}
            </div>
          )}
        </div>
      </div>

      {/* Smart Shopping List */}
      {(plannerShoppingList.length > 0 || shoppingListInfo) && (
        <div className="glass-card mt-lg p-lg">
          <h3 className="mb-md">{t('planner.shoppingListTitle')}</h3>
          {shoppingListInfo && (
            <div className="notice notice--success mb-md">✅ {shoppingListInfo}</div>
          )}
          {plannerShoppingList.length > 0 && (
            <>
              <p className="text-sm text-secondary mb-md">{t('planner.shoppingListDesc')}</p>
              <div className="grid grid-2 u-gap-md">
                {plannerShoppingList.map((item) => (
                  <div key={item.name} className="list-row">
                    <div className="list-row-main">
                      <span className="font-semibold">{item.name}</span>
                      <div className="list-row-meta">
                        {t('planner.shoppingListItemDesc', { needed: item.needed, required: item.required, inStock: item.inStock, unit: item.unit })}
                      </div>
                    </div>
                    {item.estimatedCost > 0 && (
                      <span className="text-success font-bold text-sm shrink-0">
                        {t('planner.estimatedCost', { cost: formatCurrency(item.estimatedCost) })}
                      </span>
                    )}
                  </div>
                ))}
              </div>
            </>
          )}
        </div>
      )}
    </div>
  );
}
