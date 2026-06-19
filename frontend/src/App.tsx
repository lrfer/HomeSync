import React, { useState, useEffect, lazy, Suspense } from 'react';
import { ConfirmDialog } from './components/ConfirmDialog';
import { AuthCard } from './components/auth/AuthCard';
import { BrowserRouter, Routes, Route, useNavigate, useLocation } from 'react-router-dom';
import Layout from './components/Layout';
import { SnackbarProvider, useSnackbar } from './context/SnackbarContext';
import { AuthProvider, useAuth } from './context/AuthContext';
import { isNative } from './utils/platform';
import { setupOnlineListener, syncOfflineData, getSyncQueue } from './services/offlineSync';
import { startSyncConnection } from './services/signalr';
import { App as CapApp } from '@capacitor/app';
import type { PluginListenerHandle } from '@capacitor/core';
import { LocalNotifications } from '@capacitor/local-notifications';
import { authApi, recipesApi, pantryApi, shoppingApi, getApiBase } from './services/api';
import { checkPantryExpiryNotifications } from './services/pantryNotifications';

const HomePage = lazy(() => import('./pages/HomePage'));
const RecipeDetailPage = lazy(() => import('./pages/RecipeDetailPage'));
const RecipeFormPage = lazy(() => import('./pages/RecipeFormPage'));
const PantryPage = lazy(() => import('./pages/PantryPage'));
const DietPage = lazy(() => import('./pages/DietPage'));
const ShoppingListPage = lazy(() => import('./pages/ShoppingListPage'));
const SettingsPage = lazy(() => import('./pages/SettingsPage'));
const CookingMode = lazy(() => import('./components/CookingMode'));
const DashboardPage = lazy(() => import('./pages/DashboardPage'));

function BackButtonHandler() {
  const navigate = useNavigate();
  const location = useLocation();
  const [showExitModal, setShowExitModal] = useState(false);
  const [showCookingExitModal, setShowCookingExitModal] = useState(false);

  useEffect(() => {
    const isNativeApp = isNative();
    if (!isNativeApp) return;

    let handler: PluginListenerHandle | null = null;
    const setupListener = async () => {
      handler = await CapApp.addListener('backButton', () => {
        if (location.pathname.startsWith('/cooking/')) {
          setShowCookingExitModal(true);
        } else if (location.pathname === '/') {
          setShowExitModal(true);
        } else {
          navigate(-1);
        }
      });
    };

    setupListener();

    return () => {
      if (handler) {
        handler.remove();
      }
    };
  }, [location, navigate]);

  return (
    <>
      {showExitModal && (
        <ConfirmDialog
          title="Sair do HomeSync?"
          message="Deseja realmente sair do aplicativo?"
          onConfirm={() => { setShowExitModal(false); CapApp.minimizeApp(); }}
          onCancel={() => setShowExitModal(false)}
        />
      )}
      {showCookingExitModal && (
        <ConfirmDialog
          title="Sair do Modo Culinária?"
          message="Deseja realmente sair do modo culinária?"
          onConfirm={() => { setShowCookingExitModal(false); navigate(-1); }}
          onCancel={() => setShowCookingExitModal(false)}
        />
      )}
    </>
  );
}


function PageLoader() {
  return (
    <div className="page-loader">
      <div className="page-loader-spinner" />
      <span className="page-loader-text">Carregando...</span>
    </div>
  );
}

function HomeRouter({ profileId }: { profileId: string | null }) {
  const isNativeApp = isNative();
  return isNativeApp ? (
    <HomePage profileId={profileId} />
  ) : (
    <DashboardPage profileId={profileId} />
  );
}

export default function App() {
  return (
    <AuthProvider>
      <SnackbarProvider>
        <AppContent />
      </SnackbarProvider>
    </AuthProvider>
  );
}

