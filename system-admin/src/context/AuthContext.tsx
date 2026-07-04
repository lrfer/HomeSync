import React, { createContext, useContext, useEffect, useState } from 'react';
import type { User } from '../types';

interface AuthContextValue {
  currentUser: User | null;
  setCurrentUser: (user: User | null) => void;
  logout: () => void;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [currentUser, setCurrentUserState] = useState<User | null>(() => {
    const saved = localStorage.getItem('system_admin_user');
    return saved ? JSON.parse(saved) : null;
  });

  const setCurrentUser = (user: User | null) => {
    setCurrentUserState(user);
    if (user) {
      localStorage.setItem('system_admin_user', JSON.stringify(user));
    } else {
      localStorage.removeItem('system_admin_user');
    }
  };

  const logout = () => {
    setCurrentUserState(null);
    localStorage.removeItem('system_admin_user');
    localStorage.removeItem('system_admin_token');
    localStorage.removeItem('system_admin_refresh_token');
  };

  useEffect(() => {
    const onAuthExpired = () => logout();
    window.addEventListener('auth:expired', onAuthExpired);

    // R18-F1: sincroniza a sessão entre abas. O evento `storage` só dispara
    // em OUTRAS abas, mantendo-as alinhadas quando uma delas faz login/logout.
    const onStorage = (e: StorageEvent) => {
      // Logout propagado de outra aba (token removido).
      if (e.key === 'system_admin_token' && e.newValue === null) {
        setCurrentUserState(null);
        return;
      }
      // Login/troca de usuário propagado de outra aba.
      if (e.key === 'system_admin_user') {
        try {
          setCurrentUserState(e.newValue ? (JSON.parse(e.newValue) as User) : null);
        } catch {
          setCurrentUserState(null);
        }
      }
    };
    window.addEventListener('storage', onStorage);

    return () => {
      window.removeEventListener('auth:expired', onAuthExpired);
      window.removeEventListener('storage', onStorage);
    };
  }, []);

  return (
    <AuthContext.Provider value={{ currentUser, setCurrentUser, logout }}>
      {children}
    </AuthContext.Provider>
  );
}

export function useAuth() {
  const ctx = useContext(AuthContext);
  if (!ctx) throw new Error('useAuth must be used within AuthProvider');
  return ctx;
}
