import { useState, useEffect } from 'react';
import { dietApi, recipesApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { DietLog, DietEntry, PantryItem, Recipe, MealPlanEntry } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { Modal } from '../Modal';
import { DietMacroRings } from './DietMacroRings';
import { DietAddEntryForm } from './DietAddEntryForm';
import { calcRecipeMacros } from '../../utils/macroCalculator';
import { mealTypeLabel } from '../../utils/mealTypes';
import { ActionRow, Button, FormField, NumberInput, PageHeader } from '../ui';
import { useTranslation } from 'react-i18next';
import { parseDecimal } from '../../utils/number';

interface Totals {
  calories: number;
  carbs: number;
  proteins: number;
  fats: number;
}

interface DietDiaryProps {
  log: DietLog | null;
  loading: boolean;
  date: string;
  setDate: (d: string) => void;
  calorieGoal: number;
  totals: Totals;
  todaysPlannedMeals: MealPlanEntry[];
  pantryItems: PantryItem[];
  recipes: Recipe[];
  profileId: string | null;
  onEntryAdded: () => void;
  onGoalSaved: () => void;
}

export function DietDiary({
  log, loading, date, setDate, calorieGoal, totals,
  todaysPlannedMeals, pantryItems, recipes, profileId,
  onEntryAdded, onGoalSaved
}: DietDiaryProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['diet', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  // UI toggles
  const [showMacros, setShowMacros] = useState(false);
  const [showTimeline, setShowTimeline] = useState(false);
  const [showAddForm, setShowAddForm] = useState(false);
  const [prefillValues, setPrefillValues] = useState<any>(null);

  // Goal modal state
  const [isGoalModalOpen, setIsGoalModalOpen] = useState(false);
  const [calInput, setCalInput] = useState('2000');
  const [carbInput, setCarbInput] = useState('');
  const [protInput, setProtInput] = useState('');
  const [fatInput, setFatInput] = useState('');

  // Sync goal modal inputs when log changes
  useEffect(() => {
    if (log) {
      setCalInput(String(log.calorieGoal || 2000));
      setCarbInput(log.carbGoal ? String(log.carbGoal) : '');
      setProtInput(log.proteinGoal ? String(log.proteinGoal) : '');
      setFatInput(log.fatGoal ? String(log.fatGoal) : '');
    } else {
      setCalInput('2000');
      setCarbInput('');
      setProtInput('');
      setFatInput('');
    }
  }, [log]);

  async function handleConsumePlanned(plannedMeal: { recipeTitle: string; servings: number; mealType: string }) {
    const match = recipes.find(r => r.title.toLowerCase().trim() === plannedMeal.recipeTitle.toLowerCase().trim());

    let targetHour = '12:00';
    if (plannedMeal.mealType === 'Café da Manhã') targetHour = '08:00';
    else if (plannedMeal.mealType === 'Lanche') targetHour = '16:00';
    else if (plannedMeal.mealType === 'Jantar') targetHour = '20:00';

    if (match && match.id) {
      const macros = calcRecipeMacros(match.ingredients || [], match.servings || 1, plannedMeal.servings);
      const newEntry: DietEntry = {
        entryType: 'recipe',
        recipeId: match.id,
        title: match.title,
        quantity: plannedMeal.servings,
        unit: 'porção',
        time: targetHour,
        macros: { calories: macros.calories, carbs: macros.carbs, proteins: macros.protein, fats: macros.fat }
      };
      try {
        await dietApi.addEntry(date, newEntry);
        try {
          await recipesApi.cook(match.id, plannedMeal.servings);
          alert(t('diary.consumeSuccess', { recipeTitle: plannedMeal.recipeTitle }));
        } catch (cookErr: unknown) {
          alert(t('diary.consumeSuccessNoDeduct', { recipeTitle: plannedMeal.recipeTitle, error: getErrorMessage(cookErr) }));
        }
        onEntryAdded();
      } catch (err: unknown) {
        alert(t('diary.consumeError') + getErrorMessage(err));
      }
    } else {
      setPrefillValues({
        inputType: 'manual',
        name: plannedMeal.recipeTitle,
        quantity: String(plannedMeal.servings),
        unit: 'porção',
        hour: targetHour,
        calories: '',
        carbs: '',
        proteins: '',
        fats: ''
      });
      setShowAddForm(true);
      alert(t('diary.recipeNotFound', { recipeTitle: plannedMeal.recipeTitle }));
    }
  }

  async function handleSaveGoalModal(e: React.FormEvent) {
    e.preventDefault();
    try {
      const updatedLog: DietLog = {
        id: log?.id || undefined,
        date,
        calorieGoal: parseDecimal(calInput),
        carbGoal: parseDecimal(carbInput),
        proteinGoal: parseDecimal(protInput),
        fatGoal: parseDecimal(fatInput),
        profileId: profileId ?? '',
        entries: log?.entries || []
      };
      await dietApi.upsert(updatedLog);
      setIsGoalModalOpen(false);
      onGoalSaved();
    } catch (err: unknown) {
      alert(t('diary.goalUpdateError') + getErrorMessage(err));
    }
  }

  const goalFormId = 'diet-goal-form';

  return (
    <div className="animate-fade-in">
      <PageHeader title={t('diary.title')} />

      {/* Controls */}
      <div className="stack mb-lg">
        <input type="date" value={date} onChange={(e) => setDate(e.target.value)} aria-label={t('diary.title')} style={{ maxWidth: 220 }} />
        <ActionRow>
          <Button variant="secondary" onClick={() => setShowMacros(!showMacros)}>
            {showMacros ? t('diary.hideSummary') : t('diary.showSummary')}
          </Button>
          <Button variant="secondary" onClick={() => setShowTimeline(!showTimeline)}>
            {showTimeline ? t('diary.hideTimeline') : t('diary.showTimeline')}
          </Button>
          <Button variant="secondary" onClick={() => setIsGoalModalOpen(true)}>
            {t('diary.goalBtn', { calorieGoal })}
          </Button>
          <Button variant="primary" onClick={() => setShowAddForm(!showAddForm)}>
            {showAddForm ? t('diary.closeBtn') : t('diary.addFoodBtn')}
          </Button>
        </ActionRow>
      </div>

      {/* Macro Progress Rings */}
      <DietMacroRings
        showMacros={showMacros}
        totals={totals}
        calorieGoal={calorieGoal}
        log={log}
      />

      {/* Today's Planned Meals */}
      {todaysPlannedMeals.length > 0 && (
        <div className="glass-card p-md mb-lg list-row--accent">
          <h3 className="mb-sm text-md">{t('diary.plannedTodayTitle')}</h3>
          <div>
            {todaysPlannedMeals.map((meal) => {
              const wasLogged = (log?.entries || []).some(entry => entry.title.toLowerCase().trim() === meal.recipeTitle.toLowerCase().trim());
              return (
                <div key={`${meal.dayOfWeek}-${meal.mealType}`} className="list-row">
                  <div className="list-row-main text-wrap">
                    <strong className="u-color-accent-secondary" style={{ marginRight: 6 }}>{mealTypeLabel(meal.mealType, t)}:</strong>
                    <span>{meal.recipeTitle}</span>
                    <span className="text-sm text-secondary" style={{ marginLeft: 6 }}>{t('diary.servings', { servings: meal.servings })}</span>
                  </div>
                  <Button variant="secondary" size="sm" onClick={() => handleConsumePlanned(meal)} disabled={wasLogged}>
                    {wasLogged ? t('diary.consumedBtn') : t('diary.consumeBtn')}
                  </Button>
                </div>
              );
            })}
          </div>
        </div>
      )}

      <div className={`${showAddForm ? 'grid grid-2' : ''} u-gap-lg u-items-start`}>
        {/* Add entry form */}
        {showAddForm && (
          <DietAddEntryForm
            recipes={recipes}
            pantryItems={pantryItems}
            date={date}
            onEntryAdded={() => {
              onEntryAdded();
              setShowAddForm(false);
              setPrefillValues(null);
            }}
            alert={alert}
            prefillValues={prefillValues}
          />
        )}

        {/* Timeline */}
        {showTimeline && (
          <div className="glass-card p-md">
            <h3>{t('diary.timelineTitle')}</h3>
            {loading ? (
              <div className="skeleton w-full mt-md u-height-200" />
            ) : (log?.entries?.length ?? 0) > 0 ? (
              <div className="mt-sm">
                {(log!.entries || []).slice().sort((a, b) => (a.time || '').localeCompare(b.time || '')).map((entry) => (
                  // R21-F7: chave estável (hora+título) — a timeline é reordenada por sort, key por índice grudava na linha errada.
                  <div key={`${entry.time}-${entry.title}`} className="list-row">
                    <div className="list-row-main">
                      <span className="text-sm text-accent font-bold">{entry.time}</span>
                      <h4 className="list-row-title text-capitalize">{entry.title}</h4>
                      <span className="list-row-meta">
                        {t('diary.macroSummary', { quantity: entry.quantity, unit: entry.unit, calories: entry.macros?.calories || 0, carbs: entry.macros?.carbs || 0, proteins: entry.macros?.proteins || 0, fats: entry.macros?.fats || 0 })}
                      </span>
                    </div>
                  </div>
                ))}
              </div>
            ) : (
              <div className="empty-state">
                <div className="empty-state-icon">🍽️</div>
                <p>{t('diary.emptyTimeline')}</p>
              </div>
            )}
          </div>
        )}
      </div>

      {/* Goal Config Modal */}
      <Modal
        isOpen={isGoalModalOpen}
        onClose={() => setIsGoalModalOpen(false)}
        title={t('diary.goalModalTitle')}
        footer={
          <div className="action-row">
            <Button type="button" variant="secondary" onClick={() => setIsGoalModalOpen(false)}>{t('common:action.cancel')}</Button>
            <Button type="submit" form={goalFormId} variant="primary">{t('diary.saveGoalBtn')}</Button>
          </div>
        }
      >
        <form id={goalFormId} onSubmit={handleSaveGoalModal} className="stack">
          <FormField label={t('diary.goalCalories')} required>
            <NumberInput placeholder="Ex: 2000" value={calInput} onChange={(e) => setCalInput(e.target.value)} required />
          </FormField>
          <FormField label={t('diary.goalCarbs')}>
            <NumberInput placeholder="Ex: 250" value={carbInput} onChange={(e) => setCarbInput(e.target.value)} />
          </FormField>
          <FormField label={t('diary.goalProteins')}>
            <NumberInput placeholder="Ex: 150" value={protInput} onChange={(e) => setProtInput(e.target.value)} />
          </FormField>
          <FormField label={t('diary.goalFats')}>
            <NumberInput placeholder="Ex: 70" value={fatInput} onChange={(e) => setFatInput(e.target.value)} />
          </FormField>
        </form>
      </Modal>
    </div>
  );
}
