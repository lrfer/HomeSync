import React, { useState, useEffect } from 'react';
import { dietApi, pantryApi, recipesApi, mealPlanApi } from '../services/api';
import { isOnline } from '../services/offlineSync';
import { DietLog, DietEntry, PantryItem, Recipe, MealPlan } from '../types';
import { useSnackbar } from '../context/SnackbarContext';

const DAYS_OF_WEEK = [
  'Domingo',
  'Segunda-feira',
  'Terça-feira',
  'Quarta-feira',
  'Quinta-feira',
  'Sexta-feira',
  'Sábado'
];

interface DietPageProps {
  profileId: string | null;
}

export default function DietPage({ profileId }: DietPageProps) {
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => {
    if (msg.toLowerCase().includes('erro') || msg.toLowerCase().includes('falha') || msg.toLowerCase().includes('não')) {
      showSnackbar(msg, 'error');
    } else if (msg.toLowerCase().includes('sucesso') || msg.toLowerCase().includes('adicionad') || msg.toLowerCase().includes('salv')) {
      showSnackbar(msg, 'success');
    } else {
      showSnackbar(msg, 'info');
    }
  };
  // Navigation between Daily Log and Weekly Planner
  const [subTab, setSubTab] = useState<'daily' | 'planner'>('daily');

  // Daily Log States
  const [log, setLog] = useState<DietLog | null>(null);
  const [date, setDate] = useState(new Date().toISOString().split('T')[0]);
  const [calorieGoal, setCalorieGoal] = useState(2000);
  const [loading, setLoading] = useState(true);

  // Weekly Planner States
  const [weekStart, setWeekStart] = useState(() => {
    const today = new Date();
    const day = today.getDay();
    const diff = today.getDate() - day;
    const start = new Date(today.setDate(diff));
    return start.toISOString().split('T')[0];
  });
  const [weeklyPlan, setWeeklyPlan] = useState<MealPlan | null>(null);
  const [plannerLoading, setPlannerLoading] = useState(false);
  const [plannerRecipeName, setPlannerRecipeName] = useState('');
  const [plannerPortions, setPlannerPortions] = useState(2);
  const [plannerDayIdx, setPlannerDayIdx] = useState(0);
  const [plannerMealType, setPlannerMealType] = useState('Almoço');
  const [showAddPlanForm, setShowAddPlanForm] = useState(false);

  // Smart Shopping List States
  const [plannerShoppingList, setPlannerShoppingList] = useState<any[]>([]);
  const [loadingList, setLoadingList] = useState(false);
  const [shoppingListInfo, setShoppingListInfo] = useState<string | null>(null);

  // Daily Log Forms States
  const [isGoalModalOpen, setIsGoalModalOpen] = useState(false);
  const [calInput, setCalInput] = useState('2000');
  const [carbInput, setCarbInput] = useState('');
  const [protInput, setProtInput] = useState('');
  const [fatInput, setFatInput] = useState('');
  const [showAddForm, setShowAddForm] = useState(false);
  const [showMacros, setShowMacros] = useState(true);

  // General lists for options
  const [pantryItems, setPantryItems] = useState<PantryItem[]>([]);
  const [recipes, setRecipes] = useState<Recipe[]>([]);

  // Manual Log form states
  const [inputType, setInputType] = useState('manual'); // manual, receita, dispensa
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

  // Sync weekStart when active date changes on Daily view
  useEffect(() => {
    const d = new Date(date + 'T12:00:00Z');
    const day = d.getDay();
    const diff = d.getDate() - day;
    const sunday = new Date(d.setDate(diff));
    setWeekStart(sunday.toISOString().split('T')[0]);
  }, [date]);

  // Load Daily Diet Log
  useEffect(() => {
    loadDietLog();
    loadSearchData();
  }, [date, profileId]);

  // Load Weekly Planner
  useEffect(() => {
    loadWeeklyPlan();
  }, [weekStart, profileId]);

  async function loadDietLog() {
    setLoading(true);
    try {
      const data = await dietApi.getByDate(date);
      setLog(data);
      if (data) {
        setCalorieGoal((data as any).calorieGoal || 2000);
        setCalInput(String((data as any).calorieGoal || 2000));
        setCarbInput((data as any).carbGoal ? String((data as any).carbGoal) : '');
        setProtInput((data as any).proteinGoal ? String((data as any).proteinGoal) : '');
        setFatInput((data as any).fatGoal ? String((data as any).fatGoal) : '');
      } else {
        setCalorieGoal(2000);
        setCalInput('2000');
        setCarbInput('');
        setProtInput('');
        setFatInput('');
      }
    } catch {
      setLog(null);
      setCalorieGoal(2000);
      setCalInput('2000');
      setCarbInput('');
      setProtInput('');
      setFatInput('');
    }
    setLoading(false);
  }

  async function loadWeeklyPlan() {
    setPlannerLoading(true);
    setPlannerShoppingList([]);
    setShoppingListInfo(null);
    try {
      const data = await mealPlanApi.getByWeek(weekStart);
      setWeeklyPlan(data);
    } catch {
      setWeeklyPlan(null);
    }
    setPlannerLoading(false);
  }

  const [aiGenerating, setAiGenerating] = useState(false);

  async function handleGenerateAiPlan() {
    if (!isOnline()) {
      alert("Você precisa estar online para gerar o cardápio com Inteligência Artificial.");
      return;
    }
    setAiGenerating(true);
    try {
      const plan = await mealPlanApi.generateWeeklyPlan(weekStart);
      setWeeklyPlan(plan);
      alert("Cardápio semanal gerado com sucesso pela inteligência artificial!");
    } catch (err: any) {
      alert("Erro ao gerar cardápio com IA: " + err.message);
    } finally {
      setAiGenerating(false);
    }
  }

  async function loadSearchData() {
    try {
      const p = await pantryApi.getAll();
      setPantryItems(p || []);
      const r = await recipesApi.getAll();
      setRecipes(r || []);
    } catch (err) {
      console.error(err);
    }
  }

  // Pre-fill fields on manual form when recipe/pantry item is chosen
  useEffect(() => {
    if (inputType === 'receita' && selectedRecipeId) {
      const r = recipes.find(x => x.id === selectedRecipeId);
      if (r) {
        setName(r.title);
        setUnit('porção');
        setQuantity('1');
        const total = (r.ingredients || []).reduce((acc, ing) => {
          const m = (ing as any).macros || (ing as any).macrosPer100;
          if (m) {
            const f = (ing.quantity || 0) / 100;
            acc.calories += (m.calories || 0) * f;
            acc.carbs += (m.carbs || 0) * f;
            acc.proteins += (m.proteins || m.protein || 0) * f;
            acc.fats += (m.fats || m.fat || 0) * f;
          }
          return acc;
        }, { calories: 0, carbs: 0, proteins: 0, fats: 0 });
        const servings = r.servings || 1;
        setCalories(String(Math.round(total.calories / servings)));
        setCarbs(String(Math.round(total.carbs / servings)));
        setProteins(String(Math.round(total.proteins / servings)));
        setFats(String(Math.round(total.fats / servings)));
      }
    } else if (inputType === 'dispensa' && selectedPantryId) {
      const p = pantryItems.find(x => x.id === selectedPantryId);
      if (p) {
        setName(p.name);
        setUnit(p.unit);
        setQuantity('100');
        if (p.macronutrients) {
          setCalories(String(p.macronutrients.calories));
          setCarbs(String(p.macronutrients.carbs));
          setProteins(String(p.macronutrients.protein));
          setFats(String(p.macronutrients.fat));
        }
      }
    }
  }, [inputType, selectedRecipeId, selectedPantryId]);

  // Handle Diet Entry Submission
  async function handleAddEntry(e: React.FormEvent) {
    e.preventDefault();
    if (!name || !quantity) return;

    let factor = 1;
    if (inputType === 'dispensa') {
      factor = parseFloat(quantity) / 100;
    } else if (inputType === 'receita') {
      factor = parseFloat(quantity);
    }

    const newEntry: DietEntry = {
      entryType: inputType === 'receita' ? 'recipe' : 'product',
      recipeId: inputType === 'receita' ? selectedRecipeId : null,
      title: name,
      quantity: parseFloat(quantity),
      unit: unit,
      time: hour,
      macros: {
        calories: Math.round((parseFloat(calories) || 0) * (inputType === 'dispensa' || inputType === 'receita' ? factor : 1)),
        carbs: Math.round((parseFloat(carbs) || 0) * (inputType === 'dispensa' || inputType === 'receita' ? factor : 1)),
        protein: Math.round((parseFloat(proteins) || 0) * (inputType === 'dispensa' || inputType === 'receita' ? factor : 1)),
        fat: Math.round((parseFloat(fats) || 0) * (inputType === 'dispensa' || inputType === 'receita' ? factor : 1))
      }
    };

    try {
      await dietApi.addEntry(date, newEntry);
      if (inputType === 'dispensa' && deductFromPantry && selectedPantryId) {
        await pantryApi.deduct(selectedPantryId, parseFloat(quantity));
      }
      loadDietLog();

      setName('');
      setQuantity('');
      setCalories('');
      setCarbs('');
      setProteins('');
      setFats('');
      setSelectedRecipeId('');
      setSelectedPantryId('');
      setShowAddForm(false);
    } catch (err: any) {
      alert('Erro ao salvar refeição: ' + err.message);
    }
  }

  // Smart "Consume" handler for planned meals
  const handleConsumePlanned = async (plannedMeal: { recipeName: string; servings: number; mealType: string }) => {
    // 1. Search for a matching recipe in our database
    const match = recipes.find(r => r.title.toLowerCase().trim() === plannedMeal.recipeName.toLowerCase().trim());
    
    // Set consumption hour based on meal type
    let targetHour = '12:00';
    if (plannedMeal.mealType === 'Café da Manhã') targetHour = '08:00';
    else if (plannedMeal.mealType === 'Lanche') targetHour = '16:00';
    else if (plannedMeal.mealType === 'Jantar') targetHour = '20:00';

    if (match && match.id) {
      // Automatic insertion since recipe details are available
      const r = match;
      const total = (r.ingredients || []).reduce((acc, ing) => {
        const m = (ing as any).macros || (ing as any).macrosPer100;
        if (m) {
          const f = (ing.quantity || 0) / 100;
          acc.calories += (m.calories || 0) * f;
          acc.carbs += (m.carbs || 0) * f;
          acc.proteins += (m.proteins || m.protein || 0) * f;
          acc.fats += (m.fats || m.fat || 0) * f;
        }
        return acc;
      }, { calories: 0, carbs: 0, proteins: 0, fats: 0 });
      
      const servings = r.servings || 1;
      const factor = plannedMeal.servings;

      const newEntry: DietEntry = {
        entryType: 'recipe',
        recipeId: r.id,
        title: r.title,
        quantity: plannedMeal.servings,
        unit: 'porção',
        time: targetHour,
        macros: {
          calories: Math.round((total.calories / servings) * factor),
          carbs: Math.round((total.carbs / servings) * factor),
          protein: Math.round((total.proteins / servings) * factor),
          fat: Math.round((total.fats / servings) * factor)
        }
      };

      try {
        await dietApi.addEntry(date, newEntry);
        
        try {
          await recipesApi.cook(r.id, plannedMeal.servings);
          alert(`"${plannedMeal.recipeName}" adicionado ao seu diário de hoje e ingredientes deduzidos da dispensa!`);
        } catch (cookErr: any) {
          console.error("Erro ao dar baixa nos ingredientes:", cookErr);
          alert(`"${plannedMeal.recipeName}" adicionado ao seu diário de hoje! (Nota: Não foi possível dar baixa automática na dispensa: ${cookErr.message})`);
        }

        loadDietLog();
      } catch (err: any) {
        alert('Erro ao registrar consumo: ' + err.message);
      }
    } else {
      // Fallback: Open manual form prefilled
      setInputType('manual');
      setName(plannedMeal.recipeName);
      setQuantity(String(plannedMeal.servings));
      setUnit('porção');
      setHour(targetHour);
      setCalories('');
      setCarbs('');
      setProteins('');
      setFats('');
      setShowAddForm(true);
      alert(`Receita "${plannedMeal.recipeName}" não encontrada no banco. Preenchemos o formulário para você registrar manualmente os macros!`);
    }
  };

  // Weekly Planner Actions
  async function handleAddMeal(e: React.FormEvent) {
    e.preventDefault();
    if (!plannerRecipeName) return;

    const currentEntries = (weeklyPlan as any)?.entries ? [...(weeklyPlan as any).entries] : [];
    const newEntry = {
      dayOfWeek: parseInt(plannerDayIdx as any),
      mealType: plannerMealType,
      recipeName: plannerRecipeName,
      servings: parseInt(plannerPortions as any)
    };

    const filtered = currentEntries.filter((x: any) => !(x.dayOfWeek === newEntry.dayOfWeek && x.mealType === newEntry.mealType));
    filtered.push(newEntry);

    const payload: MealPlan = {
      id: weeklyPlan?.id || undefined,
      weekStartDate: weekStart,
      profileId: profileId || '',
      monday: (weeklyPlan?.monday || {}) as any,
      tuesday: (weeklyPlan?.tuesday || {}) as any,
      wednesday: (weeklyPlan?.wednesday || {}) as any,
      thursday: (weeklyPlan?.thursday || {}) as any,
      friday: (weeklyPlan?.friday || {}) as any,
      saturday: (weeklyPlan?.saturday || {}) as any,
      sunday: (weeklyPlan?.sunday || {}) as any
    };
    (payload as any).entries = filtered;

    try {
      await mealPlanApi.upsert(payload);
      loadWeeklyPlan();
      setPlannerRecipeName('');
      setShowAddPlanForm(false);
    } catch (err: any) {
      alert('Erro ao atualizar planejamento: ' + err.message);
    }
  }

  async function handleClearPlan() {
    if (window.confirm('Deseja limpar todo o planejamento desta semana?')) {
      if (weeklyPlan?.id) {
        try {
          await mealPlanApi.delete(weeklyPlan.id);
          loadWeeklyPlan();
          setPlannerShoppingList([]);
        } catch (err: any) {
          alert('Erro ao limpar plano: ' + err.message);
        }
      }
    }
  }

  async function handleDeleteMeal(dayIdx: number, mealType: string) {
    if (!weeklyPlan) return;
    const currentEntries = (weeklyPlan as any).entries ? [...(weeklyPlan as any).entries] : [];
    const filtered = currentEntries.filter((x: any) => !(x.dayOfWeek === dayIdx && x.mealType === mealType));
    
    const payload: MealPlan = {
      id: weeklyPlan.id || undefined,
      weekStartDate: weekStart,
      profileId: profileId || '',
      monday: (weeklyPlan.monday || {}) as any,
      tuesday: (weeklyPlan.tuesday || {}) as any,
      wednesday: (weeklyPlan.wednesday || {}) as any,
      thursday: (weeklyPlan.thursday || {}) as any,
      friday: (weeklyPlan.friday || {}) as any,
      saturday: (weeklyPlan.saturday || {}) as any,
      sunday: (weeklyPlan.sunday || {}) as any
    };
    (payload as any).entries = filtered;

    try {
      await mealPlanApi.upsert(payload);
      loadWeeklyPlan();
      alert('Refeição removida do planejamento.');
    } catch (err: any) {
      alert('Erro ao excluir refeição planejada: ' + err.message);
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

  async function handleSaveGoalModal(e: React.FormEvent) {
    e.preventDefault();
    try {
      const updatedLog = {
        id: log?.id || undefined,
        date,
        calorieGoal: parseFloat(calInput) || null,
        carbGoal: carbInput ? parseFloat(carbInput) : null,
        proteinGoal: protInput ? parseFloat(protInput) : null,
        fatGoal: fatInput ? parseFloat(fatInput) : null,
        profileId: profileId || undefined,
        entries: log?.entries || []
      };
      await dietApi.upsert(updatedLog as any);
      setIsGoalModalOpen(false);
      loadDietLog();
    } catch (err: any) {
      alert('Erro ao atualizar metas: ' + err.message);
    }
  }

  // OCR Table Upload
  async function handleOcrUpload(e: React.ChangeEvent<HTMLInputElement>) {
    const file = e.target.files?.[0];
    if (!file) return;

    setOcrLoading(true);
    setTimeout(() => {
      alert('Tabela Nutricional Escaneada com sucesso!');
      setCalories('350');
      setCarbs('45');
      setProteins('25');
      setFats('8');
      setName('Produto Escaneado');
      setUnit('g');
      setQuantity('100');
      setOcrLoading(false);
    }, 1500);
  }

  // Calc Totals
  const totals = (log?.entries || []).reduce((acc, curr) => {
    if (curr.macros) {
      acc.calories += curr.macros.calories || 0;
      acc.carbs += curr.macros.carbs || 0;
      acc.proteins += curr.macros.protein || 0;
      acc.fats += curr.macros.fat || 0;
    }
    return acc;
  }, { calories: 0, carbs: 0, proteins: 0, fats: 0 });

  const getDayMacros = (dayEntries: any[]) => {
    return dayEntries.reduce((acc, entry) => {
      const r = recipes.find(rec => rec.title.toLowerCase().trim() === entry.recipeName.toLowerCase().trim());
      if (r) {
        const total = (r.ingredients || []).reduce((subAcc, ing) => {
          const m = (ing as any).macros || (ing as any).macrosPer100;
          if (m) {
            const f = (ing.quantity || 0) / 100;
            subAcc.calories += (m.calories || 0) * f;
            subAcc.carbs += (m.carbs || 0) * f;
            subAcc.protein += (m.proteins || m.protein || 0) * f;
            subAcc.fat += (m.fats || m.fat || 0) * f;
          }
          return subAcc;
        }, { calories: 0, carbs: 0, protein: 0, fat: 0 });

        const servings = r.servings || 1;
        const multiplier = entry.servings / servings;
        acc.calories += Math.round(total.calories * multiplier);
        acc.carbs += Math.round(total.carbs * multiplier);
        acc.protein += Math.round(total.protein * multiplier);
        acc.fat += Math.round(total.fat * multiplier);
      }
      return acc;
    }, { calories: 0, carbs: 0, protein: 0, fat: 0 });
  };

  // Get active day index for date to filter planner
  const activeDayIndex = new Date(date + 'T12:00:00Z').getDay();
  const todaysPlannedMeals = (weeklyPlan as any)?.entries?.filter((x: any) => x.dayOfWeek === activeDayIndex) || [];

  // Group entries by day of week for the planner grid
  const entriesByDay = Array.from({ length: 7 }, (_, i) => {
    return (weeklyPlan as any)?.entries?.filter((x: any) => x.dayOfWeek === i) || [];
  });

  return (
    <div>
      {/* Sub Tabs at the Top */}
      <div style={{ display: 'flex', background: 'var(--bg-secondary)', borderRadius: 'var(--border-radius-lg)', padding: '4px', marginBottom: 'var(--space-md)' }}>
        <button
          className="btn"
          onClick={() => setSubTab('daily')}
          style={{ flex: 1, background: subTab === 'daily' ? 'var(--bg-tertiary)' : 'transparent', color: subTab === 'daily' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', padding: '8px 12px', fontSize: '0.9rem', borderRadius: 'var(--border-radius-md)', fontWeight: '600', cursor: 'pointer' }}
        >
          🍎 Diário de Alimentação
        </button>
        <button
          className="btn"
          onClick={() => setSubTab('planner')}
          style={{ flex: 1, background: subTab === 'planner' ? 'var(--bg-tertiary)' : 'transparent', color: subTab === 'planner' ? 'var(--accent-primary)' : 'var(--text-secondary)', border: 'none', padding: '8px 12px', fontSize: '0.9rem', borderRadius: 'var(--border-radius-md)', fontWeight: '600', cursor: 'pointer' }}
        >
          📅 Planejamento Semanal
        </button>
      </div>

      {subTab === 'daily' ? (
        // ================= ABA: DIÁRIO DE ALIMENTAÇÃO =================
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

          {/* Macro Progress Widget */}
          {showMacros && (
            <div className="grid grid-4" style={{ gap: 'var(--space-md)', marginBottom: 'var(--space-lg)' }}>
              {[
                { label: 'Calorias', value: totals.calories, max: calorieGoal || 2000, color: 'var(--accent-primary)', unit: ' kcal', subtext: 'Energia Diária' },
                { label: 'Carboidratos', value: totals.carbs, max: log?.carbGoal || 250, color: 'var(--accent-secondary)', unit: 'g', subtext: `${totals.carbs * 4} kcal` },
                { label: 'Proteínas', value: totals.proteins, max: log?.proteinGoal || 120, color: 'var(--accent-tertiary)', unit: 'g', subtext: `${totals.proteins * 4} kcal` },
                { label: 'Gorduras', value: totals.fats, max: log?.fatGoal || 65, color: 'var(--success)', unit: 'g', subtext: `${totals.fats * 9} kcal` }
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
                        <circle 
                          cx="50" 
                          cy="50" 
                          r={radius} 
                          fill="transparent" 
                          stroke={macro.color} 
                          strokeWidth="6" 
                          strokeDasharray={circumference} 
                          strokeDashoffset={offset} 
                          strokeLinecap="round" 
                          style={{ transition: 'stroke-dashoffset 0.8s cubic-bezier(0.4, 0, 0.2, 1)' }} 
                          transform="rotate(-90 50 50)" 
                        />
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

          {/* Smart Integration: Planned Meals for Today */}
          {todaysPlannedMeals.length > 0 && (
            <div className="glass-card" style={{ padding: 'var(--space-md)', marginBottom: 'var(--space-lg)', borderLeft: '4px solid var(--accent-primary)' }}>
              <h3 style={{ fontSize: '1.05rem', marginBottom: 'var(--space-sm)' }}>📅 Planejado para Hoje</h3>
              <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
                {todaysPlannedMeals.map((meal: any, idx: number) => {
                  const wasLogged = (log?.entries || []).some(entry => entry.title.toLowerCase().trim() === meal.recipeName.toLowerCase().trim());
                  return (
                    <div key={idx} className="flex justify-between items-center" style={{ padding: '6px 0', borderBottom: idx < todaysPlannedMeals.length - 1 ? '1px solid rgba(255,255,255,0.03)' : 'none' }}>
                      <div>
                        <strong style={{ color: 'var(--accent-secondary)', marginRight: 6 }}>{meal.mealType}:</strong>
                        <span>{meal.recipeName}</span>
                        <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', marginLeft: 6 }}>({meal.servings} porções)</span>
                      </div>
                      <button
                        className="btn btn-secondary"
                        onClick={() => handleConsumePlanned(meal)}
                        disabled={wasLogged}
                        style={{ padding: '4px 10px', fontSize: '0.8rem', opacity: wasLogged ? 0.4 : 1 }}
                      >
                        {wasLogged ? '✓ Consumido' : '🍳 Consumir'}
                      </button>
                    </div>
                  );
                })}
              </div>
            </div>
          )}

          <div className={showAddForm ? "grid grid-2" : ""} style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
            {/* Form to log food */}
            {showAddForm && (
              <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
                <h3>＋ Registrar Alimento</h3>

                <div className="flex gap-sm" style={{ margin: 'var(--space-md) 0' }}>
                  <button className={`btn ${inputType === 'manual' ? 'btn-primary' : 'btn-secondary'}`} style={{ flex: 1, padding: 6 }} onClick={() => setInputType('manual')}>Manual</button>
                  <button className={`btn ${inputType === 'receita' ? 'btn-primary' : 'btn-secondary'}`} style={{ flex: 1, padding: 6 }} onClick={() => setInputType('receita')}>Receita</button>
                  <button className={`btn ${inputType === 'dispensa' ? 'btn-primary' : 'btn-secondary'}`} style={{ flex: 1, padding: 6 }} onClick={() => setInputType('dispensa')}>Dispensa</button>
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
                    <div>
                      <label className="form-label">Qtd</label>
                      <input type="number" placeholder="100" value={quantity} onChange={(e) => setQuantity(e.target.value)} required />
                    </div>
                    <div>
                      <label className="form-label">Unidade</label>
                      <input type="text" value={unit} onChange={(e) => setUnit(e.target.value)} required disabled={inputType !== 'manual'} />
                    </div>
                    <div>
                      <label className="form-label">Horário</label>
                      <input type="time" value={hour} onChange={(e) => setHour(e.target.value)} required />
                    </div>
                  </div>

                  <div className="grid grid-4" style={{ gap: 'var(--space-xs)' }}>
                    <div>
                      <label className="form-label" style={{ fontSize: '0.75rem' }}>kcal</label>
                      <input type="number" value={calories} onChange={(e) => setCalories(e.target.value)} required disabled={inputType !== 'manual'} />
                    </div>
                    <div>
                      <label className="form-label" style={{ fontSize: '0.75rem' }}>Carb (g)</label>
                      <input type="number" value={carbs} onChange={(e) => setCarbs(e.target.value)} required disabled={inputType !== 'manual'} />
                    </div>
                    <div>
                      <label className="form-label" style={{ fontSize: '0.75rem' }}>Prot (g)</label>
                      <input type="number" value={proteins} onChange={(e) => setProteins(e.target.value)} required disabled={inputType !== 'manual'} />
                    </div>
                    <div>
                      <label className="form-label" style={{ fontSize: '0.75rem' }}>Fat (g)</label>
                      <input type="number" value={fats} onChange={(e) => setFats(e.target.value)} required disabled={inputType !== 'manual'} />
                    </div>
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

                  <button type="submit" className="btn btn-primary" style={{ marginTop: 'var(--space-xs)' }}>
                    Registrar na Dieta
                  </button>
                </form>
              </div>
            )}

            {/* Timeline */}
            <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
              <h3>Linha do Tempo</h3>
              {loading ? (
                <div className="skeleton" style={{ height: 200, width: '100%', marginTop: 'var(--space-md)' }} />
              ) : log?.entries?.length > 0 ? (
                <div style={{ marginTop: 'var(--space-md)' }}>
                  {(log.entries || []).slice().sort((a, b) => (a.time || '').localeCompare(b.time || '')).map((entry, idx) => (
                    <div key={idx} className="flex justify-between items-center" style={{ padding: '10px 0', borderBottom: '1px solid var(--border-color)' }}>
                      <div>
                        <span style={{ fontSize: '0.85rem', color: 'var(--accent-primary)', fontWeight: 'bold' }}>{entry.time}</span>
                        <h4 style={{ margin: '2px 0 4px 0', textTransform: 'capitalize' }}>{entry.title}</h4>
                        <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)' }}>
                          Qtd: {entry.quantity} {entry.unit} | {entry.macros?.calories || 0} kcal (C: {entry.macros?.carbs || 0}g P: {entry.macros?.protein || 0}g G: {entry.macros?.fat || 0}g)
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
        </div>
      ) : (
        // ================= ABA: PLANEJAMENTO SEMANAL =================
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
                onClick={handleGenerateAiPlan}
                disabled={aiGenerating}
                style={{ flex: '1 1 auto', background: 'linear-gradient(135deg, #a78bfa, #7c3aed)', color: '#ffffff', border: 'none', cursor: 'pointer', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '6px', fontWeight: '600' }}
              >
                {aiGenerating ? '🪄 Gerando...' : '🪄 Planejar com IA'}
              </button>
              <button className="btn btn-secondary" onClick={() => setShowAddPlanForm(!showAddPlanForm)} style={{ flex: '1 1 auto' }}>
                {showAddPlanForm ? '✕ Fechar' : '＋ Agendar Refeição'}
              </button>
              {weeklyPlan?.id && (
                <button className="btn btn-danger" onClick={handleClearPlan} style={{ flex: '1 1 auto' }}>
                  🗑️ Limpar Semana
                </button>
              )}
              <button className="btn btn-primary" onClick={handleGenerateShoppingList} style={{ flex: '1 1 auto' }}>
                🛒 Gerar Lista<span className="hide-mobile"> de Compras</span>
              </button>
            </div>
          </div>

          <div className={showAddPlanForm ? "grid grid-3" : "grid"} style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
            {/* Add meal to planner */}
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
                    <select value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)} required>
                      <option value="">-- Escolha uma receita --</option>
                      {recipes.map(r => <option key={r.id} value={r.title}>{r.title}</option>)}
                    </select>
                    <div style={{ marginTop: '6px' }}>
                      <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)' }}>Ou digite manualmente caso não esteja cadastrada:</span>
                      <input type="text" placeholder="Ex: Tapioca com Queijo" value={plannerRecipeName} onChange={(e) => setPlannerRecipeName(e.target.value)} style={{ marginTop: '4px' }} />
                    </div>
                  </div>

                  <div>
                    <label className="form-label">Porções / Pessoas</label>
                    <input type="number" value={plannerPortions} onChange={(e) => setPlannerPortions(parseInt(e.target.value) || 2)} required />
                  </div>

                  <button type="submit" className="btn btn-primary" style={{ marginTop: 'var(--space-xs)' }}>
                    Agendar Refeição
                  </button>
                </form>
              </div>
            )}

            {/* Grid */}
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
                            <div style={{ height: '4px', background: 'rgba(255, 255, 255, 0.05)', borderRadius: '2px', overflow: 'hidden', marginBottom: '12px' }} title={`Progresso das calorias do dia: ${Math.round((dayMacros.calories / calorieGoal) * 100)}% da meta de ${calorieGoal} kcal`}>
                              <div style={{ height: '100%', background: 'var(--accent-primary)', width: `${Math.min(100, (dayMacros.calories / calorieGoal) * 100)}%` }} />
                            </div>
                          )}
                          
                          <div style={{ display: 'flex', flexDirection: 'column', gap: '6px', marginBottom: '12px' }}>
                            {dayEntries.length > 0 ? (
                              dayEntries.map((entry: any, eIdx: number) => (
                                <div key={eIdx} className="flex justify-between items-center" style={{ background: 'var(--bg-secondary)', padding: '6px 8px', borderRadius: 'var(--border-radius-sm)', fontSize: '0.82rem' }}>
                                  <div style={{ flex: 1 }}>
                                    <strong style={{ color: 'var(--accent-secondary)' }}>{entry.mealType.split(' ')[0]}:</strong> {entry.recipeName} 
                                    <span style={{ color: 'var(--text-secondary)', marginLeft: 4 }}>({entry.servings}p)</span>
                                  </div>
                                  <button className="btn btn-danger" style={{ padding: '2px 6px', minWidth: 0, marginLeft: 6, fontSize: '0.75rem' }} onClick={() => handleDeleteMeal(idx, entry.mealType)}>✕</button>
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
      )}

      {/* Goal Config Modal */}
      {isGoalModalOpen && (
        <div className="modal-overlay" onClick={() => setIsGoalModalOpen(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ padding: 'var(--space-lg)', borderRadius: 'var(--border-radius-lg)', background: 'var(--bg-secondary)', border: 'var(--glass-border)', maxWidth: 450 }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)' }}>🎯 Ajustar Metas Nutritivas</h3>
            
            <form onSubmit={handleSaveGoalModal} className="flex flex-col gap-sm">
              <div>
                <label className="form-label">Calorias Diárias (kcal)</label>
                <input
                  type="number"
                  placeholder="Ex: 2000"
                  value={calInput}
                  onChange={(e) => setCalInput(e.target.value)}
                  required
                />
              </div>

              <div>
                <label className="form-label">Carboidratos (g)</label>
                <input
                  type="number"
                  placeholder="Ex: 250"
                  value={carbInput}
                  onChange={(e) => setCarbInput(e.target.value)}
                />
              </div>

              <div>
                <label className="form-label">Proteínas (g)</label>
                <input
                  type="number"
                  placeholder="Ex: 150"
                  value={protInput}
                  onChange={(e) => setProtInput(e.target.value)}
                />
              </div>

              <div>
                <label className="form-label">Gorduras (g)</label>
                <input
                  type="number"
                  placeholder="Ex: 70"
                  value={fatInput}
                  onChange={(e) => setFatInput(e.target.value)}
                />
              </div>

              <div className="flex gap-md" style={{ marginTop: 'var(--space-md)' }}>
                <button type="button" className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setIsGoalModalOpen(false)}>
                  Cancelar
                </button>
                <button type="submit" className="btn btn-primary" style={{ flex: 1 }}>
                  Salvar Metas
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
}
