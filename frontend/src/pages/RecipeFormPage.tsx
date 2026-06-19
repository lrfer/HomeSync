import { useState, useEffect } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi, pantryApi } from '../services/api';
import { Recipe, PantryItem } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { RecipeIngredientManager } from '../components/recipes/RecipeIngredientManager';
import { RecipeStepManager } from '../components/recipes/RecipeStepManager';
import { calcRecipeMacros } from '../utils/macroCalculator';
import { Button, Chip } from '../components/ui';
import { useTranslation } from 'react-i18next';

interface RecipeFormPageProps {
  profileId: string | null;
}

export default function RecipeFormPage({ profileId }: RecipeFormPageProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['recipes', 'common']);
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
      alert(t('form.loadError') + err.message);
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
      alert(t('form.titleRequired'));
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
      alert(t('form.saveError') + err.message);
    }
  }

  return (
    <div style={{ maxWidth: 800, margin: '0 auto' }}>
      <h1 className="section-title">
        <span className="text-gradient">{isEdit ? t('form.editTitle') : t('form.newTitle')}</span>
      </h1>

      <form onSubmit={handleSubmit} className="flex flex-col gap-lg">
        {/* Info Geral */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3 style={{ marginBottom: 'var(--space-md)' }}>{t('form.general')}</h3>
          <div className="flex flex-col gap-sm">
            <div>
              <label className="form-label">{t('form.recipeTitleLabel')}</label>
              <input
                type="text"
                placeholder={t('form.recipeTitlePlaceholder')}
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                required
              />
            </div>
            <div>
              <div className="flex justify-between items-center">
                <label className="form-label">{t('form.descLabel')}</label>
                <Button
                  type="button"
                  variant={isRecording ? 'danger' : 'secondary'}
                  size="sm"
                  onClick={startVoiceRecognition}
                >
                  {isRecording ? t('form.dictationListening') : t('form.dictationStart')}
                </Button>
              </div>
              <textarea
                rows={3}
                placeholder={t('form.descPlaceholder')}
                value={description}
                onChange={(e) => setDescription(e.target.value)}
              />
            </div>

            <div className="grid grid-3" style={{ gap: 'var(--space-md)' }}>
              <div>
                <label className="form-label">{t('form.prepTimeLabel')}</label>
                <input
                  type="number"
                  value={prepTime}
                  onChange={(e) => setPrepTime(parseInt(e.target.value) || 0)}
                />
              </div>
              <div>
                <label className="form-label">{t('form.servingsLabel')}</label>
                <input
                  type="number"
                  value={servings}
                  onChange={(e) => setServings(parseInt(e.target.value) || 0)}
                />
              </div>
              <div>
                <label className="form-label">{t('form.categoryLabel')}</label>
                <select value={category} onChange={(e) => setCategory(e.target.value)}>
                  <option value="Café da Manhã">{t('form.catBreakfast')}</option>
                  <option value="Almoço">{t('form.catLunch')}</option>
                  <option value="Jantar">{t('form.catDinner')}</option>
                  <option value="Lanche">{t('form.catSnack')}</option>
                  <option value="Sobremesa">{t('form.catDessert')}</option>
                  <option value="Bebidas">{t('form.catDrinks')}</option>
                </select>
              </div>
            </div>

            <div>
              <label className="form-label">{t('form.imgUrlLabel')}</label>
              <input
                type="text"
                placeholder={t('form.imgUrlPlaceholder')}
                value={imageUrl}
                onChange={(e) => setImageUrl(e.target.value)}
              />
            </div>

            <div>
              <label className="form-label">{t('form.tagsLabel')}</label>
              <input
                type="text"
                placeholder={t('form.tagsPlaceholder')}
                value={tagsInput}
                onChange={(e) => setTagsInput(e.target.value)}
              />
              {existingTags.length > 0 && (
                <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginTop: 8 }}>
                  <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', alignSelf: 'center', marginRight: 4 }}>{t('form.suggestions')}</span>
                  {existingTags.map(tag => {
                    const currentTags = tagsInput.split(',').map(t => t.trim().toLowerCase()).filter(Boolean);
                    const isSelected = currentTags.includes(tag.toLowerCase());
                    return (
                      <Chip
                        key={tag}
                        variant="option"
                        selected={isSelected}
                        type="button"
                        onClick={() => {
                          const list = tagsInput.split(',').map(t => t.trim()).filter(Boolean);
                          if (isSelected) {
                            setTagsInput(list.filter(t => t.toLowerCase() !== tag.toLowerCase()).join(', '));
                          } else {
                            list.push(tag);
                            setTagsInput(list.join(', '));
                          }
                        }}
                      >
                        {tag} {isSelected ? '✓' : '＋'}
                      </Chip>
                    );
                  })}
                </div>
              )}
            </div>
          </div>
        </div>

        {/* Informações Nutricionais / Macros da Receita */}
        <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
          <h3 style={{ marginBottom: 'var(--space-md)' }}>{t('form.nutritionInfo')}</h3>
          
          <div className="grid grid-4" style={{ gap: 'var(--space-xs)' }}>
            <div>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>{t('form.kcalLabel')}</label>
              <input
                type="number"
                value={recipeMacros.calories}
                onChange={(e) => setRecipeMacros({ ...recipeMacros, calories: parseInt(e.target.value) || 0 })}
              />
            </div>
            <div>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>{t('form.carbsLabel')}</label>
              <input
                type="number"
                value={recipeMacros.carbs}
                onChange={(e) => setRecipeMacros({ ...recipeMacros, carbs: parseInt(e.target.value) || 0 })}
              />
            </div>
            <div>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>{t('form.proteinsLabel')}</label>
              <input
                type="number"
                value={recipeMacros.proteins}
                onChange={(e) => setRecipeMacros({ ...recipeMacros, proteins: parseInt(e.target.value) || 0 })}
              />
            </div>
            <div>
              <label className="form-label" style={{ fontSize: '0.75rem' }}>{t('form.fatsLabel')}</label>
              <input
                type="number"
                value={recipeMacros.fats}
                onChange={(e) => setRecipeMacros({ ...recipeMacros, fats: parseInt(e.target.value) || 0 })}
              />
            </div>
          </div>

          <div style={{ marginTop: 'var(--space-sm)', display: 'flex', gap: 'var(--space-sm)' }}>
            <Button type="button" variant="secondary" style={{ flex: 1 }} onClick={updateRecipeMacros}>
              {t('form.calcFromIngredients')}
            </Button>
          </div>

          {(() => {
            const totalGrams = (recipeMacros.carbs || 0) + (recipeMacros.proteins || 0) + (recipeMacros.fats || 0);
            const pCarbs = totalGrams > 0 ? ((recipeMacros.carbs || 0) / totalGrams) * 100 : 0;
            const pProt = totalGrams > 0 ? ((recipeMacros.proteins || 0) / totalGrams) * 100 : 0;
            const pFat = totalGrams > 0 ? ((recipeMacros.fats || 0) / totalGrams) * 100 : 0;
            
            if (totalGrams === 0) return null;
            return (
              <div style={{ marginTop: 'var(--space-md)', borderTop: '1px solid var(--border-color)', paddingTop: 12 }}>
                <label className="form-label" style={{ marginBottom: 8, fontWeight: '600' }}>{t('form.nutritionProportion')}</label>
                <div style={{ display: 'flex', height: 14, borderRadius: 7, overflow: 'hidden', background: 'var(--bg-secondary)' }}>
                  {pCarbs > 0 && <div style={{ width: `${pCarbs}%`, background: 'var(--accent-secondary)' }} title={`Carbs: ${pCarbs.toFixed(0)}%`} />}
                  {pProt > 0 && <div style={{ width: `${pProt}%`, background: 'var(--accent-success)' }} title={`Proteins: ${pProt.toFixed(0)}%`} />}
                  {pFat > 0 && <div style={{ width: `${pFat}%`, background: 'var(--accent-primary)' }} title={`Fats: ${pFat.toFixed(0)}%`} />}
                </div>
                <div style={{ display: 'flex', justifyContent: 'space-between', fontSize: '0.75rem', marginTop: 6, color: 'var(--text-secondary)' }}>
                  <span>{t('form.propCarbs', { p: pCarbs.toFixed(0) })}</span>
                  <span>{t('form.propProteins', { p: pProt.toFixed(0) })}</span>
                  <span>{t('form.propFats', { p: pFat.toFixed(0) })}</span>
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
          <Button type="button" variant="secondary" onClick={() => navigate('/')}>{t('form.cancel')}</Button>
          <Button type="submit" variant="primary">{t('form.saveBtn')}</Button>
        </div>
      </form>
    </div>
  );
}
