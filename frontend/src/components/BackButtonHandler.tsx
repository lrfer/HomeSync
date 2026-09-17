import { useState, useEffect } from 'react';
import { useNavigate, useLocation } from 'react-router-dom';
import { isNative } from '../utils/platform';
import { App as CapApp } from '@capacitor/app';
import type { PluginListenerHandle } from '@capacitor/core';
import { ConfirmDialog } from './ConfirmDialog';

export function BackButtonHandler() {
  const navigate = useNavigate();
  const location = useLocation();
  const [showExitModal, setShowExitModal] = useState(false);
  const [showCookingExitModal, setShowCookingExitModal] = useState(false);

  useEffect(() => {
    const isNativeApp = isNative();
    if (!isNativeApp) return;

    let handler: PluginListenerHandle | null = null;
    const setupListener = async () => {
      handler = await CapApp.addListener('backButton', () => {
        // Diálogo aberto (portal em <body>): o botão voltar equivale a Esc, que o Dialog trata
        // fechando só o diálogo mais recente.
        const openDialog = document.querySelector('.dialog-overlay');
        if (openDialog) {
          document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
          return;
        }

        if (location.pathname.startsWith('/cooking/')) {
          setShowCookingExitModal(true);
        } else if (location.pathname === '/') {
          setShowExitModal(true);
        } else {
          navigate(-1);
        }
      });
    };

    setupListener();

    return () => {
      if (handler) {
        handler.remove();
      }
    };
  }, [location, navigate]);

  return (
    <>
      {showExitModal && (
        <ConfirmDialog
          title="Sair do HomeSync?"
          message="Deseja realmente sair do aplicativo?"
          onConfirm={() => { setShowExitModal(false); CapApp.minimizeApp(); }}
          onCancel={() => setShowExitModal(false)}
        />
      )}
      {showCookingExitModal && (
        <ConfirmDialog
          title="Sair do Modo Culinária?"
          message="Deseja realmente sair do modo culinária?"
          onConfirm={() => { setShowCookingExitModal(false); navigate(-1); }}
          onCancel={() => setShowCookingExitModal(false)}
        />
      )}
    </>
  );
}
