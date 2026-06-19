import { useParams, useNavigate } from 'react-router-dom';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { RecipeIngredientManager } from '../components/recipes/RecipeIngredientManager';
import { RecipeStepManager } from '../components/recipes/RecipeStepManager';
import { Button, Chip } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { useVoiceDictation } from '../hooks/useVoiceDictation';
import { useRecipeForm } from '../hooks/useRecipeForm';

interface RecipeFormPageProps {
  profileId: string | null;
}

export default function RecipeFormPage({ profileId }: RecipeFormPageProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['recipes', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();

  const {
    isEdit,
    title, setTitle,
    description, setDescription,
    prepTime, setPrepTime,
    servings, setServings,
    category, setCategory,
    imageUrl, setImageUrl,
    tagsInput, setTagsInput,
    ingredients, setIngredients,
    steps, setSteps,
    stepTimers, setStepTimers,
    recipeMacros, setRecipeMacros,
    pantryItems,
    existingTags,
    recalcMacros,
    saveRecipe,
  } = useRecipeForm(id, profileId);

  const { isRecording, startVoiceRecognition } = useVoiceDictation((resultText) => {
    setDescription(prev => prev ? prev + ' ' + resultText : resultText);
  });

  async function handleSubmit(e: React.FormEvent) {
    e.preventDefault();
    if (!title) { alert(t('form.titleRequired')); return; }
    try {
      await saveRecipe();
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
            <Button type="button" variant="secondary" style={{ flex: 1 }} onClick={recalcMacros}>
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
