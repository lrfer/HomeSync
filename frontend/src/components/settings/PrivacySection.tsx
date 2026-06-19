import { useState } from 'react';
import { authApi } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { Modal } from '../Modal';
import { Button } from '../ui';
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
  const { t } = useTranslation(['settings']);

  if (!currentUser) return null;

  async function handleExportData() {
    try {
      showSnackbar(t('privacy.exporting'), 'info');
      await authApi.exportData();
      showSnackbar(t('privacy.exportSuccess'), 'success');
    } catch (err: any) {
      showSnackbar(t('privacy.exportErr') + err.message, 'error');
    }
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
      setShowDeleteAccountModal(false);
      setDeletePasswordConfirm('');
      handleLogout();
    } catch (err: any) {
      showSnackbar(t('privacy.deleteErr') + err.message, 'error');
    } finally {
      setDeletingLoading(false);
    }
  }

  return (
    <>
      {isOpen && (
        <div className="drawer-overlay" onClick={onClose}>
          <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
            <div className="drawer-header">
              <h3>{t('privacy.title')}</h3>
              <button className="drawer-close" onClick={onClose}>✕</button>
            </div>
            <div className="flex flex-col gap-md u-mt-sm">
              <p className="u-text-secondary" style={{ fontSize: '0.88rem', lineHeight: '1.5' }}>
                {t('privacy.desc')}
              </p>
              <div className="u-flex u-mt-sm" style={{ flexDirection: 'column', gap: '12px' }}>
                <Button variant="secondary" className="u-w-full" onClick={handleExportData}>
                  {t('privacy.exportBtn')}
                </Button>
                <Button variant="danger" className="u-w-full" onClick={() => setShowDeleteAccountModal(true)}>
                  {t('privacy.deleteBtn')}
                </Button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Delete Account Modal */}
      <Modal isOpen={showDeleteAccountModal} onClose={() => { setShowDeleteAccountModal(false); setDeletePasswordConfirm(''); }} title={t('privacy.deleteTitle')} center zIndex={9999}>
        <p className="u-text-secondary u-mb-md u-text-base" style={{ lineHeight: '1.5', textAlign: 'left' }}>
          {t('privacy.deleteAlert')}
        </p>
        <ul className="u-text-secondary u-text-sm u-mb-md" style={{ textAlign: 'left', paddingLeft: '20px', lineHeight: '1.4' }}>
          <li>{t('privacy.deleteItem1')}</li>
          <li>{t('privacy.deleteItem2')}</li>
          <li>{t('privacy.deleteItem3')}</li>
          {currentUser.role === 'FamilyAdmin' && <li>{t('privacy.deleteItem4')}</li>}
        </ul>

        <div className="u-mb-md" style={{ textAlign: 'left' }}>
          <label className="form-label u-text-sm">{t('privacy.confirmPassLabel')}</label>
          <input
            type="password"
            placeholder={t('privacy.confirmPassPlaceholder')}
            value={deletePasswordConfirm}
            onChange={(e) => setDeletePasswordConfirm(e.target.value)}
            className="u-w-full u-text-primary" style={{ padding: '10px', background: 'var(--bg-primary)', border: '1px solid rgba(239, 68, 68, 0.4)', borderRadius: 'var(--border-radius-sm)', outline: 'none', boxSizing: 'border-box' }}
            autoComplete="current-password"
          />
        </div>

        <div className="u-mb-lg" style={{ background: 'rgba(255, 255, 255, 0.02)', padding: '12px', borderRadius: 'var(--border-radius-md)', border: '1px solid rgba(255, 255, 255, 0.05)', textAlign: 'left' }}>
          <label className="custom-checkbox-container u-text-sm u-flex u-items-center" style={{ gap: '8px' }}>
            <input type="checkbox" checked={exportBeforeDelete} onChange={(e) => setExportBeforeDelete(e.target.checked)} />
            <span className="custom-checkbox-indicator" style={{ width: '16px', height: '16px' }} />
            <span>{t('privacy.exportCheck')}</span>
          </label>
        </div>

        <div className="flex gap-md">
          <Button variant="secondary" className="u-flex-1" onClick={() => { setShowDeleteAccountModal(false); setDeletePasswordConfirm(''); }} disabled={deletingLoading}>{t('privacy.cancelBtn')}</Button>
          <Button variant="danger" className="u-flex-1" onClick={handleDeleteAccount} disabled={deletingLoading || !deletePasswordConfirm.trim()}>
            {deletingLoading ? t('privacy.deletingBtn') : t('privacy.deleteConfirmBtn')}
          </Button>
        </div>
      </Modal>
    </>
  );
}
