import { renderHook, act } from '@testing-library/react';
import { useSpeechCommands } from '../useSpeechCommands';

// Fake da Web Speech API: registra start/stop e permite disparar `onend` manualmente.
class FakeRecognition {
  static instances: FakeRecognition[] = [];
  continuous = false;
  interimResults = false;
  lang = '';
  onresult: (() => void) | null = null;
  onerror: (() => void) | null = null;
  onend: (() => void) | null = null;
  started = 0;
  stopped = 0;
  constructor() { FakeRecognition.instances.push(this); }
  start() { this.started++; }
  stop() { this.stopped++; if (this.onend) this.onend(); } // API real dispara onend ao parar
}

function makeOptions() {
  return {
    onNext: jest.fn(),
    onPrev: jest.fn(),
    speakText: jest.fn(),
    getCurrentStepText: jest.fn(() => 'passo'),
    showSnackbar: jest.fn(),
    t: (k: string) => k,
  };
}

describe('useSpeechCommands (R21-F1)', () => {
  beforeEach(() => {
    FakeRecognition.instances = [];
    (window as unknown as { SpeechRecognition: unknown }).SpeechRecognition = FakeRecognition;
  });

  afterEach(() => {
    delete (window as unknown as { SpeechRecognition?: unknown }).SpeechRecognition;
  });

  it('desligar para o microfone e o onend NÃO reinicia (sem stale closure)', () => {
    const { result } = renderHook(() => useSpeechCommands(makeOptions()));

    act(() => { result.current.toggleVoiceCommands(); }); // liga
    expect(FakeRecognition.instances).toHaveLength(1);
    const rec = FakeRecognition.instances[0];
    expect(rec.started).toBe(1);

    act(() => { result.current.toggleVoiceCommands(); }); // desliga

    // O cleanup anula o onend antes do stop → o stop não reinicia o reconhecimento.
    expect(rec.onend).toBeNull();
    expect(rec.started).toBe(1); // não reiniciou após desligar
    expect(result.current.voiceCommandsActive).toBe(false);
  });

  it('enquanto ligado, o onend reinicia o reconhecimento (escuta contínua)', () => {
    const { result } = renderHook(() => useSpeechCommands(makeOptions()));

    act(() => { result.current.toggleVoiceCommands(); }); // liga
    const rec = FakeRecognition.instances[0];
    expect(rec.started).toBe(1);

    // Fim natural de uma sessão de escuta enquanto ainda ligado → deve reiniciar.
    act(() => { rec.onend?.(); });
    expect(rec.started).toBe(2);
  });
});
