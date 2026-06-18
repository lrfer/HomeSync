import { useState, useCallback } from 'react';

export function useVoiceDictation(onResult: (text: string) => void) {
  const [isRecording, setIsRecording] = useState(false);

  const startVoiceRecognition = useCallback(() => {
    const SpeechRecognition = (window as any).SpeechRecognition || (window as any).webkitSpeechRecognition;
    if (!SpeechRecognition) {
      alert('Seu navegador não suporta reconhecimento de voz.');
      return;
    }
    const rec = new SpeechRecognition();
    rec.lang = 'pt-BR';
    rec.interimResults = false;
    rec.maxAlternatives = 1;

    rec.onstart = () => setIsRecording(true);
    rec.onend = () => setIsRecording(false);
    rec.onerror = (e: any) => {
      console.error(e);
      setIsRecording(false);
    };
    rec.onresult = (e: any) => {
      const resultText = e.results[0][0].transcript;
      onResult(resultText);
    };
    rec.start();
  }, [onResult]);

  return { isRecording, startVoiceRecognition };
}
