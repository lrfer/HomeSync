import React, { createContext, useContext, useState, useCallback, useMemo, useRef, useEffect } from 'react';

type SnackbarType = 'success' | 'error' | 'warning' | 'info';

interface SnackbarMessage {
  id: string;
  message: string;
  type: SnackbarType;
}

interface SnackbarContextProps {
  showSnackbar: (message: string, type?: SnackbarType) => void;
}

const SnackbarContext = createContext<SnackbarContextProps | undefined>(undefined);

const SnackbarOverlay = React.memo(({ snackbars, removeSnackbar }: { snackbars: SnackbarMessage[], removeSnackbar: (id: string) => void }) => {
  return (
    <div className="snackbar-container">
      {snackbars.map((item) => (
        <div key={item.id} className={`snackbar snackbar-${item.type}`}>
          <span className="snackbar-icon">
            {item.type === 'success' && '🟢'}
            {item.type === 'error' && '🔴'}
            {item.type === 'warning' && '🟡'}
            {item.type === 'info' && '🔵'}
          </span>
          <span className="snackbar-message">{item.message}</span>
          <button className="snackbar-close" onClick={() => removeSnackbar(item.id)}>
            ✕
          </button>
        </div>
      ))}
    </div>
  );
});
SnackbarOverlay.displayName = 'SnackbarOverlay';

export function SnackbarProvider({ children }: { children: React.ReactNode }) {
  const [snackbars, setSnackbars] = useState<SnackbarMessage[]>([]);
  const timeoutsRef = useRef<Map<string, any>>(new Map());

  const showSnackbar = useCallback((message: string, type: SnackbarType = 'info') => {
    const id = Math.random().toString(36).substring(2, 9);
    setSnackbars((prev) => [...prev, { id, message, type }]);

    // Auto-dismiss after 4 seconds
    const timeoutId = setTimeout(() => {
      setSnackbars((prev) => prev.filter((item) => item.id !== id));
      timeoutsRef.current.delete(id);
    }, 4000);
    timeoutsRef.current.set(id, timeoutId);
  }, []);

  const removeSnackbar = useCallback((id: string) => {
    if (timeoutsRef.current.has(id)) {
      clearTimeout(timeoutsRef.current.get(id));
      timeoutsRef.current.delete(id);
    }
    setSnackbars((prev) => prev.filter((item) => item.id !== id));
  }, []);

  useEffect(() => {
    const timeouts = timeoutsRef.current;
    return () => {
      // Cleanup all timeouts on unmount
      timeouts.forEach(timeoutId => clearTimeout(timeoutId));
      timeouts.clear();
    };
  }, []);

  const contextValue = useMemo(() => ({ showSnackbar }), [showSnackbar]);

  return (
    <SnackbarContext.Provider value={contextValue}>
      {children}
      <SnackbarOverlay snackbars={snackbars} removeSnackbar={removeSnackbar} />
    </SnackbarContext.Provider>
  );
}

// eslint-disable-next-line react-refresh/only-export-components -- hook coabita com o Provider neste módulo de contexto
export function useSnackbar() {
  const context = useContext(SnackbarContext);
  if (!context) {
    throw new Error('useSnackbar deve ser utilizado dentro de um SnackbarProvider');
  }
  return context;
}
