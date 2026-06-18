import { useState, useEffect } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { Recipe } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { showMessage } from '../utils/showMessage';
import { ConfirmDialog } from '../components/ConfirmDialog';

interface RecipeDetailPageProps {
  profileId: string | null;
}

export default function RecipeDetailPage({ profileId }: RecipeDetailPageProps) {
  const { showSnackbar } = useSnackbar();
  const alert = (msg: string) => showMessage(showSnackbar, msg);

  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const [recipe, setRecipe] = useState<Recipe | null>(null);
  const [loading, setLoading] = useState(true);
  const [servingsInput, setServingsInput] = useState(1);
  const [showDeleteDialog, setShowDeleteDialog] = useState(false);
  const [cookingLoading, setCookingLoading] = useState(false);

  useEffect(() => {
    loadRecipe();
  }, [id]);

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

  async function handleDirectCook() {
    if (!id || !recipe) return;
    setCookingLoading(true);
    try {
      const res = await recipesApi.cook(recipe.id, servingsInput);
      if (res && res.success) {
        if (res.deducted && res.deducted.length > 0) {
          alert(`Sucesso: Receita cozinhada! Baixa realizada na dispensa para: ${res.deducted.join(', ')}`);
        } else {
          alert('Sucesso: Receita cozinhada! Nenhum ingrediente correspondente foi encontrado na dispensa para dar baixa.');
        }
      } else {
        alert('Sucesso: Receita cozinhada!');
      }
    } catch (err: any) {
      alert('Erro ao registrar preparo: ' + err.message);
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
      alert('Erro ao excluir: ' + err.message);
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
        <p>Receita não encontrada.</p>
        <button className="btn btn-primary" onClick={() => navigate('/')}>Voltar ao Início</button>
      </div>
    );
  }

  const factor = servingsInput / (recipe.servings || 1);

  // Calcula macros totais e por porção baseados nos ingredientes
  const totalMacros = recipe.macronutrients || (recipe.ingredients || []).reduce((acc, ing) => {
    const m = (ing as any).macros || (ing as any).macrosPer100;
    if (m) {
      const quantityFactor = (ing.quantity || 0) / 100;
      acc.calories += (m.calories || 0) * quantityFactor;
      acc.carbs += (m.carbs || 0) * quantityFactor;
      acc.protein += (m.protein || m.proteins || 0) * quantityFactor;
      acc.fat += (m.fat || m.fats || 0) * quantityFactor;
    }
    return acc;
  }, { calories: 0, carbs: 0, protein: 0, fat: 0 });

  // Calcula custo aproximado
  const totalCost = (recipe.ingredients || []).reduce((acc, ing) => {
    return acc + ((ing as any).estimatedCost || 0);
  }, 0);



  return (
    <div>
      <div style={{ marginBottom: 'var(--space-md)' }}>
        <div className="flex gap-sm" style={{ marginBottom: 'var(--space-sm)', flexWrap: 'wrap' }}>
          <button
            className="btn btn-secondary"
            style={{ padding: '10px 16px', fontSize: '0.9rem', flex: 1, minWidth: '100px' }}
            onClick={() => navigate('/')}
          >
            ⬅ Voltar
          </button>
          <button
            className="btn btn-primary"
            style={{ padding: '10px 16px', fontSize: '0.9rem', flex: 1, minWidth: '150px' }}
            onClick={() => navigate(`/cooking/${recipe.id}`)}
          >
            🍳 Modo Culinária
          </button>
          <button
            className="btn btn-success"
            style={{ padding: '10px 16px', fontSize: '0.9rem', flex: 2, minWidth: '200px' }}
            disabled={cookingLoading}
            onClick={handleDirectCook}
          >
            {cookingLoading ? 'Processando...' : '✔️ Marcar como Cozinhado'}
          </button>
        </div>
        {/* Secondary actions row */}
        <div className="flex gap-sm">

          <button
            className="btn btn-secondary"
            style={{ padding: '10px 16px', fontSize: '0.85rem', flex: 1 }}
            onClick={() => navigate(`/recipe/edit/${recipe.id}`)}
          >
            ✏️ Editar
          </button>
          <button
            className="btn btn-danger"
            style={{ padding: '10px 16px', fontSize: '0.85rem', flex: 1 }}
            onClick={() => setShowDeleteDialog(true)}
          >
            🗑️ Excluir
          </button>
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
            {recipe.prepTimeMinutes > 0 && <span className="tag">⏱️ {recipe.prepTimeMinutes} min</span>}
            {(recipe as any).category && <span className="tag tag-category">{(recipe as any).category}</span>}
            {recipe.tags?.map(t => <span key={t} className="tag">{t}</span>)}
          </div>

          {/* Porções e Custos */}
          <div className="glass-card" style={{ padding: 'var(--space-md)', marginBottom: 'var(--space-lg)' }}>
            <div className="flex justify-between items-center" style={{ marginBottom: 'var(--space-sm)' }}>
              <label style={{ fontWeight: '600' }}>Ajustar Porções:</label>
              <div className="flex items-center gap-sm">
                <button 
                  className="btn" 
                  style={{ padding: '4px 10px', minWidth: 0 }} 
                  onClick={() => setServingsInput(Math.max(1, servingsInput - 1))}
                >-</button>
                <span style={{ fontWeight: 'bold', minWidth: 20, textAlign: 'center' }}>{servingsInput}</span>
                <button 
                  className="btn" 
                  style={{ padding: '4px 10px', minWidth: 0 }} 
                  onClick={() => setServingsInput(servingsInput + 1)}
                >+</button>
              </div>
            </div>
            {totalCost > 0 && (
              <div className="flex justify-between" style={{ fontSize: '0.9rem', color: 'var(--text-secondary)' }}>
                <span>Custo Aproximado Total:</span>
                <span style={{ color: 'var(--accent-success)', fontWeight: 'bold' }}>R$ {(totalCost * factor).toFixed(2).replace('.', ',')}</span>
              </div>
            )}
          </div>

          {/* Ingredientes */}
          <div className="glass-card" style={{ padding: 'var(--space-md)', marginBottom: 'var(--space-lg)' }}>
            <h3 style={{ marginBottom: 'var(--space-md)' }}>Ingredientes</h3>
            <ul style={{ listStyle: 'none', padding: 0 }}>
              {recipe.ingredients?.map((ing, i) => (
                <li key={i} style={{ padding: 'var(--space-xs) 0', borderBottom: '1px solid var(--border-color)', display: 'flex', justifyContent: 'space-between', flexDirection: 'column' }}>
                  <div className="flex justify-between">
                    <span>
                      <strong>{((ing.quantity || 0) * factor).toFixed(0)} {ing.unit || 'g'}</strong> {ing.name}
                    </span>
                    {(ing as any).estimatedCost > 0 && (
                      <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>
                        R$ {((ing as any).estimatedCost * factor).toFixed(2).replace('.', ',')}
                      </span>
                    )}
                  </div>
                  {(ing as any).substitutes?.length > 0 && (
                    <div style={{ fontSize: '0.8rem', color: 'var(--text-secondary)', marginTop: 4 }}>
                      🔄 Substitutos: {(ing as any).substitutes.join(', ')}
                    </div>
                  )}
                </li>
              ))}
            </ul>
          </div>

          {/* Macros */}
          {totalMacros.calories > 0 && (
            <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
              <h3 style={{ marginBottom: 'var(--space-md)' }}>Informação Nutricional</h3>
              <div style={{ display: 'flex', gap: 'var(--space-xs)', textAlign: 'center' }}>
                <div style={{ flex: 1, minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div style={{ fontSize: '1.25rem', fontWeight: 'bold', color: 'var(--accent-primary)' }}>
                    {Math.round(totalMacros.calories * factor)}
                  </div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>kcal</div>
                </div>
                <div style={{ flex: 1, minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div style={{ fontSize: '1.25rem', fontWeight: 'bold', color: 'var(--accent-secondary)' }}>
                    {Math.round(totalMacros.carbs * factor)}g
                  </div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>Carboidratos</div>
                </div>
                <div style={{ flex: 1, minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div style={{ fontSize: '1.25rem', fontWeight: 'bold', color: 'var(--accent-success)' }}>
                    {Math.round((totalMacros.protein || (totalMacros as any).proteins || 0) * factor)}g
                  </div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>Proteínas</div>
                </div>
                <div style={{ flex: 1, minWidth: 0, background: 'var(--bg-secondary)', padding: 'var(--space-xs)', borderRadius: 'var(--border-radius-sm)' }}>
                  <div style={{ fontSize: '1.25rem', fontWeight: 'bold', color: 'var(--text-primary)' }}>
                    {Math.round((totalMacros.fat || (totalMacros as any).fats || 0) * factor)}g
                  </div>
                  <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>Gorduras</div>
                </div>
              </div>
            </div>
          )}
        </div>

        {/* Lado Direito: Modo de Preparo */}
        <div className="glass-card" style={{ padding: 'var(--space-lg)' }}>
          <h3>Modo de Preparo</h3>
          <ol style={{ paddingLeft: 'var(--space-md)', marginTop: 'var(--space-md)' }}>
            {recipe.instructions?.map((step, i) => (
              <li key={i} style={{ marginBottom: 'var(--space-md)', lineHeight: '1.6' }}>
                {step}
              </li>
            ))}
          </ol>
        </div>
      </div>

      {showDeleteDialog && (
        <ConfirmDialog
          title="Excluir Receita?"
          message={`Essa ação não pode ser desfeita. A receita "${recipe.title}" será removida permanentemente.`}
          confirmLabel="Excluir Permanentemente"
          danger
          onConfirm={() => { setShowDeleteDialog(false); handleDelete(); }}
          onCancel={() => setShowDeleteDialog(false)}
        />
      )}
    </div>
  );
}
