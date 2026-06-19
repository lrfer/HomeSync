import { useState, useEffect, useCallback } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { Recipe } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { Button } from '../components/ui';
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
    } catch (err: any) {
      alert(t('detail.cookError') + err.message);
    } finally {
      setCookingLoading(false);
    }
  }

  async function handleDelete() {
    if (!id) return;
    try {
      await recipesApi.delete(id);
      navigate('/');
    } catch (err: any) {
      alert(t('detail.deleteError') + err.message);
    }
  }

  if (loading) {
    return (
      <div className="empty-state">
        <div className="skeleton u-w-full u-mb-5" style={{ height: 200, borderRadius: 'var(--border-radius-lg)' }} />
        <div className="skeleton u-mb-4" style={{ height: 30, width: '60%' }} />
        <div className="skeleton" style={{ height: 15, width: '40%', marginBottom: 10 }} />
      </div>
    );
  }

  if (!recipe) {
    return (
      <div className="empty-state">
        <div className="empty-state-icon">❌</div>
        <p>{t('detail.notFound')}</p>
        <Button variant="primary" onClick={() => navigate('/')}>{t('detail.backHome')}</Button>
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



  return (
    <div>
      <div className="u-mb-md">
        <div className="flex gap-sm u-mb-sm u-flex-wrap">
          <Button variant="secondary" className="u-flex-1" style={{ minWidth: '100px' }} onClick={() => navigate('/')}>
            {t('detail.back')}
          </Button>
          <Button variant="primary" className="u-flex-1" style={{ minWidth: '150px' }} onClick={() => navigate(`/cooking/${recipe.id}`)}>
            {t('detail.cookingMode')}
          </Button>
          <Button variant="success" className="u-flex-2" style={{ minWidth: '200px' }} disabled={cookingLoading} onClick={handleDirectCook}>
            {cookingLoading ? t('detail.processing') : t('detail.markCooked')}
          </Button>
        </div>
        {/* Secondary actions row */}
        <div className="flex gap-sm">
          <Button variant="secondary" className="u-flex-1" onClick={() => navigate(`/recipe/edit/${recipe.id}`)}>
            {t('detail.edit')}
          </Button>
          <Button variant="danger" className="u-flex-1" onClick={() => setShowDeleteDialog(true)}>
            {t('detail.delete')}
          </Button>
        </div>
      </div>



      {recipe.imageUrl && (
        <div className="u-w-full u-mb-lg" style={{ height: 300, overflow: 'hidden', borderRadius: 'var(--border-radius-lg)' }}>
          <img src={recipe.imageUrl} alt={recipe.title} className="u-w-full u-h-full" style={{ objectFit: 'cover' }} />
        </div>
      )}

      <div className="grid grid-2 u-gap-lg u-items-start">
        {/* Lado Esquerdo: Info Geral, Ingredientes e Macros */}
        <div>
          <h1 className="u-mb-xs" style={{ fontFamily: 'var(--font-serif)', fontSize: '2.5rem' }}>
            {recipe.title}
          </h1>
          <p className="u-text-secondary u-mb-md">{recipe.description}</p>

          <div className="flex gap-sm u-mb-lg u-flex-wrap">
            {recipe.prepTime > 0 && <span className="tag">{t('detail.prepTime', { time: recipe.prepTime })}</span>}
            {recipe.category && <span className="tag tag-category">{recipe.category}</span>}
            {recipe.tags?.map(t => <span key={t} className="tag">{t}</span>)}
          </div>

          {/* Porções e Custos */}
          <div className="glass-card u-p-md u-mb-lg">
            <div className="flex justify-between items-center u-mb-sm">
              <label className="u-font-semibold">{t('detail.adjustServings')}</label>
              <div className="flex items-center gap-sm">
                <Button variant="secondary" size="sm" style={{ minWidth: 0 }} onClick={() => setServingsInput(Math.max(1, servingsInput - 1))}>-</Button>
                <span className="u-font-bold u-text-center" style={{ minWidth: 20 }}>{servingsInput}</span>
                <Button variant="secondary" size="sm" style={{ minWidth: 0 }} onClick={() => setServingsInput(servingsInput + 1)}>+</Button>
              </div>
            </div>
            {totalCost > 0 && (
              <div className="flex justify-between u-text-base u-text-secondary">
                <span>{t('detail.totalCost')}</span>
                <span className="u-text-success u-font-bold">{formatCurrency(totalCost * factor)}</span>
              </div>
            )}
          </div>

          {/* Ingredientes */}
          <div className="glass-card u-p-md u-mb-lg">
            <h3 className="u-mb-md">{t('detail.ingredients')}</h3>
            <ul style={{ listStyle: 'none', padding: 0 }}>
              {recipe.ingredients?.map((ing, i) => (
                <li key={i} className="u-flex u-justify-between" style={{ padding: 'var(--space-xs) 0', borderBottom: '1px solid var(--border-color)', flexDirection: 'column' }}>
                  <div className="flex justify-between">
                    <span>
                      <strong>{((ing.quantity || 0) * factor).toFixed(0)} {ing.unit || 'g'}</strong> {ing.name}
                    </span>
                    {(ing as any).estimatedCost > 0 && (
                      <span className="u-text-sm u-text-secondary">
                        {formatCurrency((ing as any).estimatedCost * factor)}
                      </span>
                    )}
                  </div>
                  {(ing as any).substitutes?.length > 0 && (
                    <div className="u-text-sm u-text-secondary u-mt-1">
                      {t('detail.substitutes', { subs: (ing as any).substitutes.join(', ') })}
                    </div>
                  )}
                </li>
              ))}
            </ul>
          </div>

          {/* Macros */}
          {totalMacros.calories > 0 && (
            <div className="glass-card u-p-md">
              <h3 className="u-mb-md">{t('detail.nutritionInfo')}</h3>
              <div className="u-flex u-gap-xs u-text-center">
                <div className="u-flex-1" style={{ minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div className="u-font-bold u-text-accent" style={{ fontSize: '1.25rem' }}>
                    {Math.round(totalMacros.calories * factor)}
                  </div>
                  <div className="u-text-xs u-text-secondary" style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{t('detail.kcal')}</div>
                </div>
                <div className="u-flex-1" style={{ minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div className="u-font-bold" style={{ fontSize: '1.25rem', color: 'var(--accent-secondary)' }}>
                    {Math.round(totalMacros.carbs * factor)}g
                  </div>
                  <div className="u-text-xs u-text-secondary" style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{t('detail.carbs')}</div>
                </div>
                <div className="u-flex-1" style={{ minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div className="u-font-bold u-text-success" style={{ fontSize: '1.25rem' }}>
                    {Math.round((totalMacros.proteins || 0) * factor)}g
                  </div>
                  <div className="u-text-xs u-text-secondary" style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{t('detail.proteins')}</div>
                </div>
                <div className="u-flex-1" style={{ minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div className="u-font-bold u-text-primary" style={{ fontSize: '1.25rem' }}>
                    {Math.round((totalMacros.fats || 0) * factor)}g
                  </div>
                  <div className="u-text-xs u-text-secondary" style={{ overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{t('detail.fats')}</div>
                </div>
              </div>
            </div>
          )}
        </div>

        {/* Lado Direito: Modo de Preparo */}
        <div className="glass-card u-p-lg">
          <h3>{t('detail.prepMode')}</h3>
          <ol className="u-mt-md" style={{ paddingLeft: 'var(--space-md)' }}>
            {recipe.steps?.map((step, i) => (
              <li key={i} className="u-mb-md" style={{ lineHeight: '1.6' }}>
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
