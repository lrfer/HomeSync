import { useParams, useNavigate } from 'react-router-dom';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { getErrorMessage } from '../utils/getErrorMessage';
import { RecipeIngredientManager } from '../components/recipes/RecipeIngredientManager';
import { RecipeStepManager } from '../components/recipes/RecipeStepManager';
import { Button, Chip } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { useVoiceDictation } from '../hooks/useVoiceDictation';
import { useRecipeForm } from '../hooks/useRecipeForm';
import { useForm, Controller } from 'react-hook-form';
import { useEffect } from 'react';

interface RecipeFormPageProps {
  profileId: string | null;
}

type RecipeFormInputs = {
  title: string;
  description: string;
  prepTime: number;
  servings: number;
  category: string;
  imageUrl: string;
  tagsInput: string;
  recipeMacros: {
    calories: number;
    carbs: number;
    proteins: number;
    fats: number;
  };
};

export default function RecipeFormPage({ profileId }: RecipeFormPageProps) {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['recipes', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();

  const {
    isEdit,
    title: initialTitle, setTitle: setInitialTitle, // We just use useRecipeForm to fetch data now
    description: initialDesc, setDescription: setInitialDesc,
    prepTime: initialPrep,
    servings: initialServ,
    category: initialCat,
    imageUrl: initialImg,
    tagsInput: initialTags,
    recipeMacros: initialMacros,
    ingredients, setIngredients,
    steps, setSteps,
    stepTimers, setStepTimers,
    pantryItems,
    existingTags,
    recalcMacros,
    saveRecipe,
  } = useRecipeForm(id, profileId);

  const { register, handleSubmit, control, watch, setValue, reset, formState: { errors }, setError } = useForm<RecipeFormInputs>({
    defaultValues: {
      title: '',
      description: '',
      prepTime: 30,
      servings: 2,
      category: 'Almoço',
      imageUrl: '',
      tagsInput: '',
      recipeMacros: {
        calories: 0,
        carbs: 0,
        proteins: 0,
        fats: 0,
      }
    }
  });

  const watchDescription = watch('description');
  const watchTagsInput = watch('tagsInput');
  const watchRecipeMacros = watch('recipeMacros');

  // Sync initial values from useRecipeForm hook (which fetches from API)
  useEffect(() => {
    reset({
      title: initialTitle,
      description: initialDesc,
      prepTime: initialPrep,
      servings: initialServ,
      category: initialCat,
      imageUrl: initialImg,
      tagsInput: initialTags,
      recipeMacros: initialMacros
    });
  }, [initialTitle, initialDesc, initialPrep, initialServ, initialCat, initialImg, initialTags, initialMacros, reset]);

  const { isRecording, startVoiceRecognition } = useVoiceDictation((resultText) => {
    const currentDesc = watchDescription || '';
    setValue('description', currentDesc ? currentDesc + ' ' + resultText : resultText);
  });

  async function handleFormSubmit(data: RecipeFormInputs) {
    if (!data.title) { alert(t('form.titleRequired')); return; }
    try {
      // Temporarily sync back to useRecipeForm state to use its saveRecipe method, 
      // or we can just pass data directly to a refactored saveRecipe.
      // Since useRecipeForm captures its own state variables, we need to update them before saving,
      // or better, pass the values to saveRecipe. 
      // Given we didn't refactor useRecipeForm fully, we'll sync state before calling saveRecipe.
      setInitialTitle(data.title);
      setInitialDesc(data.description);
      // Hack: In a full refactor, useRecipeForm shouldn't hold the state, but this works for now.
      
      // Let's modify saveRecipe to accept overrides so we don't rely on React state batching delays.
      await saveRecipe(data); 
    } catch (err: any) {
      if (err.errors) {
        Object.keys(err.errors).forEach(key => {
          const fieldName = key.charAt(0).toLowerCase() + key.slice(1);
          setError(fieldName as keyof RecipeFormInputs, { type: 'server', message: err.errors[key][0] });
        });
      } else {
        alert(t('form.saveError') + getErrorMessage(err));
      }
    }
  }

  const handleRecalcMacros = () => {
    const calc = recalcMacros(); // We assume recalcMacros in hook returns the calc
    if (calc) {
      setValue('recipeMacros', {
        calories: calc.calories,
        carbs: calc.carbs,
        proteins: calc.protein,
        fats: calc.fat
      });
    }
  };

  return (
    <div className="u-mx-auto u-max-width-800">
      <h1 className="section-title">
        <span className="text-gradient">{isEdit ? t('form.editTitle') : t('form.newTitle')}</span>
      </h1>

      <form onSubmit={handleSubmit(handleFormSubmit)} className="flex flex-col gap-lg">
        {/* Info Geral */}
        <div className="glass-card u-p-md">
          <h3 className="u-mb-md">{t('form.general')}</h3>
          <div className="flex flex-col gap-sm">
            <div>
              <label className="form-label">{t('form.recipeTitleLabel')}</label>
              <input
                type="text"
                placeholder={t('form.recipeTitlePlaceholder')}
                {...register('title', { required: true })}
              />
              {errors.title && <span className="u-text-accent u-font-size-0-72rem">{t('form.titleRequired')}</span>}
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
                {...register('description')}
              />
            </div>

            <div className="grid grid-3 u-gap-md">
              <div>
                <label className="form-label">{t('form.prepTimeLabel')}</label>
                <input
                  type="number"
                  {...register('prepTime', { valueAsNumber: true })}
                />
              </div>
              <div>
                <label className="form-label">{t('form.servingsLabel')}</label>
                <input
                  type="number"
                  {...register('servings', { valueAsNumber: true })}
                />
              </div>
              <div>
                <label className="form-label">{t('form.categoryLabel')}</label>
                <select {...register('category')}>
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
                {...register('imageUrl')}
              />
            </div>

            <div>
              <label className="form-label">{t('form.tagsLabel')}</label>
              <input
                type="text"
                placeholder={t('form.tagsPlaceholder')}
                {...register('tagsInput')}
              />
              {existingTags.length > 0 && (
                <div className="u-flex u-flex-wrap u-gap-1 u-mt-2">
                  <span className="u-text-sm u-text-secondary u-mr-1 u-align-self-center">{t('form.suggestions')}</span>
                  {existingTags.map(tag => {
                    const currentTags = (watchTagsInput || '').split(',').map(t => t.trim().toLowerCase()).filter(Boolean);
                    const isSelected = currentTags.includes(tag.toLowerCase());
                    return (
                      <Chip
                        key={tag}
                        variant="option"
                        selected={isSelected}
                        type="button"
                        onClick={() => {
                          const list = (watchTagsInput || '').split(',').map(t => t.trim()).filter(Boolean);
                          if (isSelected) {
                            setValue('tagsInput', list.filter(t => t.toLowerCase() !== tag.toLowerCase()).join(', '));
                          } else {
                            list.push(tag);
                            setValue('tagsInput', list.join(', '));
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
        <div className="glass-card u-p-md">
          <h3 className="u-mb-md">{t('form.nutritionInfo')}</h3>

          <div className="grid grid-4 u-gap-xs">
            <div>
              <label className="form-label u-text-xs">{t('form.kcalLabel')}</label>
              <input
                type="number"
                {...register('recipeMacros.calories', { valueAsNumber: true })}
              />
            </div>
            <div>
              <label className="form-label u-text-xs">{t('form.carbsLabel')}</label>
              <input
                type="number"
                {...register('recipeMacros.carbs', { valueAsNumber: true })}
              />
            </div>
            <div>
              <label className="form-label u-text-xs">{t('form.proteinsLabel')}</label>
              <input
                type="number"
                {...register('recipeMacros.proteins', { valueAsNumber: true })}
              />
            </div>
            <div>
              <label className="form-label u-text-xs">{t('form.fatsLabel')}</label>
              <input
                type="number"
                {...register('recipeMacros.fats', { valueAsNumber: true })}
              />
            </div>
          </div>

          <div className="u-mt-sm u-flex u-gap-sm">
            <Button type="button" variant="secondary" className="u-flex-1" onClick={handleRecalcMacros}>
              {t('form.calcFromIngredients')}
            </Button>
          </div>

          {(() => {
            const macros = watchRecipeMacros;
            if (!macros) return null;
            const totalGrams = (macros.carbs || 0) + (macros.proteins || 0) + (macros.fats || 0);
            const pCarbs = totalGrams > 0 ? ((macros.carbs || 0) / totalGrams) * 100 : 0;
            const pProt = totalGrams > 0 ? ((macros.proteins || 0) / totalGrams) * 100 : 0;
            const pFat = totalGrams > 0 ? ((macros.fats || 0) / totalGrams) * 100 : 0;

            if (totalGrams === 0) return null;
            return (
              <div className="u-mt-md u-border-top-1px-solid-border-color u-padding-top-12">
                <label className="form-label u-mb-2 u-font-semibold">{t('form.nutritionProportion')}</label>
                <div className="u-flex u-height-14 u-border-radius-7 u-overflow-hidden u-background-bg-secondary">
                  {pCarbs > 0 && <div style={{ width: `${pCarbs}%`, background: 'var(--accent-secondary)' }} title={`Carbs: ${pCarbs.toFixed(0)}%`} />}
                  {pProt > 0 && <div style={{ width: `${pProt}%`, background: 'var(--accent-success)' }} title={`Proteins: ${pProt.toFixed(0)}%`} />}
                  {pFat > 0 && <div style={{ width: `${pFat}%`, background: 'var(--accent-primary)' }} title={`Fats: ${pFat.toFixed(0)}%`} />}
                </div>
                <div className="u-flex u-justify-between u-text-xs u-text-secondary u-margin-top-6">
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
