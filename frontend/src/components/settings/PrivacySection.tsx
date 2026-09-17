import { useState } from 'react';
import { authApi } from '../../services/api';
import { getErrorMessage } from '../../utils/getErrorMessage';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { Button, Dialog, FormField } from '../ui';
import { useTranslation } from 'react-i18next';

interface PrivacySectionProps {
  isOpen: boolean;
  onClose: () => void;
}

export function PrivacySection({ isOpen, onClose }: PrivacySectionProps) {
  const { showSnackbar } = useSnackbar();
  const { currentUser, logout: handleLogout } = useAuth();

  const [showDeleteAccountModal, setShowDeleteAccountModal] = useState(false);
  const [deletePasswordConfirm, setDeletePasswordConfirm] = useState('');
  const [exportBeforeDelete, setExportBeforeDelete] = useState(true);
  const [deletingLoading, setDeletingLoading] = useState(false);
  const { t } = useTranslation(['settings', 'common']);

  if (!currentUser) return null;

  async function handleExportData() {
    try {
      showSnackbar(t('privacy.exporting'), 'info');
      await authApi.exportData();
      showSnackbar(t('privacy.exportSuccess'), 'success');
    } catch (err: unknown) {
      showSnackbar(t('privacy.exportErr') + getErrorMessage(err), 'error');
    }
  }

  function closeDeleteModal() {
    setShowDeleteAccountModal(false);
    setDeletePasswordConfirm('');
  }

  async function handleDeleteAccount() {
    if (!deletePasswordConfirm.trim()) {
      showSnackbar(t('privacy.requirePassMsg'), 'error');
      return;
    }
    if (exportBeforeDelete) {
      try { await authApi.exportData(); } catch { /* Falha silenciosa na exportação */ }
    }
    setDeletingLoading(true);
    try {
      await authApi.deleteAccount(deletePasswordConfirm);
      showSnackbar(t('privacy.deleteSuccess'), 'info');
      closeDeleteModal();
      handleLogout();
    } catch (err: unknown) {
      showSnackbar(t('privacy.deleteErr') + getErrorMessage(err), 'error');
    } finally {
      setDeletingLoading(false);
    }
  }

  return (
    <>
      <Dialog open={isOpen} onClose={onClose} title={t('privacy.title')} variant="drawer" closeLabel={t('common:action.close')}>
        <div className="stack stack--md">
          <p className="text-secondary text-sm m-0">{t('privacy.desc')}</p>
          <div className="stack">
            <Button variant="secondary" className="w-full" onClick={handleExportData}>
              {t('privacy.exportBtn')}
            </Button>
            <Button variant="danger" className="w-full" onClick={() => setShowDeleteAccountModal(true)}>
              {t('privacy.deleteBtn')}
            </Button>
          </div>
        </div>
      </Dialog>

      {/* Delete Account Modal */}
      <Dialog
        open={showDeleteAccountModal}
        onClose={closeDeleteModal}
        title={t('privacy.deleteTitle')}
        variant="center"
        disableDismiss={deletingLoading}
        footer={
          <div className="action-row">
            <Button variant="secondary" onClick={closeDeleteModal} disabled={deletingLoading}>{t('privacy.cancelBtn')}</Button>
            <Button variant="danger" onClick={handleDeleteAccount} disabled={deletingLoading || !deletePasswordConfirm.trim()}>
              {deletingLoading ? t('privacy.deletingBtn') : t('privacy.deleteConfirmBtn')}
            </Button>
          </div>
        }
      >
        <div className="stack stack--md text-left">
          <p className="text-secondary text-base m-0">{t('privacy.deleteAlert')}</p>
          <ul className="text-secondary text-sm m-0" style={{ paddingLeft: 20, lineHeight: 1.5 }}>
            <li>{t('privacy.deleteItem1')}</li>
            <li>{t('privacy.deleteItem2')}</li>
            <li>{t('privacy.deleteItem3')}</li>
            {currentUser.role === 'FamilyAdmin' && <li>{t('privacy.deleteItem4')}</li>}
          </ul>

          <FormField label={t('privacy.confirmPassLabel')}>
            <input
              type="password"
              placeholder={t('privacy.confirmPassPlaceholder')}
              value={deletePasswordConfirm}
              onChange={(e) => setDeletePasswordConfirm(e.target.value)}
              autoComplete="current-password"
            />
          </FormField>

          <label className="custom-checkbox-container">
            <input type="checkbox" checked={exportBeforeDelete} onChange={(e) => setExportBeforeDelete(e.target.checked)} />
            <span className="custom-checkbox-indicator" />
            <span>{t('privacy.exportCheck')}</span>
          </label>
        </div>
      </Dialog>
    </>
  );
}
