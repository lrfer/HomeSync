import { useState, useEffect } from 'react';
import { dietApi, pantryApi, recipesApi, mealPlanApi } from '../services/api';
import { isOnline } from '../services/offlineSync';
import { DietLog, PantryItem, Recipe, MealPlan, MealPlanEntry } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { DietDiary } from '../components/diet/DietDiary';
import { WeeklyMealPlan } from '../components/diet/WeeklyMealPlan';

interface DietPageProps {
  profileId: string | null;
}

export default function DietPage({ profileId }: DietPageProps) {
  const { showSnackbar } = useSnackbar();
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

  useEffect(() => {
    loadDietLog();
    loadSearchData();
  }, [date, profileId]);

  useEffect(() => {
    loadWeeklyPlan();
  }, [weekStart, profileId]);

  async function loadDietLog() {
    setLoading(true);
    try {
      const data = await dietApi.getByDate(date);
      setLog(data);
    } catch {
      setLog(null);
    }
    setLoading(false);
  }

  async function loadWeeklyPlan() {
    setPlannerLoading(true);
    try {
      const data = await mealPlanApi.getByWeek(weekStart);
      setWeeklyPlan(data);
    } catch {
      setWeeklyPlan(null);
    }
    setPlannerLoading(false);
  }

  async function loadSearchData() {
    try {
      const p = await pantryApi.getAll();
      setPantryItems(p || []);
      const r = await recipesApi.getAll();
      setRecipes(r || []);
    } catch {
      // Lists are optional — silent failure
    }
  }

  async function handleGenerateAiPlan() {
    if (!isOnline()) {
      alert('Você precisa estar online para gerar o cardápio com IA.');
      return;
    }
    setAiGenerating(true);
    try {
      const plan = await mealPlanApi.generateWeeklyPlan(weekStart);
      setWeeklyPlan(plan);
      alert('Cardápio semanal gerado com sucesso pela inteligência artificial!');
    } catch (err: any) {
      alert('Erro ao gerar cardápio com IA: ' + err.message);
    } finally {
      setAiGenerating(false);
    }
  }

  function handleClearPlan() {
    setConfirmState({
      title: 'Limpar planejamento',
      message: 'Deseja limpar todo o planejamento desta semana?',
      onConfirm: async () => {
        setConfirmState(null);
        if (weeklyPlan?.id) {
          try {
            await mealPlanApi.delete(weeklyPlan.id);
            loadWeeklyPlan();
          } catch (err: any) {
            alert('Erro ao limpar plano: ' + err.message);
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
      alert('Refeição removida do planejamento.');
    } catch (err: any) {
      alert('Erro ao excluir refeição planejada: ' + err.message);
    }
  }

  // Derived
  const calorieGoal = (log as any)?.calorieGoal || 2000;

  const totals = (log?.entries || []).reduce((acc, curr) => {
    if (curr.macros) {
      acc.calories += curr.macros.calories || 0;
      acc.carbs    += curr.macros.carbs    || 0;
      acc.proteins += curr.macros.proteins || 0;
      acc.fats     += curr.macros.fats     || 0;
    }
    return acc;
  }, { calories: 0, carbs: 0, proteins: 0, fats: 0 });

  const activeDayIndex = new Date(date + 'T12:00:00Z').getDay();
  const todaysPlannedMeals = (weeklyPlan?.entries || []).filter((x) => x.dayOfWeek === activeDayIndex);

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
      <div style={{ display: 'flex', background: 'var(--bg-secondary)', borderRadius: 'var(--border-radius-lg)', padding: '4px', marginBottom: 'var(--space-md)' }}>
        {(['daily', 'planner'] as const).map((tab) => {
          const labels = { daily: '🍎 Diário de Alimentação', planner: '📅 Planejamento Semanal' };
          return (
            <button
              key={tab}
              className="btn"
              onClick={() => setSubTab(tab)}
              style={{ flex: 1, background: subTab === tab ? 'var(--bg-tertiary)' : 'transparent', color: subTab === tab ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', padding: '8px 12px', fontSize: '0.9rem', borderRadius: 'var(--border-radius-md)', fontWeight: '600', cursor: 'pointer' }}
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
