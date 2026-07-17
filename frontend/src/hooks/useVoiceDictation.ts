import { useState, useCallback, useRef, useEffect } from 'react';

// A Web Speech API não faz parte do lib.dom.d.ts padrão — tipos mínimos locais.
type SpeechRecognitionLike = {
  lang: string;
  interimResults: boolean;
  maxAlternatives: number;
  onstart: (() => void) | null;
  onend: (() => void) | null;
  onerror: ((e: { error?: string }) => void) | null;
  onresult: ((e: { results: { [i: number]: { [j: number]: { transcript: string } } } }) => void) | null;
  start: () => void;
  stop: () => void;
};

function getSpeechRecognitionCtor(): (new () => SpeechRecognitionLike) | undefined {
  const w = window as unknown as { SpeechRecognition?: new () => SpeechRecognitionLike; webkitSpeechRecognition?: new () => SpeechRecognitionLike };
  return w.SpeechRecognition || w.webkitSpeechRecognition;
}

export function useVoiceDictation(onResult: (text: string) => void) {
  const [isRecording, setIsRecording] = useState(false);
  const recognitionRef = useRef<SpeechRecognitionLike | null>(null);
  // R21-F3: não setar estado após desmontar (ex.: navegar pra fora do RecipeForm gravando).
  const mountedRef = useRef(true);

  useEffect(() => {
    return () => {
      mountedRef.current = false;
      try { recognitionRef.current?.stop(); } catch { /* já parado */ }
      recognitionRef.current = null;
    };
  }, []);

  const startVoiceRecognition = useCallback(() => {
    const SpeechRecognition = getSpeechRecognitionCtor();
    if (!SpeechRecognition) {
      alert('Seu navegador não suporta reconhecimento de voz.');
      return;
    }
    const rec = new SpeechRecognition();
    rec.lang = 'pt-BR';
    rec.interimResults = false;
    rec.maxAlternatives = 1;

    rec.onstart = () => { if (mountedRef.current) setIsRecording(true); };
    rec.onend = () => { if (mountedRef.current) setIsRecording(false); recognitionRef.current = null; };
    rec.onerror = (e) => {
      console.error(e);
      if (mountedRef.current) setIsRecording(false);
    };
    rec.onresult = (e) => {
      const resultText = e.results[0][0].transcript;
      if (mountedRef.current) onResult(resultText);
    };
    recognitionRef.current = rec;
    rec.start();
  }, [onResult]);

  return { isRecording, startVoiceRecognition };
}
