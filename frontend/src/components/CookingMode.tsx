import { useState, useEffect, useCallback } from 'react';
import { useParams, useNavigate } from 'react-router-dom';
import { recipesApi } from '../services/api';
import { Recipe } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { useWakeLock } from '../hooks/useWakeLock';
import { useRecipeTimer } from '../hooks/useRecipeTimer';
import { useSwipeGesture } from '../hooks/useSwipeGesture';
import { useSpeechCommands } from '../hooks/useSpeechCommands';
import { CookingModeCarousel } from './recipes/CookingModeCarousel';
import { CookingTimerControls } from './recipes/CookingTimerControls';
import { styles } from './recipes/CookingMode.styles';
import { useTranslation } from 'react-i18next';

export default function CookingMode() {
  const { id } = useParams<{ id: string }>();
  const navigate = useNavigate();
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['recipes']);

  const [recipe, setRecipe] = useState<Recipe | null>(null);
  const [loading, setLoading] = useState(true);
  const [currentStepIndex, setCurrentStepIndex] = useState(0);
  const [showExitDialog, setShowExitDialog] = useState(false);
  const [speechSynth, setSpeechSynth] = useState<SpeechSynthesis | null>(null);

  const {
    timerSeconds, timerActive, initialTimerSeconds,
    toggleTimer, resetTimer, addTime, setTimerSeconds, setInitialTimerSeconds
  } = useRecipeTimer(recipe, currentStepIndex);

  const { isScreenActive, toggleWakeLock, requestWakeLock } = useWakeLock();

  useEffect(() => { requestWakeLock(); }, [id, requestWakeLock]);

  useEffect(() => {
    if (!id) return;
    recipesApi.getById(id)
      .then(data => setRecipe(data))
      .catch(err => console.error(err))
      .finally(() => setLoading(false));
    if ('speechSynthesis' in window) setSpeechSynth(window.speechSynthesis);
  }, [id]);

  const speakText = useCallback((text: string) => {
    if (!speechSynth) return;
    speechSynth.cancel();
    const u = new SpeechSynthesisUtterance(text);
    u.lang = 'pt-BR';
    speechSynth.speak(u);
  }, [speechSynth]);

  const totalSteps = recipe?.steps?.length ?? 0;

  const goNext = useCallback(() => {
    if (currentStepIndex < totalSteps - 1) setCurrentStepIndex(i => i + 1);
  }, [currentStepIndex, totalSteps]);

  const goPrev = useCallback(() => {
    if (currentStepIndex > 0) setCurrentStepIndex(i => i - 1);
  }, [currentStepIndex]);

  useEffect(() => {
    if (recipe?.steps?.[currentStepIndex]) {
      speakText(`Passo ${currentStepIndex + 1}: ${recipe.steps[currentStepIndex]}`);
    }
  }, [currentStepIndex, recipe, speakText]);

  const { handleTouchStart, handleTouchEnd } = useSwipeGesture({
    onSwipeLeft: goNext,
    onSwipeRight: goPrev,
  });

  const getCurrentStepText = useCallback(
    () => recipe?.steps?.[currentStepIndex],
    [recipe, currentStepIndex]
  );

  const { voiceCommandsActive, toggleVoiceCommands } = useSpeechCommands({
    onNext: goNext,
    onPrev: goPrev,
    speakText,
    getCurrentStepText,
    showSnackbar,
    t,
  });

  function handleStartTimer(minutes: number) {
    const secs = minutes * 60;
    setTimerSeconds(secs);
    setInitialTimerSeconds(secs);
    addTime(secs);
  }

  async function handleFinishCooking() {
    resetTimer();
    if (speechSynth) speechSynth.cancel();
    if (recipe?.id) {
      try { await recipesApi.cook(recipe.id, recipe.servings || 1); }
      catch (err) { console.error(t('cooking.finishError'), err); }
    }
    navigate(`/recipe/${recipe!.id}`);
  }

  function handleExit() {
    resetTimer();
    if (speechSynth) speechSynth.cancel();
    navigate(-1);
  }

  const isLastStep = currentStepIndex >= totalSteps - 1;
  const hasSteps = totalSteps > 0;

  if (loading) return <div className="empty-state">{t('cooking.loading')}</div>;
  if (!recipe) return <div className="empty-state">{t('cooking.notFound')}</div>;

  const currentStepText = hasSteps ? (recipe.steps[currentStepIndex] || '') : t('cooking.noSteps');

  return (
    <div style={styles.container as any}>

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
              <button style={styles.dialogBtnConfirm as any} onClick={handleExit}>
                {t('cooking.exitConfirmBtn')}
              </button>
            </div>
          </div>
        </div>
      )}

      <header style={styles.header as any}>
        <h2 style={styles.headerTitle as any}>🍳 {recipe.title}</h2>
        <button style={styles.exitBtn as any} onClick={() => setShowExitDialog(true)}>✕</button>
      </header>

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

      <CookingModeCarousel
        currentStepIndex={currentStepIndex}
        totalSteps={totalSteps}
        currentStepText={currentStepText}
        timerActive={timerActive}
        timerSeconds={timerSeconds}
        initialTimerSeconds={initialTimerSeconds}
        styles={styles}
        handleTouchStart={handleTouchStart}
        handleTouchEnd={handleTouchEnd}
      />

      <div style={styles.bottomBar as any}>
        <CookingTimerControls
          timerSeconds={timerSeconds}
          timerActive={timerActive}
          toggleTimer={toggleTimer}
          resetTimer={resetTimer}
          addTime={addTime}
          styles={styles}
        />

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
            >
              {isScreenActive ? '💡' : '💤'}
            </button>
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