function AppContent() {
  const { showSnackbar } = useSnackbar();
  const { currentUser, activeProfile, setCurrentUser, setActiveProfile, logout } = useAuth();
  const [isOnline, setIsOnline] = useState(navigator.onLine);
  const [backendAvailable, setBackendAvailable] = useState(true);
  const [showReconnected, setShowReconnected] = useState(false);

  const effectiveOnline = isOnline && backendAvailable;

  useEffect(() => {
    const savedTheme = localStorage.getItem('theme');
    if (savedTheme === 'light') {
      document.documentElement.classList.add('light-theme');
    } else {
      document.documentElement.classList.remove('light-theme');
    }
  }, []);

  useEffect(() => {
    let reconnectedTimer: ReturnType<typeof setTimeout> | null = null;
    setupOnlineListener(async () => {
      setIsOnline(true);
      setBackendAvailable(true);
      setShowReconnected(true);
      if (reconnectedTimer) clearTimeout(reconnectedTimer);
      reconnectedTimer = setTimeout(() => setShowReconnected(false), 3000);
      showSnackbar('Sinal de rede recuperado! Sincronizando dados offline...', 'info');
      try {
        const success = await syncOfflineData({
          createRecipe: recipesApi.create,
          updateRecipe: recipesApi.update,
          deleteRecipe: recipesApi.delete,
          createPantryItem: pantryApi.create,
          updatePantryItem: pantryApi.update,
          deletePantryItem: pantryApi.delete,
          createShoppingItem: shoppingApi.create,
          updateShoppingItem: shoppingApi.update,
          deleteShoppingItem: shoppingApi.delete
        });
        if (success) {
          showSnackbar('Sincronização offline concluída com sucesso!', 'success');
          window.dispatchEvent(new Event('pantry-sync-updated'));
          window.dispatchEvent(new Event('recipes-sync-updated'));
        }
      } catch (err) {
        console.error('Falha ao sincronizar dados offline:', err);
      }
    });
    const handleManualSync = async () => {
      if (!navigator.onLine) {
        showSnackbar('Sem conexão com a internet.', 'error');
        return;
      }
      showSnackbar('Sincronizando com o servidor...', 'info');
      try {
        const queue = await getSyncQueue();
        if (queue.length === 0) {
          showSnackbar('Não há alterações pendentes para sincronizar.', 'info');
          return;
        }

        const success = await syncOfflineData({
          createRecipe: recipesApi.create,
          updateRecipe: recipesApi.update,
          deleteRecipe: recipesApi.delete,
          createPantryItem: pantryApi.create,
          updatePantryItem: pantryApi.update,
          deletePantryItem: pantryApi.delete,
          createShoppingItem: shoppingApi.create,
          updateShoppingItem: shoppingApi.update,
          deleteShoppingItem: shoppingApi.delete
        }, true);
        if (success) {
          showSnackbar('Dados sincronizados com sucesso!', 'success');
          window.dispatchEvent(new Event('pantry-sync-updated'));
          window.dispatchEvent(new Event('recipes-sync-updated'));
          window.dispatchEvent(new Event('shopping-sync-updated'));
        } else {
          showSnackbar('Conexão instável ou falha ao sincronizar com o servidor.', 'warning');
        }
      } catch (err) {
        showSnackbar('Erro ao sincronizar dados.', 'error');
        console.error(err);
      }
    };
    window.addEventListener('trigger-manual-sync', handleManualSync);

    window.addEventListener('offline', () => {
      setIsOnline(false);
      setShowReconnected(false);
    });

    const handleBackendStatus = (e: Event) => {
      const detail = (e as CustomEvent).detail;
      setBackendAvailable(detail?.available !== false);
    };
    window.addEventListener('backend-status-changed', handleBackendStatus);

    const checkBackendHeartbeat = async () => {
      if (!navigator.onLine) return;
      try {
        const res = await fetch(`${getApiBase()}/health`, {
          headers: { 'ngrok-skip-browser-warning': 'true' },
          signal: AbortSignal.timeout(4000)
        });
        setBackendAvailable(res.ok || res.status < 500);
      } catch {
        setBackendAvailable(false);
      }
    };

    checkBackendHeartbeat();
    const heartbeatInterval = setInterval(checkBackendHeartbeat, 30000);
    const isNativeApp = isNative();
    if (isNativeApp) {
      document.body.classList.add('is-native-app');
      // Solicitar permissão de notificações apenas no app nativo
      LocalNotifications.requestPermissions().catch(err => {
        console.error('Erro ao solicitar permissões de notificação:', err);
      });
    }

    let lastNotificationTime = 0;
    const triggerPermissionsNotification = () => {
      const now = Date.now();
      if (now - lastNotificationTime > 2000) {
        showSnackbar('Suas permissões de acesso foram atualizadas!', 'info');
        lastNotificationTime = now;
      }
    };

    // Função para buscar permissões atualizadas do backend
    const checkPermissions = async () => {
      const u = localStorage.getItem('currentUser');
      if (u) {
        try {
          const currentUserParsed = JSON.parse(u);
          if (currentUserParsed && currentUserParsed.id) {
            const updated = await authApi.getUser(currentUserParsed.id);
            if (updated && updated.allowedTabs) {
              const currentAllowed = currentUserParsed.allowedTabs || [];
              const updatedAllowed = updated.allowedTabs || [];
              const roleChanged = currentUserParsed.role !== updated.role;
              const permsChanged = currentAllowed.length !== updatedAllowed.length || !currentAllowed.every((val: string) => updatedAllowed.includes(val));
              
              if (roleChanged || permsChanged) {
                localStorage.setItem('currentUser', JSON.stringify(updated));
                setCurrentUser(updated);
                triggerPermissionsNotification();
              }
            }
          }
        } catch (err) {
          console.error('Erro ao sincronizar permissões em background:', err);
        }
      }
    };

    // Escutar eventos de alteração de permissão disparados manualmente por interceptador HTTP 403 ou cabeçalhos de resposta
    const handlePermsChange = () => {
      const u = localStorage.getItem('currentUser');
      if (u) {
        const parsed = JSON.parse(u);
        setCurrentUser(parsed);
        triggerPermissionsNotification();
      }
    };

    const handleUnauthorizedLogout = () => {
      setCurrentUser(null);
      setActiveProfile(null);
      showSnackbar('Sessão expirada. Por favor, faça login novamente.', 'error');
    };

    window.addEventListener('user-permissions-changed', handlePermsChange);
    window.addEventListener('unauthorized-logout', handleUnauthorizedLogout);
    window.addEventListener('focus', checkPermissions);

    return () => {
      window.removeEventListener('user-permissions-changed', handlePermsChange);
      window.removeEventListener('unauthorized-logout', handleUnauthorizedLogout);
      window.removeEventListener('focus', checkPermissions);
      window.removeEventListener('backend-status-changed', handleBackendStatus);
      window.removeEventListener('trigger-manual-sync', handleManualSync);
      clearInterval(heartbeatInterval);
    };
  }, [showSnackbar]);

  useEffect(() => {
    if (currentUser && activeProfile) {
      const cleanup = startSyncConnection(activeProfile, (type) => {
        if (type === 'pantry') {
          window.dispatchEvent(new Event('pantry-sync-updated'));
        } else if (type === 'shopping') {
          window.dispatchEvent(new Event('shopping-sync-updated'));
        }
      });
      return cleanup;
    }
  }, [currentUser, activeProfile]);

  // Verificar itens vencendo ao entrar no app e ao retomar do background
  useEffect(() => {
    if (!currentUser) return;

    checkPantryExpiryNotifications();

    const isNativeApp = isNative();
    if (!isNativeApp) return;

    let appStateHandler: PluginListenerHandle | null = null;
    CapApp.addListener('appStateChange', ({ isActive }) => {
      if (isActive) checkPantryExpiryNotifications();
    }).then(h => { appStateHandler = h; });

    return () => { appStateHandler?.remove(); };
  }, [currentUser]);

  const handleLogout = () => {
    logout();
    showSnackbar('Você saiu da sua conta.', 'info');
  };

  if (!currentUser) {
    return <AuthCard />;
  }

  // Permissões de telas
  const allowed = currentUser.allowedTabs || [];
  const hasAccess = (tab: string) => allowed.includes(tab);

  return (
    <BrowserRouter>
      <BackButtonHandler />
      {!effectiveOnline && (
        <div className="status-pill status-pill-offline" style={{ position: 'fixed', bottom: '80px', right: '16px', zIndex: 9999, pointerEvents: 'none', boxShadow: '0 4px 12px rgba(0,0,0,0.3)' }}>
          {!isOnline ? '⚠️ Modo Offline Ativo' : '🔴 Servidor Indisponível'}
        </div>
      )}
      {effectiveOnline && showReconnected && (
        <div className="status-pill status-pill-online" style={{ position: 'fixed', bottom: '80px', right: '16px', zIndex: 9999, pointerEvents: 'none', boxShadow: '0 4px 12px rgba(0,0,0,0.3)', transition: 'all 0.5s ease' }}>
          ✓ Sincronizado & Online
        </div>
      )}
      <Suspense fallback={<PageLoader />}>
        <Routes>
          <Route path="/" element={<Layout isOnline={effectiveOnline} />}>
            <Route index element={<HomeRouter profileId={activeProfile} />} />
            
            {hasAccess("recipes") && (
              <>
                <Route path="recipes" element={<HomePage profileId={activeProfile} />} />
                <Route path="recipe/:id" element={<RecipeDetailPage profileId={activeProfile} />} />
                <Route path="recipe/new" element={<RecipeFormPage profileId={activeProfile} />} />
                <Route path="recipe/edit/:id" element={<RecipeFormPage profileId={activeProfile} />} />
              </>
            )}

            {hasAccess("dashboard") && (
              <Route path="dashboard" element={<DashboardPage profileId={activeProfile} />} />
            )}
            
            {hasAccess("pantry") && (
              <Route path="pantry" element={<PantryPage profileId={activeProfile} />} />
            )}
            
            {hasAccess("diet") && (
              <Route path="diet" element={<DietPage profileId={activeProfile} />} />
            )}
            
            {hasAccess("shopping") && (
              <Route path="shoppinglist" element={<ShoppingListPage profileId={activeProfile} />} />
            )}

            <Route path="settings" element={
              <SettingsPage />
            } />
          </Route>
          <Route path="cooking/:id" element={<CookingMode />} />
        </Routes>
      </Suspense>
    </BrowserRouter>
  );
}
