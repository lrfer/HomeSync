import { useState } from 'react';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { useSnackbar } from '../../context/SnackbarContext';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';

interface AccountSettingsSectionProps {
  isOpen: boolean;
  onClose: () => void;
}

export function AccountSettingsSection({ isOpen, onClose }: AccountSettingsSectionProps) {
  const { showSnackbar } = useSnackbar();
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [passwordLoading, setPasswordLoading] = useState(false);
  const { t } = useTranslation(['settings']);

  if (!isOpen) return null;

  async function handleChangePassword(e: React.FormEvent) {
    e.preventDefault();
    if (newPassword !== confirmPassword) {
      showSnackbar(t('account.errNotMatch'), 'error');
      return;
    }
    if (newPassword.length < 6) {
      showSnackbar(t('account.errLength'), 'error');
      return;
    }
    setPasswordLoading(true);
    try {
      const response = await authApi.changePassword(currentPassword, newPassword);
      if (response.success) {
        showSnackbar(t('account.success'), 'success');
        setCurrentPassword('');
        setNewPassword('');
        setConfirmPassword('');
        onClose();
      } else {
        showSnackbar(response.message || t('account.errChange'), 'error');
      }
    } catch (err: unknown) {
      showSnackbar(t('account.errChange') + getErrorMessage(err), 'error');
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
        <form onSubmit={handleChangePassword} className="flex flex-col gap-sm u-mt-sm">
          <div>
            <label className="form-label u-text-sm">{t('account.currentPass')}</label>
            <input type="password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} required className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none" />
          </div>
          <div>
            <label className="form-label u-text-sm">{t('account.newPass')}</label>
            <input type="password" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none" />
          </div>
          <div>
            <label className="form-label u-text-sm">{t('account.confirmPass')}</label>
            <input type="password" value={confirmPassword} onChange={(e) => setConfirmPassword(e.target.value)} required className="u-w-full u-text-primary u-padding-10px u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-08 u-border-radius-border-radius-sm u-outline-none" />
          </div>
          <Button type="submit" variant="primary" size="lg" className="u-w-full u-mt-sm" disabled={passwordLoading}>
            {passwordLoading ? t('account.changing') : t('account.updateBtn')}
          </Button>
        </form>
      </div>
    </div>
  );
}
