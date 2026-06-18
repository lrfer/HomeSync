import { useState } from 'react';
import { mealPlanApi } from '../../services/api';
import { MealPlan, MealPlanEntry, Recipe } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
import { calcRecipeMacros } from '../../utils/macroCalculator';

const DAYS_OF_WEEK = ['Domingo', 'Segunda-feira', 'Terça-feira', 'Quarta-feira', 'Quinta-feira', 'Sexta-feira', 'Sábado'];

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
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const [plannerRecipeName, setPlannerRecipeName] = useState('');
  const [plannerPortions, setPlannerPortions] = useState(2);
  const [plannerDayIdx, setPlannerDayIdx] = useState(0);
  const [plannerMealType, setPlannerMealType] = useState('Almoço');
  const [showAddPlanForm, setShowAddPlanForm] = useState(false);

  const [plannerShoppingList, setPlannerShoppingList] = useState<any[]>([]);
  const [loadingList, setLoadingList] = useState(false);
  const [shoppingListInfo, setShoppingListInfo] = useState<string | null>(null);

  const getDayMacros = (dayEntries: any[]) => {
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
      alert('Erro ao atualizar planejamento: ' + err.message);
    }
  }

  async function handleGenerateShoppingList() {
    setLoadingList(true);
    setShoppingListInfo(null);
    try {
      const data = await mealPlanApi.getShoppingList(weekStart);
      setPlannerShoppingList(data || []);
      if (!data || data.length === 0) {
        setShoppingListInfo('Todos os ingredientes necessários já estão na dispensa! Nada para comprar.');
      }
    } catch (err: any) {
      setPlannerShoppingList([]);
      alert('Erro ao carregar lista de compras: ' + err.message);
    }
    setLoadingList(false);
  }

  return (
    <div className="animate-fade-in">
      <h1 className="section-title">
        <span className="text-gradient">Planejamento Semanal</span>
      </h1>

      <div className="flex justify-between items-center gap-sm" style={{ marginBottom: 'var(--space-lg)', flexWrap: 'wrap' }}>
        <div className="flex items-center gap-sm" style={{ flex: '1 1 auto', minWidth: '200px' }}>
          <label style={{ fontWeight: '600' }}>Início da Semana:</label>
          <input type="date" value={weekStart} onChange={(e) => setWeekStart(e.target.value)} style={{ width: 'auto', flex: 1, padding: 'var(--space-sm) var(--space-md)' }} />
        </div>
        <div className="flex gap-sm" style={{ flex: '1 1 auto', justifyContent: 'flex-end', flexWrap: 'wrap' }}>
          <button
            className="btn"
            onClick={onGenerateAiPlan}
            disabled={aiGenerating}
            style={{ flex: '1 1 auto', background: 'linear-gradient(135deg, #a78bfa, #7c3aed)', color: '#ffffff', border: 'none', cursor: 'pointer', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '6px', fontWeight: '600' }}
          >
            {aiGenerating ? '🪄 Gerando...' : '🪄 Planejar com IA'}
          </button>
          <button className="btn btn-secondary" onClick={() => setShowAddPlanForm(!showAddPlanForm)} style={{ flex: '1 1 auto' }}>
            {showAddPlanForm ? '✕ Fechar' : '＋ Agendar Refeição'}
          </button>
          {weeklyPlan?.id && (
            <button className="btn btn-danger" onClick={onClearPlan} style={{ flex: '1 1 auto' }}>🗑️ Limpar Semana</button>
          )}
          <button className="btn btn-primary" onClick={handleGenerateShoppingList} disabled={loadingList} style={{ flex: '1 1 auto' }}>
            🛒 Gerar Lista<span className="hide-mobile"> de Compras</span>
          </button>
        </div>
      </div>

      <div className={showAddPlanForm ? "grid grid-3" : "grid"} style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
        {/* Add meal form */}
        {showAddPlanForm && (
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>＋ Agendar Refeição</h3>
            <form onSubmit={handleAddMeal} className="flex flex-col gap-sm" style={{ marginTop: 'var(--space-md)' }}>
              <div>
                <label className="form-label">Dia da Semana</label>
                <select value={plannerDayIdx} onChange={(e) => setPlannerDayIdx(parseInt(e.target.value) || 0)}>
                  {DAYS_OF_WEEK.map((d, idx) => <option key={idx} value={idx}>{d}</option>)}
                </select>
              </div>
              <div>
                <label className="form-label">Refeição</label>
                <select value={plannerMealType} onChange={(e) => setPlannerMealType(e.target.value)}>
                  <option value="Café da Manhã">Café da Manhã</option>
                  <option value="Almoço">Almoço</option>
                  <option value="Lanche">Lanche</option>
                  <option value="Jantar">Jantar</option>
                </select>
              </div>
              <div>
                <label className="form-label">Selecionar Receita</label>
                <select value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)}>
                  <option value="">-- Escolha uma receita --</option>
                  {recipes.map(r => <option key={r.id} value={r.title}>{r.title}</option>)}
                </select>
                <div style={{ marginTop: '6px' }}>
                  <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)' }}>Ou digite manualmente:</span>
                  <input type="text" placeholder="Ex: Tapioca com Queijo" value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)} style={{ marginTop: '4px' }} />
                </div>
              </div>
              <div>
                <label className="form-label">Porções / Pessoas</label>
                <input type="number" value={plannerPortions} onChange={(e) => setPlannerPortions(parseInt(e.target.value) || 2)} required />
              </div>
              <button type="submit" className="btn btn-primary" style={{ marginTop: 'var(--space-xs)' }}>Agendar Refeição</button>
            </form>
          </div>
        )}

        {/* Weekly grid */}
        <div className="glass-card" style={{ padding: 'var(--space-md)', gridColumn: showAddPlanForm ? 'span 2' : 'span 3' }}>
          <h3>Quadro da Semana</h3>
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
                          dayEntries.map((entry: any, eIdx: number) => (
                            <div key={eIdx} className="flex justify-between items-center" style={{ background: 'var(--bg-secondary)', padding: '6px 8px', borderRadius: 'var(--border-radius-sm)', fontSize: '0.82rem' }}>
                              <div style={{ flex: 1 }}>
                                <strong style={{ color: 'var(--accent-secondary)' }}>{entry.mealType.split(' ')[0]}:</strong> {entry.recipeTitle}
                                <span style={{ color: 'var(--text-secondary)', marginLeft: 4 }}>({entry.servings}p)</span>
                              </div>
                              <button className="btn btn-danger" style={{ padding: '2px 6px', minWidth: 0, marginLeft: 6, fontSize: '0.75rem' }} onClick={() => onDeleteMeal(idx, entry.mealType)}>✕</button>
                            </div>
                          ))
                        ) : (
                          <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', fontStyle: 'italic' }}>Nenhuma refeição</span>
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
          <h3 style={{ marginBottom: 'var(--space-md)' }}>🛒 Lista de Compras Inteligente</h3>
          {shoppingListInfo && (
            <div style={{ padding: 'var(--space-md)', borderRadius: 'var(--border-radius-md)', background: 'rgba(34, 197, 94, 0.1)', color: 'var(--accent-success)', border: '1px solid rgba(34, 197, 94, 0.2)', marginBottom: 'var(--space-md)' }}>
              ✅ {shoppingListInfo}
            </div>
          )}
          {plannerShoppingList.length > 0 && (
            <>
              <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>
                Calculada cruzando as receitas planejadas com os itens disponíveis na sua dispensa.
              </p>
              <div className="grid grid-2" style={{ gap: 'var(--space-md)' }}>
                {plannerShoppingList.map((item, idx) => (
                  <div key={idx} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                    <div>
                      <span style={{ fontWeight: '600' }}>{item.name}</span>
                      <div style={{ fontSize: '0.8rem', color: 'var(--text-secondary)' }}>
                        Falta: {item.needed} {item.unit} | Necessário: {item.required} {item.unit} (Na Dispensa: {item.inStock} {item.unit})
                      </div>
                    </div>
                    {item.estimatedCost > 0 && (
                      <span style={{ color: 'var(--accent-success)', fontWeight: 'bold' }}>
                        Est. R$ {item.estimatedCost.toFixed(2).replace('.', ',')}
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
