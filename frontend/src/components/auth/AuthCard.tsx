import React, { useState } from 'react';
import HomeSyncIcon from '../HomeSyncIcon';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { useTranslation } from 'react-i18next';
import { useForm } from 'react-hook-form';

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
        <h2 className="u-margin-space-sm-0-space-xs-0 u-font-family-font-display">
          Home<span className="bg-gradient-brand u--webkit-background-clip-text u--webkit-text-fill-color-transparent u-background-clip-text">Sync</span>
        </h2>
        <p className="u-text-secondary u-text-base u-mb-lg">{t('subtitle')}</p>

        {isForgotPassword ? (
          <form onSubmit={handleSubmit(onSubmitForgotPassword)} className="flex flex-col gap-sm u-text-align-left">
            <h3 className="u-mb-sm u-text-center">{t('forgot.title')}</h3>
            <p className="u-text-secondary u-text-sm u-mb-md u-text-center">
              {t('forgot.desc')}
            </p>

            <div>
              <label className="form-label">{t('emailLabel')}</label>
              <input
                type="email"
                className="login-input"
                placeholder={t('emailPlaceholder')}
                {...register('email', { required: t('messages.emailRequired') })}
              />
              {errors.email && <span className="u-text-accent u-font-size-0-72rem">{errors.email.message}</span>}
            </div>

            <button
              type="submit"
              className="btn btn-primary u-w-full u-mt-sm"
              disabled={loginLoading}
            >
              {loginLoading ? t('forgot.sendingBtn') : t('forgot.sendBtn')}
            </button>

            <button
              type="button"
              onClick={() => {
                setIsForgotPassword(false);
                clearErrors();
              }}
              className="btn btn-secondary u-w-full u-mt-xs"
            >
              {t('forgot.backBtn')}
            </button>
          </form>
        ) : (
          <form onSubmit={handleSubmit(onSubmitLogin)} className="flex flex-col gap-sm u-text-align-left">
            <div className="login-tab-bar">
              <button
                type="button"
                onClick={() => {
                  setIsRegister(false);
                  clearErrors();
                }}
                className="login-tab-btn"
                style={{ color: !isRegister ? 'var(--accent-primary)' : 'var(--text-secondary)', fontWeight: !isRegister ? 'bold' : 'normal' }}
              >
                {t('loginTab')}
              </button>
              <button
                type="button"
                onClick={() => {
                  setIsRegister(true);
                  clearErrors();
                }}
                className="login-tab-btn"
                style={{ color: isRegister ? 'var(--accent-primary)' : 'var(--text-secondary)', fontWeight: isRegister ? 'bold' : 'normal' }}
              >
                {t('registerTab')}
              </button>
            </div>

            <div>
              <label className="form-label">{t('emailLabel')}</label>
              <input
                type="email"
                className="login-input"
                placeholder={t('emailPlaceholder')}
                {...register('email', { required: t('messages.emailRequired') })}
              />
              {errors.email && <span className="u-text-accent u-font-size-0-72rem">{errors.email.message}</span>}
            </div>

            <div>
              <label className="form-label">{t('passwordLabel')}</label>
              <div className="password-field">
                <input
                  type={showPassword ? 'text' : 'password'}
                  className="login-input"
                  placeholder={t('passwordPlaceholder')}
                  {...register('password', { required: !isForgotPassword ? t('messages.pwdRequired') : false })}
                />
                <button
                  type="button"
                  className="password-toggle"
                  onClick={() => setShowPassword(!showPassword)}
                  title={showPassword ? t('hidePassword') : t('showPassword')}
                >
                  {showPassword ? "👁️" : "🙈"}
                </button>
              </div>
              {errors.password && <span className="u-text-accent u-font-size-0-72rem">{errors.password.message}</span>}
            </div>

            {!isRegister && (
              <div className="u-text-right">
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
                <div>
                  <label className="form-label">{t('nameLabel')}</label>
                  <input
                    type="text"
                    className="login-input"
                    placeholder={t('namePlaceholder')}
                    {...register('name')}
                  />
                  {errors.name && <span className="u-text-accent u-font-size-0-72rem">{errors.name.message}</span>}
                </div>

                <div>
                  <label className="form-label">{t('familyCodeLabel')}</label>
                  <input
                    type="text"
                    className="login-input"
                    placeholder={t('familyCodePlaceholder')}
                    {...register('familyCode')}
                  />
                  {errors.familyCode && <span className="u-text-accent u-font-size-0-72rem">{errors.familyCode.message}</span>}
                </div>
              </>
            )}

            <button
              type="submit"
              className="btn btn-primary u-w-full u-mt-sm"
              disabled={loginLoading}
            >
              {loginLoading ? t('loadingBtn') : (isRegister ? t('registerBtn') : t('loginBtn'))}
            </button>
          </form>
        )}

        <div className="login-divider">
          <span>{t('or')}</span>
        </div>

        <button
          type="button"
          className="btn btn-secondary u-w-full u-flex u-items-center u-justify-center u-gap-8px u-opacity-0p5 u-cursor-not-allowed"
          disabled
        >
          <svg width="18" height="18" viewBox="0 0 24 24"><path d="M22.56 12.25c0-.78-.07-1.53-.2-2.25H12v4.26h5.92c-.26 1.37-1.04 2.53-2.21 3.31v2.77h3.57c2.08-1.92 3.28-4.74 3.28-8.09z" fill="#4285F4"/><path d="M12 23c2.97 0 5.46-.98 7.28-2.66l-3.57-2.77c-.98.66-2.23 1.06-3.71 1.06-2.86 0-5.29-1.93-6.16-4.53H2.18v2.84C3.99 20.53 7.7 23 12 23z" fill="#34A853"/><path d="M5.84 14.09c-.22-.66-.35-1.36-.35-2.09s.13-1.43.35-2.09V7.06H2.18C1.43 8.55 1 10.22 1 12s.43 3.45 1.18 4.94l2.85-2.22.81-.63z" fill="#FBBC05"/><path d="M12 5.38c1.62 0 3.06.56 4.21 1.64l3.15-3.15C17.45 2.09 14.97 1 12 1 7.7 1 3.99 3.47 2.18 7.06l3.66 2.84c.87-2.6 3.3-4.52 6.16-4.52z" fill="#EA4335"/></svg>
          {t('googleBtn')}
        </button>
        <p className="u-text-xs u-text-secondary u-margin-top-8px">{t('googleNotice')}</p>
      </div>
    </div>
  );
}
