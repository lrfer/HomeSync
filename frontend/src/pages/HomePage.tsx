import { useState, useEffect, useCallback, memo } from 'react';
import { useNavigate } from 'react-router-dom';
import type { TFunction } from 'i18next';
import { recipesApi } from '../services/api';
import { getLocalRecipes, setLocalRecipes, isOnline } from '../services/offlineSync';
import { Recipe } from '../types';
import { useTranslation, Trans } from 'react-i18next';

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
      className="glass-card recipe-card u-cursor-pointer u-position-relative"
      onClick={() => onOpen(recipe.id)}
    >
      {showScores && urgency > 0 && (
        <div className="u-position-absolute u-top-8 u-right-8 u-z-index-1 u-background-warning u-color-000 u-border-radius-20px u-padding-2px-10px u-font-size-0-72rem u-font-weight-700">
          {t('home.warningCloseToExpire')}
        </div>
      )}
      {recipe.imageUrl ? (
        <img src={recipe.imageUrl} alt={recipe.title} className="recipe-card-image" />
      ) : (
        <div className="recipe-card-image u-flex u-items-center u-justify-center u-text-3xl u-background-bg-tertiary">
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
          <div className="u-margin-top-6">
            <div className="u-flex u-items-center u-gap-1">
              <div className="u-flex-1 u-height-6 u-background-rgba-255-255-255-0-1 u-border-radius-3 u-overflow-hidden">
                <div style={{
                  width: `${match}%`, height: '100%',
                  background: match === 100 ? 'var(--success)' : match >= 50 ? 'var(--accent-primary)' : 'var(--warning)',
                  borderRadius: 3, transition: 'width 0.4s'
                }} />
              </div>
              <span className="u-text-xs u-text-secondary u-white-space-nowrap">
                {t('home.availableMatch', { match })}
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

  return (
    <div>
      <h1 className="section-title">
        <span className="text-gradient">{t('home.title')}</span>
      </h1>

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
          <div className="search-bar u-mb-lg">
            <span className="search-icon">🔍</span>
            <input
              type="text"
              placeholder={t('home.searchPlaceholder')}
              value={search}
              onChange={(e) => setSearch(e.target.value)}
            />
          </div>

          {/* Filtros de categoria */}
          <div className="flex gap-sm u-mb-lg u-flex-wrap">
            <button
              className={`tag ${!filterCategory ? 'tag-category' : ''} u-cursor-pointer`}
              onClick={() => setFilterCategory('')}
            >
              {t('home.filterAll')}
            </button>
            {categories.map(cat => (
              <button
                key={cat}
                className={`tag ${filterCategory === cat ? 'tag-category' : ''} u-cursor-pointer`}
                onClick={() => setFilterCategory(cat)}
              >
                {cat}
              </button>
            ))}
          </div>

          {loading ? (
            <div className="recipe-grid">
              {[1, 2, 3, 4].map(i => (
                <div key={i} className="glass-card recipe-card">
                  <div className="skeleton u-height-180" />
                  <div className="recipe-card-body">
                    <div className="skeleton u-mb-2 u-height-20 u-width-70" />
                    <div className="skeleton u-height-14 u-width-50" />
                  </div>
                </div>
              ))}
            </div>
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
              <p className="u-text-sm u-mt-2">
                <Trans i18nKey="home.emptyAllDesc" t={t}>
                  Clique no botão <strong className="u-text-accent">＋</strong> para adicionar sua primeira receita!
                </Trans>
              </p>
            </div>
          )}
        </>
      )}

      {activeTab === 'sugestoes' && (
        <>
          <p className="u-text-secondary u-mb-lg u-text-base">
            {t('home.suggestionsDesc')}
          </p>

          {suggestionsLoading ? (
            <div className="recipe-grid">
              {[1, 2, 3].map(i => (
                <div key={i} className="glass-card recipe-card">
                  <div className="skeleton u-height-180" />
                  <div className="recipe-card-body">
                    <div className="skeleton u-mb-2 u-height-20 u-width-70" />
                    <div className="skeleton u-w-full u-height-6" />
                  </div>
                </div>
              ))}
            </div>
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
              <p className="u-text-sm u-mt-2">
                {t('home.emptySuggDesc')}
              </p>
            </div>
          )}
        </>
      )}
    </div>
  );
}
