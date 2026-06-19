import { useCallback, useEffect, useState } from 'react';
import HomeSyncIcon from './HomeSyncIcon';
import { Outlet, NavLink, useNavigate, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { getSyncQueue } from '../services/offlineSync';
import { useAuth } from '../context/AuthContext';
import { isNative } from '../utils/platform';

interface LayoutProps {
  isOnline: boolean;
}

export default function Layout({ isOnline }: LayoutProps) {
  const navigate = useNavigate();
  const location = useLocation();
  const { currentUser, logout: handleLogout } = useAuth();
  const isNativeApp = isNative();
  const { t } = useTranslation('common');
  const [pendingSyncCount, setPendingSyncCount] = useState(0);
  const [isLight, setIsLight] = useState(() => {
    return document.documentElement.classList.contains('light-theme');
  });

  const handleToggleTheme = () => {
    const nextLight = !isLight;
    if (nextLight) {
      document.documentElement.classList.add('light-theme');
      localStorage.setItem('theme', 'light');
    } else {
      document.documentElement.classList.remove('light-theme');
      localStorage.setItem('theme', 'dark');
    }
    setIsLight(nextLight);
    window.dispatchEvent(new Event('theme-changed'));
  };

  const updateQueueCount = async () => {
    try {
      const queue = await getSyncQueue();
      setPendingSyncCount(queue.length);
    } catch (err) {
      console.error(err);
    }
  };

  useEffect(() => {
    updateQueueCount();
    window.addEventListener('offline-queue-changed', updateQueueCount);
    window.addEventListener('online', updateQueueCount);
    
    const syncTheme = () => {
      setIsLight(document.documentElement.classList.contains('light-theme'));
    };
    window.addEventListener('theme-changed', syncTheme);

    return () => {
      window.removeEventListener('offline-queue-changed', updateQueueCount);
      window.removeEventListener('online', updateQueueCount);
      window.removeEventListener('theme-changed', syncTheme);
    };
  }, [isLight]);

  const hasAccess = useCallback((tab: string) => {
    const allowedTabs = currentUser?.allowedTabs || ["recipes", "shopping", "pantry", "diet", "dashboard"];
    return allowedTabs.includes(tab);
  }, [currentUser?.allowedTabs]);

  // Determinar a página com a maior prioridade de acesso permitida
  const getFallbackRoute = useCallback((): string => {
    const priority = ["dashboard", "recipes", "pantry", "diet", "shopping"];
    for (const tab of priority) {
      if (hasAccess(tab)) {
        if (tab === "dashboard") return "/dashboard";
        if (tab === "recipes") return isNative ? "/" : "/recipes";
        if (tab === "pantry") return "/pantry";
        if (tab === "diet") return "/diet";
        if (tab === "shopping") return "/shoppinglist";
      }
    }
    return "/settings";
  }, [hasAccess]);

  useEffect(() => {
    const path = location.pathname;
    let isPathBlocked = false;

    // Verificar se a rota atual está bloqueada
    if (path.startsWith('/recipes') && !hasAccess('recipes')) isPathBlocked = true;
    else if (path.startsWith('/pantry') && !hasAccess('pantry')) isPathBlocked = true;
    else if (path.startsWith('/diet') && !hasAccess('diet')) isPathBlocked = true;
    else if (path.startsWith('/shoppinglist') && !hasAccess('shopping')) isPathBlocked = true;
    else if (path.startsWith('/dashboard') && !hasAccess('dashboard')) isPathBlocked = true;
    else if (path === '/') {
      // Se estiver na Home ("/"), verifica se tem acesso à visualização padrão
      const defaultTab = isNative ? 'recipes' : 'dashboard';
      if (!hasAccess(defaultTab)) {
        isPathBlocked = true;
      }
    }

    if (isPathBlocked) {
      const fallback = getFallbackRoute();
      navigate(fallback);
    }
  }, [location.pathname, hasAccess, getFallbackRoute, navigate]);

  const showRecipeFab = hasAccess("recipes") && (isNative ? location.pathname === '/' : location.pathname === '/recipes');

  return (
    <div className="app-layout">
      {/* Header */}
      <header className="app-header">
        <a href="/" className="app-logo" onClick={(e) => { e.preventDefault(); navigate('/'); }}>
          <HomeSyncIcon size={32} />
          {!isNativeApp && (
            <span>
              Home<span style={{ background: 'linear-gradient(135deg, #8b5cf6, #06b6d4)', WebkitBackgroundClip: 'text', WebkitTextFillColor: 'transparent', backgroundClip: 'text' }}>Sync</span>
            </span>
          )}
        </a>
        <div className="header-actions" style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
          {currentUser && (
            <>
              <span className="hide-mobile" style={{ fontSize: '0.8rem', marginRight: 8, color: 'var(--text-secondary)' }}>
                👤 {currentUser.name} ({t(`roles.${currentUser.role}`)})
              </span>
              <button
                onClick={handleLogout}
                data-tooltip={t('action.logout')}
                className="header-tooltip"
                style={{
                  width: 32, height: 32,
                  display: 'inline-flex', alignItems: 'center', justifyContent: 'center',
                  fontSize: isNativeApp ? '1rem' : '0.75rem',
                  background: 'rgba(239, 68, 68, 0.1)',
                  border: '1px solid rgba(239, 68, 68, 0.2)',
                  color: 'var(--danger)',
                  cursor: 'pointer',
                  borderRadius: 'var(--border-radius-sm)',
                  fontWeight: '600',
                  transition: 'all var(--transition-fast)',
                  whiteSpace: 'nowrap',
                  padding: isNativeApp ? 0 : '0 10px',
                  minWidth: isNativeApp ? 32 : 'auto',
                }}
              >
                {isNativeApp ? '🚪' : `🚪 ${t('action.logout')}`}
              </button>
            </>
          )}
          {pendingSyncCount > 0 && (
            <button
              data-tooltip={t('sync.pending', { count: pendingSyncCount })}
              className="header-tooltip"
              onClick={() => window.dispatchEvent(new Event('trigger-manual-sync'))}
              style={{
                width: 32, height: 32,
                display: 'inline-flex', alignItems: 'center', justifyContent: 'center',
                fontSize: isNativeApp ? '0.7rem' : '0.75rem',
                color: '#fff',
                borderRadius: isNativeApp ? 'var(--border-radius-sm)' : 'var(--border-radius-full)',
                background: 'rgba(239, 68, 68, 0.85)',
                border: '1px solid rgba(239, 68, 68, 0.95)',
                animation: 'sync-pulse 2s infinite',
                fontWeight: '700',
                cursor: 'pointer',
                padding: isNativeApp ? 0 : '0 10px',
                minWidth: isNativeApp ? 32 : 'auto',
                gap: isNativeApp ? 0 : '4px',
                flexDirection: 'column',
                lineHeight: 1,
              }}
            >
              {isNativeApp ? (
                <>
                  <span style={{ fontSize: '0.6rem' }}>⏳</span>
                  <span style={{ fontSize: '0.6rem' }}>{pendingSyncCount}</span>
                </>
              ) : (
                <>{t('sync.saved', { count: pendingSyncCount })}</>
              )}
            </button>
          )}
          <button
            data-tooltip={isOnline ? t('status.onlineSync') : t('status.offline')}
            className="header-tooltip"
            onClick={() => isOnline && window.dispatchEvent(new Event('trigger-manual-sync'))}
            style={{
              width: 32, height: 32,
              display: 'inline-flex', alignItems: 'center', justifyContent: 'center',
              gap: '6px',
              color: isOnline ? 'var(--success)' : 'var(--warning)',
              borderRadius: isNativeApp ? 'var(--border-radius-sm)' : 'var(--border-radius-full)',
              background: isOnline ? 'rgba(52,211,153,0.1)' : 'rgba(251,191,36,0.1)',
              border: `1px solid ${isOnline ? 'rgba(52,211,153,0.2)' : 'rgba(251,191,36,0.2)'}`,
              padding: isNativeApp ? 0 : '0 10px',
              minWidth: isNativeApp ? 32 : 'auto',
              cursor: isOnline ? 'pointer' : 'default',
              fontSize: '0.75rem',
            }}
          >
            <span
              className="online-dot"
              style={{ background: isOnline ? 'var(--success)' : 'var(--warning)' }}
            />
            {!isNativeApp && <span style={{ fontSize: '0.75rem' }}>{isOnline ? t('status.online') : t('status.offline')}</span>}
          </button>
          <button
            onClick={handleToggleTheme}
            data-tooltip={isLight ? t('theme.dark') : t('theme.light')}
            className="header-tooltip"
            style={{
              width: 32, height: 32,
              display: 'inline-flex', alignItems: 'center', justifyContent: 'center',
              fontSize: '1rem',
              background: 'rgba(255, 255, 255, 0.04)',
              border: '1px solid rgba(255, 255, 255, 0.08)',
              cursor: 'pointer',
              borderRadius: 'var(--border-radius-sm)',
              transition: 'all var(--transition-fast)',
              color: 'var(--text-primary)',
              padding: 0,
            }}
          >
            {isLight ? '🌙' : '☀️'}
          </button>
        </div>
      </header>

      {/* Conteúdo Principal */}
      <main className="main-content">
        <Outlet />
      </main>

      {/* Navegação Inferior (Mobile) / Lateral (Desktop) */}
      <nav className="bottom-nav">
        {!isNative ? (
          <>
            {hasAccess("dashboard") && (
              <NavLink to="/" end className={({ isActive }) => `nav-item ${isActive ? 'active' : ''}`}>
                <span className="nav-icon">📊</span>
                <span>{t('nav.dashboard')}</span>
              </NavLink>
            )}
            {hasAccess("recipes") && (
              <NavLink to="/recipes" className={({ isActive }) => `nav-item ${isActive ? 'active' : ''}`}>
                <span className="nav-icon">🍔</span>
                <span>{t('nav.recipes')}</span>
              </NavLink>
            )}
          </>
        ) : (
          hasAccess("recipes") && (
            <NavLink to="/" end className={({ isActive }) => `nav-item ${isActive ? 'active' : ''}`}>
              <span className="nav-icon">🍔</span>
              <span>{t('nav.recipes')}</span>
            </NavLink>
          )
        )}
        {hasAccess("pantry") && (
          <NavLink to="/pantry" className={({ isActive }) => `nav-item ${isActive ? 'active' : ''}`}>
            <span className="nav-icon">🧊</span>
            <span>{t('nav.pantry')}</span>
          </NavLink>
        )}
        {hasAccess("diet") && (
          <NavLink to="/diet" className={({ isActive }) => `nav-item ${isActive ? 'active' : ''}`}>
            <span className="nav-icon">🍎</span>
            <span>{t('nav.diet')}</span>
          </NavLink>
        )}
        {hasAccess("shopping") && (
          <NavLink to="/shoppinglist" className={({ isActive }) => `nav-item ${isActive ? 'active' : ''}`}>
            <span className="nav-icon">🛒</span>
            <span>{t('nav.shopping')}</span>
          </NavLink>
        )}
        <NavLink to="/settings" className={({ isActive }) => `nav-item ${isActive ? 'active' : ''}`}>
          <span className="nav-icon">⚙️</span>
          <span>{t('nav.settings')}</span>
        </NavLink>
      </nav>

      {/* FAB: Adicionar Receita */}
      {showRecipeFab && (
        <button className="fab" onClick={() => navigate('/recipe/new')} title={t('layout.addRecipe')}>
          ＋
        </button>
      )}
    </div>
  );
}
