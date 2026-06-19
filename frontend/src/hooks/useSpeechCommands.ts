import { useState, useEffect, useRef, useCallback } from 'react';

interface UseSpeechCommandsOptions {
  onNext: () => void;
  onPrev: () => void;
  speakText: (text: string) => void;
  getCurrentStepText: () => string | undefined;
  showSnackbar: (msg: string, type: string) => void;
  t: (key: string) => string;
}

export function useSpeechCommands({
  onNext,
  onPrev,
  speakText,
  getCurrentStepText,
  showSnackbar,
  t,
}: UseSpeechCommandsOptions) {
  const [voiceCommandsActive, setVoiceCommandsActive] = useState(false);
  const recognitionRef = useRef<any>(null);

  useEffect(() => {
    const SpeechRecognition = (window as any).SpeechRecognition || (window as any).webkitSpeechRecognition;
    if (!SpeechRecognition || !voiceCommandsActive) return;

    const rec = new SpeechRecognition();
    rec.continuous = true;
    rec.interimResults = false;
    rec.lang = 'pt-BR';

    rec.onresult = (e: any) => {
      const text = e.results[e.results.length - 1][0].transcript.trim().toLowerCase();
      if (text.includes('próximo') || text.includes('próxima') || text.includes('next') || text.includes('avançar') || text.includes('seguinte')) {
        onNext();
      } else if (text.includes('voltar') || text.includes('anterior') || text.includes('back') || text.includes('retornar')) {
        onPrev();
      } else if (text.includes('repetir') || text.includes('repeat') || text.includes('falar novamente') || text.includes('ler') || text.includes('fale')) {
        const stepText = getCurrentStepText();
        if (stepText) speakText(stepText);
      }
    };

    rec.onerror = (e: any) => console.warn(t('cooking.voiceWarning'), e.error);

    rec.onend = () => {
      if (voiceCommandsActive) {
        try { rec.start(); } catch { /* reconhecimento já em execução */ }
      }
    };

    recognitionRef.current = rec;
    try { rec.start(); } catch { /* reconhecimento já em execução */ }

    return () => { recognitionRef.current?.stop(); };
  }, [voiceCommandsActive, onNext, onPrev, speakText, getCurrentStepText, t]);

  const toggleVoiceCommands = useCallback(() => {
    const SpeechRecognition = (window as any).SpeechRecognition || (window as any).webkitSpeechRecognition;
    if (!SpeechRecognition) {
      showSnackbar(t('cooking.voiceNotSupported'), 'warning');
      return;
    }

    if (voiceCommandsActive) {
      setVoiceCommandsActive(false);
      recognitionRef.current?.stop();
      speakText(t('cooking.voiceOff'));
    } else {
      setVoiceCommandsActive(true);
      speakText(t('cooking.voiceOn'));
    }
  }, [voiceCommandsActive, showSnackbar, speakText, t]);

  return { voiceCommandsActive, toggleVoiceCommands };
}
