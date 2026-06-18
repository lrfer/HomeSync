import React from 'react';

export const styles: Record<string, React.CSSProperties> = {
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
