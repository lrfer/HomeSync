import { useState, useEffect } from 'react';
import { dietApi, pantryApi, recipesApi } from '../../services/api';
import { DietLog, DietEntry, PantryItem, Recipe, MealPlanEntry } from '../../types';
import { useSnackbar } from '../../context/SnackbarContext';
import { showMessage } from '../../utils/showMessage';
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
  const [showMacros, setShowMacros] = useState(true);
  const [showAddForm, setShowAddForm] = useState(false);

  // Add entry form state
  const [inputType, setInputType] = useState('manual');
  const [selectedRecipeId, setSelectedRecipeId] = useState('');
  const [selectedPantryId, setSelectedPantryId] = useState('');
  const [name, setName] = useState('');
  const [quantity, setQuantity] = useState('');
  const [unit, setUnit] = useState('g');
  const [hour, setHour] = useState('08:00');
  const [calories, setCalories] = useState('');
  const [carbs, setCarbs] = useState('');
  const [proteins, setProteins] = useState('');
  const [fats, setFats] = useState('');
  const [ocrLoading, setOcrLoading] = useState(false);
  const [deductFromPantry, setDeductFromPantry] = useState(false);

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

  // Pre-fill form when recipe/pantry item is selected
  useEffect(() => {
    if (inputType === 'receita' && selectedRecipeId) {
      const r = recipes.find(x => x.id === selectedRecipeId);
      if (r) {
        setName(r.title);
        setUnit('porção');
        setQuantity('1');
        const macros = calcRecipeMacros(r.ingredients || [], r.servings || 1, 1);
        setCalories(String(macros.calories));
        setCarbs(String(macros.carbs));
        setProteins(String(macros.protein));
        setFats(String(macros.fat));
      }
    } else if (inputType === 'dispensa' && selectedPantryId) {
      const p = pantryItems.find(x => x.id === selectedPantryId);
      if (p) {
        setName(p.name);
        setUnit(p.unit);
        setQuantity('100');
        if (p.macrosPer100) {
          setCalories(String(p.macrosPer100.calories));
          setCarbs(String(p.macrosPer100.carbs));
          setProteins(String(p.macrosPer100.proteins ?? ''));
          setFats(String(p.macrosPer100.fats ?? ''));
        }
      }
    }
  }, [inputType, selectedRecipeId, selectedPantryId]);

  async function handleAddEntry(e: React.FormEvent) {
    e.preventDefault();
    if (!name || !quantity) return;

    let factor = 1;
    if (inputType === 'dispensa') factor = parseFloat(quantity) / 100;
    else if (inputType === 'receita') factor = parseFloat(quantity);

    const newEntry: DietEntry = {
      entryType: inputType === 'receita' ? 'recipe' : 'product',
      recipeId: inputType === 'receita' ? selectedRecipeId : null,
      title: name,
      quantity: parseFloat(quantity),
      unit,
      time: hour,
      macros: {
        calories: Math.round((parseFloat(calories) || 0) * (inputType !== 'manual' ? factor : 1)),
        carbs:    Math.round((parseFloat(carbs)    || 0) * (inputType !== 'manual' ? factor : 1)),
        proteins: Math.round((parseFloat(proteins) || 0) * (inputType !== 'manual' ? factor : 1)),
        fats:     Math.round((parseFloat(fats)     || 0) * (inputType !== 'manual' ? factor : 1))
      }
    };

    try {
      await dietApi.addEntry(date, newEntry);
      if (inputType === 'dispensa' && deductFromPantry && selectedPantryId) {
        await pantryApi.deduct(selectedPantryId, parseFloat(quantity));
      }
      onEntryAdded();
      setName(''); setQuantity(''); setCalories(''); setCarbs(''); setProteins(''); setFats('');
      setSelectedRecipeId(''); setSelectedPantryId('');
      setShowAddForm(false);
    } catch (err: any) {
      alert('Erro ao salvar refeição: ' + err.message);
    }
  }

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
      setInputType('manual');
      setName(plannedMeal.recipeTitle);
      setQuantity(String(plannedMeal.servings));
      setUnit('porção');
      setHour(targetHour);
      setCalories(''); setCarbs(''); setProteins(''); setFats('');
      setShowAddForm(true);
      alert(`Receita "${plannedMeal.recipeTitle}" não encontrada. Preencha os macros manualmente.`);
    }
  }

  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;
    setOcrLoading(true);
    try {
      const result = await dietApi.ocrNutrition(file);
      if (result.success && result.data) {
        const { name: n, unit: u, macros } = result.data;
        setName(n || ''); setUnit(u || 'g'); setQuantity('100');
        setCalories(String(macros.calories || ''));
        setCarbs(String(macros.carbs || ''));
        setProteins(String(macros.proteins || ''));
        setFats(String(macros.fats || ''));
        showSnackbar('Tabela nutricional escaneada! Revise os dados.', 'success');
      } else {
        showSnackbar('Não foi possível extrair dados da imagem.', 'warning');
      }
    } catch (err: any) {
      showSnackbar('Erro ao processar imagem: ' + err.message, 'error');
    }
    setOcrLoading(false);
    e.target.value = '';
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
          <button className="btn btn-secondary" onClick={() => setIsGoalModalOpen(true)} style={{ flex: 1, whiteSpace: 'nowrap' }}>
            🎯 Meta: {calorieGoal} kcal
          </button>
          <button className="btn btn-primary" onClick={() => setShowAddForm(!showAddForm)} style={{ flex: 1, whiteSpace: 'nowrap' }}>
            {showAddForm ? '✕ Fechar' : '＋ Registrar Alimento'}
          </button>
        </div>
      </div>

      {/* Macro Progress Rings */}
      {showMacros && (
        <div className="grid grid-4" style={{ gap: 'var(--space-md)', marginBottom: 'var(--space-lg)' }}>
          {[
            { label: 'Calorias', value: totals.calories, max: calorieGoal || 2000, color: 'var(--accent-primary)', unit: ' kcal', subtext: 'Energia Diária' },
            { label: 'Carboidratos', value: totals.carbs, max: (log as any)?.carbGoal || 250, color: 'var(--accent-secondary)', unit: 'g', subtext: `${totals.carbs * 4} kcal` },
            { label: 'Proteínas', value: totals.proteins, max: (log as any)?.proteinGoal || 120, color: 'var(--accent-tertiary)', unit: 'g', subtext: `${totals.proteins * 4} kcal` },
            { label: 'Gorduras', value: totals.fats, max: (log as any)?.fatGoal || 65, color: 'var(--success)', unit: 'g', subtext: `${totals.fats * 9} kcal` }
          ].map((macro, idx) => {
            const percent = Math.min(100, Math.max(0, (macro.value / macro.max) * 100));
            const radius = 38;
            const circumference = 2 * Math.PI * radius;
            const offset = circumference - (percent / 100) * circumference;
            return (
              <div key={idx} className="glass-card" style={{ padding: 'var(--space-md)', display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', minHeight: '190px' }}>
                <h4 style={{ margin: '0 0 10px 0', color: 'var(--text-secondary)', fontSize: '0.82rem', textTransform: 'uppercase', letterSpacing: '1px' }}>{macro.label}</h4>
                <div style={{ position: 'relative', width: '90px', height: '90px' }}>
                  <svg viewBox="0 0 100 100" width="100%" height="100%">
                    <circle cx="50" cy="50" r={radius} fill="transparent" stroke="rgba(255,255,255,0.04)" strokeWidth="6" />
                    <circle cx="50" cy="50" r={radius} fill="transparent" stroke={macro.color} strokeWidth="6"
                      strokeDasharray={circumference} strokeDashoffset={offset} strokeLinecap="round"
                      style={{ transition: 'stroke-dashoffset 0.8s cubic-bezier(0.4, 0, 0.2, 1)' }} transform="rotate(-90 50 50)" />
                  </svg>
                  <div style={{ position: 'absolute', inset: 0, display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', lineHeight: '1' }}>
                    <span style={{ fontSize: '1rem', fontWeight: '800', color: 'var(--text-primary)' }}>{macro.value}</span>
                    <span style={{ fontSize: '0.65rem', color: 'var(--text-tertiary)', marginTop: '2px' }}>/ {macro.max}{macro.unit.trim()}</span>
                  </div>
                </div>
                <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', marginTop: '10px', fontWeight: '500' }}>{macro.subtext}</span>
              </div>
            );
          })}
        </div>
      )}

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
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>＋ Registrar Alimento</h3>
            <div className="flex gap-sm" style={{ margin: 'var(--space-md) 0' }}>
              {['manual', 'receita', 'dispensa'].map(t => (
                <button key={t} className={`btn ${inputType === t ? 'btn-primary' : 'btn-secondary'}`} style={{ flex: 1, padding: 6 }} onClick={() => setInputType(t)}>
                  {t === 'manual' ? 'Manual' : t === 'receita' ? 'Receita' : 'Dispensa'}
                </button>
              ))}
            </div>
            <form onSubmit={handleAddEntry} className="flex flex-col gap-sm">
              {inputType === 'receita' && (
                <div>
                  <label className="form-label">Selecionar Receita</label>
                  <select value={selectedRecipeId} onChange={(e) => setSelectedRecipeId(e.target.value)} required>
                    <option value="">-- Escolha uma receita --</option>
                    {recipes.map(r => <option key={r.id} value={r.id}>{r.title}</option>)}
                  </select>
                </div>
              )}
              {inputType === 'dispensa' && (
                <div>
                  <label className="form-label">Selecionar Item da Dispensa</label>
                  <select value={selectedPantryId} onChange={(e) => setSelectedPantryId(e.target.value)} required>
                    <option value="">-- Escolha um item --</option>
                    {pantryItems.map(p => <option key={p.id} value={p.id}>{p.name} ({p.quantity} {p.unit})</option>)}
                  </select>
                </div>
              )}
              <div>
                <label className="form-label">Nome do Alimento / Refeição</label>
                <input type="text" placeholder="Ex: Panqueca" value={name} onChange={(e) => setName(e.target.value)} required disabled={inputType !== 'manual'} />
              </div>
              <div className="grid grid-3" style={{ gap: 'var(--space-sm)' }}>
                <div><label className="form-label">Qtd</label><input type="number" placeholder="100" value={quantity} onChange={(e) => setQuantity(e.target.value)} required /></div>
                <div><label className="form-label">Unidade</label><input type="text" value={unit} onChange={(e) => setUnit(e.target.value)} required disabled={inputType !== 'manual'} /></div>
                <div><label className="form-label">Horário</label><input type="time" value={hour} onChange={(e) => setHour(e.target.value)} required /></div>
              </div>
              <div className="grid grid-4" style={{ gap: 'var(--space-xs)' }}>
                <div><label className="form-label" style={{ fontSize: '0.75rem' }}>kcal</label><input type="number" value={calories} onChange={(e) => setCalories(e.target.value)} required disabled={inputType !== 'manual'} /></div>
                <div><label className="form-label" style={{ fontSize: '0.75rem' }}>Carb (g)</label><input type="number" value={carbs} onChange={(e) => setCarbs(e.target.value)} required disabled={inputType !== 'manual'} /></div>
                <div><label className="form-label" style={{ fontSize: '0.75rem' }}>Prot (g)</label><input type="number" value={proteins} onChange={(e) => setProteins(e.target.value)} required disabled={inputType !== 'manual'} /></div>
                <div><label className="form-label" style={{ fontSize: '0.75rem' }}>Fat (g)</label><input type="number" value={fats} onChange={(e) => setFats(e.target.value)} required disabled={inputType !== 'manual'} /></div>
              </div>
              {inputType === 'dispensa' && (
                <label style={{ display: 'flex', alignItems: 'center', gap: 8, cursor: 'pointer', fontSize: '0.9rem', marginTop: 5 }}>
                  <input type="checkbox" checked={deductFromPantry} onChange={(e) => setDeductFromPantry(e.target.checked)} />
                  Dar baixa automaticamente na quantidade da dispensa
                </label>
              )}
              {inputType === 'manual' && (
                <div style={{ marginTop: 10, background: 'var(--bg-secondary)', padding: 'var(--space-sm)', borderRadius: 'var(--border-radius-md)' }}>
                  <label className="form-label" style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <span>📸 Escanear Tabela Nutricional (OCR)</span>
                    {ocrLoading && <span style={{ fontSize: '0.8rem' }}>Processando...</span>}
                  </label>
                  <input type="file" accept="image/*" onChange={handleOcrUpload} disabled={ocrLoading} />
                </div>
              )}
              <button type="submit" className="btn btn-primary" style={{ marginTop: 'var(--space-xs)' }}>Registrar na Dieta</button>
            </form>
          </div>
        )}

        {/* Timeline */}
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
      </div>

      {/* Goal Config Modal */}
      {isGoalModalOpen && (
        <div className="modal-overlay" onClick={() => setIsGoalModalOpen(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: 450 }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>🎯 Ajustar Metas Nutritivas</h3>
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
          </div>
        </div>
      )}
    </div>
  );
}
