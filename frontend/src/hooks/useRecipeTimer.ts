import { useState, useRef, useEffect, useCallback } from 'react';
import { isCapacitor } from '../utils/platform';
import { registerPlugin } from '@capacitor/core';
import { Recipe } from '../types';
import { useTranslation } from 'react-i18next';

const NativeTimerService = registerPlugin<any>('TimerService');

export function useRecipeTimer(recipe: Recipe | null, currentStepIndex: number) {
  const { t } = useTranslation(['recipes']);
  const [timerSeconds, setTimerSeconds] = useState(0);
  const [timerActive, setTimerActive] = useState(false);
  const [initialTimerSeconds, setInitialTimerSeconds] = useState(0);
  const timerIntervalRef = useRef<any>(null);
  const alarmTimeoutRef = useRef<any>(null);

  useEffect(() => {
    if (isCapacitor()) {
      NativeTimerService.requestNotificationPermission?.().catch(() => {});
    }
  }, []);

  const startNativeTimer = useCallback(async (seconds: number) => {
    if (!isCapacitor()) return;
    try {
      await NativeTimerService.startTimer({
        seconds,
        message: t('cooking.nativeTimerTitle', { step: currentStepIndex + 1, title: recipe?.title || 'Receita' })
      });
    } catch (e) { console.error(t('cooking.nativeTimerError'), e); }
  }, [recipe, currentStepIndex, t]);

  const stopNativeTimer = useCallback(async () => {
    if (!isCapacitor()) return;
    try { await NativeTimerService.stopTimer(); } catch { /* timer já parado ou indisponível */ }
  }, []);

  useEffect(() => {
    if (recipe) {
      stopNativeTimer();
      if (timerIntervalRef.current) { clearInterval(timerIntervalRef.current); timerIntervalRef.current = null; }
      const pre = (recipe as any).stepTimers?.[currentStepIndex];
      if (pre && pre > 0) { setTimerSeconds(pre); setInitialTimerSeconds(pre); }
      else { setTimerSeconds(0); setInitialTimerSeconds(0); }
      setTimerActive(false);
    }
  }, [currentStepIndex, recipe, stopNativeTimer]);

  const playAlarm = useCallback(() => {
    try {
      const audio = new Audio('/alarm.mp3');
      audio.play().catch(() => {});
      if ('vibrate' in navigator) navigator.vibrate([300, 100, 300, 100, 300]);
    } catch { /* áudio/vibração indisponível neste dispositivo */ }
  }, []);

  useEffect(() => {
    if (timerIntervalRef.current) { clearInterval(timerIntervalRef.current); timerIntervalRef.current = null; }
    if (timerActive && timerSeconds > 0) {
      timerIntervalRef.current = setInterval(() => {
        setTimerSeconds(s => {
          if (s <= 1) {
            clearInterval(timerIntervalRef.current);
            timerIntervalRef.current = null;
            setTimerActive(false);
            alarmTimeoutRef.current = setTimeout(() => playAlarm(), 50);
            return 0;
          }
          return s - 1;
        });
      }, 1000);
    } else if (!timerActive) {
      if (timerIntervalRef.current) { clearInterval(timerIntervalRef.current); timerIntervalRef.current = null; }
    }
    return () => { 
      if (timerIntervalRef.current) clearInterval(timerIntervalRef.current); 
      if (alarmTimeoutRef.current) clearTimeout(alarmTimeoutRef.current);
    };
    // timerSeconds é lido apenas como guarda inicial; a contagem usa updater
    // funcional, então o efeito deve reagir somente à (des)ativação do timer.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [timerActive, playAlarm]);

  const toggleTimer = useCallback(() => {
    if (timerSeconds <= 0) return;
    if (timerActive) {
      setTimerActive(false);
      stopNativeTimer();
    } else {
      setTimerActive(true);
      startNativeTimer(timerSeconds);
    }
  }, [timerSeconds, timerActive, stopNativeTimer, startNativeTimer]);

  const resetTimer = useCallback(() => {
    setTimerActive(false);
    setTimerSeconds(initialTimerSeconds);
    stopNativeTimer();
  }, [initialTimerSeconds, stopNativeTimer]);

  // R22-F2: ref para leitura atual sem stale closure em chamadas rápidas.
  const timerSecondsRef = useRef(timerSeconds);
  useEffect(() => { timerSecondsRef.current = timerSeconds; }, [timerSeconds]);

  const addTime = useCallback((secs: number) => {
    // Efeito fora do updater (R22-F2): updater deve ser puro; em StrictMode ele roda 2×
    // e iniciaria o timer nativo em duplicidade.
    const nw = timerSecondsRef.current + secs;
    setTimerSeconds(nw);
    if (timerActive) startNativeTimer(nw);
  }, [timerActive, startNativeTimer]);

  return {
    timerSeconds,
    timerActive,
    initialTimerSeconds,
    toggleTimer,
    resetTimer,
    addTime,
    setTimerSeconds,
    setInitialTimerSeconds
  };
}
