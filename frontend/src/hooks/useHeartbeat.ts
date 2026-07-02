import { useState, useEffect } from 'react';
import { getApiBase, makeTimeoutSignal } from '../services/api';

export function useHeartbeat(isOnline: boolean) {
  const [backendAvailable, setBackendAvailable] = useState(true);

  useEffect(() => {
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
          signal: makeTimeoutSignal(4000)
        });
        setBackendAvailable(res.ok || res.status < 500);
      } catch {
        setBackendAvailable(false);
      }
    };

    checkBackendHeartbeat();
    const heartbeatInterval = setInterval(checkBackendHeartbeat, 30000);

    return () => {
      window.removeEventListener('backend-status-changed', handleBackendStatus);
      clearInterval(heartbeatInterval);
    };
  }, [isOnline]);

  return { backendAvailable, setBackendAvailable };
}
