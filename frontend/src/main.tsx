import React from 'react';
import ReactDOM from 'react-dom/client';
import App from './App';
import './index.css';
import './i18n';
import { setupGlobalErrorHandlers } from './services/logger';

// Inicializar tratamento de erros global do frontend
setupGlobalErrorHandlers();

// O PWA foi desativado (o mobile é o app Capacitor). Remove qualquer service worker que tenha
// ficado de antes, para clientes que já carregam este JS. Os que ainda estão presos no cache do
// SW antigo são resolvidos pelo public/sw.js, que se autodestrói na próxima checagem.
if ('serviceWorker' in navigator) {
  navigator.serviceWorker.getRegistrations()
    .then(registrations => Promise.all(registrations.map(r => r.unregister())))
    .catch(() => { /* sem permissão/indisponível: nada a limpar */ });
}

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode>
    <App />
  </React.StrictMode>,
);
