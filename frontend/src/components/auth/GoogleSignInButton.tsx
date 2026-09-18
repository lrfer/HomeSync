import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { SocialLoginButton } from './SocialLoginButton';
import { getGoogleClientId, loadGoogleIdentity } from '../../services/googleIdentity';
import { isNative } from '../../utils/platform';

interface GoogleSignInButtonProps {
  /** Recebe o ID token emitido pelo Google; quem valida é o backend. */
  onCredential: (idToken: string) => void;
}

type Status = 'loading' | 'ready' | 'unavailable' | 'error';

// Largura máxima aceita pelo renderButton do Google.
const MAX_BUTTON_WIDTH = 400;

/**
 * "Entrar com Google" na web: renderiza o botão OFICIAL do Google Identity Services (a marca e o
 * texto são do Google, como os termos de uso da API exigem).
 *
 * No app Android o GIS não funciona dentro do WebView — lá o login precisa de plugin nativo
 * (pendente); até isso, o botão aparece desabilitado com aviso, assim como sem client ID.
 */
export default function GoogleSignInButton({ onCredential }: GoogleSignInButtonProps) {
  const { t, i18n } = useTranslation('auth');
  const containerRef = useRef<HTMLDivElement>(null);
  const clientId = getGoogleClientId();
  const unavailable = !clientId || isNative();
  const [status, setStatus] = useState<Status>(unavailable ? 'unavailable' : 'loading');

  // O callback do Google é registrado uma vez; a ref mantém sempre o handler mais recente.
  const onCredentialRef = useRef(onCredential);
  useEffect(() => { onCredentialRef.current = onCredential; }, [onCredential]);

  useEffect(() => {
    if (unavailable) return;
    let cancelled = false;

    loadGoogleIdentity()
      .then(() => {
        const container = containerRef.current;
        const gis = window.google?.accounts?.id;
        if (cancelled || !container || !gis) return;

        gis.initialize({
          client_id: clientId,
          callback: (response) => {
            if (response.credential) onCredentialRef.current(response.credential);
          },
          ux_mode: 'popup',
          auto_select: false,
        });
        gis.renderButton(container, {
          type: 'standard',
          theme: 'outline',
          size: 'large',
          text: 'continue_with',
          shape: 'rectangular',
          logo_alignment: 'center',
          locale: i18n.language,
          width: Math.min(MAX_BUTTON_WIDTH, container.offsetWidth || MAX_BUTTON_WIDTH),
        });
        setStatus('ready');
      })
      .catch(() => {
        if (!cancelled) setStatus('error');
      });

    return () => { cancelled = true; };
  }, [unavailable, clientId, i18n.language]);

  if (status === 'unavailable' || status === 'error') {
    const notice = status === 'error'
      ? t('googleLoadErr')
      : (isNative() ? t('googleNativePending') : t('googleNotConfigured'));
    return (
      <>
        <SocialLoginButton provider="google" label={t('googleBtn')} disabled />
        <p className="text-xs text-secondary mt-sm">{notice}</p>
      </>
    );
  }

  return <div ref={containerRef} className="google-signin" data-testid="google-signin" />;
}
