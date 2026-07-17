import { useMemo, useState, useCallback } from 'react';
import { mealPlanApi } from '../../services/api';
import { MealPlan, MealPlanEntry, PlannerShoppingItem, Recipe } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { calcRecipeMacros } from '../../utils/macroCalculator';
import { mealTypeOptions, mealTypeLabel } from '../../utils/mealTypes';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../../i18n/format';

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
  const [plannerPortions, setPlannerPortions] = useState(2);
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
      servings: plannerPortions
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
      <h1 className="section-title">
        <span className="text-gradient">{t('planner.title')}</span>
      </h1>

      <div className="flex justify-between items-center gap-sm u-mb-lg u-flex-wrap">
        <div className="flex items-center gap-sm u-flex-1-1-auto u-min-width-200px">
          <label className="u-font-semibold">{t('planner.weekStart')}</label>
          <input type="date" value={weekStart} onChange={(e) => setWeekStart(e.target.value)} className="u-flex-1 u-width-auto u-padding-space-sm-space-md" />
        </div>
        <div className="flex gap-sm u-flex-wrap u-flex-1-1-auto u-justify-content-flex-end">
          <Button
            variant="primary"
            onClick={onGenerateAiPlan}
            disabled={aiGenerating}
            className="u-flex-1-1-auto bg-gradient-violet u-border-none"
          >
            {aiGenerating ? t('planner.aiGeneratingBtn') : t('planner.aiPlanBtn')}
          </Button>
          <Button variant="secondary" onClick={() => setShowAddPlanForm(!showAddPlanForm)} className="u-flex-1-1-auto">
            {showAddPlanForm ? t('planner.closeBtn') : t('planner.addMealBtn')}
          </Button>
          {weeklyPlan?.id && (
            <Button variant="danger" onClick={onClearPlan} className="u-flex-1-1-auto">{t('planner.clearWeekBtn')}</Button>
          )}
          <Button variant="primary" onClick={handleGenerateShoppingList} disabled={loadingList} className="u-flex-1-1-auto">
            {t('planner.generateListBtn')}<span className="hide-mobile">{t('planner.generateListMobileBtn')}</span>
          </Button>
        </div>
      </div>

      <div className={`${showAddPlanForm ? "grid grid-3" : "grid"} u-gap-lg u-items-start`}>
        {/* Add meal form */}
        {showAddPlanForm && (
          <div className="glass-card u-p-md">
            <h3>{t('planner.addMealTitle')}</h3>
            <form onSubmit={handleAddMeal} className="flex flex-col gap-sm u-mt-md">
              <div>
                <label className="form-label">{t('planner.dayOfWeekLabel')}</label>
                <select value={plannerDayIdx} onChange={(e) => setPlannerDayIdx(parseInt(e.target.value) || 0)}>
                  {DAYS_OF_WEEK.map((d, idx) => <option key={idx} value={idx}>{d}</option>)}
                </select>
              </div>
              <div>
                <label className="form-label">{t('planner.mealLabel')}</label>
                <select value={plannerMealType} onChange={(e) => setPlannerMealType(e.target.value)}>
                  {MEAL_TYPES.map(mt => <option key={mt.value} value={mt.value}>{mt.label}</option>)}
                </select>
              </div>
              <div>
                <label className="form-label">{t('planner.selectRecipeLabel')}</label>
                <select value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)}>
                  <option value="">{t('planner.selectRecipeOption')}</option>
                  {recipes.map(r => <option key={r.id} value={r.title}>{r.title}</option>)}
                </select>
                <div className="u-margin-top-6px">
                  <span className="u-text-xs u-text-secondary">{t('planner.orManualLabel')}</span>
                  <input type="text" placeholder={t('planner.manualPlaceholder')} value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)} className="u-margin-top-4px" />
                </div>
              </div>
              <div>
                <label className="form-label">{t('planner.portionsLabel')}</label>
                <input type="number" value={plannerPortions} onChange={(e) => setPlannerPortions(parseInt(e.target.value) || 2)} required />
              </div>
              <Button type="submit" variant="primary" className="u-mt-xs">{t('planner.submitMealBtn')}</Button>
            </form>
          </div>
        )}

        {/* Weekly grid */}
        <div className="glass-card u-p-md" style={{ gridColumn: showAddPlanForm ? 'span 2' : 'span 3' }}>
          <h3>{t('planner.boardTitle')}</h3>
          {plannerLoading ? (
            <div className="skeleton u-w-full u-mt-md u-height-200" />
          ) : (
            <div className="u-gap-md u-mt-md u-display-grid grid-cards-auto">
              {DAYS_OF_WEEK.map((dayName, idx) => {
                const dayEntries = entriesByDay[idx];
                const dayMacros = dayMacrosByDay[idx];
                return (
                  <div key={idx} className="glass-card u-p-md u-flex u-justify-between u-flex-direction-column u-min-height-200px u-border-1px-solid-rgba-255-255-255-0-05">
                    <div>
                      <div className="flex justify-between items-center u-margin-bottom-8px">
                        <h4 className="u-m-0 u-text-accent u-font-bold">{dayName}</h4>
                        {dayMacros.calories > 0 && (
                          <span className="u-text-xs u-text-accent u-font-bold u-padding-2px-8px u-border-radius-10px u-background-rgba-99-102-241-0-15">
                            {dayMacros.calories} kcal
                          </span>
                        )}
                      </div>
                      {dayMacros.calories > 0 && (
                        <div className="u-height-4px u-background-rgba-255-255-255-0-05 u-border-radius-2px u-overflow-hidden u-margin-bottom-12px">
                          <div style={{ height: '100%', background: 'var(--accent-primary)', width: `${Math.min(100, (dayMacros.calories / calorieGoal) * 100)}%` }} />
                        </div>
                      )}
                      <div className="u-flex u-flex-direction-column u-gap-6px u-margin-bottom-12px">
                        {dayEntries.length > 0 ? (
                          dayEntries.map((entry) => (
                            // R21-F7: chave estável por slot (dia+refeição) — refeições são removidas
                            // por mealType, então key por índice grudava estado/animação na linha errada.
                            <div key={`${entry.dayOfWeek}-${entry.mealType}`} className="flex justify-between items-center u-background-bg-secondary u-padding-6px-8px u-border-radius-border-radius-sm u-font-size-0-82rem">
                              <div className="u-flex-1">
                                <strong className="u-color-accent-secondary">{mealTypeLabel(entry.mealType, t)}:</strong> {entry.recipeTitle}
                                <span className="u-text-secondary u-margin-left-4">{`(${entry.servings}p)`}</span>
                              </div>
                              <Button variant="danger" size="sm" className="u-min-width-0 u-margin-left-6" onClick={() => onDeleteMeal(idx, entry.mealType)}>✕</Button>
                            </div>
                          ))
                        ) : (
                          <span className="u-text-sm u-text-secondary u-font-style-italic">{t('planner.noMeal')}</span>
                        )}
                      </div>
                    </div>
                    {dayMacros.calories > 0 && (
                      <div className="u-text-xs u-text-secondary u-flex border-top-light u-padding-top-8px u-justify-content-space-around">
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
        <div className="glass-card u-mt-lg u-p-lg">
          <h3 className="u-mb-md">{t('planner.shoppingListTitle')}</h3>
          {shoppingListInfo && (
            <div className="u-p-md u-text-success u-mb-md u-border-radius-border-radius-md u-background-rgba-34-197-94-0-1 u-border-1px-solid-rgba-34-197-94-0-2">
              ✅ {shoppingListInfo}
            </div>
          )}
          {plannerShoppingList.length > 0 && (
            <>
              <p className="u-text-sm u-text-secondary u-mb-md">
                {t('planner.shoppingListDesc')}
              </p>
              <div className="grid grid-2 u-gap-md">
                {plannerShoppingList.map((item) => (
                  <div key={item.name} className="flex justify-between items-center u-padding-8px-0 u-border-bottom-1px-solid-border-color">
                    <div>
                      <span className="u-font-semibold">{item.name}</span>
                      <div className="u-text-sm u-text-secondary">
                        {t('planner.shoppingListItemDesc', { needed: item.needed, required: item.required, inStock: item.inStock, unit: item.unit })}
                      </div>
                    </div>
                    {item.estimatedCost > 0 && (
                      <span className="u-text-success u-font-bold">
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
