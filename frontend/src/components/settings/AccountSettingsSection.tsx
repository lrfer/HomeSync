import { useState } from 'react';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { useSnackbar } from '../../context/SnackbarContext';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';
import { useForm } from 'react-hook-form';

interface AccountSettingsSectionProps {
  isOpen: boolean;
  onClose: () => void;
}

type ChangePasswordFormInputs = {
  currentPassword: string;
  newPassword: string;
  confirmPassword: string;
};

export function AccountSettingsSection({ isOpen, onClose }: AccountSettingsSectionProps) {
  const { showSnackbar } = useSnackbar();
  const [passwordLoading, setPasswordLoading] = useState(false);
  const { t } = useTranslation(['settings']);

  const { register, handleSubmit, formState: { errors }, setError, reset } = useForm<ChangePasswordFormInputs>();

  if (!isOpen) return null;

  async function handleChangePassword(data: ChangePasswordFormInputs) {
    if (data.newPassword !== data.confirmPassword) {
      showSnackbar(t('account.errNotMatch'), 'error');
      return;
    }
    setPasswordLoading(true);
    try {
      const response = await authApi.changePassword(data.currentPassword, data.newPassword);
      if (response.success) {
        showSnackbar(t('account.success'), 'success');
        reset();
        onClose();
      } else {
        showSnackbar(response.message || t('account.errChange'), 'error');
      }
    } catch (err: any) {
      if (err.errors) {
        Object.keys(err.errors).forEach(key => {
          const fieldName = key.charAt(0).toLowerCase() + key.slice(1);
          setError(fieldName as keyof ChangePasswordFormInputs, { type: 'server', message: err.errors[key][0] });
        });
      } else {
        showSnackbar(t('account.errChange') + getErrorMessage(err), 'error');
      }
    } finally {
      setPasswordLoading(false);
    }
  }

  return (
    <div className="drawer-overlay" onClick={onClose}>
      <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
        <div className="drawer-header">
          <h3>{t('account.title')}</h3>
          <button className="drawer-close" onClick={onClose}>✕</button>
        </div>
        <form onSubmit={handleSubmit(handleChangePassword)} className="flex flex-col gap-sm u-mt-sm">
          <div>
            <label className="form-label u-text-sm">{t('account.currentPass')}</label>
            <input type="password" {...register('currentPassword', { required: true })} className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none" />
            {errors.currentPassword && <span className="u-text-accent u-font-size-0-72rem">{errors.currentPassword.message || t('account.errRequired', { defaultValue: 'Required' })}</span>}
          </div>
          <div>
            <label className="form-label u-text-sm">{t('account.newPass')}</label>
            <input type="password" {...register('newPassword', { required: true, minLength: { value: 6, message: t('account.errLength') } })} className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none" />
            {errors.newPassword && <span className="u-text-accent u-font-size-0-72rem">{errors.newPassword.message || t('account.errRequired', { defaultValue: 'Required' })}</span>}
          </div>
          <div>
            <label className="form-label u-text-sm">{t('account.confirmPass')}</label>
            <input type="password" {...register('confirmPassword', { required: true })} className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none" />
            {errors.confirmPassword && <span className="u-text-accent u-font-size-0-72rem">{errors.confirmPassword.message || t('account.errRequired', { defaultValue: 'Required' })}</span>}
          </div>
          <Button type="submit" variant="primary" size="lg" className="u-w-full u-mt-sm" disabled={passwordLoading}>
            {passwordLoading ? t('account.changing') : t('account.updateBtn')}
          </Button>
        </form>
      </div>
    </div>
  );
}
