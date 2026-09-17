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
import { Button, Dialog } from './ui';
import styles from './recipes/CookingMode.module.css';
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
    toggleTimer, resetTimer, addTime
  } = useRecipeTimer(recipe, currentStepIndex);

  const { isScreenActive, toggleWakeLock, requestWakeLock } = useWakeLock();

  useEffect(() => { requestWakeLock(); }, [id, requestWakeLock]);

  useEffect(() => {
    if (!id) return;
    // Ao trocar de receita sem desmontar, zera o passo — evita índice fora de range
    // se a nova receita tiver menos passos que a posição atual.
    setCurrentStepIndex(0);
    setLoading(true);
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
    <div className={styles.container}>
      <Dialog
        open={showExitDialog}
        onClose={() => setShowExitDialog(false)}
        title={t('cooking.exitTitle')}
        variant="center"
        size="sm"
        showClose={false}
        centeredText
        footer={
          <div className="stack">
            <Button variant="primary" onClick={() => setShowExitDialog(false)}>
              {t('cooking.exitCancelBtn')}
            </Button>
            <Button variant="danger" onClick={handleExit}>
              {t('cooking.exitConfirmBtn')}
            </Button>
          </div>
        }
      >
        <div className="text-2xl mb-sm" aria-hidden="true">🍳</div>
        <p className="text-secondary text-base m-0">{t('cooking.exitMsg')}</p>
      </Dialog>

      <header className={styles.header}>
        <h2 className={styles.headerTitle}>🍳 {recipe.title}</h2>
        <Button
          variant="secondary"
          size="sm"
          className="btn-icon"
          onClick={() => setShowExitDialog(true)}
          aria-label={t('cooking.exitConfirmBtn')}
        >
          ✕
        </Button>
      </header>

      {hasSteps && (
        <div className={styles.stepIndicator}>
          {recipe.steps.map((_, i) => (
            <div
              key={i}
              className={[
                styles.stepDot,
                i === currentStepIndex ? styles.stepDotCurrent : '',
                i < currentStepIndex ? styles.stepDotDone : '',
              ].filter(Boolean).join(' ')}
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
        handleTouchStart={handleTouchStart}
        handleTouchEnd={handleTouchEnd}
      />

      <div className={styles.bottomBar}>
        <CookingTimerControls
          timerSeconds={timerSeconds}
          timerActive={timerActive}
          toggleTimer={toggleTimer}
          resetTimer={resetTimer}
          addTime={addTime}
        />

        <div className={styles.navRow}>
          <Button
            variant="secondary"
            className={styles.navBtn}
            disabled={currentStepIndex === 0}
            onClick={goPrev}
          >
            {t('cooking.prevBtn')}
          </Button>

          <div className={styles.navCenter}>
            <Button
              variant="secondary"
              className={`btn-icon ${voiceCommandsActive ? styles.btnOn : ''}`}
              onClick={toggleVoiceCommands}
              title={t('cooking.voiceTitle')}
              aria-label={t('cooking.voiceTitle')}
              aria-pressed={voiceCommandsActive}
            >
              {voiceCommandsActive ? '🎙️' : '🔇'}
            </Button>

            <Button
              variant="secondary"
              className={`btn-icon ${isScreenActive ? styles.btnAccent : ''}`}
              onClick={toggleWakeLock}
              title={t('cooking.wakeTitle')}
              aria-label={t('cooking.wakeTitle')}
              aria-pressed={isScreenActive}
            >
              {isScreenActive ? '💡' : '💤'}
            </Button>
          </div>

          {isLastStep ? (
            <Button variant="success" className={styles.navBtn} onClick={handleFinishCooking}>
              {t('cooking.finishBtn')}
            </Button>
          ) : (
            <Button variant="primary" className={styles.navBtn} disabled={!hasSteps} onClick={goNext}>
              {t('cooking.nextBtn')}
            </Button>
          )}
        </div>
      </div>
    </div>
  );
}
