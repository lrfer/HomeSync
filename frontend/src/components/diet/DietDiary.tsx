import { useState, useEffect } from 'react';
import { dietApi, recipesApi } from '../../services/api';
import { DietLog, DietEntry, PantryItem, Recipe, MealPlanEntry } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { Modal } from '../Modal';
import { DietMacroRings } from './DietMacroRings';
import { DietAddEntryForm } from './DietAddEntryForm';
import { calcRecipeMacros } from '../../utils/macroCalculator';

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
      setCalInput(String((log as any).calorieGoal || 2000));
      setCarbInput((log as any).carbGoal ? String((log as any).carbGoal) : '');
      setProtInput((log as any).proteinGoal ? String((log as any).proteinGoal) : '');
      setFatInput((log as any).fatGoal ? String((log as any).fatGoal) : '');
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
          alert(`"${plannedMeal.recipeTitle}" adicionado ao diário e ingredientes deduzidos da dispensa!`);
        } catch (cookErr: any) {
          alert(`"${plannedMeal.recipeTitle}" adicionado ao diário! (Não foi possível dar baixa automática: ${cookErr.message})`);
        }
        onEntryAdded();
      } catch (err: any) {
        alert('Erro ao registrar consumo: ' + err.message);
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
      alert(`Receita "${plannedMeal.recipeTitle}" não encontrada. Preencha os macros manualmente.`);
    }
  }

  async function handleSaveGoalModal(e: React.FormEvent) {
    e.preventDefault();
    try {
      const updatedLog: DietLog = {
        id: log?.id || undefined,
        date,
        calorieGoal: parseFloat(calInput) || null,
        carbGoal: carbInput ? parseFloat(carbInput) : null,
        proteinGoal: protInput ? parseFloat(protInput) : null,
        fatGoal: fatInput ? parseFloat(fatInput) : null,
        profileId: profileId ?? '',
        entries: log?.entries || []
      };
      await dietApi.upsert(updatedLog);
      setIsGoalModalOpen(false);
      onGoalSaved();
    } catch (err: any) {
      alert('Erro ao atualizar metas: ' + err.message);
    }
  }

  return (
    <div className="animate-fade-in">
      <h1 className="section-title">
        <span className="text-gradient">Diário de Dieta</span>
      </h1>

      {/* Controls */}
      <div className="flex justify-between items-center gap-sm" style={{ marginBottom: 'var(--space-lg)', flexWrap: 'wrap' }}>
        <input type="date" value={date} onChange={(e) => setDate(e.target.value)} style={{ width: 'auto', flex: '1 1 120px', padding: 'var(--space-sm) var(--space-md)' }} />
        <div className="flex gap-sm" style={{ flex: '1 1 auto', flexWrap: 'wrap' }}>
          <button className="btn btn-secondary" onClick={() => setShowMacros(!showMacros)} style={{ flex: 1, whiteSpace: 'nowrap' }}>
            {showMacros ? '📊 Ocultar Resumo' : '📊 Exibir Resumo'}
          </button>
          <button className="btn btn-secondary" onClick={() => setShowTimeline(!showTimeline)} style={{ flex: 1, whiteSpace: 'nowrap' }}>
            {showTimeline ? '🕒 Ocultar Linha do Tempo' : '🕒 Exibir Linha do Tempo'}
          </button>
          <button className="btn btn-secondary" onClick={() => setIsGoalModalOpen(true)} style={{ flex: 1, whiteSpace: 'nowrap' }}>
            🎯 Meta: {calorieGoal} kcal
          </button>
          <button className="btn btn-primary" onClick={() => setShowAddForm(!showAddForm)} style={{ flex: 1, whiteSpace: 'nowrap' }}>
            {showAddForm ? '✕ Fechar' : '＋ Registrar Alimento'}
          </button>
        </div>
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
        <div className="glass-card" style={{ padding: 'var(--space-md)', marginBottom: 'var(--space-lg)', borderLeft: '4px solid var(--accent-primary)' }}>
          <h3 style={{ fontSize: '1.05rem', marginBottom: 'var(--space-sm)' }}>📅 Planejado para Hoje</h3>
          <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
            {todaysPlannedMeals.map((meal: any, idx: number) => {
              const wasLogged = (log?.entries || []).some(entry => entry.title.toLowerCase().trim() === meal.recipeTitle.toLowerCase().trim());
              return (
                <div key={idx} className="flex justify-between items-center" style={{ padding: '6px 0', borderBottom: idx < todaysPlannedMeals.length - 1 ? '1px solid rgba(255,255,255,0.03)' : 'none' }}>
                  <div>
                    <strong style={{ color: 'var(--accent-secondary)', marginRight: 6 }}>{meal.mealType}:</strong>
                    <span>{meal.recipeTitle}</span>
                    <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', marginLeft: 6 }}>({meal.servings} porções)</span>
                  </div>
                  <button className="btn btn-secondary" onClick={() => handleConsumePlanned(meal)} disabled={wasLogged} style={{ padding: '4px 10px', fontSize: '0.8rem', opacity: wasLogged ? 0.4 : 1 }}>
                    {wasLogged ? '✓ Consumido' : '🍳 Consumir'}
                  </button>
                </div>
              );
            })}
          </div>
        </div>
      )}

      <div className={showAddForm ? "grid grid-2" : ""} style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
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
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>Linha do Tempo</h3>
            {loading ? (
              <div className="skeleton" style={{ height: 200, width: '100%', marginTop: 'var(--space-md)' }} />
            ) : (log?.entries?.length ?? 0) > 0 ? (
              <div style={{ marginTop: 'var(--space-md)' }}>
                {(log!.entries || []).slice().sort((a, b) => (a.time || '').localeCompare(b.time || '')).map((entry, idx) => (
                  <div key={idx} className="flex justify-between items-center" style={{ padding: '10px 0', borderBottom: '1px solid var(--border-color)' }}>
                    <div>
                      <span style={{ fontSize: '0.85rem', color: 'var(--accent-primary)', fontWeight: 'bold' }}>{entry.time}</span>
                      <h4 style={{ margin: '2px 0 4px 0', textTransform: 'capitalize' }}>{entry.title}</h4>
                      <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)' }}>
                        Qtd: {entry.quantity} {entry.unit} | {entry.macros?.calories || 0} kcal (C: {entry.macros?.carbs || 0}g P: {entry.macros?.proteins || 0}g G: {entry.macros?.fats || 0}g)
                      </span>
                    </div>
                  </div>
                ))}
              </div>
            ) : (
              <div className="empty-state" style={{ padding: 'var(--space-lg) 0' }}>
                <div className="empty-state-icon">🍽️</div>
                <p>Nenhum alimento registrado para esta data.</p>
              </div>
            )}
          </div>
        )}
      </div>

      {/* Goal Config Modal */}
      <Modal isOpen={isGoalModalOpen} onClose={() => setIsGoalModalOpen(false)} title="🎯 Ajustar Metas Nutritivas">
        <form onSubmit={handleSaveGoalModal} className="flex flex-col gap-sm">
          <div><label className="form-label">Calorias Diárias (kcal)</label><input type="number" placeholder="Ex: 2000" value={calInput} onChange={(e) => setCalInput(e.target.value)} required /></div>
          <div><label className="form-label">Carboidratos (g)</label><input type="number" placeholder="Ex: 250" value={carbInput} onChange={(e) => setCarbInput(e.target.value)} /></div>
          <div><label className="form-label">Proteínas (g)</label><input type="number" placeholder="Ex: 150" value={protInput} onChange={(e) => setProtInput(e.target.value)} /></div>
          <div><label className="form-label">Gorduras (g)</label><input type="number" placeholder="Ex: 70" value={fatInput} onChange={(e) => setFatInput(e.target.value)} /></div>
          <div className="flex gap-md" style={{ marginTop: 'var(--space-md)' }}>
            <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsGoalModalOpen(false)}>Cancelar</button>
            <button type="submit" className="btn btn-primary" style={{ flex: 1 }}>Salvar Metas</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
