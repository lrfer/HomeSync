import { useCallback, useEffect, useState } from 'react';
import HomeSyncIcon from './HomeSyncIcon';
import { Outlet, NavLink, useNavigate, useLocation } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { getSyncQueue } from '../services/offlineSync';
import { useAuth } from '../context/AuthContext';
import { isNative } from '../utils/platform';
import styles from './Header.module.css';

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
              Home<span className="text-gradient">Sync</span>
            </span>
          )}
        </a>
        <div className={`${styles.headerActions} header-actions`}>
          {currentUser && (
            <>
              <span className={`hide-mobile ${styles.userNameLabel}`}>
                👤 {currentUser.name} ({t(`roles.${currentUser.role}`)})
              </span>
              <button
                onClick={handleLogout}
                data-tooltip={t('action.logout')}
                className={`header-tooltip ${styles.btnLogout} ${isNativeApp ? styles.btnLogoutCommonNative : styles.btnLogoutCommonWeb}`}
              >
                {isNativeApp ? '🚪' : `🚪 ${t('action.logout')}`}
              </button>
            </>
          )}
          {pendingSyncCount > 0 && (
            <button
              data-tooltip={t('sync.pending', { count: pendingSyncCount })}
              className={`header-tooltip ${styles.btnPendingSync} ${isNativeApp ? styles.btnPendingSyncNative : styles.btnPendingSyncWeb}`}
              onClick={() => window.dispatchEvent(new Event('trigger-manual-sync'))}
            >
              {isNativeApp ? (
                <>
                  <span className={styles.pendingSyncSpan}>⏳</span>
                  <span className={styles.pendingSyncSpan}>{pendingSyncCount}</span>
                </>
              ) : (
                <>{t('sync.saved', { count: pendingSyncCount })}</>
              )}
            </button>
          )}
          <button
            data-tooltip={isOnline ? t('status.onlineSync') : t('status.offline')}
            className={`header-tooltip ${styles.btnStatus} ${isOnline ? styles.btnStatusOnline : styles.btnStatusOffline} ${isNativeApp ? styles.btnStatusNative : styles.btnStatusWeb}`}
            onClick={() => isOnline && window.dispatchEvent(new Event('trigger-manual-sync'))}
          >
            <span className={`online-dot ${styles.onlineDot} ${isOnline ? styles.onlineDotOnline : styles.onlineDotOffline}`} />
            {!isNativeApp && <span className={styles.statusSpan}>{isOnline ? t('status.online') : t('status.offline')}</span>}
          </button>
          <button
            onClick={handleToggleTheme}
            data-tooltip={isLight ? t('theme.dark') : t('theme.light')}
            className={`header-tooltip ${styles.btnTheme}`}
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
