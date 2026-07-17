import { useState, useEffect, useCallback, useMemo } from 'react';
import { dietApi, pantryApi, recipesApi, mealPlanApi } from '../services/api';
import { isOnline } from '../services/offlineSync';
import { DietLog, PantryItem, Recipe, MealPlan } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { getErrorMessage } from '../utils/getErrorMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { DietDiary } from '../components/diet/DietDiary';
import { WeeklyMealPlan } from '../components/diet/WeeklyMealPlan';
import { useTranslation } from 'react-i18next';

interface DietPageProps {
  profileId: string | null;
}

export default function DietPage({ profileId }: DietPageProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['diet', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);

  const [subTab, setSubTab] = useState<'daily' | 'planner'>('daily');

  // Daily log state
  const [log, setLog] = useState<DietLog | null>(null);
  const [date, setDate] = useState(new Date().toISOString().split('T')[0]);
  const [loading, setLoading] = useState(true);

  // Weekly planner state
  const [weekStart, setWeekStart] = useState(() => {
    const today = new Date();
    const diff = today.getDate() - today.getDay();
    const start = new Date(today.setDate(diff));
    return start.toISOString().split('T')[0];
  });
  const [weeklyPlan, setWeeklyPlan] = useState<MealPlan | null>(null);
  const [plannerLoading, setPlannerLoading] = useState(false);
  const [aiGenerating, setAiGenerating] = useState(false);

  // Shared data
  const [pantryItems, setPantryItems] = useState<PantryItem[]>([]);
  const [recipes, setRecipes] = useState<Recipe[]>([]);

  // Sync weekStart when date changes
  useEffect(() => {
    const d = new Date(date + 'T12:00:00Z');
    const sunday = new Date(d.setDate(d.getDate() - d.getDay()));
    setWeekStart(sunday.toISOString().split('T')[0]);
  }, [date]);

  const loadDietLog = useCallback(async () => {
    setLoading(true);
    try {
      const data = await dietApi.getByDate(date);
      setLog(data);
    } catch {
      setLog(null);
    }
    setLoading(false);
  }, [date]);

  const loadWeeklyPlan = useCallback(async () => {
    setPlannerLoading(true);
    try {
      const data = await mealPlanApi.getByWeek(weekStart);
      setWeeklyPlan(data);
    } catch {
      setWeeklyPlan(null);
    }
    setPlannerLoading(false);
  }, [weekStart]);

  const loadSearchData = useCallback(async () => {
    try {
      const p = await pantryApi.getAll();
      setPantryItems(p || []);
      const r = await recipesApi.getAll();
      setRecipes(r || []);
    } catch {
      // Lists are optional — silent failure
    }
  }, []);

  useEffect(() => {
    loadDietLog();
    loadSearchData();
  }, [loadDietLog, loadSearchData, profileId]);

  useEffect(() => {
    loadWeeklyPlan();
  }, [loadWeeklyPlan, profileId]);



  async function handleGenerateAiPlan() {
    if (!isOnline()) {
      alert(t('page.offlineAiError'));
      return;
    }
    setAiGenerating(true);
    try {
      const plan = await mealPlanApi.generateWeeklyPlan(weekStart);
      setWeeklyPlan(plan);
      alert(t('page.aiSuccess'));
    } catch (err: unknown) {
      alert(t('page.aiError') + getErrorMessage(err));
    } finally {
      setAiGenerating(false);
    }
  }

  function handleClearPlan() {
    setConfirmState({
      title: t('page.clearPlanTitle'),
      message: t('page.clearPlanMsg'),
      onConfirm: async () => {
        setConfirmState(null);
        if (weeklyPlan?.id) {
          try {
            await mealPlanApi.delete(weeklyPlan.id);
            loadWeeklyPlan();
          } catch (err: unknown) {
            alert(t('page.clearPlanError') + getErrorMessage(err));
          }
        }
      },
    });
  }

  async function handleDeleteMeal(dayIdx: number, mealType: string) {
    if (!weeklyPlan) return;
    const filtered = (weeklyPlan.entries || []).filter((x) => !(x.dayOfWeek === dayIdx && x.mealType === mealType));
    const payload: MealPlan = {
      id: weeklyPlan.id || undefined,
      weekStartDate: weekStart,
      profileId: profileId || '',
      entries: filtered,
    };
    try {
      await mealPlanApi.upsert(payload);
      loadWeeklyPlan();
      alert(t('page.removeMealSuccess'));
    } catch (err: unknown) {
      alert(t('page.removeMealError') + getErrorMessage(err));
    }
  }

  // Derived (R21-F6: memoizados — antes recalculavam reduce/filter a cada render e repassavam
  // novas referências para DietDiary→DietMacroRings; `calorieGoal` já existe no tipo DietLogDto).
  const calorieGoal = log?.calorieGoal || 2000;

  const totals = useMemo(() => (log?.entries || []).reduce((acc, curr) => {
    if (curr.macros) {
      acc.calories += curr.macros.calories || 0;
      acc.carbs    += curr.macros.carbs    || 0;
      acc.proteins += curr.macros.proteins || 0;
      acc.fats     += curr.macros.fats     || 0;
    }
    return acc;
  }, { calories: 0, carbs: 0, proteins: 0, fats: 0 }), [log]);

  const activeDayIndex = useMemo(() => new Date(date + 'T12:00:00Z').getDay(), [date]);
  const todaysPlannedMeals = useMemo(
    () => (weeklyPlan?.entries || []).filter((x) => x.dayOfWeek === activeDayIndex),
    [weeklyPlan, activeDayIndex]
  );

  return (
    <div>
      {confirmState && (
        <ConfirmDialog
          title={confirmState.title}
          message={confirmState.message}
          danger
          onConfirm={confirmState.onConfirm}
          onCancel={() => setConfirmState(null)}
        />
      )}

      {/* Sub-tabs */}
      <div className="tab-bar">
        {(['daily', 'planner'] as const).map((tab) => {
          const labels = { daily: t('page.tabDaily'), planner: t('page.tabPlanner') };
          return (
            <button
              key={tab}
              className={`tab-bar-btn ${subTab === tab ? 'active' : ''}`}
              onClick={() => setSubTab(tab)}
            >
              {labels[tab]}
            </button>
          );
        })}
      </div>

      {subTab === 'daily' ? (
        <DietDiary
          log={log}
          loading={loading}
          date={date}
          setDate={setDate}
          calorieGoal={calorieGoal}
          totals={totals}
          todaysPlannedMeals={todaysPlannedMeals}
          pantryItems={pantryItems}
          recipes={recipes}
          profileId={profileId}
          onEntryAdded={loadDietLog}
          onGoalSaved={loadDietLog}
        />
      ) : (
        <WeeklyMealPlan
          weeklyPlan={weeklyPlan}
          plannerLoading={plannerLoading}
          weekStart={weekStart}
          setWeekStart={setWeekStart}
          recipes={recipes}
          calorieGoal={calorieGoal}
          profileId={profileId}
          aiGenerating={aiGenerating}
          onGenerateAiPlan={handleGenerateAiPlan}
          onDeleteMeal={handleDeleteMeal}
          onClearPlan={handleClearPlan}
          onPlanChanged={loadWeeklyPlan}
        />
      )}
    </div>
  );
}
