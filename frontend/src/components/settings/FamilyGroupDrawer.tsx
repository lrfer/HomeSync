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
            <div className="skeleton" style={{ height: 100, width: '100%' }} />
          ) : currentUser.familyId ? (
            <div className="flex flex-col gap-md" style={{ marginTop: 'var(--space-sm)' }}>
              <p><strong>{t('family.accessCode')}</strong></p>
              <div style={{ display: 'flex', gap: '8px', alignItems: 'center' }}>
                <code style={{ fontSize: '1.4rem', fontWeight: 'bold', background: 'var(--bg-secondary)', padding: '6px 12px', borderRadius: 'var(--border-radius-sm)', color: 'var(--accent-primary)', fontFamily: 'monospace', width: '100%', textAlign: 'center' }}>
                  {familyDisplayCode}
                </code>
              </div>
              <Button variant="secondary" style={{ width: '100%' }} onClick={() => { navigator.clipboard.writeText(familyDisplayCode); showSnackbar(t('family.copiedMsg'), 'success'); }}>
                {t('family.copyBtn')}
              </Button>

              <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', marginTop: 'var(--space-md)', padding: 'var(--space-md)', background: 'rgba(255, 255, 255, 0.02)', borderRadius: 'var(--border-radius-md)', border: '1px solid rgba(255, 255, 255, 0.05)' }}>
                <span style={{ fontSize: '0.85rem', marginBottom: 'var(--space-sm)', color: 'var(--text-secondary)' }}>{t('family.scanQr')}</span>
                <div style={{ background: '#FFFFFF', padding: '12px', borderRadius: '8px', display: 'inline-block' }}>
                  <QRCodeSVG value={familyDisplayCode} size={150} bgColor="#FFFFFF" fgColor="#000000" level="H" />
                </div>
              </div>

              <p style={{ fontSize: '0.82rem', color: 'var(--text-secondary)', lineHeight: '1.4' }}>
                {t('family.shareMsg')}
              </p>

              <Button variant="danger" style={{ marginTop: 'var(--space-md)', width: '100%' }} onClick={() => setShowLeaveModal(true)}>
                {t('family.leaveBtn')}
              </Button>
            </div>
          ) : (
            <div className="flex flex-col gap-md" style={{ marginTop: 'var(--space-sm)' }}>
              <p style={{ fontSize: '0.9rem', color: 'var(--text-secondary)' }}>{t('family.noFamily')}</p>

              <form onSubmit={handleCreateFamily} className="flex flex-col gap-xs" style={{ borderTop: '1px solid rgba(255,255,255,0.05)', paddingTop: '16px' }}>
                <label className="form-label">{t('family.createTitle')}</label>
                <div style={{ display: 'flex', gap: '8px' }}>
                  <input type="text" placeholder={t('family.createPlaceholder')} value={familyName} onChange={(e) => setFamilyName(e.target.value)} style={{ flex: 1, padding: '8px' }} disabled={createFamilyLoading || joinFamilyLoading} required />
                  <Button type="submit" variant="primary" disabled={createFamilyLoading || joinFamilyLoading}>{createFamilyLoading ? t('family.creatingBtn') : t('family.createBtn')}</Button>
                </div>
              </form>

              <form onSubmit={handleJoinFamily} className="flex flex-col gap-xs" style={{ borderTop: '1px solid rgba(255,255,255,0.05)', paddingTop: '16px' }}>
                <label className="form-label">{t('family.joinTitle')}</label>
                <div style={{ display: 'flex', gap: '8px' }}>
                  <input type="text" placeholder={t('family.joinPlaceholder')} value={familyCode} onChange={(e) => setFamilyCode(e.target.value)} style={{ flex: 1, padding: '8px' }} disabled={createFamilyLoading || joinFamilyLoading} required />
                  <Button type="submit" variant="primary" disabled={createFamilyLoading || joinFamilyLoading}>{joinFamilyLoading ? t('family.joiningBtn') : t('family.joinBtn')}</Button>
                </div>
              </form>
            </div>
          )}
        </div>
      </div>

      <Modal isOpen={showLeaveModal} onClose={() => setShowLeaveModal(false)} title={t('leaveModal.title')} maxWidth={400} center zIndex={9999}>
        <div style={{ textAlign: 'center' }}>
          {isOnlyFamilyAdmin && members.length > 1 && (
            <div style={{ background: 'rgba(245, 158, 11, 0.1)', border: '1px solid rgba(245, 158, 11, 0.4)', borderRadius: 'var(--border-radius-md)', padding: '10px 14px', marginBottom: 'var(--space-md)', textAlign: 'left' }}>
              <p style={{ color: '#f59e0b', fontSize: '0.82rem', margin: 0, lineHeight: 1.5 }}>{t('leaveModal.adminWarn')}</p>
            </div>
          )}
          {isOnlyFamilyAdmin && members.length === 1 && (
            <div style={{ background: 'rgba(239, 68, 68, 0.1)', border: '1px solid rgba(239, 68, 68, 0.4)', borderRadius: 'var(--border-radius-md)', padding: '10px 14px', marginBottom: 'var(--space-md)', textAlign: 'left' }}>
              <p style={{ color: 'var(--danger)', fontSize: '0.82rem', margin: 0, lineHeight: 1.5 }}>{t('leaveModal.deleteWarn')}</p>
            </div>
          )}
          <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-lg)', fontSize: '0.9rem', lineHeight: '1.5' }}>
            {t('leaveModal.desc')}
          </p>
          <div className="flex gap-md">
            <Button variant="secondary" style={{ flex: 1 }} onClick={() => setShowLeaveModal(false)} disabled={leavingLoading}>{t('leaveModal.cancelBtn')}</Button>
            <Button variant="danger" style={{ flex: 1 }} onClick={handleLeaveFamily} disabled={leavingLoading}>
              {leavingLoading ? t('leaveModal.leavingBtn') : t('leaveModal.confirmBtn')}
            </Button>
          </div>
        </div>
      </Modal>
    </>
  );
}
