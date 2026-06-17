import { useState, useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { getLocalRecipes, setLocalRecipes, isOnline } from '../services/offlineSync';
import { Recipe } from '../types';

interface HomePageProps {
  profileId: string | null;
}

type Tab = 'todas' | 'sugestoes';

export default function HomePage({ profileId }: HomePageProps) {
  const [recipes, setRecipes] = useState<Recipe[]>([]);
  const [suggestions, setSuggestions] = useState<Recipe[]>([]);
  const [search, setSearch] = useState('');
  const [filterCategory, setFilterCategory] = useState('');
  const [activeTab, setActiveTab] = useState<Tab>('todas');
  const [loading, setLoading] = useState(true);
  const [suggestionsLoading, setSuggestionsLoading] = useState(false);
  const navigate = useNavigate();

  useEffect(() => { loadRecipes(); }, [profileId]);
  useEffect(() => {
    if (activeTab === 'sugestoes' && suggestions.length === 0) loadSuggestions();
  }, [activeTab]);

  async function loadRecipes() {
    setLoading(true);
    try {
      if (isOnline()) {
        const data = await recipesApi.getAll();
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

  async function loadSuggestions() {
    setSuggestionsLoading(true);
    try {
      const data = await recipesApi.getAvailable(false);
      setSuggestions(data);
    } catch {
      setSuggestions([]);
    }
    setSuggestionsLoading(false);
  }

  const categories = [...new Set(recipes.map(r => (r as any).category).filter(Boolean))];

  const filteredRecipes = recipes.filter(r => {
    const matchSearch = !search ||
      r.title.toLowerCase().includes(search.toLowerCase()) ||
      r.tags?.some(t => t.toLowerCase().includes(search.toLowerCase())) ||
      r.ingredients?.some(i => i.name.toLowerCase().includes(search.toLowerCase()));
    const matchCategory = !filterCategory || (r as any).category === filterCategory;
    return matchSearch && matchCategory;
  });

  function RecipeCard({ recipe, showScores }: { recipe: Recipe; showScores?: boolean }) {
    const match = recipe.matchPercentage ?? 0;
    const urgency = recipe.urgencyScore ?? 0;
    return (
      <div
        className="glass-card recipe-card"
        onClick={() => navigate(`/recipe/${recipe.id}`)}
        style={{ cursor: 'pointer', position: 'relative' }}
      >
        {showScores && urgency > 0 && (
          <div style={{
            position: 'absolute', top: 8, right: 8, zIndex: 1,
            background: 'var(--warning)', color: '#000', borderRadius: '20px',
            padding: '2px 10px', fontSize: '0.72rem', fontWeight: 700
          }}>
            ⚠️ Vence em breve
          </div>
        )}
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
          {showScores && (
            <div style={{ marginTop: 6 }}>
              <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
                <div style={{
                  flex: 1, height: 6, background: 'rgba(255,255,255,0.1)', borderRadius: 3, overflow: 'hidden'
                }}>
                  <div style={{
                    width: `${match}%`, height: '100%',
                    background: match === 100 ? 'var(--success)' : match >= 50 ? 'var(--accent-primary)' : 'var(--warning)',
                    borderRadius: 3, transition: 'width 0.4s'
                  }} />
                </div>
                <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', whiteSpace: 'nowrap' }}>
                  {match}% disponível
                </span>
              </div>
            </div>
          )}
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
    );
  }

  return (
    <div>
      <h1 className="section-title">
        <span className="text-gradient">Minhas Receitas</span>
      </h1>

      {/* Abas */}
      <div className="flex gap-sm" style={{ marginBottom: 'var(--space-lg)', borderBottom: '1px solid var(--border-color)', paddingBottom: 'var(--space-sm)' }}>
        <button
          className={`btn btn-sm ${activeTab === 'todas' ? 'btn-primary' : 'btn-ghost'}`}
          onClick={() => setActiveTab('todas')}
        >
          📖 Todas
        </button>
        <button
          className={`btn btn-sm ${activeTab === 'sugestoes' ? 'btn-primary' : 'btn-ghost'}`}
          onClick={() => setActiveTab('sugestoes')}
        >
          🧊 Sugestões
        </button>
      </div>

      {activeTab === 'todas' && (
        <>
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

          {/* Filtros de categoria */}
          <div className="flex gap-sm" style={{ marginBottom: 'var(--space-lg)', flexWrap: 'wrap' }}>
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
          </div>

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
                <RecipeCard key={recipe.id} recipe={recipe} />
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
        </>
      )}

      {activeTab === 'sugestoes' && (
        <>
          <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-lg)', fontSize: '0.9rem' }}>
            Receitas ordenadas por ingredientes disponíveis na sua dispensa. Itens marcados com ⚠️ usam ingredientes prestes a vencer.
          </p>

          {suggestionsLoading ? (
            <div className="recipe-grid">
              {[1, 2, 3].map(i => (
                <div key={i} className="glass-card recipe-card">
                  <div className="skeleton" style={{ height: 180 }} />
                  <div className="recipe-card-body">
                    <div className="skeleton" style={{ height: 20, width: '70%', marginBottom: 8 }} />
                    <div className="skeleton" style={{ height: 6, width: '100%' }} />
                  </div>
                </div>
              ))}
            </div>
          ) : suggestions.length > 0 ? (
            <div className="recipe-grid">
              {suggestions.map(recipe => (
                <RecipeCard key={recipe.id} recipe={recipe} showScores />
              ))}
            </div>
          ) : (
            <div className="empty-state">
              <div className="empty-state-icon">🧊</div>
              <p>Nenhuma receita compatível com a dispensa atual.</p>
              <p style={{ fontSize: '0.85rem', marginTop: 8 }}>
                Adicione itens à dispensa para ver sugestões de receitas que você já pode preparar.
              </p>
            </div>
          )}
        </>
      )}
    </div>
  );
}
