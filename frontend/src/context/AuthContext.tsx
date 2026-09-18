import React, { createContext, useContext, useState, useEffect, useCallback, useMemo } from 'react';
import { User } from '../types';
import { clearApiCaches, endSession } from '../services/api/core';
import { purgeForeignQueueActions } from '../services/offlineSync';

// =====================================================================
// Tipos
// =====================================================================

interface AuthContextValue {
  /** Usuário autenticado atual. `null` quando não há sessão ativa. */
  currentUser: User | null;
  /** ID do perfil ativo (família ou usuário individual). */
  activeProfile: string | null;
  /** Atualiza o usuário em estado e localStorage. */
  setCurrentUser: (user: User | null) => void;
  /** Atualiza o perfil ativo em estado e localStorage. */
  setActiveProfile: (id: string | null) => void;
  /**
   * Persiste login: salva token(s) no localStorage e atualiza o estado.
   * Chamado por handleLogin em App.tsx após uma resposta bem-sucedida da API.
   */
  login: (user: User, token: string, refreshToken?: string) => void;
  /** Limpa toda a sessão do localStorage e reseta o estado. */
  logout: () => void;
}

// =====================================================================
// Contexto
// =====================================================================

const AuthContext = createContext<AuthContextValue | null>(null);

// =====================================================================
// Hook
// =====================================================================

/**
 * Retorna o contexto de autenticação.
 * Lança erro se usado fora de `AuthProvider`.
 */
// eslint-disable-next-line react-refresh/only-export-components -- hook coabita com o Provider neste módulo de contexto
export function useAuth(): AuthContextValue {
  const ctx = useContext(AuthContext);
  if (!ctx) {
    throw new Error('useAuth() deve ser usado dentro de <AuthProvider>');
  }
  return ctx;
}

// =====================================================================
// Helpers de localStorage — centralizados aqui para evitar repetição
// =====================================================================

function readUser(): User | null {
  try {
    const raw = localStorage.getItem('currentUser');
    return raw ? (JSON.parse(raw) as User) : null;
  } catch {
    return null;
  }
}

function writeUser(user: User | null): void {
  if (user) {
    localStorage.setItem('currentUser', JSON.stringify(user));
  } else {
    localStorage.removeItem('currentUser');
  }
}

function readActiveProfile(): string | null {
  return localStorage.getItem('activeProfileId') || null;
}

function writeActiveProfile(id: string | null): void {
  if (id) {
    localStorage.setItem('activeProfileId', id);
  } else {
    localStorage.removeItem('activeProfileId');
  }
}

// =====================================================================
// Provider
// =====================================================================

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [currentUser, setCurrentUserState] = useState<User | null>(readUser);
  const [activeProfile, setActiveProfileState] = useState<string | null>(readActiveProfile);

  // Sincronizar activeProfile no localStorage sempre que mudar
  useEffect(() => {
    writeActiveProfile(activeProfile);
  }, [activeProfile]);

  // Sincronizar estado com outras abas
  useEffect(() => {
    const handleStorageChange = (e: StorageEvent) => {
      if (e.key === 'currentUser') {
        setCurrentUserState(readUser());
      }
      if (e.key === 'activeProfileId') {
        setActiveProfileState(readActiveProfile());
      }
      if (e.key === 'jwtToken' && !e.newValue) {
        setCurrentUserState(null);
        setActiveProfileState(null);
      }
    };
    window.addEventListener('storage', handleStorageChange);
    return () => window.removeEventListener('storage', handleStorageChange);
  }, []);

  const setCurrentUser = useCallback((user: User | null) => {
    writeUser(user);
    setCurrentUserState(user);
  }, []);

  const setActiveProfile = useCallback((id: string | null) => {
    // Troca de perfil invalida respostas cacheadas em memória (ETag/304) do perfil anterior (R19-A5).
    clearApiCaches();
    writeActiveProfile(id);
    setActiveProfileState(id);
  }, []);

  const login = useCallback((user: User, token: string, refreshToken?: string) => {
    // Sessão nova não pode herdar caches de resposta do usuário anterior (R19-A5).
    clearApiCaches();
    localStorage.setItem('jwtToken', token);
    if (refreshToken) localStorage.setItem('refreshToken', refreshToken);
    writeUser(user);
    setCurrentUserState(user);
    // Perfil padrão: família (se existir) ou o próprio usuário
    const profile = user.familyId || user.id || null;
    writeActiveProfile(profile);
    setActiveProfileState(profile);

    // R23-F2: alterações offline de OUTRA pessoa não têm mais destino neste aparelho; as do
    // próprio usuário (sessão que expirou) sobem agora, sem esperar o próximo evento de rede.
    if (user.id) {
      void purgeForeignQueueActions(user.id)
        .finally(() => window.dispatchEvent(new Event('session-started')));
    }
  }, []);

  const logout = useCallback(() => {
    // Revoga no servidor e limpa localStorage, caches em memória e IndexedDB — o mesmo caminho
    // do 401 (R23-F1), só que aqui a fila offline também sai: quem sai pode não voltar.
    endSession('logout');
    setCurrentUserState(null);
    setActiveProfileState(null);
  }, []);

  const contextValue = useMemo(() => ({
    currentUser, activeProfile, setCurrentUser, setActiveProfile, login, logout
  }), [currentUser, activeProfile, setCurrentUser, setActiveProfile, login, logout]);

  return (
    <AuthContext.Provider value={contextValue}>
      {children}
    </AuthContext.Provider>
  );
}
