import { useState, useEffect, useRef, useCallback } from 'react';
import { KeepAwake } from '@capacitor-community/keep-awake';
import { isCapacitor } from '../utils/platform';

export function useWakeLock() {
  const [isScreenActive, setIsScreenActive] = useState(false);
  const wakeLockRef = useRef<any>(null);

  const requestWakeLock = useCallback(async () => {
    if (isCapacitor()) {
      try {
        await KeepAwake.keepAwake();
        setIsScreenActive(true);
      } catch (e) {
        console.error('Falha ao ativar KeepAwake no Capacitor:', e);
      }
    } else if ('wakeLock' in navigator) {
      try {
        const lock = await (navigator as any).wakeLock.request('screen');
        wakeLockRef.current = lock;
        setIsScreenActive(true);
      } catch (e) {
        console.error('Falha ao ativar WakeLock na Web:', e);
      }
    }
  }, []);

  const releaseWakeLock = useCallback(async () => {
    if (isCapacitor()) {
      try {
        await KeepAwake.allowSleep();
        setIsScreenActive(false);
      } catch (e) {
        console.error('Falha ao desativar KeepAwake no Capacitor:', e);
      }
    } else {
      try {
        if (wakeLockRef.current) {
          await wakeLockRef.current.release();
          wakeLockRef.current = null;
        }
        setIsScreenActive(false);
      } catch (e) {
        console.error('Falha ao liberar WakeLock na Web:', e);
      }
    }
  }, []);

  const toggleWakeLock = useCallback(async () => {
    if (isScreenActive) {
      await releaseWakeLock();
    } else {
      await requestWakeLock();
    }
  }, [isScreenActive, requestWakeLock, releaseWakeLock]);

  // Limpa o wake lock no unmount do componente
  useEffect(() => {
    return () => {
      if (isCapacitor()) {
        KeepAwake.allowSleep().catch(() => {});
      } else if (wakeLockRef.current) {
        wakeLockRef.current.release().catch(() => {});
      }
    };
  }, []);

  return {
    isScreenActive,
    toggleWakeLock,
    requestWakeLock,
    releaseWakeLock
  };
}
