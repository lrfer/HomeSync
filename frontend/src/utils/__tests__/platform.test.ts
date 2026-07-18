import { isCapacitor, isNative, getPlatform } from '../platform';

afterEach(() => {
  delete (window as any).Capacitor;
});

describe('isCapacitor', () => {
  it('retorna false quando Capacitor não está definido', () => {
    expect(isCapacitor()).toBe(false);
  });

  it('retorna true quando Capacitor está definido', () => {
    (window as any).Capacitor = {};
    expect(isCapacitor()).toBe(true);
  });

  it('retorna true para objeto Capacitor completo', () => {
    (window as any).Capacitor = { getPlatform: () => 'android', isNativePlatform: () => true };
    expect(isCapacitor()).toBe(true);
  });
});

describe('isNative', () => {
  it('retorna false quando Capacitor não está definido', () => {
    expect(isNative()).toBe(false);
  });

  it('retorna false quando platform é web', () => {
    (window as any).Capacitor = { getPlatform: () => 'web' };
    expect(isNative()).toBe(false);
  });

  it('retorna true quando platform é android', () => {
    (window as any).Capacitor = { getPlatform: () => 'android' };
    expect(isNative()).toBe(true);
  });

  it('retorna true quando platform é ios', () => {
    (window as any).Capacitor = { getPlatform: () => 'ios' };
    expect(isNative()).toBe(true);
  });

  it('retorna false quando Capacitor existe mas getPlatform está ausente', () => {
    (window as any).Capacitor = {};
    expect(isNative()).toBe(false);
  });
});

describe('getPlatform', () => {
  it('retorna web quando Capacitor não está definido', () => {
    expect(getPlatform()).toBe('web');
  });

  it('retorna android quando platform é android', () => {
    (window as any).Capacitor = { getPlatform: () => 'android' };
    expect(getPlatform()).toBe('android');
  });

  it('retorna ios quando platform é ios', () => {
    (window as any).Capacitor = { getPlatform: () => 'ios' };
    expect(getPlatform()).toBe('ios');
  });

  it('retorna web quando Capacitor existe mas getPlatform retorna web', () => {
    (window as any).Capacitor = { getPlatform: () => 'web' };
    expect(getPlatform()).toBe('web');
  });
});
