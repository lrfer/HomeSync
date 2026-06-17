import React, { useState, useEffect, lazy, Suspense } from 'react';
import { BrowserRouter, Routes, Route, useNavigate, useLocation } from 'react-router-dom';
import Layout from './components/Layout';

const HomePage = lazy(() => import('./pages/HomePage'));
const RecipeDetailPage = lazy(() => import('./pages/RecipeDetailPage'));
const RecipeFormPage = lazy(() => import('./pages/RecipeFormPage'));
const PantryPage = lazy(() => import('./pages/PantryPage'));
const DietPage = lazy(() => import('./pages/DietPage'));
const ShoppingListPage = lazy(() => import('./pages/ShoppingListPage'));
const SettingsPage = lazy(() => import('./pages/SettingsPage'));
const CookingMode = lazy(() => import('./components/CookingMode'));
const DashboardPage = lazy(() => import('./pages/DashboardPage'));
import { setupOnlineListener, syncOfflineData } from './services/offlineSync';
import { startSyncConnection } from './services/signalr';
import { App as CapApp } from '@capacitor/app';
import { LocalNotifications } from '@capacitor/local-notifications';
import { authApi, recipesApi, pantryApi, shoppingApi } from './services/api';
import { checkPantryExpiryNotifications } from './services/pantryNotifications';
import { User } from './types';

function BackButtonHandler() {
  const navigate = useNavigate();
  const location = useLocation();
  const [showExitModal, setShowExitModal] = useState(false);
  const [showCookingExitModal, setShowCookingExitModal] = useState(false);

  useEffect(() => {
    const isNative = (window as any).Capacitor && (window as any).Capacitor.getPlatform() !== 'web';
    if (!isNative) return;

    let handler: any;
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
        <div className="modal-overlay" style={{ display: 'flex', zIndex: 9999 }} onClick={() => setShowExitModal(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ padding: 'var(--space-lg)', borderRadius: 'var(--border-radius-lg)', background: 'var(--bg-secondary)', border: 'var(--glass-border)', maxWidth: 320, textAlign: 'center', boxShadow: 'var(--shadow-lg)' }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)', color: 'var(--text-primary)' }}>Sair do HomeSync?</h3>
            <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-lg)', fontSize: '0.9rem' }}>
              Deseja realmente sair do aplicativo?
            </p>
            <div className="flex gap-md">
              <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setShowExitModal(false)}>
                Cancelar
              </button>
              <button className="btn btn-primary" style={{ flex: 1 }} onClick={() => {
                setShowExitModal(false);
                CapApp.minimizeApp();
              }}>
                Confirmar
              </button>
            </div>
          </div>
        </div>
      )}

      {showCookingExitModal && (
        <div className="modal-overlay" style={{ display: 'flex', zIndex: 9999 }} onClick={() => setShowCookingExitModal(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ padding: 'var(--space-lg)', borderRadius: 'var(--border-radius-lg)', background: 'var(--bg-secondary)', border: 'var(--glass-border)', maxWidth: 320, textAlign: 'center', boxShadow: 'var(--shadow-lg)' }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)', color: 'var(--text-primary)' }}>Sair do Modo Culinária?</h3>
            <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-lg)', fontSize: '0.9rem' }}>
              Deseja realmente sair do modo culinária?
            </p>
            <div className="flex gap-md">
              <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setShowCookingExitModal(false)}>
                Cancelar
              </button>
              <button className="btn btn-primary" style={{ flex: 1 }} onClick={() => {
                setShowCookingExitModal(false);
                navigate(-1);
              }}>
                Confirmar
              </button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}

import { SnackbarProvider, useSnackbar } from './context/SnackbarContext';

function PageLoader() {
  return (
    <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', justifyContent: 'center', minHeight: '50vh', gap: '16px' }}>
      <div style={{
        border: '3px solid rgba(255, 255, 255, 0.05)',
        width: '36px',
        height: '36px',
        borderRadius: '50%',
        borderLeftColor: 'var(--accent-primary)',
        animation: 'spin 0.8s linear infinite'
      }} />
      <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', fontWeight: 500 }}>Carregando...</span>
    </div>
  );
}

