import { useEffect } from 'react';
import { authApi } from '../services/api';

interface User {
  id?: string;
  role: string;
  allowedTabs: string[];
}

export function usePermissionWatcher(
  currentUser: User | null,
  setCurrentUser: (u: any) => void,
  setActiveProfile: (p: any) => void,
  showSnackbar: (msg: string, type: 'success' | 'error' | 'info' | 'warning') => void
) {
  useEffect(() => {
    let lastNotificationTime = 0;
    const triggerPermissionsNotification = () => {
      const now = Date.now();
      if (now - lastNotificationTime > 2000) {
        showSnackbar('Suas permissões de acesso foram atualizadas!', 'info');
        lastNotificationTime = now;
      }
    };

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
  }, [currentUser, setCurrentUser, setActiveProfile, showSnackbar]);
}
