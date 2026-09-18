import { useState } from 'react';
import HomeSyncIcon from '../HomeSyncIcon';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { useTranslation } from 'react-i18next';
import { useForm } from 'react-hook-form';
import { Button, FormField } from '../ui';
import GoogleSignInButton from './GoogleSignInButton';

type AuthFormInputs = {
  email: string;
  password?: string;
  name?: string;
  familyCode?: string;
};

export function AuthCard() {
  const { login } = useAuth();
  const { showSnackbar } = useSnackbar();

  const [showPassword, setShowPassword] = useState(false);
  const [isRegister, setIsRegister] = useState(false);
  const [isForgotPassword, setIsForgotPassword] = useState(false);
  const [loginLoading, setLoginLoading] = useState(false);
  const { t } = useTranslation(['auth', 'common']);

  const { register, handleSubmit, formState: { errors }, setError, clearErrors } = useForm<AuthFormInputs>();

  const onGoogleCredential = async (idToken: string) => {
    setLoginLoading(true);
    try {
      const user = await authApi.googleLogin(idToken);
      login(user, localStorage.getItem('jwtToken') || '', localStorage.getItem('refreshToken') || undefined);
      showSnackbar(t('messages.loginSuccess'), 'success');
    } catch (err: any) {
      showSnackbar(getErrorMessage(err) || t('messages.googleErr'), 'error');
    }
    setLoginLoading(false);
  };

  const onSubmitLogin = async (data: AuthFormInputs) => {
    setLoginLoading(true);
    clearErrors();
    try {
      let user;
      if (isRegister) {
        user = await authApi.register(
          data.email,
          data.password!,
          data.name || null,
          data.familyCode || null
        );
      } else {
        user = await authApi.login(data.email, data.password!);
      }
      login(user, localStorage.getItem('jwtToken') || '', localStorage.getItem('refreshToken') || undefined);
      showSnackbar(isRegister ? t('messages.registerSuccess') : t('messages.loginSuccess'), 'success');
    } catch (err: any) {
      if (err.errors) {
        Object.keys(err.errors).forEach(key => {
          // Map backend field names (e.g. "Email", "Password") to form names ("email", "password")
          const fieldName = key.charAt(0).toLowerCase() + key.slice(1);
          setError(fieldName as keyof AuthFormInputs, { type: 'server', message: err.errors[key][0] });
        });
      } else {
        const isNetwork = getErrorMessage(err)?.toLowerCase().includes('fetch') || getErrorMessage(err)?.toLowerCase().includes('network');
        const msg = isNetwork
          ? t('messages.networkErr')
          : getErrorMessage(err) || (isRegister
            ? t('messages.registerErr')
            : t('messages.loginErr'));
        showSnackbar(msg, 'error');
      }
    }
    setLoginLoading(false);
  };

  const onSubmitForgotPassword = async (data: AuthFormInputs) => {
    setLoginLoading(true);
    clearErrors();
    try {
      const res = await authApi.forgotPassword(data.email);
      showSnackbar(res.message || t('messages.forgotSuccess'), 'success');
      setIsForgotPassword(false);
    } catch (err: any) {
      if (err.errors) {
        Object.keys(err.errors).forEach(key => {
          const fieldName = key.charAt(0).toLowerCase() + key.slice(1);
          setError(fieldName as keyof AuthFormInputs, { type: 'server', message: err.errors[key][0] });
        });
      } else {
        showSnackbar(getErrorMessage(err) || t('messages.errorMsg'), 'error');
      }
    }
    setLoginLoading(false);
  };

  return (
    <div className="login-container">
      <div className="glass-card login-card">
        <HomeSyncIcon size={72} />
        <h2 className="login-brand">
          Home<span className="text-gradient">Sync</span>
        </h2>
        <p className="text-secondary text-base mb-lg">{t('subtitle')}</p>

        {isForgotPassword ? (
          <form onSubmit={handleSubmit(onSubmitForgotPassword)} className="stack text-left" noValidate>
            <h3 className="text-center mb-xs">{t('forgot.title')}</h3>
            <p className="text-secondary text-sm mb-md text-center">
              {t('forgot.desc')}
            </p>

            <FormField label={t('emailLabel')} error={errors.email?.message}>
              <input
                type="email"
                autoComplete="email"
                placeholder={t('emailPlaceholder')}
                {...register('email', { required: t('messages.emailRequired') })}
              />
            </FormField>

            <Button type="submit" variant="primary" size="lg" className="w-full mt-sm" disabled={loginLoading}>
              {loginLoading ? t('forgot.sendingBtn') : t('forgot.sendBtn')}
            </Button>

            <Button
              type="button"
              variant="secondary"
              className="w-full"
              onClick={() => {
                setIsForgotPassword(false);
                clearErrors();
              }}
            >
              {t('forgot.backBtn')}
            </Button>
          </form>
        ) : (
          <form onSubmit={handleSubmit(onSubmitLogin)} className="stack text-left" noValidate>
            <div className="login-tab-bar">
              <button
                type="button"
                onClick={() => {
                  setIsRegister(false);
                  clearErrors();
                }}
                className={`login-tab-btn ${!isRegister ? 'active' : ''}`}
              >
                {t('loginTab')}
              </button>
              <button
                type="button"
                onClick={() => {
                  setIsRegister(true);
                  clearErrors();
                }}
                className={`login-tab-btn ${isRegister ? 'active' : ''}`}
              >
                {t('registerTab')}
              </button>
            </div>

            <FormField label={t('emailLabel')} error={errors.email?.message}>
              <input
                type="email"
                autoComplete="email"
                placeholder={t('emailPlaceholder')}
                {...register('email', { required: t('messages.emailRequired') })}
              />
            </FormField>

            <FormField label={t('passwordLabel')} error={errors.password?.message}>
              <div className="password-field">
                <input
                  type={showPassword ? 'text' : 'password'}
                  autoComplete={isRegister ? 'new-password' : 'current-password'}
                  placeholder={t('passwordPlaceholder')}
                  {...register('password', { required: !isForgotPassword ? t('messages.pwdRequired') : false })}
                />
                <button
                  type="button"
                  className="password-toggle"
                  onClick={() => setShowPassword(!showPassword)}
                  title={showPassword ? t('hidePassword') : t('showPassword')}
                  aria-label={showPassword ? t('hidePassword') : t('showPassword')}
                >
                  {showPassword ? '👁️' : '🙈'}
                </button>
              </div>
            </FormField>

            {!isRegister && (
              <div className="text-right">
                <button
                  type="button"
                  onClick={() => {
                    setIsForgotPassword(true);
                    clearErrors();
                  }}
                  className="login-forgot-btn"
                >
                  {t('forgotPassword')}
                </button>
              </div>
            )}

            {isRegister && (
              <>
                <FormField label={t('nameLabel')} error={errors.name?.message}>
                  <input
                    type="text"
                    autoComplete="name"
                    placeholder={t('namePlaceholder')}
                    {...register('name')}
                  />
                </FormField>

                <FormField label={t('familyCodeLabel')} error={errors.familyCode?.message}>
                  <input
                    type="text"
                    placeholder={t('familyCodePlaceholder')}
                    {...register('familyCode')}
                  />
                </FormField>
              </>
            )}

            <Button type="submit" variant="primary" size="lg" className="w-full mt-sm" disabled={loginLoading}>
              {loginLoading ? t('loadingBtn') : (isRegister ? t('registerBtn') : t('loginBtn'))}
            </Button>
          </form>
        )}

        <div className="login-divider">
          <span>{t('or')}</span>
        </div>

        <GoogleSignInButton onCredential={onGoogleCredential} />
      </div>
    </div>
  );
}
