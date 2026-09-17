import { useState } from 'react';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { useSnackbar } from '../../context/SnackbarContext';
import { Button, Dialog, FormField } from '../ui';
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
  const { t } = useTranslation(['settings', 'common']);

  const { register, handleSubmit, formState: { errors }, setError, reset } = useForm<ChangePasswordFormInputs>();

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

  const required = t('common:validation.required');
  const formId = 'change-password-form';

  return (
    <Dialog
      open={isOpen}
      onClose={onClose}
      title={t('account.title')}
      variant="drawer"
      closeLabel={t('common:action.close')}
      footer={
        <Button type="submit" form={formId} variant="primary" size="lg" className="w-full" disabled={passwordLoading}>
          {passwordLoading ? t('account.changing') : t('account.updateBtn')}
        </Button>
      }
    >
      <form id={formId} onSubmit={handleSubmit(handleChangePassword)} className="stack" noValidate>
        <FormField label={t('account.currentPass')} error={errors.currentPassword ? (errors.currentPassword.message || required) : undefined}>
          <input type="password" autoComplete="current-password" {...register('currentPassword', { required: true })} />
        </FormField>
        <FormField label={t('account.newPass')} error={errors.newPassword ? (errors.newPassword.message || required) : undefined}>
          <input type="password" autoComplete="new-password" {...register('newPassword', { required: true, minLength: { value: 6, message: t('account.errLength') } })} />
        </FormField>
        <FormField label={t('account.confirmPass')} error={errors.confirmPassword ? (errors.confirmPassword.message || required) : undefined}>
          <input type="password" autoComplete="new-password" {...register('confirmPassword', { required: true })} />
        </FormField>
      </form>
    </Dialog>
  );
}
