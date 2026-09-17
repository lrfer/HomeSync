import React, { useState, useEffect, lazy, Suspense } from 'react';
import { ConfirmDialog } from './components/ConfirmDialog';
import { ChunkErrorBoundary } from './components/ChunkErrorBoundary';
import { AuthCard } from './components/auth/AuthCard';
import { ResetPasswordCard } from './components/auth/ResetPasswordCard';
import { BrowserRouter, Routes, Route, useNavigate, useLocation, Navigate } from 'react-router-dom';
import Layout from './components/Layout';
import { SnackbarProvider, useSnackbar } from './context/SnackbarContext';
import { AuthProvider, useAuth } from './context/AuthContext';
import { isNative } from './utils/platform';
import { startSyncConnection } from './services/signalr';
import { App as CapApp } from '@capacitor/app';
import type { PluginListenerHandle } from '@capacitor/core';
import { LocalNotifications } from '@capacitor/local-notifications';
import { checkPantryExpiryNotifications } from './services/pantryNotifications';

// Custom Hooks
import { useOfflineSync } from './hooks/useOfflineSync';
import { useHeartbeat } from './hooks/useHeartbeat';
import { usePermissionWatcher } from './hooks/usePermissionWatcher';
import { ThemeProvider } from './context/ThemeContext';

const HomePage = lazy(() => import('./pages/HomePage'));
const RecipeDetailPage = lazy(() => import('./pages/RecipeDetailPage'));
const RecipeFormPage = lazy(() => import('./pages/RecipeFormPage'));
const PantryPage = lazy(() => import('./pages/PantryPage'));
const DietPage = lazy(() => import('./pages/DietPage'));
const ShoppingListPage = lazy(() => import('./pages/ShoppingListPage'));
const ReceiptReconciliationPage = lazy(() => import('./pages/ReceiptReconciliationPage'));
const SettingsPage = lazy(() => import('./pages/SettingsPage'));
const CookingMode = lazy(() => import('./components/CookingMode'));
const DashboardPage = lazy(() => import('./pages/DashboardPage'));
import { BackButtonHandler } from './components/BackButtonHandler';
import { PageLoader } from './components/ui/PageLoader';

function HomeRouter({ profileId }: { profileId: string | null }) {
  const isNativeApp = isNative();
  return isNativeApp ? (
    <HomePage profileId={profileId} />
  ) : (
    <DashboardPage profileId={profileId} />
  );
}

function AppContent() {
  const { showSnackbar } = useSnackbar();
  const { currentUser, activeProfile, setCurrentUser, setActiveProfile } = useAuth();

  const { isOnline } = useOfflineSync(showSnackbar);
  const { backendAvailable } = useHeartbeat(isOnline);
  usePermissionWatcher(currentUser, setCurrentUser, setActiveProfile, showSnackbar);

  const effectiveOnline = isOnline && backendAvailable;

  useEffect(() => {
    const isNativeApp = isNative();
    if (isNativeApp) {
      document.body.classList.add('is-native-app');
      LocalNotifications.requestPermissions().catch(err => {
        console.error('Erro ao solicitar permissões de notificação:', err);
      });
    }
  }, []);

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

  useEffect(() => {
    const handleConcurrency = () => {
      showSnackbar('Conflito de edição. Recarregando dados mais recentes...', 'warning');
      window.dispatchEvent(new Event('shopping-sync-updated'));
      window.dispatchEvent(new Event('pantry-sync-updated'));
    };
    window.addEventListener('concurrency-conflict', handleConcurrency);
    return () => window.removeEventListener('concurrency-conflict', handleConcurrency);
  }, [showSnackbar]);

  // R22-F2: o roteador precisa existir MESMO deslogado. Antes o `<BrowserRouter>` só era montado
  // depois do login, então não havia como ter uma rota pública — e o link de redefinição de senha
  // enviado por e-mail (`/reset-password?token=...`) caía na tela de login com o token perdido.
  if (!currentUser) {
    return (
      <BrowserRouter>
        <Routes>
          <Route path="/reset-password" element={<ResetPasswordCard />} />
          <Route path="*" element={<AuthCard />} />
        </Routes>
      </BrowserRouter>
    );
  }

  // Permissões de telas
  const allowed = currentUser.allowedTabs || [];
  const hasAccess = (tab: string) => allowed.includes(tab);

  return (
    <BrowserRouter>
      <BackButtonHandler />
      {/* Status de conexão é indicado APENAS pela bolinha no header (Layout) —
          sem banners/pills flutuantes para não poluir a interface. */}
      {/* Sem este boundary, um chunk que sumiu (build novo com a aba antiga aberta) derruba a
          árvore inteira e a tela fica cinza, sem mensagem. */}
      <ChunkErrorBoundary>
      <Suspense fallback={<PageLoader />}>
        <Routes>
          <Route path="/" element={<Layout isOnline={effectiveOnline} />}>
            <Route index element={<HomeRouter profileId={activeProfile} />} />
            
            {hasAccess("recipes") && (
              <>
                <Route path="recipes" element={<HomePage profileId={activeProfile} />} />
                <Route path="recipe/:id" element={<RecipeDetailPage />} />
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
              <>
                <Route path="shoppinglist" element={<ShoppingListPage profileId={activeProfile} />} />
                <Route path="shoppinglist/reconcile" element={<ReceiptReconciliationPage />} />
              </>
            )}

            <Route path="settings" element={
              <SettingsPage />
            } />
          </Route>
          <Route path="cooking/:id" element={<CookingMode />} />
          <Route path="*" element={<Navigate to="/" replace />} />
        </Routes>
      </Suspense>
      </ChunkErrorBoundary>
    </BrowserRouter>
  );
}

export default function App() {
  return (
    <AuthProvider>
      <ThemeProvider>
        <SnackbarProvider>
          <AppContent />
        </SnackbarProvider>
      </ThemeProvider>
    </AuthProvider>
  );
}
