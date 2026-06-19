import { useState, useEffect } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { Recipe } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { Button } from '../components/ui';
import { useTranslation } from 'react-i18next';
import { formatCurrency } from '../i18n/format';

interface RecipeDetailPageProps {
  profileId: string | null;
}

export default function RecipeDetailPage({ profileId }: RecipeDetailPageProps) {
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

  async function loadRecipe() {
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
  }

  useEffect(() => {
    loadRecipe();
   
  }, [id]);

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
        <div className="skeleton" style={{ height: 200, width: '100%', borderRadius: 'var(--border-radius-lg)', marginBottom: 20 }} />
        <div className="skeleton" style={{ height: 30, width: '60%', marginBottom: 15 }} />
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
      <div style={{ marginBottom: 'var(--space-md)' }}>
        <div className="flex gap-sm" style={{ marginBottom: 'var(--space-sm)', flexWrap: 'wrap' }}>
          <Button variant="secondary" style={{ flex: 1, minWidth: '100px' }} onClick={() => navigate('/')}>
            {t('detail.back')}
          </Button>
          <Button variant="primary" style={{ flex: 1, minWidth: '150px' }} onClick={() => navigate(`/cooking/${recipe.id}`)}>
            {t('detail.cookingMode')}
          </Button>
          <Button variant="success" style={{ flex: 2, minWidth: '200px' }} disabled={cookingLoading} onClick={handleDirectCook}>
            {cookingLoading ? t('detail.processing') : t('detail.markCooked')}
          </Button>
        </div>
        {/* Secondary actions row */}
        <div className="flex gap-sm">
          <Button variant="secondary" style={{ flex: 1 }} onClick={() => navigate(`/recipe/edit/${recipe.id}`)}>
            {t('detail.edit')}
          </Button>
          <Button variant="danger" style={{ flex: 1 }} onClick={() => setShowDeleteDialog(true)}>
            {t('detail.delete')}
          </Button>
        </div>
      </div>



      {recipe.imageUrl && (
        <div style={{ height: 300, width: '100%', overflow: 'hidden', borderRadius: 'var(--border-radius-lg)', marginBottom: 'var(--space-lg)' }}>
          <img src={recipe.imageUrl} alt={recipe.title} style={{ width: '100%', height: '100%', objectFit: 'cover' }} />
        </div>
      )}

      <div className="grid grid-2" style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
        {/* Lado Esquerdo: Info Geral, Ingredientes e Macros */}
        <div>
          <h1 style={{ fontFamily: 'var(--font-serif)', fontSize: '2.5rem', marginBottom: 'var(--space-xs)' }}>
            {recipe.title}
          </h1>
          <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-md)' }}>{recipe.description}</p>

          <div className="flex gap-sm" style={{ marginBottom: 'var(--space-lg)', flexWrap: 'wrap' }}>
            {recipe.prepTime > 0 && <span className="tag">{t('detail.prepTime', { time: recipe.prepTime })}</span>}
            {(recipe as any).category && <span className="tag tag-category">{(recipe as any).category}</span>}
            {recipe.tags?.map(t => <span key={t} className="tag">{t}</span>)}
          </div>

          {/* Porções e Custos */}
          <div className="glass-card" style={{ padding: 'var(--space-md)', marginBottom: 'var(--space-lg)' }}>
            <div className="flex justify-between items-center" style={{ marginBottom: 'var(--space-sm)' }}>
              <label style={{ fontWeight: '600' }}>{t('detail.adjustServings')}</label>
              <div className="flex items-center gap-sm">
                <Button variant="secondary" size="sm" style={{ minWidth: 0 }} onClick={() => setServingsInput(Math.max(1, servingsInput - 1))}>-</Button>
                <span style={{ fontWeight: 'bold', minWidth: 20, textAlign: 'center' }}>{servingsInput}</span>
                <Button variant="secondary" size="sm" style={{ minWidth: 0 }} onClick={() => setServingsInput(servingsInput + 1)}>+</Button>
              </div>
            </div>
            {totalCost > 0 && (
              <div className="flex justify-between" style={{ fontSize: '0.9rem', color: 'var(--text-secondary)' }}>
                <span>{t('detail.totalCost')}</span>
                <span style={{ color: 'var(--accent-success)', fontWeight: 'bold' }}>{formatCurrency(totalCost * factor)}</span>
              </div>
            )}
          </div>

          {/* Ingredientes */}
          <div className="glass-card" style={{ padding: 'var(--space-md)', marginBottom: 'var(--space-lg)' }}>
            <h3 style={{ marginBottom: 'var(--space-md)' }}>{t('detail.ingredients')}</h3>
            <ul style={{ listStyle: 'none', padding: 0 }}>
              {recipe.ingredients?.map((ing, i) => (
                <li key={i} style={{ padding: 'var(--space-xs) 0', borderBottom: '1px solid var(--border-color)', display: 'flex', justifyContent: 'space-between', flexDirection: 'column' }}>
                  <div className="flex justify-between">
                    <span>
                      <strong>{((ing.quantity || 0) * factor).toFixed(0)} {ing.unit || 'g'}</strong> {ing.name}
                    </span>
                    {(ing as any).estimatedCost > 0 && (
                      <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>
                        {formatCurrency((ing as any).estimatedCost * factor)}
                      </span>
                    )}
                  </div>
                  {(ing as any).substitutes?.length > 0 && (
                    <div style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', marginTop: 4 }}>
                      {t('detail.substitutes', { subs: (ing as any).substitutes.join(', ') })}
                    </div>
                  )}
                </li>
              ))}
            </ul>
          </div>

          {/* Macros */}
          {totalMacros.calories > 0 && (
            <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
              <h3 style={{ marginBottom: 'var(--space-md)' }}>{t('detail.nutritionInfo')}</h3>
              <div style={{ display: 'flex', gap: 'var(--space-xs)', textAlign: 'center' }}>
                <div style={{ flex: 1, minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div style={{ fontSize: '1.25rem', fontWeight: 'bold', color: 'var(--accent-primary)' }}>
                    {Math.round(totalMacros.calories * factor)}
                  </div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{t('detail.kcal')}</div>
                </div>
                <div style={{ flex: 1, minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div style={{ fontSize: '1.25rem', fontWeight: 'bold', color: 'var(--accent-secondary)' }}>
                    {Math.round(totalMacros.carbs * factor)}g
                  </div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{t('detail.carbs')}</div>
                </div>
                <div style={{ flex: 1, minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div style={{ fontSize: '1.25rem', fontWeight: 'bold', color: 'var(--accent-success)' }}>
                    {Math.round((totalMacros.proteins || 0) * factor)}g
                  </div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{t('detail.proteins')}</div>
                </div>
                <div style={{ flex: 1, minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div style={{ fontSize: '1.25rem', fontWeight: 'bold', color: 'var(--text-primary)' }}>
                    {Math.round((totalMacros.fats || 0) * factor)}g
                  </div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>{t('detail.fats')}</div>
                </div>
              </div>
            </div>
          )}
        </div>

        {/* Lado Direito: Modo de Preparo */}
        <div className="glass-card" style={{ padding: 'var(--space-lg)' }}>
          <h3>{t('detail.prepMode')}</h3>
          <ol style={{ paddingLeft: 'var(--space-md)', marginTop: 'var(--space-md)' }}>
            {recipe.steps?.map((step, i) => (
              <li key={i} style={{ marginBottom: 'var(--space-md)', lineHeight: '1.6' }}>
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
