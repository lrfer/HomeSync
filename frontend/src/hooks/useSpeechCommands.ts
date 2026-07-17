import { useState, useEffect, useRef, useCallback } from 'react';

interface UseSpeechCommandsOptions {
  onNext: () => void;
  onPrev: () => void;
  speakText: (text: string) => void;
  getCurrentStepText: () => string | undefined;
  showSnackbar: (msg: string, type: string) => void;
  t: (key: string) => string;
}

// A Web Speech API não faz parte do lib.dom.d.ts padrão — tipos mínimos locais.
type SpeechRecognitionLike = {
  continuous: boolean;
  interimResults: boolean;
  lang: string;
  onresult: ((e: { results: { [i: number]: { [j: number]: { transcript: string } } ; length: number } }) => void) | null;
  onerror: ((e: { error: string }) => void) | null;
  onend: (() => void) | null;
  start: () => void;
  stop: () => void;
};

function getSpeechRecognitionCtor(): (new () => SpeechRecognitionLike) | undefined {
  const w = window as unknown as { SpeechRecognition?: new () => SpeechRecognitionLike; webkitSpeechRecognition?: new () => SpeechRecognitionLike };
  return w.SpeechRecognition || w.webkitSpeechRecognition;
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
  const recognitionRef = useRef<SpeechRecognitionLike | null>(null);
  // R21-F1: fonte de verdade do "ligado" que o `onend` lê — evita o stale closure em que o
  // handler capturava `voiceCommandsActive === true` e reiniciava o microfone após o usuário desligar.
  const activeRef = useRef(false);

  // R21-F2: callbacks em ref — antes estavam nas deps do efeito e, como no CookingMode eles mudam
  // de identidade a cada passo, o recognizer era destruído/recriado no meio da escuta contínua.
  const handlersRef = useRef({ onNext, onPrev, speakText, getCurrentStepText, t });
  useEffect(() => {
    handlersRef.current = { onNext, onPrev, speakText, getCurrentStepText, t };
  });

  useEffect(() => {
    const SpeechRecognition = getSpeechRecognitionCtor();
    if (!SpeechRecognition || !voiceCommandsActive) return;

    activeRef.current = true;
    const rec = new SpeechRecognition();
    rec.continuous = true;
    rec.interimResults = false;
    rec.lang = 'pt-BR';

    rec.onresult = (e) => {
      const text = e.results[e.results.length - 1][0].transcript.trim().toLowerCase();
      const h = handlersRef.current;
      if (text.includes('próximo') || text.includes('próxima') || text.includes('next') || text.includes('avançar') || text.includes('seguinte')) {
        h.onNext();
      } else if (text.includes('voltar') || text.includes('anterior') || text.includes('back') || text.includes('retornar')) {
        h.onPrev();
      } else if (text.includes('repetir') || text.includes('repeat') || text.includes('falar novamente') || text.includes('ler') || text.includes('fale')) {
        const stepText = h.getCurrentStepText();
        if (stepText) h.speakText(stepText);
      }
    };

    rec.onerror = (e) => console.warn(handlersRef.current.t('cooking.voiceWarning'), e.error);

    rec.onend = () => {
      // Reinicia só enquanto realmente ligado (lê o valor ATUAL via ref, não o capturado).
      if (activeRef.current) {
        try { rec.start(); } catch { /* reconhecimento já em execução */ }
      }
    };

    recognitionRef.current = rec;
    try { rec.start(); } catch { /* reconhecimento já em execução */ }

    return () => {
      // Desligar/desmontar: impede o auto-restart ANTES de parar (senão `onend` reabriria o mic).
      activeRef.current = false;
      rec.onend = null;
      try { rec.stop(); } catch { /* já parado */ }
      recognitionRef.current = null;
    };
  }, [voiceCommandsActive]);

  const toggleVoiceCommands = useCallback(() => {
    if (!getSpeechRecognitionCtor()) {
      showSnackbar(t('cooking.voiceNotSupported'), 'warning');
      return;
    }
    setVoiceCommandsActive(prev => {
      const next = !prev;
      speakText(next ? t('cooking.voiceOn') : t('cooking.voiceOff'));
      return next;
    });
  }, [showSnackbar, speakText, t]);

  return { voiceCommandsActive, toggleVoiceCommands };
}
