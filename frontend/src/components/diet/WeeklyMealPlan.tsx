import { useState } from 'react';
import { mealPlanApi } from '../../services/api';
import { MealPlan, MealPlanEntry, Recipe } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { calcRecipeMacros } from '../../utils/macroCalculator';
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

  const [plannerShoppingList, setPlannerShoppingList] = useState<any[]>([]);
  const [loadingList, setLoadingList] = useState(false);
  const [shoppingListInfo, setShoppingListInfo] = useState<string | null>(null);

  const getDayMacros = (dayEntries: MealPlanEntry[]) => {
    return dayEntries.reduce((acc, entry) => {
      const r = recipes.find(rec => rec.title.toLowerCase().trim() === entry.recipeTitle.toLowerCase().trim());
      if (r) {
        const macros = calcRecipeMacros(r.ingredients || [], r.servings || 1, entry.servings);
        acc.calories += macros.calories;
        acc.carbs    += macros.carbs;
        acc.protein  += macros.protein;
        acc.fat      += macros.fat;
      }
      return acc;
    }, { calories: 0, carbs: 0, protein: 0, fat: 0 });
  };

  const entriesByDay = Array.from({ length: 7 }, (_, i) =>
    weeklyPlan?.entries?.filter((x) => x.dayOfWeek === i) || []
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

  // O `value` é o valor de domínio persistido (mantido em pt-BR para não quebrar
  // dados existentes); apenas o rótulo exibido é traduzido.
  const MEAL_TYPES = [
    { value: 'Café da Manhã', label: t('planner.mealTypes.breakfast') },
    { value: 'Almoço', label: t('planner.mealTypes.lunch') },
    { value: 'Lanche', label: t('planner.mealTypes.snack') },
    { value: 'Jantar', label: t('planner.mealTypes.dinner') },
  ];
  const mealTypeLabel = (value: string) =>
    MEAL_TYPES.find(mt => mt.value === value)?.label ?? value;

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
    } catch (err: any) {
      alert(t('planner.updateError') + err.message);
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
    } catch (err: any) {
      setPlannerShoppingList([]);
      alert(t('planner.shoppingListError') + err.message);
    }
    setLoadingList(false);
  }

  return (
    <div className="animate-fade-in">
      <h1 className="section-title">
        <span className="text-gradient">{t('planner.title')}</span>
      </h1>

      <div className="flex justify-between items-center gap-sm" style={{ marginBottom: 'var(--space-lg)', flexWrap: 'wrap' }}>
        <div className="flex items-center gap-sm" style={{ flex: '1 1 auto', minWidth: '200px' }}>
          <label style={{ fontWeight: '600' }}>{t('planner.weekStart')}</label>
          <input type="date" value={weekStart} onChange={(e) => setWeekStart(e.target.value)} style={{ width: 'auto', flex: 1, padding: 'var(--space-sm) var(--space-md)' }} />
        </div>
        <div className="flex gap-sm" style={{ flex: '1 1 auto', justifyContent: 'flex-end', flexWrap: 'wrap' }}>
          <Button
            variant="primary"
            onClick={onGenerateAiPlan}
            disabled={aiGenerating}
            style={{ flex: '1 1 auto', background: 'linear-gradient(135deg, #a78bfa, #7c3aed)', border: 'none' }}
          >
            {aiGenerating ? t('planner.aiGeneratingBtn') : t('planner.aiPlanBtn')}
          </Button>
          <Button variant="secondary" onClick={() => setShowAddPlanForm(!showAddPlanForm)} style={{ flex: '1 1 auto' }}>
            {showAddPlanForm ? t('planner.closeBtn') : t('planner.addMealBtn')}
          </Button>
          {weeklyPlan?.id && (
            <Button variant="danger" onClick={onClearPlan} style={{ flex: '1 1 auto' }}>{t('planner.clearWeekBtn')}</Button>
          )}
          <Button variant="primary" onClick={handleGenerateShoppingList} disabled={loadingList} style={{ flex: '1 1 auto' }}>
            {t('planner.generateListBtn')}<span className="hide-mobile">{t('planner.generateListMobileBtn')}</span>
          </Button>
        </div>
      </div>

      <div className={showAddPlanForm ? "grid grid-3" : "grid"} style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
        {/* Add meal form */}
        {showAddPlanForm && (
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>{t('planner.addMealTitle')}</h3>
            <form onSubmit={handleAddMeal} className="flex flex-col gap-sm" style={{ marginTop: 'var(--space-md)' }}>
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
                <div style={{ marginTop: '6px' }}>
                  <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)' }}>{t('planner.orManualLabel')}</span>
                  <input type="text" placeholder={t('planner.manualPlaceholder')} value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)} style={{ marginTop: '4px' }} />
                </div>
              </div>
              <div>
                <label className="form-label">{t('planner.portionsLabel')}</label>
                <input type="number" value={plannerPortions} onChange={(e) => setPlannerPortions(parseInt(e.target.value) || 2)} required />
              </div>
              <Button type="submit" variant="primary" style={{ marginTop: 'var(--space-xs)' }}>{t('planner.submitMealBtn')}</Button>
            </form>
          </div>
        )}

        {/* Weekly grid */}
        <div className="glass-card" style={{ padding: 'var(--space-md)', gridColumn: showAddPlanForm ? 'span 2' : 'span 3' }}>
          <h3>{t('planner.boardTitle')}</h3>
          {plannerLoading ? (
            <div className="skeleton" style={{ height: 200, width: '100%', marginTop: 'var(--space-md)' }} />
          ) : (
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fill, minmax(280px, 1fr))', gap: 'var(--space-md)', marginTop: 'var(--space-md)' }}>
              {DAYS_OF_WEEK.map((dayName, idx) => {
                const dayEntries = entriesByDay[idx];
                const dayMacros = getDayMacros(dayEntries);
                return (
                  <div key={idx} className="glass-card" style={{ padding: 'var(--space-md)', display: 'flex', flexDirection: 'column', justifyContent: 'space-between', minHeight: '200px', border: '1px solid rgba(255, 255, 255, 0.05)' }}>
                    <div>
                      <div className="flex justify-between items-center" style={{ marginBottom: '8px' }}>
                        <h4 style={{ margin: 0, color: 'var(--accent-primary)', fontWeight: 'bold' }}>{dayName}</h4>
                        {dayMacros.calories > 0 && (
                          <span style={{ fontSize: '0.75rem', padding: '2px 8px', borderRadius: '10px', background: 'rgba(99, 102, 241, 0.15)', color: 'var(--accent-primary)', fontWeight: 'bold' }}>
                            {dayMacros.calories} kcal
                          </span>
                        )}
                      </div>
                      {dayMacros.calories > 0 && (
                        <div style={{ height: '4px', background: 'rgba(255, 255, 255, 0.05)', borderRadius: '2px', overflow: 'hidden', marginBottom: '12px' }}>
                          <div style={{ height: '100%', background: 'var(--accent-primary)', width: `${Math.min(100, (dayMacros.calories / calorieGoal) * 100)}%` }} />
                        </div>
                      )}
                      <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', marginBottom: '12px' }}>
                        {dayEntries.length > 0 ? (
                          dayEntries.map((entry, eIdx: number) => (
                            <div key={eIdx} className="flex justify-between items-center" style={{ background: 'var(--bg-secondary)', padding: '6px 8px', borderRadius: 'var(--border-radius-sm)', fontSize: '0.82rem' }}>
                              <div style={{ flex: 1 }}>
                                <strong style={{ color: 'var(--accent-secondary)' }}>{mealTypeLabel(entry.mealType)}:</strong> {entry.recipeTitle}
                                <span style={{ color: 'var(--text-secondary)', marginLeft: 4 }}>{`(${entry.servings}p)`}</span>
                              </div>
                              <Button variant="danger" size="sm" style={{ minWidth: 0, marginLeft: 6 }} onClick={() => onDeleteMeal(idx, entry.mealType)}>✕</Button>
                            </div>
                          ))
                        ) : (
                          <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', fontStyle: 'italic' }}>{t('planner.noMeal')}</span>
                        )}
                      </div>
                    </div>
                    {dayMacros.calories > 0 && (
                      <div style={{ borderTop: '1px solid rgba(255, 255, 255, 0.05)', paddingTop: '8px', fontSize: '0.75rem', color: 'var(--text-secondary)', display: 'flex', justifyContent: 'space-around' }}>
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
        <div className="glass-card" style={{ marginTop: 'var(--space-lg)', padding: 'var(--space-lg)' }}>
          <h3 style={{ marginBottom: 'var(--space-md)' }}>{t('planner.shoppingListTitle')}</h3>
          {shoppingListInfo && (
            <div style={{ padding: 'var(--space-md)', borderRadius: 'var(--border-radius-md)', background: 'rgba(34, 197, 94, 0.1)', color: 'var(--accent-success)', border: '1px solid rgba(34, 197, 94, 0.2)', marginBottom: 'var(--space-md)' }}>
              ✅ {shoppingListInfo}
            </div>
          )}
          {plannerShoppingList.length > 0 && (
            <>
              <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>
                {t('planner.shoppingListDesc')}
              </p>
              <div className="grid grid-2" style={{ gap: 'var(--space-md)' }}>
                {plannerShoppingList.map((item, idx) => (
                  <div key={idx} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                    <div>
                      <span style={{ fontWeight: '600' }}>{item.name}</span>
                      <div style={{ fontSize: '0.8rem', color: 'var(--text-secondary)' }}>
                        {t('planner.shoppingListItemDesc', { needed: item.needed, required: item.required, inStock: item.inStock, unit: item.unit })}
                      </div>
                    </div>
                    {item.estimatedCost > 0 && (
                      <span style={{ color: 'var(--accent-success)', fontWeight: 'bold' }}>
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
