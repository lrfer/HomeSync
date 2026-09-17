import React, { createContext, useContext, useState, useEffect, useCallback, useMemo } from 'react';
import { User } from '../types';
import { clearApiCaches } from '../services/api/core';
import { authApi } from '../services/api';
import { clearAllOfflineData } from '../services/offlineSync';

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
  }, []);

  const logout = useCallback(() => {
    // R22-S5: revoga o refresh token no servidor ANTES de descartá-lo localmente. Sem isto ele
    // seguia válido por 30 dias e "sair" não encerrava nada de fato.
    const refreshToken = localStorage.getItem('refreshToken');
    if (refreshToken) {
      void authApi.logout(refreshToken);
    }

    localStorage.removeItem('currentUser');
    localStorage.removeItem('activeProfileId');
    localStorage.removeItem('jwtToken');
    localStorage.removeItem('jwtToken:refreshedAt');
    localStorage.removeItem('refreshToken');
    clearApiCaches();

    // R22-S6: o IndexedDB (caches offline + fila de mutações) sobrevivia ao logout. Encerrar
    // sessão é UMA operação: os três armazenamentos saem juntos.
    void clearAllOfflineData();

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
