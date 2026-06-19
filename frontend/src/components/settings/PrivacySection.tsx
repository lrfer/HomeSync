import { useState } from 'react';
import { authApi } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { Modal } from '../Modal';
import { User } from '../../types';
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
            <div className="flex flex-col gap-md" style={{ marginTop: 'var(--space-sm)' }}>
              <p style={{ fontSize: '0.88rem', color: 'var(--text-secondary)', lineHeight: '1.5' }}>
                {t('privacy.desc')}
              </p>
              <div style={{ display: 'flex', flexDirection: 'column', gap: '12px', marginTop: 'var(--space-sm)' }}>
                <Button variant="secondary" style={{ width: '100%' }} onClick={handleExportData}>
                  {t('privacy.exportBtn')}
                </Button>
                <Button variant="danger" style={{ width: '100%' }} onClick={() => setShowDeleteAccountModal(true)}>
                  {t('privacy.deleteBtn')}
                </Button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Delete Account Modal */}
      <Modal isOpen={showDeleteAccountModal} onClose={() => { setShowDeleteAccountModal(false); setDeletePasswordConfirm(''); }} title={t('privacy.deleteTitle')} center zIndex={9999}>
        <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-md)', fontSize: '0.9rem', lineHeight: '1.5', textAlign: 'left' }}>
          {t('privacy.deleteAlert')}
        </p>
        <ul style={{ color: 'var(--text-secondary)', fontSize: '0.85rem', textAlign: 'left', marginBottom: 'var(--space-md)', paddingLeft: '20px', lineHeight: '1.4' }}>
          <li>{t('privacy.deleteItem1')}</li>
          <li>{t('privacy.deleteItem2')}</li>
          <li>{t('privacy.deleteItem3')}</li>
          {currentUser.role === 'FamilyAdmin' && <li>{t('privacy.deleteItem4')}</li>}
        </ul>

        <div style={{ textAlign: 'left', marginBottom: 'var(--space-md)' }}>
          <label className="form-label" style={{ fontSize: '0.85rem' }}>{t('privacy.confirmPassLabel')}</label>
          <input
            type="password"
            placeholder={t('privacy.confirmPassPlaceholder')}
            value={deletePasswordConfirm}
            onChange={(e) => setDeletePasswordConfirm(e.target.value)}
            style={{ width: '100%', padding: '10px', background: 'var(--bg-primary)', border: '1px solid rgba(239,68,68,0.4)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none', boxSizing: 'border-box' }}
            autoComplete="current-password"
          />
        </div>

        <div style={{ background: 'rgba(255,255,255,0.02)', padding: '12px', borderRadius: 'var(--border-radius-md)', border: '1px solid rgba(255,255,255,0.05)', marginBottom: 'var(--space-lg)', textAlign: 'left' }}>
          <label className="custom-checkbox-container" style={{ fontSize: '0.85rem', display: 'flex', alignItems: 'center', gap: '8px' }}>
            <input type="checkbox" checked={exportBeforeDelete} onChange={(e) => setExportBeforeDelete(e.target.checked)} />
            <span className="custom-checkbox-indicator" style={{ width: '16px', height: '16px' }} />
            <span>{t('privacy.exportCheck')}</span>
          </label>
        </div>

        <div className="flex gap-md">
          <Button variant="secondary" style={{ flex: 1 }} onClick={() => { setShowDeleteAccountModal(false); setDeletePasswordConfirm(''); }} disabled={deletingLoading}>{t('privacy.cancelBtn')}</Button>
          <Button variant="danger" style={{ flex: 1 }} onClick={handleDeleteAccount} disabled={deletingLoading || !deletePasswordConfirm.trim()}>
            {deletingLoading ? t('privacy.deletingBtn') : t('privacy.deleteConfirmBtn')}
          </Button>
        </div>
      </Modal>
    </>
  );
}
