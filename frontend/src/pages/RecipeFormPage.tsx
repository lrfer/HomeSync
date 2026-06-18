import { useState, useEffect } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi, pantryApi } from '../services/api';
import { Recipe, PantryItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { RecipeIngredientManager } from '../components/recipes/RecipeIngredientManager';
import { RecipeStepManager } from '../components/recipes/RecipeStepManager';
import { useVoiceDictation } from '../hooks/useVoiceDictation';
import { calcRecipeMacros } from '../utils/macroCalculator';

interface RecipeFormPageProps {
  profileId: string | null;
}

export default function RecipeFormPage({ profileId }: RecipeFormPageProps) {
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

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

  // Ditado de voz custom hook
  const { isRecording, startVoiceRecognition } = useVoiceDictation((resultText) => {
    setDescription(prev => prev ? prev + ' ' + resultText : resultText);
  });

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
      setPrepTime(r.prepTime || 30);
      setServings(r.servings || 2);
      setCategory(r.category || 'Almoço');
      setImageUrl(r.imageUrl || '');
      setTagsInput(r.tags?.join(', ') || '');
      setIngredients(r.ingredients || []);
      setSteps(r.steps?.length ? r.steps : ['']);
      setStepTimers(r.stepTimers?.length ? r.stepTimers : (r.steps?.length ? new Array(r.steps.length).fill(null) : [null]));
      setRecipeMacros(r.macros ? {
        calories: r.macros.calories || 0,
        carbs: r.macros.carbs || 0,
        proteins: r.macros.proteins || 0,
        fats: r.macros.fats || 0
      } : { calories: 0, carbs: 0, proteins: 0, fats: 0 });
    } catch (err: any) {
      alert('Erro ao carregar receita: ' + err.message);
    }
  }

  function updateRecipeMacros() {
    const calculated = calcRecipeMacros(ingredients, servings || 1, servings || 1, pantryItems);
    setRecipeMacros({
      calories: calculated.calories,
      carbs: calculated.carbs,
      proteins: calculated.protein,
      fats: calculated.fat
    });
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
    payload.category = category;
    payload.stepTimers = stepTimers;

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
              onClick={updateRecipeMacros}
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
        <RecipeIngredientManager
          ingredients={ingredients}
          setIngredients={setIngredients}
          pantryItems={pantryItems}
          alert={alert}
        />

        {/* Modo de Preparo */}
        <RecipeStepManager
          steps={steps}
          setSteps={setSteps}
          stepTimers={stepTimers}
          setStepTimers={setStepTimers}
        />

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
