import { useState, useEffect, useRef } from 'react';
import { getApiBase, makeTimeoutSignal } from '../services/api';

export function useHeartbeat(isOnline: boolean) {
  const [backendAvailable, setBackendAvailable] = useState(true);
  // Disponibilidade anterior — para detectar a TRANSIÇÃO indisponível→disponível.
  const wasAvailableRef = useRef(true);

  useEffect(() => {
    /**
     * Anuncia a recuperação do backend. O evento `online` do navegador só cobre queda de REDE;
     * quando é a API que sai do ar (rede de pé), nada avisava que dava para sincronizar de novo
     * — a fila offline ficava parada e itens seguiam presos com id `temp_`.
     */
    const applyAvailability = (available: boolean) => {
      setBackendAvailable(available);
      if (available && !wasAvailableRef.current) {
        window.dispatchEvent(new Event('backend-recovered'));
      }
      wasAvailableRef.current = available;
    };

    const handleBackendStatus = (e: Event) => {
      const detail = (e as CustomEvent).detail;
      applyAvailability(detail?.available !== false);
    };
    window.addEventListener('backend-status-changed', handleBackendStatus);

    const checkBackendHeartbeat = async () => {
      if (!navigator.onLine) return;
      try {
        const res = await fetch(`${getApiBase()}/health`, {
          headers: { 'ngrok-skip-browser-warning': 'true' },
          signal: makeTimeoutSignal(4000)
        });
        applyAvailability(res.ok || res.status < 500);
      } catch {
        applyAvailability(false);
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
