import { useState, useEffect, useCallback, memo } from 'react';
import { useNavigate } from 'react-router-dom';
import type { TFunction } from 'i18next';
import { recipesApi } from '../services/api';
import { getLocalRecipes, setLocalRecipes, isOnline } from '../services/offlineSync';
import { Recipe } from '../types';
import { useTranslation, Trans } from 'react-i18next';
import { PageHeader } from '../components/ui';

interface HomePageProps {
  profileId: string | null;
}

type Tab = 'todas' | 'sugestoes';

// Extraído do corpo de HomePage (R17-F4): definido inline, era recriado a cada render e
// remontava toda a grade de cards a cada tecla da busca. Agora é um componente estável e memoizado.
interface RecipeCardProps {
  recipe: Recipe;
  showScores?: boolean;
  t: TFunction;
  onOpen: (id?: string) => void;
}

const RecipeCard = memo(function RecipeCard({ recipe, showScores, t, onOpen }: RecipeCardProps) {
  const match = recipe.matchPercentage ?? 0;
  const urgency = recipe.urgencyScore ?? 0;
  return (
    <div
      className="glass-card recipe-card"
      style={{ position: 'relative' }}
      onClick={() => onOpen(recipe.id)}
    >
      {showScores && urgency > 0 && (
        <span className="tag tag-warning" style={{ position: 'absolute', top: 8, right: 8, zIndex: 1 }}>
          {t('home.warningCloseToExpire')}
        </span>
      )}
      {recipe.imageUrl ? (
        <img src={recipe.imageUrl} alt={recipe.title} className="recipe-card-image" />
      ) : (
        <div className="recipe-card-image row" style={{ justifyContent: 'center', fontSize: 'var(--text-2xl)' }}>
          🍽️
        </div>
      )}
      <div className="recipe-card-body">
        <h3 className="recipe-card-title">{recipe.title}</h3>
        <div className="recipe-card-meta">
          {recipe.prepTime > 0 && <span>{t('home.prepTime', { time: recipe.prepTime })}</span>}
          {recipe.servings > 0 && <span>{t('home.servings', { count: recipe.servings })}</span>}
          {recipe.category && <span className="tag tag-category">{recipe.category}</span>}
        </div>
        {showScores && (
          <div className="row mb-sm">
            <div className="progress progress--thin grow">
              <div
                className={`progress-bar ${match === 100 ? 'progress-bar--success' : match >= 50 ? '' : 'progress-bar--warning'}`}
                style={{ width: `${match}%` }}
              />
            </div>
            <span className="text-xs text-secondary shrink-0">
              {t('home.availableMatch', { match })}
            </span>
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
});

export default function HomePage({ profileId }: HomePageProps) {
  const [recipes, setRecipes] = useState<Recipe[]>([]);
  const [suggestions, setSuggestions] = useState<Recipe[]>([]);
  const [search, setSearch] = useState('');
  const [filterCategory, setFilterCategory] = useState('');
  const [activeTab, setActiveTab] = useState<Tab>('todas');
  const [loading, setLoading] = useState(true);
  const [suggestionsLoading, setSuggestionsLoading] = useState(false);
  const navigate = useNavigate();
  const { t } = useTranslation('recipes');

  const loadRecipes = useCallback(async () => {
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
  }, []);

  const loadSuggestions = useCallback(async () => {
    setSuggestionsLoading(true);
    try {
      const data = await recipesApi.getAvailable(false);
      setSuggestions(data);
    } catch {
      setSuggestions([]);
    }
    setSuggestionsLoading(false);
  }, []);

  useEffect(() => { loadRecipes(); }, [loadRecipes, profileId]);
  useEffect(() => {
    if (activeTab === 'sugestoes' && suggestions.length === 0) loadSuggestions();
  }, [activeTab, suggestions.length, loadSuggestions]);

  const categories = [...new Set(recipes.map(r => r.category).filter(Boolean))];

  const filteredRecipes = recipes.filter(r => {
    const matchSearch = !search ||
      r.title.toLowerCase().includes(search.toLowerCase()) ||
      r.tags?.some(t => t.toLowerCase().includes(search.toLowerCase())) ||
      r.ingredients?.some(i => i.name.toLowerCase().includes(search.toLowerCase()));
    const matchCategory = !filterCategory || r.category === filterCategory;
    return matchSearch && matchCategory;
  });

  const openRecipe = useCallback((id?: string) => navigate(`/recipe/${id}`), [navigate]);

  const skeletonGrid = (count: number) => (
    <div className="recipe-grid">
      {Array.from({ length: count }, (_, i) => (
        <div key={i} className="glass-card recipe-card">
          <div className="skeleton u-height-180" />
          <div className="recipe-card-body">
            <div className="skeleton mb-sm" style={{ height: 20, width: '70%' }} />
            <div className="skeleton" style={{ height: 14, width: '50%' }} />
          </div>
        </div>
      ))}
    </div>
  );

  return (
    <div>
      <PageHeader title={t('home.title')} />

      {/* Abas */}
      <div className="tab-bar">
        <button
          className={`tab-bar-btn ${activeTab === 'todas' ? 'active' : ''}`}
          onClick={() => setActiveTab('todas')}
        >
          {t('home.tabAll')}
        </button>
        <button
          className={`tab-bar-btn ${activeTab === 'sugestoes' ? 'active' : ''}`}
          onClick={() => setActiveTab('sugestoes')}
        >
          {t('home.tabSuggestions')}
        </button>
      </div>

      {activeTab === 'todas' && (
        <>
          {/* Barra de Pesquisa */}
          <div className="search-bar mb-md">
            <span className="search-icon">🔍</span>
            <input
              type="search"
              placeholder={t('home.searchPlaceholder')}
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>

          {/* Filtros de categoria */}
          <div className="chip-scroller mb-lg">
            <button
              type="button"
              className={`tag ${!filterCategory ? 'tag-category' : ''}`}
              onClick={() => setFilterCategory('')}
            >
              {t('home.filterAll')}
            </button>
            {categories.map(cat => (
              <button
                key={cat}
                type="button"
                className={`tag ${filterCategory === cat ? 'tag-category' : ''}`}
                onClick={() => setFilterCategory(cat)}
              >
                {cat}
              </button>
            ))}
          </div>

          {loading ? (
            skeletonGrid(4)
          ) : filteredRecipes.length > 0 ? (
            <div className="recipe-grid">
              {filteredRecipes.map(recipe => (
                <RecipeCard key={recipe.id} recipe={recipe} t={t} onOpen={openRecipe} />
              ))}
            </div>
          ) : (
            <div className="empty-state">
              <div className="empty-state-icon">📖</div>
              <p>{t('home.emptyAllTitle')}</p>
              <p className="text-sm mt-sm">
                <Trans i18nKey="home.emptyAllDesc" t={t}>
                  Clique no botão <strong className="text-accent">＋</strong> para adicionar sua primeira receita!
                </Trans>
              </p>
            </div>
          )}
        </>
      )}

      {activeTab === 'sugestoes' && (
        <>
          <p className="text-secondary mb-lg text-base">
            {t('home.suggestionsDesc')}
          </p>

          {suggestionsLoading ? (
            skeletonGrid(3)
          ) : suggestions.length > 0 ? (
            <div className="recipe-grid">
              {suggestions.map(recipe => (
                <RecipeCard key={recipe.id} recipe={recipe} showScores t={t} onOpen={openRecipe} />
              ))}
            </div>
          ) : (
            <div className="empty-state">
              <div className="empty-state-icon">🧊</div>
              <p>{t('home.emptySuggTitle')}</p>
              <p className="text-sm mt-sm">
                {t('home.emptySuggDesc')}
              </p>
            </div>
          )}
        </>
      )}
    </div>
  );
}
