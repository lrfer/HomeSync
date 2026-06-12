import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { getLocalRecipes, setLocalRecipes, isOnline } from '../services/offlineSync';
import { Recipe } from '../types';

interface HomePageProps {
  profileId: string | null;
}

export default function HomePage({ profileId }: HomePageProps) {
  const [recipes, setRecipes] = useState<Recipe[]>([]);
  const [search, setSearch] = useState('');
  const [filterCategory, setFilterCategory] = useState('');
  const [filterPantry, setFilterPantry] = useState(false);
  const [loading, setLoading] = useState(true);
  const navigate = useNavigate();

  useEffect(() => { loadRecipes(); }, [profileId, filterPantry]);

  async function loadRecipes() {
    setLoading(true);
    try {
      if (isOnline()) {
        let data: Recipe[];
        if (filterPantry) {
          data = await recipesApi.getAvailable(false);
        } else {
          data = await recipesApi.getAll();
        }
        setRecipes(data);
        await setLocalRecipes(data);
      } else {
        setRecipes(await getLocalRecipes());
      }
    } catch {
      setRecipes(await getLocalRecipes());
    }
    setLoading(false);
  }

  const filteredRecipes = recipes.filter(r => {
    const matchSearch = !search ||
      r.title.toLowerCase().includes(search.toLowerCase()) ||
      r.tags?.some(t => t.toLowerCase().includes(search.toLowerCase())) ||
      r.ingredients?.some(i => i.name.toLowerCase().includes(search.toLowerCase()));
    const matchCategory = !filterCategory || (r as any).category === filterCategory;
    return matchSearch && matchCategory;
  });

  const categories = [...new Set(recipes.map(r => (r as any).category).filter(Boolean))];

  return (
    <div>
      <h1 className="section-title">
        <span className="text-gradient">Minhas Receitas</span>
      </h1>

      {/* Barra de Pesquisa */}
      <div className="search-bar" style={{ marginBottom: 'var(--space-lg)' }}>
        <span className="search-icon">🔍</span>
        <input
          type="text"
          placeholder="Buscar receita, ingrediente ou tag..."
          value={search}
          onChange={(e) => setSearch(e.target.value)}
        />
      </div>

      {/* Filtros */}
      <div className="flex gap-sm" style={{ marginBottom: 'var(--space-lg)', flexWrap: 'wrap', alignItems: 'center' }}>
        <button
          className={`tag ${!filterCategory ? 'tag-category' : ''}`}
          onClick={() => setFilterCategory('')}
          style={{ cursor: 'pointer' }}
        >
          Todas
        </button>
        {categories.map(cat => (
          <button
            key={cat}
            className={`tag ${filterCategory === cat ? 'tag-category' : ''}`}
            onClick={() => setFilterCategory(cat)}
            style={{ cursor: 'pointer' }}
          >
            {cat}
          </button>
        ))}
        <button
          className={`tag ${filterPantry ? 'tag-success' : ''}`}
          onClick={() => setFilterPantry(!filterPantry)}
          style={{ cursor: 'pointer' }}
        >
          🧊 {filterPantry ? 'Filtro Dispensa ON' : 'Filtrar pela Dispensa'}
        </button>
      </div>

      {/* Grid de Receitas */}
      {loading ? (
        <div className="recipe-grid">
          {[1, 2, 3, 4].map(i => (
            <div key={i} className="glass-card recipe-card">
              <div className="skeleton" style={{ height: 180 }} />
              <div className="recipe-card-body">
                <div className="skeleton" style={{ height: 20, width: '70%', marginBottom: 8 }} />
                <div className="skeleton" style={{ height: 14, width: '50%' }} />
              </div>
            </div>
          ))}
        </div>
      ) : filteredRecipes.length > 0 ? (
        <div className="recipe-grid">
          {filteredRecipes.map(recipe => (
            <div
              key={recipe.id}
              className="glass-card recipe-card"
              onClick={() => navigate(`/recipe/${recipe.id}`)}
            >
              {recipe.imageUrl ? (
                <img src={recipe.imageUrl} alt={recipe.title} className="recipe-card-image" />
              ) : (
                <div className="recipe-card-image" style={{
                  display: 'flex', alignItems: 'center', justifyContent: 'center',
                  fontSize: '3rem', background: 'var(--bg-tertiary)'
                }}>
                  🍽️
                </div>
              )}
              <div className="recipe-card-body">
                <h3 className="recipe-card-title">{recipe.title}</h3>
                <div className="recipe-card-meta">
                  {(recipe as any).prepTime > 0 && <span>⏱ {(recipe as any).prepTime} min</span>}
                  {recipe.servings > 0 && <span>👤 {recipe.servings} porções</span>}
                  {(recipe as any).category && <span className="tag tag-category">{(recipe as any).category}</span>}
                </div>
                {recipe.tags?.length > 0 && (
                  <div className="recipe-card-tags">
                    {recipe.tags.slice(0, 3).map(tag => (
                      <span key={tag} className="tag">{tag}</span>
                    ))}
                    {recipe.tags.length > 3 && <span className="tag">+{recipe.tags.length - 3}</span>}
                  </div>
                )}
              </div>
            </div>
          ))}
        </div>
      ) : (
        <div className="empty-state">
          <div className="empty-state-icon">📖</div>
          <p>Nenhuma receita encontrada.</p>
          <p style={{ fontSize: '0.85rem', marginTop: 8 }}>
            Clique no botão <strong style={{ color: 'var(--accent-primary)' }}>＋</strong> para adicionar sua primeira receita!
          </p>
        </div>
      )}
    </div>
  );
}
