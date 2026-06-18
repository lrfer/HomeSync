import { useState, useEffect, useRef, useCallback } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { KeepAwake } from '@capacitor-community/keep-awake';
import { registerPlugin } from '@capacitor/core';
import { Recipe } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { isCapacitor } from '../utils/platform';

const NativeTimerService = registerPlugin<any>('TimerService');

export default function CookingMode() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { showSnackbar } = useSnackbar();
  const [recipe, setRecipe] = useState<Recipe | null>(null);
  const [loading, setLoading] = useState(true);
  const [currentStepIndex, setCurrentStepIndex] = useState(0);

  // Timer
  const [timerSeconds, setTimerSeconds] = useState(0);
  const [timerActive, setTimerActive] = useState(false);
  const [initialTimerSeconds, setInitialTimerSeconds] = useState(0);
  const timerIntervalRef = useRef<any>(null);

  // Wake Lock
  const wakeLockRef = useRef<any>(null);
  const [isScreenActive, setIsScreenActive] = useState(false);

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

  // KeepAwake on mount
  useEffect(() => {
    const acquireLock = async () => {
      if (isCapacitor()) {
        try { await KeepAwake.keepAwake(); setIsScreenActive(true); } catch (e) { console.error(e); }
      } else if ('wakeLock' in navigator) {
        try { const l = await (navigator as any).wakeLock.request('screen'); wakeLockRef.current = l; setIsScreenActive(true); } catch (e) { console.error(e); }
      }
    };
    acquireLock();
    return () => {
      (async () => {
        if (isCapacitor()) { try { await KeepAwake.allowSleep(); } catch (e) {} }
        else if (wakeLockRef.current) { try { await wakeLockRef.current.release(); } catch (e) {} }
      })();
    };
  }, [id]);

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
        message: `Passo ${currentStepIndex + 1}: ${recipe?.title || 'Receita'}`
      });
    } catch (e) { console.error('Erro ao iniciar timer nativo:', e); }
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
      speakText(`Passo ${currentStepIndex + 1}: ${recipe.instructions[currentStepIndex]}`);
    }
  }, [currentStepIndex, recipe]);

  function playAlarm() {
    if ('vibrate' in navigator) navigator.vibrate([500, 250, 500, 250, 500]);
    speakText('O tempo do cronômetro acabou!');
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
        console.error("Erro ao dar baixa nos ingredientes da receita:", err);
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
        console.log('🎤 Comando de voz ouvido:', text);

        if (text.includes('próximo') || text.includes('próxima') || text.includes('next') || text.includes('avançar') || text.includes('seguinte')) {
          goNext();
        } else if (text.includes('voltar') || text.includes('anterior') || text.includes('back') || text.includes('retornar')) {
          goPrev();
        } else if (text.includes('repetir') || text.includes('repeat') || text.includes('falar novamente') || text.includes('ler') || text.includes('fale')) {
          if (recipe?.instructions?.[currentStepIndex]) {
            speakText(recipe.instructions[currentStepIndex]);
          }
        }
      };

      rec.onerror = (e: any) => {
        console.warn('Erro no reconhecimento de voz:', e.error);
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
      showSnackbar('Seu navegador não suporta comandos de voz. Tente usar o Google Chrome.', 'warning');
      return;
    }

    if (voiceCommandsActive) {
      setVoiceCommandsActive(false);
      if (recognitionRef.current) {
        recognitionRef.current.stop();
      }
      speakText("Comandos de voz desativados.");
    } else {
      setVoiceCommandsActive(true);
      speakText("Comandos de voz ativados. Fale 'Próximo', 'Voltar' ou 'Repetir'.");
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

  // Timer progress: remaining ratio (1 = full, 0 = empty)
  const remainingRatio = initialTimerSeconds > 0 ? timerSeconds / initialTimerSeconds : 1;
  const circumference = 2 * Math.PI * 52;
  const isLastStep = currentStepIndex >= totalSteps - 1;
  const hasSteps = totalSteps > 0;

  if (loading) return <div className="empty-state">Carregando...</div>;
  if (!recipe) return <div className="empty-state">Receita não encontrada.</div>;

  const currentStepText = hasSteps ? (recipe.instructions[currentStepIndex] || '') : 'Nenhum passo cadastrado.';
  const formatTime = (s: number) => `${Math.floor(s / 60)}:${(s % 60).toString().padStart(2, '0')}`;

  return (
    <div style={styles.container as any}>

      {/* Custom Exit Dialog */}
      {showExitDialog && (
        <div style={styles.overlay as any} onClick={() => setShowExitDialog(false)}>
          <div style={styles.dialog as any} onClick={e => e.stopPropagation()}>
            <div style={styles.dialogIcon as any}>🍳</div>
            <h3 style={styles.dialogTitle as any}>Sair do Modo Culinária?</h3>
            <p style={styles.dialogText as any}>O timer será cancelado e o progresso será perdido.</p>
            <div style={styles.dialogActions as any}>
              <button style={styles.dialogBtnCancel as any} onClick={() => setShowExitDialog(false)}>
                Continuar Cozinhando
              </button>
              <button style={styles.dialogBtnConfirm as any} onClick={handleExit}>Sair</button>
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
          {recipe.instructions.map((_, i) => (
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
          Passo {currentStepIndex + 1} de {totalSteps}
        </span>
        <p style={styles.stepText as any}>{currentStepText}</p>

        {/* Swipe hint */}
        <div style={styles.swipeHint as any}>
          ← deslize para navegar →
        </div>

        {/* Timer circular display - starts FULL orange, drains as time passes */}
        {(timerActive || timerSeconds > 0) && (
          <div style={styles.timerCircleWrap as any}>
            <svg viewBox="0 0 120 120" width="120" height="120" style={{ transform: 'rotate(-90deg)' }}>
              {/* Background track */}
              <circle cx="60" cy="60" r="52" fill="none" stroke="rgba(255,255,255,0.1)" strokeWidth="6" />
              {/* Orange arc: starts full, drains down */}
              <circle
                cx="60" cy="60" r="52" fill="none"
                stroke="#FF6B35"
                strokeWidth="6"
                strokeDasharray={circumference}
                strokeDashoffset={circumference * (1 - remainingRatio)}
                strokeLinecap="round"
                style={{ transition: 'stroke-dashoffset 1s linear' }}
              />
            </svg>
            <div style={{ ...(styles.timerCircleText as any), color: '#FF6B35' }}>
              {formatTime(timerSeconds)}
            </div>
          </div>
        )}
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
            ◀ Anterior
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
              title="Voz Hands-Free"
            >
              {voiceCommandsActive ? '🎙️' : '🔇'}
            </button>

            <button
              style={{ ...(styles.navIconBtn as any), background: isScreenActive ? '#FF6B35' : 'var(--bg-primary)' }}
              onClick={async () => {
                if (isScreenActive) {
                  if (isCapacitor()) { try { await KeepAwake.allowSleep(); } catch(e){} }
                  else if (wakeLockRef.current) { try { await wakeLockRef.current.release(); wakeLockRef.current = null; } catch(e){} }
                  setIsScreenActive(false);
                } else {
                  if (isCapacitor()) { try { await KeepAwake.keepAwake(); } catch(e){} }
                  else if ('wakeLock' in navigator) { try { const l = await (navigator as any).wakeLock.request('screen'); wakeLockRef.current = l; } catch(e){} }
                  setIsScreenActive(true);
                }
              }}
              title="Tela ativa"
            >{isScreenActive ? '💡' : '💤'}</button>
          </div>

          {isLastStep ? (
            <button
              style={{ ...(styles.navBtn as any), background: '#22c55e', color: '#fff', borderColor: '#22c55e' }}
              onClick={handleFinishCooking}
            >
              🎉 Finalizar
            </button>
          ) : (
            <button
              style={{ ...(styles.navBtn as any), background: '#FF6B35', color: '#fff', borderColor: '#FF6B35' }}
              disabled={!hasSteps}
              onClick={goNext}
            >
              Próximo ▶
            </button>
          )}
        </div>
      </div>
    </div>
  );
}

const styles = {
  container: {
    position: 'fixed', top: 0, left: 0, width: '100vw', height: '100dvh',
    background: 'var(--bg-primary)', zIndex: 1000,
    display: 'flex', flexDirection: 'column', overflow: 'hidden',
    userSelect: 'none'
  },
  header: {
    display: 'flex', justifyContent: 'space-between', alignItems: 'center',
    padding: '12px 16px', borderBottom: '1px solid var(--border-color)',
    background: 'var(--bg-secondary)', flexShrink: 0
  },
  headerTitle: {
    fontFamily: 'var(--font-serif)', margin: 0, fontSize: '1rem',
    overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', flex: 1
  },
  exitBtn: {
    width: 36, height: 36, borderRadius: '50%', border: '1px solid var(--border-color)',
    background: 'transparent', color: 'var(--text-secondary)', fontSize: '1.1rem',
    cursor: 'pointer', flexShrink: 0, display: 'flex', alignItems: 'center', justifyContent: 'center'
  },
  stepIndicator: {
    display: 'flex', justifyContent: 'center', alignItems: 'center',
    gap: 5, padding: '10px 16px', flexShrink: 0
  },
  mainContent: {
    flex: 1, display: 'flex', flexDirection: 'column',
    justifyContent: 'center', alignItems: 'center',
    padding: '16px 24px', textAlign: 'center', overflow: 'auto',
    touchAction: 'pan-y'
  },
  stepLabel: {
    fontSize: '0.75rem', color: '#FF6B35', fontWeight: '700',
    textTransform: 'uppercase', letterSpacing: 2, marginBottom: 12
  },
  stepText: {
    fontSize: '1.4rem', lineHeight: 1.6, fontWeight: '400',
    color: 'var(--text-primary)', margin: 0, maxWidth: 600
  },
  swipeHint: {
    fontSize: '0.7rem', color: 'rgba(255,255,255,0.25)', marginTop: 16,
    letterSpacing: 1
  },
  timerCircleWrap: {
    position: 'relative', width: 120, height: 120, marginTop: 20
  },
  timerCircleText: {
    position: 'absolute', top: '50%', left: '50%', transform: 'translate(-50%, -50%)',
    fontSize: '1.5rem', fontWeight: 'bold', fontFamily: 'monospace'
  },
  bottomBar: {
    borderTop: '1px solid var(--border-color)', background: 'var(--bg-secondary)',
    padding: '10px 16px', paddingBottom: 'max(10px, env(safe-area-inset-bottom))', flexShrink: 0
  },
  timerRow: {
    display: 'flex', alignItems: 'center', justifyContent: 'center', gap: 8, marginBottom: 10
  },
  timerBtn: {
    width: 36, height: 36, borderRadius: '50%', border: 'none',
    color: '#fff', fontSize: '0.9rem', cursor: 'pointer',
    display: 'flex', alignItems: 'center', justifyContent: 'center'
  },
  timerText: {
    fontSize: '1.2rem', fontWeight: 'bold', fontFamily: 'monospace',
    color: 'var(--text-primary)', minWidth: 55, textAlign: 'center'
  },
  presetBtn: {
    padding: '6px 14px', borderRadius: 20, border: '1px solid var(--border-color)',
    background: 'var(--bg-primary)', color: 'var(--text-primary)',
    fontSize: '0.8rem', cursor: 'pointer', fontWeight: '600'
  },
  navRow: {
    display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8
  },
  navBtn: {
    flex: 1, padding: '12px 8px', borderRadius: 12,
    border: '1px solid var(--border-color)', background: 'var(--bg-primary)',
    color: 'var(--text-primary)', fontSize: '0.85rem', fontWeight: '600',
    cursor: 'pointer', textAlign: 'center'
  },
  navCenter: { display: 'flex', gap: 6, flexShrink: 0 },
  navIconBtn: {
    width: 42, height: 42, borderRadius: 12, border: '1px solid var(--border-color)',
    fontSize: '1.1rem', cursor: 'pointer', display: 'flex', alignItems: 'center', justifyContent: 'center'
  },
  overlay: {
    position: 'fixed', top: 0, left: 0, width: '100vw', height: '100vh',
    background: 'rgba(0,0,0,0.7)', zIndex: 2000,
    display: 'flex', alignItems: 'center', justifyContent: 'center', padding: 24
  },
  dialog: {
    background: 'var(--bg-secondary)', borderRadius: 20,
    padding: '28px 24px', maxWidth: 340, width: '100%',
    textAlign: 'center', border: '1px solid var(--border-color)',
    boxShadow: '0 20px 60px rgba(0,0,0,0.5)'
  },
  dialogIcon: { fontSize: '2.5rem', marginBottom: 12 },
  dialogTitle: { margin: '0 0 8px', fontSize: '1.2rem', fontWeight: '700', color: 'var(--text-primary)' },
  dialogText: { margin: '0 0 20px', fontSize: '0.9rem', color: 'var(--text-secondary)', lineHeight: 1.5 },
  dialogActions: { display: 'flex', flexDirection: 'column', gap: 10 },
  dialogBtnCancel: {
    padding: 12, borderRadius: 12, border: 'none',
    background: '#FF6B35', color: '#fff', fontSize: '0.95rem', fontWeight: '600', cursor: 'pointer'
  },
  dialogBtnConfirm: {
    padding: 12, borderRadius: 12, border: '1px solid var(--border-color)',
    background: 'transparent', color: '#ef4444', fontSize: '0.95rem', fontWeight: '600', cursor: 'pointer'
  }
};
