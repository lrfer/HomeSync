import { useParams, useNavigate } from 'react-router-dom';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { getErrorMessage } from '../utils/getErrorMessage';
import { RecipeIngredientManager } from '../components/recipes/RecipeIngredientManager';
import { RecipeStepManager } from '../components/recipes/RecipeStepManager';
import { ActionRow, Button, Chip, FormField, NumberInput, PageHeader } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { useVoiceDictation } from '../hooks/useVoiceDictation';
import { useRecipeForm } from '../hooks/useRecipeForm';
import { useForm } from 'react-hook-form';
import { useEffect } from 'react';
import { parseDecimal } from '../utils/number';

// NumberInput é um input de TEXTO (aceita vírgula): `valueAsNumber` só funciona em type="number".
const asNumber = (v: unknown) => (typeof v === 'number' ? v : parseDecimal(String(v ?? '')) ?? 0);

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
    title: initialTitle, setTitle: setInitialTitle,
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

  const { register, handleSubmit, watch, setValue, reset, formState: { errors }, setError } = useForm<RecipeFormInputs>({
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
      // useRecipeForm ainda guarda título/descrição como estado próprio; sincronizamos antes de
      // salvar e passamos os valores do formulário como override.
      setInitialTitle(data.title);
      setInitialDesc(data.description);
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
    const calc = recalcMacros();
    if (calc) {
      setValue('recipeMacros', {
        calories: calc.calories,
        carbs: calc.carbs,
        proteins: calc.protein,
        fats: calc.fat
      });
    }
  };

  const macros = watchRecipeMacros;
  const totalGrams = macros ? (macros.carbs || 0) + (macros.proteins || 0) + (macros.fats || 0) : 0;
  const pCarbs = totalGrams > 0 ? ((macros.carbs || 0) / totalGrams) * 100 : 0;
  const pProt = totalGrams > 0 ? ((macros.proteins || 0) / totalGrams) * 100 : 0;
  const pFat = totalGrams > 0 ? ((macros.fats || 0) / totalGrams) * 100 : 0;

  return (
    <div className="page-narrow">
      <PageHeader title={isEdit ? t('form.editTitle') : t('form.newTitle')} />

      <form onSubmit={handleSubmit(handleFormSubmit)} className="stack stack--lg" noValidate>
        {/* Info Geral */}
        <div className="glass-card p-md">
          <h3 className="mb-md">{t('form.general')}</h3>
          <div className="stack">
            <FormField
              label={t('form.recipeTitleLabel')}
              required
              error={errors.title ? (errors.title.message || t('form.titleRequired')) : undefined}
            >
              <input
                type="text"
                placeholder={t('form.recipeTitlePlaceholder')}
                {...register('title', { required: true })}
              />
            </FormField>

            <FormField
              label={t('form.descLabel')}
              labelAction={
                <Button
                  type="button"
                  variant={isRecording ? 'danger' : 'secondary'}
                  size="sm"
                  onClick={startVoiceRecognition}
                >
                  {isRecording ? t('form.dictationListening') : t('form.dictationStart')}
                </Button>
              }
            >
              <textarea
                rows={3}
                placeholder={t('form.descPlaceholder')}
                {...register('description')}
              />
            </FormField>

            <div className="form-row form-row--3">
              <FormField label={t('form.prepTimeLabel')}>
                <NumberInput {...register('prepTime', { setValueAs: asNumber })} />
              </FormField>
              <FormField label={t('form.servingsLabel')}>
                <NumberInput {...register('servings', { setValueAs: asNumber })} />
              </FormField>
              <FormField label={t('form.categoryLabel')}>
                <select {...register('category')}>
                  <option value="Café da Manhã">{t('form.catBreakfast')}</option>
                  <option value="Almoço">{t('form.catLunch')}</option>
                  <option value="Jantar">{t('form.catDinner')}</option>
                  <option value="Lanche">{t('form.catSnack')}</option>
                  <option value="Sobremesa">{t('form.catDessert')}</option>
                  <option value="Bebidas">{t('form.catDrinks')}</option>
                </select>
              </FormField>
            </div>

            <FormField label={t('form.imgUrlLabel')}>
              <input
                type="url"
                placeholder={t('form.imgUrlPlaceholder')}
                {...register('imageUrl')}
              />
            </FormField>

            <FormField label={t('form.tagsLabel')}>
              <input
                type="text"
                placeholder={t('form.tagsPlaceholder')}
                {...register('tagsInput')}
              />
              {existingTags.length > 0 && (
                <div className="row row--wrap mt-xs" style={{ gap: 'var(--space-xs)' }}>
                  <span className="text-sm text-secondary">{t('form.suggestions')}</span>
                  {existingTags.map(tag => {
                    const currentTags = (watchTagsInput || '').split(',').map(x => x.trim().toLowerCase()).filter(Boolean);
                    const isSelected = currentTags.includes(tag.toLowerCase());
                    return (
                      <Chip
                        key={tag}
                        variant="option"
                        selected={isSelected}
                        type="button"
                        onClick={() => {
                          const list = (watchTagsInput || '').split(',').map(x => x.trim()).filter(Boolean);
                          if (isSelected) {
                            setValue('tagsInput', list.filter(x => x.toLowerCase() !== tag.toLowerCase()).join(', '));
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
            </FormField>
          </div>
        </div>

        {/* Informações Nutricionais / Macros da Receita */}
        <div className="glass-card p-md">
          <h3 className="mb-md">{t('form.nutritionInfo')}</h3>

          <div className="form-row form-row--4" style={{ gridTemplateColumns: 'repeat(2, minmax(0, 1fr))' }}>
            <FormField label={t('form.kcalLabel')}>
              <NumberInput {...register('recipeMacros.calories', { setValueAs: asNumber })} />
            </FormField>
            <FormField label={t('form.carbsLabel')}>
              <NumberInput {...register('recipeMacros.carbs', { setValueAs: asNumber })} />
            </FormField>
            <FormField label={t('form.proteinsLabel')}>
              <NumberInput {...register('recipeMacros.proteins', { setValueAs: asNumber })} />
            </FormField>
            <FormField label={t('form.fatsLabel')}>
              <NumberInput {...register('recipeMacros.fats', { setValueAs: asNumber })} />
            </FormField>
          </div>

          <ActionRow className="mt-sm">
            <Button type="button" variant="secondary" onClick={handleRecalcMacros}>
              {t('form.calcFromIngredients')}
            </Button>
          </ActionRow>

          {totalGrams > 0 && (
            <div className="mt-md" style={{ borderTop: 'var(--border-subtle)', paddingTop: 12 }}>
              <span className="field-label mb-xs">{t('form.nutritionProportion')}</span>
              <div className="progress" style={{ height: 14, display: 'flex' }}>
                {pCarbs > 0 && <div style={{ width: `${pCarbs}%`, background: 'var(--accent-secondary)' }} title={`Carbs: ${pCarbs.toFixed(0)}%`} />}
                {pProt > 0 && <div style={{ width: `${pProt}%`, background: 'var(--accent-success)' }} title={`Proteins: ${pProt.toFixed(0)}%`} />}
                {pFat > 0 && <div style={{ width: `${pFat}%`, background: 'var(--accent-primary)' }} title={`Fats: ${pFat.toFixed(0)}%`} />}
              </div>
              <div className="row row--between text-xs text-secondary mt-xs">
                <span>{t('form.propCarbs', { p: pCarbs.toFixed(0) })}</span>
                <span>{t('form.propProteins', { p: pProt.toFixed(0) })}</span>
                <span>{t('form.propFats', { p: pFat.toFixed(0) })}</span>
              </div>
            </div>
          )}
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

        <ActionRow end>
          <Button type="button" variant="secondary" onClick={() => navigate('/')}>{t('form.cancel')}</Button>
          <Button type="submit" variant="primary">{t('form.saveBtn')}</Button>
        </ActionRow>
      </form>
    </div>
  );
}
