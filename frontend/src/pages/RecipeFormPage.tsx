import { useState, useEffect } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi, pantryApi } from '../services/api';
import { conversions } from '../services/conversions';
import { Recipe, PantryItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { AutocompleteInput } from '../components/AutocompleteInput';

interface RecipeFormPageProps {
  profileId: string | null;
}

export default function RecipeFormPage({ profileId }: RecipeFormPageProps) {
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => {
    if (msg.toLowerCase().includes('erro') || msg.toLowerCase().includes('falha') || msg.toLowerCase().includes('não')) {
      showSnackbar(msg, 'error');
    } else if (msg.toLowerCase().includes('sucesso') || msg.toLowerCase().includes('salv')) {
      showSnackbar(msg, 'success');
    } else {
      showSnackbar(msg, 'info');
    }
  };

  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const isEdit = !!id;

  const [title, setTitle] = useState('');
  const [description, setDescription] = useState('');
  const [prepTime, setPrepTime] = useState<number>(30);
  const [servings, setServings] = useState<number>(2);
  const [category, setCategory] = useState('Almoço');
  const [imageUrl, setImageUrl] = useState('');
  const [tagsInput, setTagsInput] = useState('');
  const [ingredients, setIngredients] = useState<any[]>([]);
  const [steps, setSteps] = useState<string[]>(['']);
  const [stepTimers, setStepTimers] = useState<(number | null)[]>([null]);
  const [recipeMacros, setRecipeMacros] = useState({ calories: 0, carbs: 0, proteins: 0, fats: 0 });
  const [pantryItems, setPantryItems] = useState<PantryItem[]>([]);
  const [existingTags, setExistingTags] = useState<string[]>([]);
  
  // Ingrediente temporário
  const [ingName, setIngName] = useState('');
  const [ingQty, setIngQty] = useState('');
  const [ingUnit, setIngUnit] = useState('g');
  const [ingCost, setIngCost] = useState('');
  const [ingSubs, setIngSubs] = useState('');
  const [ingMacros, setIngMacros] = useState<any>({ calories: 0, carbs: 0, proteins: 0, fats: 0 });
  const [showMacroForm, setShowMacroForm] = useState(false);

  // Ditado de voz
  const [isRecording, setIsRecording] = useState(false);

  useEffect(() => {
    loadPantry();
    loadExistingTags();
    if (isEdit) {
      loadRecipe();
    }
  }, [id, profileId]);

  async function loadPantry() {
    try {
      const data = await pantryApi.getAll();
      setPantryItems(data || []);
    } catch (err) {
      console.error(err);
    }
  }

  async function loadExistingTags() {
    try {
      const all = await recipesApi.getAll();
      const tagsSet = new Set<string>(['Proteico', 'Sem Glúten', 'Low Carb', 'Vegano', 'Vegetariano', 'Rápido', 'Fácil', 'Fit', 'Sobremesa']);
      all.forEach(r => {
        r.tags?.forEach(t => {
          if (t) tagsSet.add(t);
        });
      });
      setExistingTags(Array.from(tagsSet));
    } catch (err) {
      console.error(err);
    }
  }

  async function loadRecipe() {
    if (!id) return;
    try {
      const r = await recipesApi.getById(id);
      setTitle(r.title || '');
      setDescription(r.description || '');
      setPrepTime(r.prepTimeMinutes || 30);
      setServings(r.servings || 2);
      setCategory((r as any).category || 'Almoço');
      setImageUrl(r.imageUrl || '');
      setTagsInput(r.tags?.join(', ') || '');
      setIngredients(r.ingredients || []);
      setSteps(r.instructions?.length ? r.instructions : ['']);
      setStepTimers((r as any).stepTimers?.length ? (r as any).stepTimers : (r.instructions?.length ? new Array(r.instructions.length).fill(null) : [null]));
      setRecipeMacros(r.macronutrients ? {
        calories: r.macronutrients.calories || 0,
        carbs: r.macronutrients.carbs || 0,
        proteins: r.macronutrients.protein || 0,
        fats: r.macronutrients.fat || 0
      } : { calories: 0, carbs: 0, proteins: 0, fats: 0 });
    } catch (err: any) {
      alert('Erro ao carregar receita: ' + err.message);
    }
  }

  function calculateRecipeMacros() {
    let totalCalories = 0;
    let totalCarbs = 0;
    let totalProteins = 0;
    let totalFats = 0;

    ingredients.forEach(ing => {
      let m = ing.macros || ing.macrosPer100;
      if (!m || (m.calories === 0 && m.carbs === 0 && m.proteins === 0 && m.fats === 0)) {
        const matchPantry = pantryItems.find(p => p.name.toLowerCase().trim() === (ing.name || '').toLowerCase().trim());
        if (matchPantry && matchPantry.macronutrients) {
          m = {
            calories: matchPantry.macronutrients.calories,
            carbs: matchPantry.macronutrients.carbs,
            proteins: matchPantry.macronutrients.protein,
            fats: matchPantry.macronutrients.fat
          };
        }
      }

      if (m) {
        const factor = (ing.unit === 'g' || ing.unit === 'ml') ? (ing.quantity / 100) : ing.quantity;
        totalCalories += (m.calories || 0) * factor;
        totalCarbs += (m.carbs || 0) * factor;
        totalProteins += (m.proteins || m.protein || 0) * factor;
        totalFats += (m.fats || m.fat || 0) * factor;
      }
    });

    setRecipeMacros({
      calories: Math.round(totalCalories),
      carbs: Math.round(totalCarbs),
      proteins: Math.round(totalProteins),
      fats: Math.round(totalFats)
    });
  }

  function getEstimatedRecipeCost() {
    let total = 0;
    ingredients.forEach(ing => {
      if (ing.estimatedCost > 0) {
        total += ing.estimatedCost;
      } else {
        const matchPantry = pantryItems.find(p => p.name.toLowerCase().trim() === (ing.name || '').toLowerCase().trim());
        const priceVal = matchPantry && matchPantry.price;
        const qtyVal = matchPantry && matchPantry.quantity;
        if (matchPantry && priceVal && qtyVal && qtyVal > 0) {
          const unitPrice = priceVal / qtyVal;
          total += ing.quantity * unitPrice;
        }
      }
    });
    return total;
  }

  // Preenche macros base do ingrediente de acordo com conversões pré-definidas se disponível
  useEffect(() => {
    const cleanName = ingName.toLowerCase().trim();
    if (conversions[cleanName]) {
      const info = conversions[cleanName];
      setIngUnit(info.baseUnit);
      if ((info as any).macrosPer100g) {
        setIngMacros((info as any).macrosPer100g);
      }
    }
  }, [ingName]);

  function handleAddIngredient() {
    if (!ingName || !ingQty) {
      alert('Preencha pelo menos Nome e Quantidade do ingrediente.');
      return;
    }

    const newIng = {
      name: ingName.trim(),
      quantity: parseFloat(ingQty),
      unit: ingUnit,
      estimatedCost: ingCost ? parseFloat(ingCost) : 0,
      substitutes: ingSubs ? ingSubs.split(',').map(s => s.trim()).filter(Boolean) : [],
      macros: showMacroForm ? {
        calories: parseFloat(ingMacros.calories) || 0,
        carbs: parseFloat(ingMacros.carbs) || 0,
        proteins: parseFloat(ingMacros.proteins) || 0,
        fats: parseFloat(ingMacros.fats) || 0
      } : { ...ingMacros }
    };

    setIngredients([...ingredients, newIng]);
    setIngName('');
    setIngQty('');
    setIngCost('');
    setIngSubs('');
    setIngMacros({ calories: 0, carbs: 0, proteins: 0, fats: 0 });
    setShowMacroForm(false);
  }

  function handleRemoveIngredient(index: number) {
    setIngredients(ingredients.filter((_, i) => i !== index));
  }

  function handleAddStep() {
    setSteps([...steps, '']);
    setStepTimers([...stepTimers, null]);
  }

  const handleStepChange = (index: number, val: string) => {
    const nextSteps = [...steps];
    nextSteps[index] = val;
    setSteps(nextSteps);
  };

  const handleStepTimerChange = (index: number, val: number | null) => {
    const nextTimers = [...stepTimers];
    nextTimers[index] = val;
    setStepTimers(nextTimers);
  };

  function handleRemoveStep(index: number) {
    if (steps.length === 1) return;
    setSteps(steps.filter((_, i) => i !== index));
    setStepTimers(stepTimers.filter((_, i) => i !== index));
  }

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!title) {
      alert('Por favor, informe o título da receita.');
      return;
    }

    const payload: Recipe = {
      title,
      description,
      prepTimeMinutes: prepTime || 0,
      servings: servings || 1,
      ingredients,
      instructions: steps.map(s => s.trim()).filter(Boolean),
      imageUrl,
      tags: tagsInput ? tagsInput.split(',').map(t => t.trim()).filter(Boolean) : [],
      macronutrients: {
        calories: recipeMacros.calories,
        carbs: recipeMacros.carbs,
        fat: recipeMacros.fats,
        protein: recipeMacros.proteins
      },
      profileId: profileId || undefined
    };
    (payload as any).category = category;
    (payload as any).stepTimers = stepTimers;

    try {
      if (isEdit && id) {
        await recipesApi.update(id, payload);
      } else {
        await recipesApi.create(payload);
      }
      navigate('/');
    } catch (err: any) {
      alert('Erro ao salvar receita: ' + err.message);
    }
  }

  // Ditado de voz simplificado
  function startVoiceRecognition() {
    const SpeechRecognition = (window as any).SpeechRecognition || (window as any).webkitSpeechRecognition;
    if (!SpeechRecognition) {
      alert('Seu navegador não suporta reconhecimento de voz.');
      return;
    }
    const rec = new SpeechRecognition();
    rec.lang = 'pt-BR';
    rec.interimResults = false;
    rec.maxAlternatives = 1;

    rec.onstart = () => setIsRecording(true);
    rec.onend = () => setIsRecording(false);
    rec.onerror = (e: any) => {
      console.error(e);
      setIsRecording(false);
    };
    rec.onresult = (e: any) => {
      const resultText = e.results[0][0].transcript;
      setDescription(prev => prev ? prev + ' ' + resultText : resultText);
    };
    rec.start();
  }

  return (
    <div style={{ maxWidth: 800, margin: '0 auto' }}>
      <h1 className="section-title">
        <span className="text-gradient">{isEdit ? 'Editar Receita' : 'Nova Receita'}</span>
      </h1>

      <form onSubmit={handleSubmit} className="flex flex-col gap-lg">
        {/* Info Geral */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3 style={{ marginBottom: 'var(--space-md)' }}>Geral</h3>
          <div className="flex flex-col gap-sm">
            <div>
              <label className="form-label">Título da Receita *</label>
              <input
                type="text"
                placeholder="Ex: Strogonoff de Frango Fit"
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                required
              />
            </div>
            <div>
              <div className="flex justify-between items-center">
                <label className="form-label">Descrição</label>
                <button
                  type="button"
                  className={`btn ${isRecording ? 'btn-danger' : 'btn-secondary'}`}
                  style={{ padding: '4px 8px', fontSize: '0.8rem' }}
                  onClick={startVoiceRecognition}
                >
                  {isRecording ? '🎙️ Ouvindo...' : '🎙️ Ditado por Voz'}
                </button>
              </div>
              <textarea
                rows={3}
                placeholder="Fale ou digite algo sobre a receita..."
                value={description}
                onChange={(e) => setDescription(e.target.value)}
              />
            </div>

            <div className="grid grid-3" style={{ gap: 'var(--space-md)' }}>
              <div>
                <label className="form-label">Tempo de Preparo (min)</label>
                <input
                  type="number"
                  value={prepTime}
                  onChange={(e) => setPrepTime(parseInt(e.target.value) || 0)}
                />
              </div>
              <div>
                <label className="form-label">Porções</label>
                <input
                  type="number"
                  value={servings}
                  onChange={(e) => setServings(parseInt(e.target.value) || 0)}
                />
              </div>
              <div>
                <label className="form-label">Categoria</label>
                <select value={category} onChange={(e) => setCategory(e.target.value)}>
                  <option value="Café da Manhã">Café da Manhã</option>
                  <option value="Almoço">Almoço</option>
                  <option value="Jantar">Jantar</option>
                  <option value="Lanche">Lanche</option>
                  <option value="Sobremesa">Sobremesa</option>
                  <option value="Bebidas">Bebidas</option>
                </select>
              </div>
            </div>

            <div>
              <label className="form-label">URL da Imagem</label>
              <input
                type="text"
                placeholder="https://exemplo.com/imagem.jpg"
                value={imageUrl}
                onChange={(e) => setImageUrl(e.target.value)}
              />
            </div>

            <div>
              <label className="form-label">Tags (separadas por vírgula)</label>
              <input
                type="text"
                placeholder="Ex: Proteico, Sem Glúten, Low Carb"
                value={tagsInput}
                onChange={(e) => setTagsInput(e.target.value)}
              />
              {existingTags.length > 0 && (
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginTop: 8 }}>
                  <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', alignSelf: 'center', marginRight: 4 }}>Sugestões:</span>
                  {existingTags.map(tag => {
                    const currentTags = tagsInput.split(',').map(t => t.trim().toLowerCase()).filter(Boolean);
                    const isSelected = currentTags.includes(tag.toLowerCase());
                    return (
                      <span
                        key={tag}
                        onClick={() => {
                          const list = tagsInput.split(',').map(t => t.trim()).filter(Boolean);
                          if (isSelected) {
                            const updated = list.filter(t => t.toLowerCase() !== tag.toLowerCase());
                            setTagsInput(updated.join(', '));
                          } else {
                            list.push(tag);
                            setTagsInput(list.join(', '));
                          }
                        }}
                        style={{
                          fontSize: '0.72rem',
                          padding: '3px 8px',
                          borderRadius: 12,
                          background: isSelected ? 'var(--accent-primary)' : 'var(--bg-secondary)',
                          color: isSelected ? '#fff' : 'var(--text-secondary)',
                          cursor: 'pointer',
                          border: isSelected ? '1px solid var(--accent-primary)' : '1px solid var(--border-color)',
                          transition: 'all 0.2s',
                          userSelect: 'none'
                        }}
                      >
                        {tag} {isSelected ? '✓' : '＋'}
                      </span>
                    );
                  })}
                </div>
              )}
            </div>
          </div>
        </div>

        {/* Informações Nutricionais / Macros da Receita */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3 style={{ marginBottom: 'var(--space-md)' }}>Informação Nutricional da Receita</h3>
          
          <div className="grid grid-4" style={{ gap: 'var(--space-xs)' }}>
            <div>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>kcal</label>
              <input
                type="number"
                value={recipeMacros.calories}
                onChange={(e) => setRecipeMacros({ ...recipeMacros, calories: parseInt(e.target.value) || 0 })}
              />
            </div>
            <div>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>Carboidratos (g)</label>
              <input
                type="number"
                value={recipeMacros.carbs}
                onChange={(e) => setRecipeMacros({ ...recipeMacros, carbs: parseInt(e.target.value) || 0 })}
              />
            </div>
            <div>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>Proteínas (g)</label>
              <input
                type="number"
                value={recipeMacros.proteins}
                onChange={(e) => setRecipeMacros({ ...recipeMacros, proteins: parseInt(e.target.value) || 0 })}
              />
            </div>
            <div>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>Gorduras (g)</label>
              <input
                type="number"
                value={recipeMacros.fats}
                onChange={(e) => setRecipeMacros({ ...recipeMacros, fats: parseInt(e.target.value) || 0 })}
              />
            </div>
          </div>

          <div style={{ marginTop: 'var(--space-sm)', display: 'flex', gap: 'var(--space-sm)' }}>
            <button
              type="button"
              className="btn btn-secondary"
              style={{ fontSize: '0.85rem', flex: 1 }}
              onClick={calculateRecipeMacros}
            >
              🔄 Calcular dos Ingredientes
            </button>
          </div>

          {(() => {
            const totalGrams = (recipeMacros.carbs || 0) + (recipeMacros.proteins || 0) + (recipeMacros.fats || 0);
            const pCarbs = totalGrams > 0 ? ((recipeMacros.carbs || 0) / totalGrams) * 100 : 0;
            const pProt = totalGrams > 0 ? ((recipeMacros.proteins || 0) / totalGrams) * 100 : 0;
            const pFat = totalGrams > 0 ? ((recipeMacros.fats || 0) / totalGrams) * 100 : 0;
            
            if (totalGrams === 0) return null;
            return (
              <div style={{ marginTop: 'var(--space-md)', borderTop: '1px solid var(--border-color)', paddingTop: 12 }}>
                <label className="form-label" style={{ marginBottom: 8, fontWeight: '600' }}>Proporção Nutricional das Calorias</label>
                <div style={{ display: 'flex', height: 14, borderRadius: 7, overflow: 'hidden', background: 'var(--bg-secondary)' }}>
                  {pCarbs > 0 && <div style={{ width: `${pCarbs}%`, background: 'var(--accent-secondary)' }} title={`Carboidratos: ${pCarbs.toFixed(0)}%`} />}
                  {pProt > 0 && <div style={{ width: `${pProt}%`, background: 'var(--accent-success)' }} title={`Proteínas: ${pProt.toFixed(0)}%`} />}
                  {pFat > 0 && <div style={{ width: `${pFat}%`, background: 'var(--accent-primary)' }} title={`Gorduras: ${pFat.toFixed(0)}%`} />}
                </div>
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '0.75rem', marginTop: 6, color: 'var(--text-secondary)' }}>
                  <span>🍞 Carbos: {pCarbs.toFixed(0)}%</span>
                  <span>💪 Proteínas: {pProt.toFixed(0)}%</span>
                  <span>🥑 Gorduras: {pFat.toFixed(0)}%</span>
                </div>
              </div>
            );
          })()}
        </div>

        {/* Ingredientes */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3 style={{ marginBottom: 'var(--space-md)' }}>Ingredientes</h3>

          {ingredients.length > 0 && (
            <>
              <ul style={{ listStyle: 'none', padding: 0, marginBottom: 'var(--space-md)' }}>
                {ingredients.map((ing, idx) => (
                  <li key={idx} className="flex justify-between items-center" style={{ padding: '8px 0', borderBottom: '1px solid var(--border-color)' }}>
                    <div>
                      <strong>{ing.quantity} {ing.unit}</strong> {ing.name}
                      {ing.estimatedCost > 0 && <span style={{ color: 'var(--accent-success)', marginLeft: 8 }}>(R$ {ing.estimatedCost.toFixed(2).replace('.', ',')})</span>}
                      {ing.substitutes?.length > 0 && <span style={{ color: 'var(--text-secondary)', fontSize: '0.8rem', marginLeft: 8 }}>(Sub: {ing.substitutes.join(', ')})</span>}
                    </div>
                    <button type="button" className="btn btn-danger" style={{ padding: '4px 8px' }} onClick={() => handleRemoveIngredient(idx)}>✕</button>
                  </li>
                ))}
              </ul>
              <div className="flex justify-between items-center" style={{ margin: 'var(--space-md) 0', padding: '10px 0', borderTop: '1px dashed var(--border-color)', fontWeight: 'bold' }}>
                <span>Custo Estimado da Receita:</span>
                <span style={{ color: 'var(--accent-success)', fontSize: '1.1rem' }}>R$ {getEstimatedRecipeCost().toFixed(2).replace('.', ',')}</span>
              </div>
            </>
          )}

          <div className="flex flex-col gap-sm" style={{ background: 'var(--bg-secondary)', padding: 'var(--space-sm)', borderRadius: 'var(--border-radius-md)' }}>
            <div className="grid grid-3" style={{ gap: 'var(--space-sm)' }}>
              <div>
                <label className="form-label">Nome do Ingrediente</label>
                <AutocompleteInput
                  value={ingName}
                  onChange={setIngName}
                  onSelectSuggestion={(selectedName, predictedUnit) => {
                    setIngName(selectedName);
                    if (predictedUnit) {
                      setIngUnit(predictedUnit);
                    }
                  }}
                  placeholder="Ex: Leite"
                  context="recipe"
                />
              </div>
              <div>
                <label className="form-label">Qtd</label>
                <input
                  type="number"
                  placeholder="100"
                  value={ingQty}
                  onChange={(e) => setIngQty(e.target.value)}
                />
              </div>
              <div>
                <label className="form-label">Unidade</label>
                <select value={ingUnit} onChange={(e) => setIngUnit(e.target.value)}>
                  <option value="g">g</option>
                  <option value="ml">ml</option>
                  <option value="unidade">unidade(s)</option>
                  <option value="colher de sopa">colher(es) de sopa</option>
                  <option value="xícara">xícara(s)</option>
                </select>
              </div>
            </div>

            <div className="grid grid-2" style={{ gap: 'var(--space-sm)' }}>
              <div>
                <label className="form-label">Custo Estimado (R$)</label>
                <input
                  type="number"
                  step="0.01"
                  placeholder="0.00"
                  value={ingCost}
                  onChange={(e) => setIngCost(e.target.value)}
                />
              </div>
              <div>
                <label className="form-label">Substitutos (vírgula)</label>
                <input
                  type="text"
                  placeholder="Ex: Bebida de soja, Aveia"
                  value={ingSubs}
                  onChange={(e) => setIngSubs(e.target.value)}
                />
              </div>
            </div>

            {/* Macros Form */}
            <div>
              <button
                type="button"
                className="btn btn-secondary"
                style={{ fontSize: '0.8rem', padding: '4px 8px' }}
                onClick={() => setShowMacroForm(!showMacroForm)}
              >
                {showMacroForm ? 'Ocultar Macros' : 'Editar Macros (por 100g / 100ml / unid)'}
              </button>

              {(showMacroForm || ingMacros.calories > 0) && (
                <div className="grid grid-4" style={{ gap: 'var(--space-xs)', marginTop: 'var(--space-sm)' }}>
                  <div>
                    <label className="form-label" style={{ fontSize: '0.75rem' }}>kcal</label>
                    <input
                      type="number"
                      value={ingMacros.calories}
                      onChange={(e) => setIngMacros({ ...ingMacros, calories: e.target.value })}
                    />
                  </div>
                  <div>
                    <label className="form-label" style={{ fontSize: '0.75rem' }}>Carbos (g)</label>
                    <input
                      type="number"
                      value={ingMacros.carbs}
                      onChange={(e) => setIngMacros({ ...ingMacros, carbs: e.target.value })}
                    />
                  </div>
                  <div>
                    <label className="form-label" style={{ fontSize: '0.75rem' }}>Proteínas (g)</label>
                    <input
                      type="number"
                      value={ingMacros.proteins}
                      onChange={(e) => setIngMacros({ ...ingMacros, proteins: e.target.value })}
                    />
                  </div>
                  <div>
                    <label className="form-label" style={{ fontSize: '0.75rem' }}>Gorduras (g)</label>
                    <input
                      type="number"
                      value={ingMacros.fats}
                      onChange={(e) => setIngMacros({ ...ingMacros, fats: e.target.value })}
                    />
                  </div>
                </div>
              )}
            </div>

            <button
              type="button"
              className="btn btn-primary"
              style={{ marginTop: 'var(--space-xs)' }}
              onClick={handleAddIngredient}
            >
              ＋ Adicionar Ingrediente
            </button>
          </div>
        </div>

        {/* Modo de Preparo */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3 style={{ marginBottom: 'var(--space-md)' }}>Modo de Preparo</h3>

          <div className="flex flex-col gap-sm">
            {steps.map((step, idx) => (
              <div key={idx} className="flex gap-sm items-start" style={{ marginBottom: 'var(--space-xs)' }}>
                <span style={{ fontWeight: 'bold', marginTop: 10 }}>{idx + 1}.</span>
                <textarea
                  rows={2}
                  style={{ flex: 1 }}
                  placeholder={`Passo ${idx + 1}...`}
                  value={step}
                  onChange={(e) => handleStepChange(idx, e.target.value)}
                />
                <div style={{ width: 110, display: 'flex', flexDirection: 'column' }}>
                  <label className="form-label" style={{ fontSize: '0.65rem', marginBottom: 4, letterSpacing: '0.5px' }}>⏱️ Timer (min)</label>
                  <input
                    type="number"
                    placeholder="Nenhum"
                    value={stepTimers[idx] !== null && stepTimers[idx] !== undefined ? Math.round(stepTimers[idx]! / 60) : ''}
                    onChange={(e) => {
                      const mins = e.target.value ? parseFloat(e.target.value) : null;
                      handleStepTimerChange(idx, mins !== null ? mins * 60 : null);
                    }}
                    style={{
                      padding: '10px 12px',
                      fontSize: '0.85rem',
                      background: 'var(--bg-tertiary)',
                      border: '1px solid rgba(255, 255, 255, 0.08)',
                      borderRadius: 'var(--border-radius-md)',
                      color: 'var(--text-primary)',
                      outline: 'none',
                      transition: 'all 0.2s ease'
                    }}
                    onFocus={(e) => e.target.style.borderColor = 'var(--accent-primary)'}
                    onBlur={(e) => e.target.style.borderColor = 'rgba(255, 255, 255, 0.08)'}
                  />
                </div>
                <button
                  type="button"
                  className="btn btn-danger"
                  style={{ padding: '12px 14px', marginTop: 22 }}
                  onClick={() => handleRemoveStep(idx)}
                >
                  ✕
                </button>
              </div>
            ))}
            <button
              type="button"
              className="btn btn-secondary"
              onClick={handleAddStep}
            >
              ＋ Adicionar Passo
            </button>
          </div>
        </div>

        <div className="flex justify-end gap-md">
          <button type="button" className="btn btn-secondary" onClick={() => navigate('/')}>
            Cancelar
          </button>
          <button type="submit" className="btn btn-primary">
            Salvar Receita
          </button>
        </div>
      </form>
    </div>
  );
}
