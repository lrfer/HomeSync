import React from 'react';

export type SocialProvider = 'google';

interface SocialLoginButtonProps extends Omit<React.ButtonHTMLAttributes<HTMLButtonElement>, 'children'> {
  provider: SocialProvider;
  label: string;
}

// Marca do provedor: cores e desenho seguem as diretrizes dele, não os tokens do app.
const ICONS: Record<SocialProvider, React.ReactNode> = {
  google: (
    <svg width="20" height="20" viewBox="0 0 24 24" aria-hidden="true">
      <path d="M22.56 12.25c0-.78-.07-1.53-.2-2.25H12v4.26h5.92c-.26 1.37-1.04 2.53-2.21 3.31v2.77h3.57c2.08-1.92 3.28-4.74 3.28-8.09z" fill="#4285F4" />
      <path d="M12 23c2.97 0 5.46-.98 7.28-2.66l-3.57-2.77c-.98.66-2.23 1.06-3.71 1.06-2.86 0-5.29-1.93-6.16-4.53H2.18v2.84C3.99 20.53 7.7 23 12 23z" fill="#34A853" />
      <path d="M5.84 14.09c-.22-.66-.35-1.36-.35-2.09s.13-1.43.35-2.09V7.06H2.18C1.43 8.55 1 10.22 1 12s.43 3.45 1.18 4.94l2.85-2.22.81-.63z" fill="#FBBC05" />
      <path d="M12 5.38c1.62 0 3.06.56 4.21 1.64l3.15-3.15C17.45 2.09 14.97 1 12 1 7.7 1 3.99 3.47 2.18 7.06l3.66 2.84c.87-2.6 3.3-4.52 6.16-4.52z" fill="#EA4335" />
    </svg>
  ),
};

/**
 * Botão "Continuar com …" de login social: largura total, ícone à esquerda, cores da marca.
 * Usado onde o botão oficial do provedor não pode ser renderizado (app nativo, indisponível).
 * Para um provedor novo: acrescentar em {@link SocialProvider}, no ICONS e a variante no CSS.
 */
export function SocialLoginButton({ provider, label, className = '', type = 'button', ...props }: SocialLoginButtonProps) {
  return (
    <button type={type} className={['btn', 'btn-social', `btn-social--${provider}`, className].filter(Boolean).join(' ')} {...props}>
      <span className="btn-social__icon">{ICONS[provider]}</span>
      <span className="btn-social__label">{label}</span>
    </button>
  );
}