function HomeRouter({ profileId }: { profileId: string | null }) {
  const isNative = (window as any).Capacitor && (window as any).Capacitor.getPlatform() !== 'web';
  return isNative ? (
    <HomePage profileId={profileId} />
  ) : (
    <DashboardPage profileId={profileId} />
  );
}

export default function App() {
  return (
    <SnackbarProvider>
      <AppContent />
    </SnackbarProvider>
  );
}

function AppContent() {
  const { showSnackbar } = useSnackbar();
  const [isOnline, setIsOnline] = useState(navigator.onLine);
  const [showReconnected, setShowReconnected] = useState(false);
  const [currentUser, setCurrentUser] = useState<User | null>(() => {
    try {
      const u = localStorage.getItem('currentUser');
      return u ? JSON.parse(u) : null;
    } catch {
      return null;
    }
  });

  const [activeProfile, setActiveProfile] = useState<string | null>(
    localStorage.getItem('activeProfileId') || null
  );

  const [loginEmail, setLoginEmail] = useState('');
  const [loginName, setLoginName] = useState('');
  const [loginPassword, setLoginPassword] = useState('');
  const [showPassword, setShowPassword] = useState(false);
  const [loginFamilyCode, setLoginFamilyCode] = useState('');
  const [isRegister, setIsRegister] = useState(false);
  const [isForgotPassword, setIsForgotPassword] = useState(false);
  const [loginLoading, setLoginLoading] = useState(false);

  useEffect(() => {
    const savedTheme = localStorage.getItem('theme');
    if (savedTheme === 'light') {
      document.documentElement.classList.add('light-theme');
    } else {
      document.documentElement.classList.remove('light-theme');
    }
  }, []);

  useEffect(() => {
    let reconnectedTimer: any;
    setupOnlineListener(async () => {
      setIsOnline(true);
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
    window.addEventListener('offline', () => {
      setIsOnline(false);
      setShowReconnected(false);
    });
    const isNative = (window as any).Capacitor && (window as any).Capacitor.getPlatform() !== 'web';
    if (isNative) {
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
    };
  }, [showSnackbar]);

  useEffect(() => {
    if (activeProfile) localStorage.setItem('activeProfileId', activeProfile);
  }, [activeProfile]);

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

    const isNativeApp = (window as any).Capacitor && (window as any).Capacitor.getPlatform() !== 'web';
    if (!isNativeApp) return;

    let appStateHandler: any;
    CapApp.addListener('appStateChange', ({ isActive }) => {
      if (isActive) checkPantryExpiryNotifications();
    }).then(h => { appStateHandler = h; });

    return () => { appStateHandler?.remove(); };
  }, [currentUser]);

  const handleLogin = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!loginEmail) return;
    if (!loginPassword) {
      showSnackbar('Senha é obrigatória.', 'error');
      return;
    }
    setLoginLoading(true);
    try {
      let user;
      if (isRegister) {
        user = await authApi.register(
          loginEmail,
          loginPassword,
          loginName || null,
          loginFamilyCode || null
        );
      } else {
        user = await authApi.login(loginEmail, loginPassword);
      }
      setCurrentUser(user);
      localStorage.setItem('currentUser', JSON.stringify(user));
      setActiveProfile(user.familyId || user.id || null);
      showSnackbar(isRegister ? 'Conta criada com sucesso!' : 'Bem-vindo ao HomeSync!', 'success');
    } catch (err: any) {
      const isNetwork = err.message?.toLowerCase().includes('fetch') || err.message?.toLowerCase().includes('network');
      const msg = isNetwork
        ? 'Não foi possível conectar ao servidor. Verifique sua conexão e tente novamente.'
        : err.message || (isRegister
          ? 'Não foi possível criar a conta. Verifique os dados e tente novamente.'
          : 'E-mail ou senha incorretos. Verifique suas credenciais e tente novamente.');
      showSnackbar(msg, 'error');
    }
    setLoginLoading(false);
  };

  const handleForgotPassword = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!loginEmail) {
      showSnackbar('E-mail é obrigatório.', 'error');
      return;
    }
    setLoginLoading(true);
    try {
      const res = await authApi.forgotPassword(loginEmail);
      showSnackbar(res.message || 'Instruções enviadas com sucesso!', 'success');
      setIsForgotPassword(false);
    } catch (err: any) {
      showSnackbar(err.message || 'Erro ao processar solicitação.', 'error');
    }
    setLoginLoading(false);
  };

  const handleLogout = () => {
    setCurrentUser(null);
    setActiveProfile(null);
    localStorage.removeItem('currentUser');
    localStorage.removeItem('activeProfileId');
    localStorage.removeItem('jwtToken');
    showSnackbar('Você saiu da sua conta.', 'info');
  };

  if (!currentUser) {
    return (
      <div className="app-layout" style={{ display: 'flex', justifyContent: 'center', alignItems: 'center', minHeight: '100vh', background: 'var(--bg-primary)', padding: 'var(--space-md)' }}>
        <div className="glass-card" style={{ maxWidth: 400, width: '100%', padding: 'var(--space-lg)', textAlign: 'center', border: '1px solid rgba(255,255,255,0.08)', boxShadow: 'var(--shadow-lg)' }}>
          <span style={{ fontSize: '3rem' }}>🏡</span>
          <h2 style={{ margin: 'var(--space-sm) 0 var(--space-xs) 0', color: 'var(--text-primary)' }}>HomeSync</h2>
          <p style={{ color: 'var(--text-secondary)', fontSize: '0.9rem', marginBottom: 'var(--space-lg)' }}>Gestão Integrada de Lar, Gastos e Alimentação</p>

          {isForgotPassword ? (
            <form onSubmit={handleForgotPassword} className="flex flex-col gap-sm" style={{ textAlign: 'left' }}>
              <h3 style={{ color: 'var(--text-primary)', marginBottom: 'var(--space-sm)', textAlign: 'center' }}>Recuperar Senha</h3>
              <p style={{ color: 'var(--text-secondary)', fontSize: '0.85rem', marginBottom: 'var(--space-md)', textAlign: 'center' }}>
                Informe seu e-mail para receber as instruções de redefinição de senha.
              </p>

              <div>
                <label className="form-label">E-mail</label>
                <input 
                  type="email" 
                  placeholder="Ex: seuemail@email.com" 
                  value={loginEmail} 
                  onChange={(e) => setLoginEmail(e.target.value)} 
                  required 
                  style={{ width: '100%', padding: '10px', background: 'var(--bg-primary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none' }}
                />
              </div>

              <button 
                type="submit" 
                className="btn btn-primary" 
                style={{ width: '100%', padding: '12px', marginTop: 'var(--space-sm)', fontWeight: 'bold' }}
                disabled={loginLoading}
              >
                {loginLoading ? 'Enviando...' : 'Enviar Instruções'}
              </button>

              <button 
                type="button" 
                onClick={() => setIsForgotPassword(false)} 
                className="btn btn-secondary" 
                style={{ width: '100%', padding: '12px', marginTop: 'var(--space-xs)', fontWeight: 'bold' }}
              >
                Voltar para o Login
              </button>
            </form>
          ) : (
            <form onSubmit={handleLogin} className="flex flex-col gap-sm" style={{ textAlign: 'left' }}>
              <div style={{ display: 'flex', justifyContent: 'space-around', marginBottom: 'var(--space-md)', borderBottom: '1px solid rgba(255,255,255,0.08)', paddingBottom: '10px' }}>
                <button 
                  type="button" 
                  onClick={() => setIsRegister(false)} 
                  style={{ background: 'none', border: 'none', color: !isRegister ? 'var(--accent-primary)' : 'var(--text-secondary)', fontWeight: !isRegister ? 'bold' : 'normal', cursor: 'pointer', fontSize: '1rem' }}
                >
                  Login
                </button>
                <button 
                  type="button" 
                  onClick={() => setIsRegister(true)} 
                  style={{ background: 'none', border: 'none', color: isRegister ? 'var(--accent-primary)' : 'var(--text-secondary)', fontWeight: isRegister ? 'bold' : 'normal', cursor: 'pointer', fontSize: '1rem' }}
                >
                  Cadastrar-se
                </button>
              </div>

              <div>
                <label className="form-label">E-mail</label>
                <input 
                  type="email" 
                  placeholder="Ex: seuemail@email.com" 
                  value={loginEmail} 
                  onChange={(e) => setLoginEmail(e.target.value)} 
                  required 
                  style={{ width: '100%', padding: '10px', background: 'var(--bg-primary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none' }}
                />
              </div>

              <div>
                <label className="form-label">Senha</label>
                <div style={{ position: 'relative' }}>
                  <input 
                    type={showPassword ? 'text' : 'password'} 
                    placeholder="Sua senha" 
                    value={loginPassword} 
                    onChange={(e) => setLoginPassword(e.target.value)} 
                    required 
                    style={{ width: '100%', padding: '10px 40px 10px 10px', background: 'var(--bg-primary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none' }}
                  />
                  <button
                    type="button"
                    onClick={() => setShowPassword(!showPassword)}
                    style={{
                      position: 'absolute',
                      right: '10px',
                      top: '50%',
                      transform: 'translateY(-50%)',
                      background: 'none',
                      border: 'none',
                      color: 'var(--text-secondary)',
                      cursor: 'pointer',
                      fontSize: '0.9rem',
                      padding: '4px',
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'center'
                    }}
                    title={showPassword ? "Ocultar Senha" : "Mostrar Senha"}
                  >
                    {showPassword ? "👁️" : "🙈"}
                  </button>
                </div>
              </div>
              
              {!isRegister && (
                <div style={{ textAlign: 'right' }}>
                  <button 
                    type="button" 
                    onClick={() => setIsForgotPassword(true)} 
                    style={{ background: 'none', border: 'none', color: 'var(--text-secondary)', fontSize: '0.8rem', cursor: 'pointer', textDecoration: 'underline', padding: '0' }}
                  >
                    Esqueci minha senha
                  </button>
                </div>
              )}
              
              {isRegister && (
                <>
                  <div>
                    <label className="form-label">Nome (Opcional)</label>
                    <input 
                      type="text" 
                      placeholder="Ex: Luiz" 
                      value={loginName} 
                      onChange={(e) => setLoginName(e.target.value)} 
                      style={{ width: '100%', padding: '10px', background: 'var(--bg-primary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none' }}
                    />
                  </div>

                  <div>
                    <label className="form-label">Código da Família (Opcional)</label>
                    <input 
                      type="text" 
                      placeholder="Ex: ABCD12" 
                      value={loginFamilyCode} 
                      onChange={(e) => setLoginFamilyCode(e.target.value)} 
                      style={{ width: '100%', padding: '10px', background: 'var(--bg-primary)', border: '1px solid var(--border-color)', borderRadius: 'var(--border-radius-md)', color: 'var(--text-primary)', outline: 'none' }}
                    />
                  </div>
                </>
              )}

              <button 
                type="submit" 
                className="btn btn-primary" 
                style={{ width: '100%', padding: '12px', marginTop: 'var(--space-sm)', fontWeight: 'bold' }}
                disabled={loginLoading}
              >
                {loginLoading ? 'Carregando...' : (isRegister ? 'Registrar e Entrar' : 'Acessar App')}
              </button>
            </form>
          )}

          <div style={{ margin: 'var(--space-md) 0', position: 'relative' }}>
            <hr style={{ border: '0', borderTop: '1px solid rgba(255,255,255,0.08)' }} />
            <span style={{ position: 'absolute', top: '-10px', left: '50%', transform: 'translateX(-50%)', background: 'var(--bg-secondary)', padding: '0 8px', fontSize: '0.8rem', color: 'var(--text-secondary)' }}>OU</span>
          </div>

          <button 
            type="button" 
            className="btn btn-secondary" 
            style={{ width: '100%', padding: '12px', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', opacity: 0.5, cursor: 'not-allowed' }}
            disabled
          >
            <svg width="18" height="18" viewBox="0 0 24 24"><path d="M22.56 12.25c0-.78-.07-1.53-.2-2.25H12v4.26h5.92c-.26 1.37-1.04 2.53-2.21 3.31v2.77h3.57c2.08-1.92 3.28-4.74 3.28-8.09z" fill="#4285F4"/><path d="M12 23c2.97 0 5.46-.98 7.28-2.66l-3.57-2.77c-.98.66-2.23 1.06-3.71 1.06-2.86 0-5.29-1.93-6.16-4.53H2.18v2.84C3.99 20.53 7.7 23 12 23z" fill="#34A853"/><path d="M5.84 14.09c-.22-.66-.35-1.36-.35-2.09s.13-1.43.35-2.09V7.06H2.18C1.43 8.55 1 10.22 1 12s.43 3.45 1.18 4.94l2.85-2.22.81-.63z" fill="#FBBC05"/><path d="M12 5.38c1.62 0 3.06.56 4.21 1.64l3.15-3.15C17.45 2.09 14.97 1 12 1 7.7 1 3.99 3.47 2.18 7.06l3.66 2.84c.87-2.6 3.3-4.52 6.16-4.52z" fill="#EA4335"/></svg>
            Entrar com Google
          </button>
          <p style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', marginTop: '8px' }}>Google SSO em homologação (Use e-mail acima para teste)</p>
        </div>
      </div>
    );
  }

  // Permissões de telas
  const allowed = currentUser.allowedTabs || [];
  const hasAccess = (tab: string) => allowed.includes(tab);

  return (
    <BrowserRouter>
      <BackButtonHandler />
      {!isOnline && (
        <div style={{
          position: 'fixed',
          bottom: '80px',
          right: '16px',
          background: 'var(--warning)',
          color: '#000',
          padding: '8px 16px',
          borderRadius: '24px',
          fontWeight: 'bold',
          fontSize: '0.85rem',
          boxShadow: '0 4px 12px rgba(0,0,0,0.3)',
          display: 'flex',
          alignItems: 'center',
          gap: '8px',
          zIndex: 9999,
          pointerEvents: 'none'
        }}>
          ⚠️ Modo Offline Ativo
        </div>
      )}
      {isOnline && showReconnected && (
        <div style={{
          position: 'fixed',
          bottom: '80px',
          right: '16px',
          background: 'var(--success)',
          color: '#fff',
          padding: '8px 16px',
          borderRadius: '24px',
          fontWeight: 'bold',
          fontSize: '0.85rem',
          boxShadow: '0 4px 12px rgba(0,0,0,0.3)',
          display: 'flex',
          alignItems: 'center',
          gap: '8px',
          zIndex: 9999,
          pointerEvents: 'none',
          transition: 'all 0.5s ease'
        }}>
          ✓ Sincronizado & Online
        </div>
      )}
      <Suspense fallback={<PageLoader />}>
        <Routes>
          <Route path="/" element={<Layout isOnline={isOnline} currentUser={currentUser} handleLogout={handleLogout} />}>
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
              <SettingsPage 
                activeProfile={activeProfile} 
                setActiveProfile={setActiveProfile} 
                currentUser={currentUser} 
                setCurrentUser={setCurrentUser} 
                handleLogout={handleLogout} 
              />
            } />
          </Route>
          <Route path="cooking/:id" element={<CookingMode />} />
        </Routes>
      </Suspense>
    </BrowserRouter>
  );
}
