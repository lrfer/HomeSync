import { useState, useEffect, useRef, useCallback } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { registerPlugin } from '@capacitor/core';
import { Recipe } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { isCapacitor } from '../utils/platform';
import { useWakeLock } from '../hooks/useWakeLock';
import { CookingTimerCircle } from './recipes/CookingTimerCircle';
import { styles } from './recipes/CookingMode.styles';
import { useTranslation } from 'react-i18next';

const NativeTimerService = registerPlugin<any>('TimerService');

export default function CookingMode() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { showSnackbar } = useSnackbar();
  const [recipe, setRecipe] = useState<Recipe | null>(null);
  const [loading, setLoading] = useState(true);
  const [currentStepIndex, setCurrentStepIndex] = useState(0);
  const { t } = useTranslation(['recipes']);

  // Timer
  const [timerSeconds, setTimerSeconds] = useState(0);
  const [timerActive, setTimerActive] = useState(false);
  const [initialTimerSeconds, setInitialTimerSeconds] = useState(0);
  const timerIntervalRef = useRef<any>(null);

  // Wake Lock Hook
  const { isScreenActive, toggleWakeLock, requestWakeLock } = useWakeLock();

  // KeepAwake on mount
  useEffect(() => {
    requestWakeLock();
  }, [id, requestWakeLock]);

  // Speech Synth
  const [speechSynth, setSpeechSynth] = useState<SpeechSynthesis | null>(null);

  // Voice commands hands-free
  const [voiceCommandsActive, setVoiceCommandsActive] = useState(false);
  const recognitionRef = useRef<any>(null);

  // Custom exit dialog
  const [showExitDialog, setShowExitDialog] = useState(false);

  // Swipe gesture refs
  const touchStartX = useRef(0);
  const touchStartY = useRef(0);
  const swiping = useRef(false);

  useEffect(() => {
    loadRecipe();
    if ('speechSynthesis' in window) setSpeechSynth(window.speechSynthesis);
    if (isCapacitor()) {
      NativeTimerService.requestNotificationPermission?.().catch(() => {});
    }
  }, [id]);

  // Native timer service
  const startNativeTimer = async (seconds: number) => {
    if (!isCapacitor()) return;
    try {
      await NativeTimerService.startTimer({
        seconds,
        message: t('cooking.nativeTimerTitle', { step: currentStepIndex + 1, title: recipe?.title || 'Receita' })
      });
    } catch (e) { console.error(t('cooking.nativeTimerError'), e); }
  };

  const stopNativeTimer = async () => {
    if (!isCapacitor()) return;
    try { await NativeTimerService.stopTimer(); } catch (e) {}
  };

  // Reset timer when step changes
  useEffect(() => {
    if (recipe) {
      stopNativeTimer();
      if (timerIntervalRef.current) { clearInterval(timerIntervalRef.current); timerIntervalRef.current = null; }
      const pre = (recipe as any).stepTimers?.[currentStepIndex];
      if (pre && pre > 0) { setTimerSeconds(pre); setInitialTimerSeconds(pre); }
      else { setTimerSeconds(0); setInitialTimerSeconds(0); }
      setTimerActive(false);
    }
  }, [currentStepIndex, recipe]);

  // Timer countdown
  useEffect(() => {
    if (timerIntervalRef.current) { clearInterval(timerIntervalRef.current); timerIntervalRef.current = null; }
    if (timerActive && timerSeconds > 0) {
      timerIntervalRef.current = setInterval(() => {
        setTimerSeconds(s => {
          if (s <= 1) {
            clearInterval(timerIntervalRef.current);
            timerIntervalRef.current = null;
            setTimerActive(false);
            setTimeout(() => playAlarm(), 50);
            return 0;
          }
          return s - 1;
        });
      }, 1000);
    }
    return () => { if (timerIntervalRef.current) { clearInterval(timerIntervalRef.current); timerIntervalRef.current = null; } };
  }, [timerActive]);

  async function loadRecipe() {
    if (!id) return;
    try { const data = await recipesApi.getById(id); setRecipe(data); }
    catch (err) { console.error(err); }
    setLoading(false);
  }

  function speakText(text: string) {
    if (!speechSynth) return;
    speechSynth.cancel();
    const u = new SpeechSynthesisUtterance(text); u.lang = 'pt-BR'; speechSynth.speak(u);
  }

  useEffect(() => {
    if (recipe?.instructions?.[currentStepIndex]) {
      speakText(`Passo ${currentStepIndex + 1}: ${recipe.steps[currentStepIndex]}`);
    }
  }, [currentStepIndex, recipe]);

  function playAlarm() {
    if ('vibrate' in navigator) navigator.vibrate([500, 250, 500, 250, 500]);
    speakText(t('cooking.alarmMsg'));
    try {
      const ctx = new (window.AudioContext || (window as any).webkitAudioContext)();
      [0, 0.3, 0.6].forEach(t => {
        const osc = ctx.createOscillator(); const gain = ctx.createGain();
        osc.type = 'sine'; osc.frequency.setValueAtTime(1200, ctx.currentTime + t);
        gain.gain.setValueAtTime(0.3, ctx.currentTime + t);
        gain.gain.exponentialRampToValueAtTime(0.001, ctx.currentTime + t + 0.15);
        osc.connect(gain); gain.connect(ctx.destination);
        osc.start(ctx.currentTime + t); osc.stop(ctx.currentTime + t + 0.15);
      });
    } catch (e) {}
  }

  function handleStartTimer(minutes: number) {
    const secs = minutes * 60;
    setTimerSeconds(secs);
    setInitialTimerSeconds(secs);
    setTimerActive(true);
    startNativeTimer(secs);
  }

  function handleToggleTimer() {
    if (timerActive) { setTimerActive(false); stopNativeTimer(); }
    else if (timerSeconds > 0) { setTimerActive(true); startNativeTimer(timerSeconds); }
  }

  function handleResetTimer() {
    setTimerActive(false); setTimerSeconds(0); setInitialTimerSeconds(0); stopNativeTimer();
    if (timerIntervalRef.current) { clearInterval(timerIntervalRef.current); timerIntervalRef.current = null; }
  }

  async function handleFinishCooking() {
    handleResetTimer();
    if (speechSynth) speechSynth.cancel();
    
    const activeProfile = localStorage.getItem('activeProfileId');
    if (recipe && recipe.id) {
      try {
        await recipesApi.cook(recipe.id, recipe.servings || 1);
      } catch (err) {
        console.error(t('cooking.finishError'), err);
      }
    }
    
    navigate(`/recipe/${recipe.id}`);
  }

  function handleExit() {
    handleResetTimer();
    if (speechSynth) speechSynth.cancel();
    navigate(-1);
  }

  // ===== SWIPE GESTURE HANDLERS =====
  const totalSteps = recipe?.instructions?.length || 0;

  const goNext = useCallback(() => {
    if (currentStepIndex < totalSteps - 1) setCurrentStepIndex(i => i + 1);
  }, [currentStepIndex, totalSteps]);

  const goPrev = useCallback(() => {
    if (currentStepIndex > 0) setCurrentStepIndex(i => i - 1);
  }, [currentStepIndex]);

  // Speech Recognition hands-free voice control
  useEffect(() => {
    const SpeechRecognition = (window as any).SpeechRecognition || (window as any).webkitSpeechRecognition;
    if (SpeechRecognition && voiceCommandsActive) {
      const rec = new SpeechRecognition();
      rec.continuous = true;
      rec.interimResults = false;
      rec.lang = 'pt-BR';

      rec.onresult = (e: any) => {
        const lastResultIndex = e.results.length - 1;
        const text = e.results[lastResultIndex][0].transcript.trim().toLowerCase();
        if (text.includes('próximo') || text.includes('próxima') || text.includes('next') || text.includes('avançar') || text.includes('seguinte')) {
          goNext();
        } else if (text.includes('voltar') || text.includes('anterior') || text.includes('back') || text.includes('retornar')) {
          goPrev();
        } else if (text.includes('repetir') || text.includes('repeat') || text.includes('falar novamente') || text.includes('ler') || text.includes('fale')) {
          if (recipe?.instructions?.[currentStepIndex]) {
            speakText(recipe.steps[currentStepIndex]);
          }
        }
      };

      rec.onerror = (e: any) => {
        console.warn(t('cooking.voiceWarning'), e.error);
      };

      rec.onend = () => {
        if (voiceCommandsActive) {
          try { rec.start(); } catch (err) {}
        }
      };

      recognitionRef.current = rec;
      try { rec.start(); } catch (err) {}
    }

    return () => {
      if (recognitionRef.current) {
        recognitionRef.current.stop();
      }
    };
  }, [voiceCommandsActive, currentStepIndex, recipe, goNext, goPrev]);

  const toggleVoiceCommands = () => {
    const SpeechRecognition = (window as any).SpeechRecognition || (window as any).webkitSpeechRecognition;
    if (!SpeechRecognition) {
      showSnackbar(t('cooking.voiceNotSupported'), 'warning');
      return;
    }

    if (voiceCommandsActive) {
      setVoiceCommandsActive(false);
      if (recognitionRef.current) {
        recognitionRef.current.stop();
      }
      speakText(t('cooking.voiceOff'));
    } else {
      setVoiceCommandsActive(true);
      speakText(t('cooking.voiceOn'));
    }
  };

  const handleTouchStart = (e: React.TouchEvent) => {
    touchStartX.current = e.touches[0].clientX;
    touchStartY.current = e.touches[0].clientY;
    swiping.current = true;
  };

  const handleTouchEnd = (e: React.TouchEvent) => {
    if (!swiping.current) return;
    swiping.current = false;
    const dx = e.changedTouches[0].clientX - touchStartX.current;
    const dy = e.changedTouches[0].clientY - touchStartY.current;
    // Only handle horizontal swipes (must be more horizontal than vertical, and > 60px)
    if (Math.abs(dx) > 60 && Math.abs(dx) > Math.abs(dy) * 1.5) {
      if (dx < 0) goNext();   // Swipe left = next
      else goPrev();          // Swipe right = previous
    }
  };

  const isLastStep = currentStepIndex >= totalSteps - 1;
  const hasSteps = totalSteps > 0;

  if (loading) return <div className="empty-state">{t('cooking.loading')}</div>;
  if (!recipe) return <div className="empty-state">{t('cooking.notFound')}</div>;

  const currentStepText = hasSteps ? (recipe.steps[currentStepIndex] || '') : t('cooking.noSteps');
  const formatTime = (s: number) => `${Math.floor(s / 60)}:${(s % 60).toString().padStart(2, '0')}`;

  return (
    <div style={styles.container as any}>

      {/* Custom Exit Dialog */}
      {showExitDialog && (
        <div style={styles.overlay as any} onClick={() => setShowExitDialog(false)}>
          <div style={styles.dialog as any} onClick={e => e.stopPropagation()}>
            <div style={styles.dialogIcon as any}>🍳</div>
            <h3 style={styles.dialogTitle as any}>{t('cooking.exitTitle')}</h3>
            <p style={styles.dialogText as any}>{t('cooking.exitMsg')}</p>
            <div style={styles.dialogActions as any}>
              <button style={styles.dialogBtnCancel as any} onClick={() => setShowExitDialog(false)}>
                {t('cooking.exitCancelBtn')}
              </button>
              <button style={styles.dialogBtnConfirm as any} onClick={handleExit}>{t('cooking.exitConfirmBtn')}</button>
            </div>
          </div>
        </div>
      )}

      {/* Header */}
      <header style={styles.header as any}>
        <h2 style={styles.headerTitle as any}>🍳 {recipe.title}</h2>
        <button style={styles.exitBtn as any} onClick={() => setShowExitDialog(true)}>✕</button>
      </header>

      {/* Step dots indicator */}
      {hasSteps && (
        <div style={styles.stepIndicator as any}>
          {recipe.steps.map((_, i) => (
            <div
              key={i}
              style={{
                height: 6,
                width: i === currentStepIndex ? 20 : 6,
                borderRadius: 3,
                background: i === currentStepIndex ? '#FF6B35' : i < currentStepIndex ? '#22c55e' : 'rgba(255,255,255,0.2)',
                transition: 'all 0.3s ease'
              }}
            />
          ))}
        </div>
      )}

      {/* Main swipeable content area */}
      <div
        style={styles.mainContent as any}
        onTouchStart={handleTouchStart}
        onTouchEnd={handleTouchEnd}
      >
        <span style={styles.stepLabel as any}>
          {t('cooking.stepOf', { current: currentStepIndex + 1, total: totalSteps })}
        </span>
        <p style={styles.stepText as any}>{currentStepText}</p>

        {/* Swipe hint */}
        <div style={styles.swipeHint as any}>
          {t('cooking.swipeHint')}
        </div>

        {/* Timer circular display - starts FULL orange, drains as time passes */}
        <CookingTimerCircle
          timerActive={timerActive}
          timerSeconds={timerSeconds}
          initialTimerSeconds={initialTimerSeconds}
          styles={styles}
        />
      </div>

      {/* Bottom controls */}
      <div style={styles.bottomBar as any}>
        {/* Timer presets / controls */}
        <div style={styles.timerRow as any}>
          {timerSeconds > 0 ? (
            <>
              <button style={{ ...(styles.timerBtn as any), background: timerActive ? '#f59e0b' : '#22c55e' }} onClick={handleToggleTimer}>
                {timerActive ? '⏸' : '▶'}
              </button>
              <span style={styles.timerText as any}>{formatTime(timerSeconds)}</span>
              <button style={{ ...(styles.timerBtn as any), background: '#ef4444' }} onClick={handleResetTimer}>✕</button>
            </>
          ) : (
            <>
              <span style={{ fontSize: '0.75rem', color: 'var(--text-secondary)', marginRight: 6 }}>⏰</span>
              {[1, 5, 10, 15].map(m => (
                <button key={m} style={styles.presetBtn as any} onClick={() => handleStartTimer(m)}>{m}m</button>
              ))}
            </>
          )}
        </div>

        {/* Navigation */}
        <div style={styles.navRow as any}>
          <button
            style={{ ...(styles.navBtn as any), opacity: currentStepIndex === 0 ? 0.35 : 1 }}
            disabled={currentStepIndex === 0}
            onClick={goPrev}
          >
            {t('cooking.prevBtn')}
          </button>

          <div style={styles.navCenter as any}>
            <button
              style={{
                ...(styles.navIconBtn as any),
                background: voiceCommandsActive ? '#22c55e' : 'var(--bg-primary)',
                color: '#fff',
                borderColor: voiceCommandsActive ? '#22c55e' : 'var(--border-color)',
                position: 'relative'
              }}
              onClick={toggleVoiceCommands}
              title={t('cooking.voiceTitle')}
            >
              {voiceCommandsActive ? '🎙️' : '🔇'}
            </button>

            <button
              style={{ ...(styles.navIconBtn as any), background: isScreenActive ? '#FF6B35' : 'var(--bg-primary)' }}
              onClick={toggleWakeLock}
              title={t('cooking.wakeTitle')}
            >{isScreenActive ? '💡' : '💤'}</button>
          </div>

          {isLastStep ? (
            <button
              style={{ ...(styles.navBtn as any), background: '#22c55e', color: '#fff', borderColor: '#22c55e' }}
              onClick={handleFinishCooking}
            >
              {t('cooking.finishBtn')}
            </button>
          ) : (
            <button
              style={{ ...(styles.navBtn as any), background: '#FF6B35', color: '#fff', borderColor: '#FF6B35' }}
              disabled={!hasSteps}
              onClick={goNext}
            >
              {t('cooking.nextBtn')}
            </button>
          )}
        </div>
      </div>
    </div>
  );
}


