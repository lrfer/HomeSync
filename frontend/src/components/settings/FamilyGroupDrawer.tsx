import { useState } from 'react';
import { QRCodeSVG } from 'qrcode.react';
import { authApi } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { User, Family } from '../../types';
import { Modal } from '../Modal';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';

interface FamilyGroupDrawerProps {
  isOpen: boolean;
  onClose: () => void;
  family: Family | null;
  members: User[];
  loading: boolean;
  isOnlyFamilyAdmin: boolean;
  onFamilyChanged: () => void;
}

export function FamilyGroupDrawer({
  isOpen,
  onClose,
  family,
  members,
  loading,
  isOnlyFamilyAdmin,
  onFamilyChanged,
}: FamilyGroupDrawerProps) {
  const { showSnackbar } = useSnackbar();
  const { currentUser, setCurrentUser, setActiveProfile } = useAuth();
  const { t } = useTranslation(['settings']);

  const [familyName, setFamilyName] = useState('');
  const [familyCode, setFamilyCode] = useState('');
  const [createFamilyLoading, setCreateFamilyLoading] = useState(false);
  const [joinFamilyLoading, setJoinFamilyLoading] = useState(false);
  const [showLeaveModal, setShowLeaveModal] = useState(false);
  const [leavingLoading, setLeavingLoading] = useState(false);

  if (!isOpen || !currentUser) return null;

  const familyDisplayCode = family?.familyCode || currentUser.familyId?.substring(0, 6).toUpperCase() || '';

  async function handleCreateFamily(e: React.FormEvent) {
    e.preventDefault();
    if (!familyName.trim() || createFamilyLoading) return;
    setCreateFamilyLoading(true);
    try {
      const newFamily = await authApi.createFamily(familyName.trim());
      const updatedUser: User = { ...currentUser!, familyId: newFamily.id, role: 'FamilyAdmin' };
      setCurrentUser(updatedUser);
      localStorage.setItem('currentUser', JSON.stringify(updatedUser));
      setActiveProfile(newFamily.id || null);
      showSnackbar(t('family.createSuccess', { code: newFamily.familyCode }), 'success');
      onClose();
      onFamilyChanged();
    } catch (err: any) {
      showSnackbar(t('family.createErr') + err.message, 'error');
    } finally {
      setCreateFamilyLoading(false);
    }
  }

  async function handleJoinFamily(e: React.FormEvent) {
    e.preventDefault();
    if (!familyCode.trim() || joinFamilyLoading) return;
    setJoinFamilyLoading(true);
    try {
      const updatedUser = await authApi.joinFamily(familyCode.trim().toUpperCase());
      setCurrentUser(updatedUser);
      localStorage.setItem('currentUser', JSON.stringify(updatedUser));
      setActiveProfile(updatedUser.familyId || null);
      showSnackbar(t('family.joinSuccess'), 'success');
      onClose();
      onFamilyChanged();
    } catch (err: any) {
      showSnackbar(t('family.joinErr') + err.message, 'error');
    } finally {
      setJoinFamilyLoading(false);
    }
  }

  async function handleLeaveFamily() {
    setLeavingLoading(true);
    try {
      const updatedUser = await authApi.leaveFamily();
      setCurrentUser(updatedUser);
      setActiveProfile(updatedUser.id || null);
      showSnackbar(t('family.leaveSuccess'), 'success');
      setShowLeaveModal(false);
      onClose();
      onFamilyChanged();
    } catch (err: any) {
      showSnackbar(t('family.leaveErr') + err.message, 'error');
    } finally {
      setLeavingLoading(false);
    }
  }

  return (
    <>
      <div className="drawer-overlay" onClick={onClose}>
        <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
          <div className="drawer-header">
            <h3>{t('family.title')}</h3>
            <button className="drawer-close" onClick={onClose}>✕</button>
          </div>

          {loading ? (
            <div className="skeleton u-w-full" style={{ height: 100 }} />
          ) : currentUser.familyId ? (
            <div className="flex flex-col gap-md u-mt-sm">
              <p><strong>{t('family.accessCode')}</strong></p>
              <div className="u-flex u-items-center" style={{ gap: '8px' }}>
                <code className="u-font-bold u-text-accent u-w-full u-text-center" style={{ fontSize: '1.4rem', background: 'var(--bg-secondary)', padding: '6px 12px', borderRadius: 'var(--border-radius-sm)', fontFamily: 'monospace' }}>
                  {familyDisplayCode}
                </code>
              </div>
              <Button variant="secondary" className="u-w-full" onClick={() => { navigator.clipboard.writeText(familyDisplayCode); showSnackbar(t('family.copiedMsg'), 'success'); }}>
                {t('family.copyBtn')}
              </Button>

              <div className="u-flex u-items-center u-mt-md u-p-md" style={{ flexDirection: 'column', background: 'rgba(255, 255, 255, 0.02)', borderRadius: 'var(--border-radius-md)', border: '1px solid rgba(255, 255, 255, 0.05)' }}>
                <span className="u-text-sm u-mb-sm u-text-secondary">{t('family.scanQr')}</span>
                <div style={{ background: '#FFFFFF', padding: '12px', borderRadius: '8px', display: 'inline-block' }}>
                  <QRCodeSVG value={familyDisplayCode} size={150} bgColor="#FFFFFF" fgColor="#000000" level="H" />
                </div>
              </div>

              <p className="u-text-secondary" style={{ fontSize: '0.82rem', lineHeight: '1.4' }}>
                {t('family.shareMsg')}
              </p>

              <Button variant="danger" className="u-mt-md u-w-full" onClick={() => setShowLeaveModal(true)}>
                {t('family.leaveBtn')}
              </Button>
            </div>
          ) : (
            <div className="flex flex-col gap-md u-mt-sm">
              <p className="u-text-base u-text-secondary">{t('family.noFamily')}</p>

              <form onSubmit={handleCreateFamily} className="flex flex-col gap-xs" style={{ borderTop: '1px solid rgba(255,255,255,0.05)', paddingTop: '16px' }}>
                <label className="form-label">{t('family.createTitle')}</label>
                <div className="u-flex" style={{ gap: '8px' }}>
                  <input type="text" placeholder={t('family.createPlaceholder')} value={familyName} onChange={(e) => setFamilyName(e.target.value)} className="u-flex-1" style={{ padding: '8px' }} disabled={createFamilyLoading || joinFamilyLoading} required />
                  <Button type="submit" variant="primary" disabled={createFamilyLoading || joinFamilyLoading}>{createFamilyLoading ? t('family.creatingBtn') : t('family.createBtn')}</Button>
                </div>
              </form>

              <form onSubmit={handleJoinFamily} className="flex flex-col gap-xs" style={{ borderTop: '1px solid rgba(255,255,255,0.05)', paddingTop: '16px' }}>
                <label className="form-label">{t('family.joinTitle')}</label>
                <div className="u-flex" style={{ gap: '8px' }}>
                  <input type="text" placeholder={t('family.joinPlaceholder')} value={familyCode} onChange={(e) => setFamilyCode(e.target.value)} className="u-flex-1" style={{ padding: '8px' }} disabled={createFamilyLoading || joinFamilyLoading} required />
                  <Button type="submit" variant="primary" disabled={createFamilyLoading || joinFamilyLoading}>{joinFamilyLoading ? t('family.joiningBtn') : t('family.joinBtn')}</Button>
                </div>
              </form>
            </div>
          )}
        </div>
      </div>

      <Modal isOpen={showLeaveModal} onClose={() => setShowLeaveModal(false)} title={t('leaveModal.title')} maxWidth={400} center zIndex={9999}>
        <div className="u-text-center">
          {isOnlyFamilyAdmin && members.length > 1 && (
            <div className="u-mb-md" style={{ background: 'rgba(245, 158, 11, 0.1)', border: '1px solid rgba(245, 158, 11, 0.4)', borderRadius: 'var(--border-radius-md)', padding: '10px 14px', textAlign: 'left' }}>
              <p className="u-m-0" style={{ color: '#f59e0b', fontSize: '0.82rem', lineHeight: 1.5 }}>{t('leaveModal.adminWarn')}</p>
            </div>
          )}
          {isOnlyFamilyAdmin && members.length === 1 && (
            <div className="u-mb-md" style={{ background: 'rgba(239, 68, 68, 0.1)', border: '1px solid rgba(239, 68, 68, 0.4)', borderRadius: 'var(--border-radius-md)', padding: '10px 14px', textAlign: 'left' }}>
              <p className="u-m-0" style={{ color: 'var(--danger)', fontSize: '0.82rem', lineHeight: 1.5 }}>{t('leaveModal.deleteWarn')}</p>
            </div>
          )}
          <p className="u-text-secondary u-mb-lg u-text-base" style={{ lineHeight: '1.5' }}>
            {t('leaveModal.desc')}
          </p>
          <div className="flex gap-md">
            <Button variant="secondary" className="u-flex-1" onClick={() => setShowLeaveModal(false)} disabled={leavingLoading}>{t('leaveModal.cancelBtn')}</Button>
            <Button variant="danger" className="u-flex-1" onClick={handleLeaveFamily} disabled={leavingLoading}>
              {leavingLoading ? t('leaveModal.leavingBtn') : t('leaveModal.confirmBtn')}
            </Button>
          </div>
        </div>
      </Modal>
    </>
  );
}
