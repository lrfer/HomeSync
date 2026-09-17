import { useState, useEffect, useCallback } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { Recipe } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { getErrorMessage } from '../utils/getErrorMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { ActionRow, Button } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../i18n/format';

export default function RecipeDetailPage() {
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['recipes', 'common']);
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [recipe, setRecipe] = useState<Recipe | null>(null);
  const [loading, setLoading] = useState(true);
  const [servingsInput, setServingsInput] = useState(1);
  const [showDeleteDialog, setShowDeleteDialog] = useState(false);
  const [cookingLoading, setCookingLoading] = useState(false);

  const loadRecipe = useCallback(async () => {
    if (!id) return;
    setLoading(true);
    try {
      const data = await recipesApi.getById(id);
      setRecipe(data);
      setServingsInput(data.servings || 1);
    } catch (err) {
      console.error(err);
    }
    setLoading(false);
  }, [id]);

  useEffect(() => {
    loadRecipe();
  }, [loadRecipe]);

  async function handleDirectCook() {
    if (!id || !recipe) return;
    setCookingLoading(true);
    try {
      const res = await recipesApi.cook(recipe.id, servingsInput);
      if (res && res.success) {
        if (res.deducted && res.deducted.length > 0) {
          alert(t('detail.cookSuccess', { items: res.deducted.join(', ') }));
        } else {
          alert(t('detail.cookSuccessNoDeduct'));
        }
      } else {
        alert(t('detail.cookSuccessBasic'));
      }
    } catch (err: unknown) {
      alert(t('detail.cookError') + getErrorMessage(err));
    } finally {
      setCookingLoading(false);
    }
  }

  async function handleDelete() {
    if (!id) return;
    try {
      await recipesApi.delete(id);
      navigate('/');
    } catch (err: unknown) {
      alert(t('detail.deleteError') + getErrorMessage(err));
    }
  }

  if (loading) {
    return (
      <div className="stack stack--md">
        <div className="skeleton w-full" style={{ height: 200, borderRadius: 'var(--border-radius-lg)' }} />
        <div className="skeleton" style={{ height: 30, width: '60%' }} />
        <div className="skeleton" style={{ height: 15, width: '40%' }} />
      </div>
    );
  }

  if (!recipe) {
    return (
      <div className="empty-state">
        <div className="empty-state-icon">❌</div>
        <p>{t('detail.notFound')}</p>
        <Button variant="primary" className="mt-md" onClick={() => navigate('/')}>{t('detail.backHome')}</Button>
      </div>
    );
  }

  const factor = servingsInput / (recipe.servings || 1);

  // Calcula macros totais e por porção baseados nos ingredientes
  const totalMacros = recipe.macros || (recipe.ingredients || []).reduce((acc, ing) => {
    const m = ing.macrosPer100;
    if (m) {
      const quantityFactor = (ing.quantity || 0) / 100;
      acc.calories += (m.calories || 0) * quantityFactor;
      acc.carbs    += (m.carbs    || 0) * quantityFactor;
      acc.proteins += (m.proteins || 0) * quantityFactor;
      acc.fats     += (m.fats     || 0) * quantityFactor;
    }
    return acc;
  }, { calories: 0, carbs: 0, proteins: 0, fats: 0 });

  // Calcula custo aproximado
  const totalCost = (recipe.ingredients || []).reduce((acc, ing) => {
    return acc + ((ing as any).estimatedCost || 0);
  }, 0);

  const macroCells = [
    { value: Math.round(totalMacros.calories * factor), label: t('detail.kcal'), cls: 'text-accent' },
    { value: `${Math.round(totalMacros.carbs * factor)}g`, label: t('detail.carbs'), cls: 'u-color-accent-secondary' },
    { value: `${Math.round((totalMacros.proteins || 0) * factor)}g`, label: t('detail.proteins'), cls: 'text-success' },
    { value: `${Math.round((totalMacros.fats || 0) * factor)}g`, label: t('detail.fats'), cls: '' },
  ];

  return (
    <div>
      <div className="stack mb-lg">
        <ActionRow>
          <Button variant="secondary" onClick={() => navigate('/')}>
            {t('detail.back')}
          </Button>
          <Button variant="primary" onClick={() => navigate(`/cooking/${recipe.id}`)}>
            {t('detail.cookingMode')}
          </Button>
          <Button variant="success" disabled={cookingLoading} onClick={handleDirectCook}>
            {cookingLoading ? t('detail.processing') : t('detail.markCooked')}
          </Button>
        </ActionRow>
        {/* Secondary actions row */}
        <ActionRow>
          <Button variant="secondary" onClick={() => navigate(`/recipe/edit/${recipe.id}`)}>
            {t('detail.edit')}
          </Button>
          <Button variant="danger" onClick={() => setShowDeleteDialog(true)}>
            {t('detail.delete')}
          </Button>
        </ActionRow>
      </div>

      {recipe.imageUrl && (
        <div className="w-full mb-lg" style={{ height: 300, overflow: 'hidden', borderRadius: 'var(--border-radius-lg)' }}>
          <img src={recipe.imageUrl} alt={recipe.title} className="w-full" style={{ height: '100%', objectFit: 'cover' }} />
        </div>
      )}

      <div className="grid grid-2 u-gap-lg u-items-start">
        {/* Lado Esquerdo: Info Geral, Ingredientes e Macros */}
        <div>
          <h1 className="page-title mb-xs text-wrap">{recipe.title}</h1>
          <p className="text-secondary mb-md">{recipe.description}</p>

          <div className="row row--wrap mb-lg">
            {recipe.prepTime > 0 && <span className="tag">{t('detail.prepTime', { time: recipe.prepTime })}</span>}
            {recipe.category && <span className="tag tag-category">{recipe.category}</span>}
            {recipe.tags?.map(tag => <span key={tag} className="tag">{tag}</span>)}
          </div>

          {/* Porções e Custos */}
          <div className="glass-card p-md mb-lg">
            <div className="row row--between mb-sm">
              <label className="font-semibold">{t('detail.adjustServings')}</label>
              <div className="row">
                <Button variant="secondary" size="sm" className="btn-icon" onClick={() => setServingsInput(Math.max(1, servingsInput - 1))} aria-label="-">-</Button>
                <span className="font-bold text-center" style={{ minWidth: 24 }}>{servingsInput}</span>
                <Button variant="secondary" size="sm" className="btn-icon" onClick={() => setServingsInput(servingsInput + 1)} aria-label="+">+</Button>
              </div>
            </div>
            {totalCost > 0 && (
              <div className="row row--between text-base text-secondary">
                <span>{t('detail.totalCost')}</span>
                <span className="text-success font-bold">{formatCurrency(totalCost * factor)}</span>
              </div>
            )}
          </div>

          {/* Ingredientes */}
          <div className="glass-card p-md mb-lg">
            <h3 className="mb-md">{t('detail.ingredients')}</h3>
            <ul className="u-list-style-none u-padding-0">
              {recipe.ingredients?.map((ing, i) => (
                <li key={i} className="list-row" style={{ flexDirection: 'column', alignItems: 'stretch', gap: 2 }}>
                  <div className="row row--between">
                    <span className="text-wrap">
                      <strong>{((ing.quantity || 0) * factor).toFixed(0)} {ing.unit || 'g'}</strong> {ing.name}
                    </span>
                    {(ing as any).estimatedCost > 0 && (
                      <span className="text-sm text-secondary shrink-0">
                        {formatCurrency((ing as any).estimatedCost * factor)}
                      </span>
                    )}
                  </div>
                  {(ing as any).substitutes?.length > 0 && (
                    <div className="text-sm text-secondary">
                      {t('detail.substitutes', { subs: (ing as any).substitutes.join(', ') })}
                    </div>
                  )}
                </li>
              ))}
            </ul>
          </div>

          {/* Macros */}
          {totalMacros.calories > 0 && (
            <div className="glass-card p-md">
              <h3 className="mb-md">{t('detail.nutritionInfo')}</h3>
              <div className="form-row form-row--4" style={{ gridTemplateColumns: 'repeat(4, minmax(0, 1fr))', gap: 'var(--space-xs)' }}>
                {macroCells.map(cell => (
                  <div key={cell.label} className="text-center p-sm" style={{ background: 'var(--bg-secondary)', borderRadius: 'var(--border-radius-sm)', minWidth: 0 }}>
                    <div className={`font-bold text-lg ${cell.cls}`}>{cell.value}</div>
                    <div className="text-xs text-secondary text-truncate">{cell.label}</div>
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>

        {/* Lado Direito: Modo de Preparo */}
        <div className="glass-card p-lg">
          <h3>{t('detail.prepMode')}</h3>
          <ol className="mt-md" style={{ paddingLeft: 'var(--space-md)' }}>
            {recipe.steps?.map((step, i) => (
              <li key={i} className="mb-md" style={{ lineHeight: 1.6 }}>
                {step}
              </li>
            ))}
          </ol>
        </div>
      </div>

      {showDeleteDialog && (
        <ConfirmDialog
          title={t('detail.deleteDialogTitle')}
          message={t('detail.deleteDialogMsg', { title: recipe.title })}
          confirmLabel={t('detail.deleteConfirm')}
          danger
          onConfirm={() => { setShowDeleteDialog(false); handleDelete(); }}
          onCancel={() => setShowDeleteDialog(false)}
        />
      )}
    </div>
  );
}
