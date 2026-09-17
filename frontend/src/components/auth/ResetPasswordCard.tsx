import { useState } from 'react';
import { useSearchParams, useNavigate } from 'react-router-dom';
import { useForm } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import HomeSyncIcon from '../HomeSyncIcon';
import { useSnackbar } from '../../context/SnackbarContext';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { Button, FormField } from '../ui';

type ResetFormInputs = {
  newPassword: string;
  confirmPassword: string;
};

/**
 * Redefinição de senha a partir do link enviado por e-mail.
 *
 * R22-F2: o backend já tinha o fluxo inteiro e bem feito (token opaco de 256 bits, guardado como
 * hash, uso único, expira em 1h, revoga as sessões ao concluir) — mas NADA no front o consumia.
 * Não existia rota `/reset-password`, e o `<BrowserRouter>` só era montado depois do login, então
 * quem clicava no link do e-mail caía na tela de login e o token se perdia. Na prática, quem
 * esquecia a senha não tinha como recuperar a conta.
 */
export function ResetPasswordCard() {
  const [searchParams] = useSearchParams();
  const navigate = useNavigate();
  const { showSnackbar } = useSnackbar();
  const { t } = useTranslation(['auth', 'common']);
  const [loading, setLoading] = useState(false);

  const token = searchParams.get('token') ?? '';

  const { register, handleSubmit, watch, formState: { errors }, setError, clearErrors } =
    useForm<ResetFormInputs>();

  const onSubmit = async (data: ResetFormInputs) => {
    setLoading(true);
    clearErrors();
    try {
      await authApi.resetPassword(token, data.newPassword);
      showSnackbar(t('reset.success'), 'success');
      navigate('/', { replace: true });
    } catch (err: any) {
      // A política de senha é validada no servidor (PasswordRules): os erros por campo vêm
      // do FluentValidation e são exibidos no próprio input, como no resto do app.
      if (err.errors) {
        Object.keys(err.errors).forEach(key => {
          const fieldName = key.charAt(0).toLowerCase() + key.slice(1);
          setError(fieldName as keyof ResetFormInputs, { type: 'server', message: err.errors[key][0] });
        });
      } else {
        showSnackbar(getErrorMessage(err) || t('reset.error'), 'error');
      }
    }
    setLoading(false);
  };

  return (
    <div className="login-container">
      <div className="glass-card login-card">
        <HomeSyncIcon size={72} />
        <h2 className="login-brand">
          Home<span className="text-gradient">Sync</span>
        </h2>

        {!token ? (
          <div className="stack">
            <div className="notice notice--danger">{t('reset.missingToken')}</div>
            <Button type="button" variant="secondary" className="w-full" onClick={() => navigate('/', { replace: true })}>
              {t('reset.backToLogin')}
            </Button>
          </div>
        ) : (
          <form onSubmit={handleSubmit(onSubmit)} className="stack text-left" noValidate>
            <h3 className="text-center mb-xs">{t('reset.title')}</h3>
            <p className="text-secondary text-sm mb-md text-center">{t('reset.desc')}</p>

            <FormField label={t('reset.newPasswordLabel')} error={errors.newPassword?.message}>
              <input
                type="password"
                autoComplete="new-password"
                placeholder={t('reset.newPasswordPlaceholder')}
                {...register('newPassword', { required: t('reset.passwordRequired') })}
              />
            </FormField>

            <FormField label={t('reset.confirmPasswordLabel')} error={errors.confirmPassword?.message}>
              <input
                type="password"
                autoComplete="new-password"
                placeholder={t('reset.confirmPasswordPlaceholder')}
                {...register('confirmPassword', {
                  required: t('reset.passwordRequired'),
                  validate: value => value === watch('newPassword') || t('reset.passwordsDoNotMatch')
                })}
              />
            </FormField>

            <Button type="submit" variant="primary" size="lg" className="w-full mt-sm" disabled={loading}>
              {loading ? t('reset.submitting') : t('reset.submit')}
            </Button>

            <Button type="button" variant="secondary" className="w-full" onClick={() => navigate('/', { replace: true })}>
              {t('reset.backToLogin')}
            </Button>
          </form>
        )}
      </div>
    </div>
  );
}
