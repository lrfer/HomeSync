import { useState } from 'react';
import { QRCodeSVG } from 'qrcode.react';
import { authApi } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { ConfirmDialog } from '../ConfirmDialog';
import { User, Family } from '../../types';
import { Modal } from '../Modal';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';

interface FamilySettingsSectionProps {
  activeFamilyDrawer: boolean;
  activeMembersDrawer: boolean;
  onClose: () => void;
  family: Family | null;
  members: User[];
  familyLogs: any[];
  loading: boolean;
  isOnlyFamilyAdmin: boolean;
  onFamilyChanged: () => void;
  onUpdateMemberRole: (memberId: string, role: string, allowedTabs: string[]) => void;
  onRemoveFromFamily: (memberId: string) => void;
}

export function FamilySettingsSection({
  activeFamilyDrawer, activeMembersDrawer, onClose,
  family, members, familyLogs, loading, isOnlyFamilyAdmin,
  onFamilyChanged, onUpdateMemberRole, onRemoveFromFamily
}: FamilySettingsSectionProps) {
  const { showSnackbar } = useSnackbar();
  const { currentUser, setCurrentUser, setActiveProfile } = useAuth();

  const [familyName, setFamilyName] = useState('');
  const [familyCode, setFamilyCode] = useState('');
  const [createFamilyLoading, setCreateFamilyLoading] = useState(false);
  const [joinFamilyLoading, setJoinFamilyLoading] = useState(false);
  const [showLeaveFamilyModal, setShowLeaveFamilyModal] = useState(false);
  const [leavingLoading, setLeavingLoading] = useState(false);
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);
  const { t } = useTranslation(['settings']);

  if (!currentUser) return null;

  async function handleCreateFamily(e: React.FormEvent) {
    e.preventDefault();
    if (!familyName.trim() || createFamilyLoading) return;
    setCreateFamilyLoading(true);
    try {
      const newFamily = await authApi.createFamily(familyName.trim());
      const updatedUser: User = { ...currentUser, familyId: newFamily.id, role: 'FamilyAdmin' };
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
      setShowLeaveFamilyModal(false);
      onClose();
      onFamilyChanged();
    } catch (err: any) {
      showSnackbar(t('family.leaveErr') + err.message, 'error');
    } finally {
      setLeavingLoading(false);
    }
  }

  const familyDisplayCode = family?.familyCode || currentUser.familyId?.substring(0, 6).toUpperCase() || '';

  return (
    <>
      {confirmState && (
        <ConfirmDialog
          title={confirmState.title}
          message={confirmState.message}
          danger
          onConfirm={confirmState.onConfirm}
          onCancel={() => setConfirmState(null)}
        />
      )}

      {/* DRAWER: GRUPO FAMILIAR */}
      {activeFamilyDrawer && (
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

                <Button variant="danger" style={{ marginTop: 'var(--space-md)', width: '100%' }} onClick={() => setShowLeaveFamilyModal(true)}>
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
      )}

      {/* DRAWER: MEMBROS & ATIVIDADES */}
      {activeMembersDrawer && currentUser.familyId && (
        <div className="drawer-overlay" onClick={onClose}>
          <div className="drawer-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: '520px' }}>
            <div className="drawer-header">
              <h3>{t('members.title')}</h3>
              <button className="drawer-close" onClick={onClose}>✕</button>
            </div>

            {loading ? (
              <div className="skeleton" style={{ height: 250, width: '100%' }} />
            ) : (
              <div className="flex flex-col gap-md" style={{ overflowY: 'auto', flex: 1 }}>
                <h4>{t('members.countTitle', { count: members.length })}</h4>
                <div className="flex flex-col gap-sm">
                  {members.map(member => {
                    const isSelf = member.id === currentUser.id;
                    const isAdmin = currentUser.role === 'FamilyAdmin' || currentUser.role === 'SystemAdmin';
                    return (
                      <div key={member.id} className="glass-card" style={{ padding: 'var(--space-sm)', background: 'rgba(255,255,255,0.01)', border: '1px solid rgba(255,255,255,0.03)' }}>
                        <div className="flex justify-between items-center">
                          <div>
                            <h4 style={{ margin: 0, fontSize: '0.95rem' }}>{member.name} {isSelf && t('members.you')}</h4>
                            <span style={{ fontSize: '0.78rem', color: 'var(--text-secondary)' }}>{member.email}</span>
                          </div>
                          <span style={{ fontSize: '0.75rem', fontWeight: 'bold', color: 'var(--accent-primary)', textTransform: 'uppercase' }}>
                            {member.role === 'SystemAdmin' ? t('roles.SysAdmin') : member.role === 'FamilyAdmin' ? t('roles.FamilyAdmin') : t('roles.Member')}
                          </span>
                        </div>

                        {isAdmin && !isSelf && (
                          <div style={{ marginTop: '10px', paddingTop: '8px', borderTop: '1px solid rgba(255,255,255,0.05)' }}>
                            <div className="flex justify-between items-center" style={{ marginBottom: '8px' }}>
                              <span style={{ fontSize: '0.8rem' }}>{t('members.roleLabel')}</span>
                              <select value={member.role} onChange={(e) => onUpdateMemberRole(member.id!, e.target.value, member.allowedTabs)} style={{ padding: '4px', fontSize: '0.8rem' }}>
                                <option value="Member">{t('roles.Member')}</option>
                                <option value="FamilyAdmin">{t('roles.FamilyAdmin')}</option>
                              </select>
                            </div>
                            <div className="flex flex-col gap-xs">
                              <span style={{ fontSize: '0.8rem' }}>{t('members.permsLabel')}</span>
                              <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px', marginTop: '4px' }}>
                                {[
                                  { key: 'recipes', label: t('members.tabs.recipes') },
                                  { key: 'shopping', label: t('members.tabs.shopping') },
                                  { key: 'pantry', label: t('members.tabs.pantry') },
                                  { key: 'diet', label: t('members.tabs.diet') },
                                  { key: 'dashboard', label: t('members.tabs.dashboard') },
                                  ...(currentUser.role === 'SystemAdmin' ? [{ key: 'remove_member', label: t('members.tabs.remove_member') }] : [])
                                ].map(tab => {
                                  const isChecked = member.allowedTabs?.includes(tab.key);
                                  return (
                                    <label key={tab.key} className="custom-checkbox-container" style={{ padding: '4px 8px', fontSize: '0.75rem' }}>
                                      <input type="checkbox" checked={isChecked} onChange={() => {
                                        const nextTabs = isChecked
                                          ? member.allowedTabs.filter(t => t !== tab.key)
                                          : [...(member.allowedTabs || []), tab.key];
                                        onUpdateMemberRole(member.id!, member.role, nextTabs);
                                      }} />
                                      <span className="custom-checkbox-indicator" style={{ width: '14px', height: '14px', fontSize: '0.55rem' }} />
                                      <span>{tab.label}</span>
                                    </label>
                                  );
                                })}
                              </div>
                            </div>
                            {(currentUser.role === 'SystemAdmin' || (currentUser.role === 'FamilyAdmin' && currentUser.allowedTabs?.includes('remove_member'))) && (
                              <Button variant="danger" size="sm" style={{ marginTop: '10px', width: '100%' }} onClick={() => onRemoveFromFamily(member.id!)}>
                                {t('members.removeBtn')}
                              </Button>
                            )}
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>

                <h4 style={{ marginTop: 'var(--space-md)' }}>{t('members.historyTitle')}</h4>
                <div style={{ overflowY: 'auto', maxHeight: '250px', display: 'flex', flexDirection: 'column', gap: '8px' }}>
                  {familyLogs.length > 0 ? (
                    familyLogs.map(log => (
                      <div key={log.id} style={{ fontSize: '0.8rem', padding: '8px', borderRadius: 'var(--border-radius-sm)', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.03)' }}>
                        <div className="flex justify-between" style={{ marginBottom: '4px', color: 'var(--text-secondary)', fontSize: '0.72rem' }}>
                          <span><strong>{log.userName}</strong></span>
                          <span>{new Date(log.createdAt).toLocaleString('pt-BR')}</span>
                        </div>
                        <div style={{ color: 'var(--text-primary)' }}>{log.action}</div>
                      </div>
                    ))
                  ) : (
                    <p style={{ fontSize: '0.82rem', color: 'var(--text-secondary)', textAlign: 'center', margin: '10px 0' }}>{t('members.noActivity')}</p>
                  )}
                </div>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Modal: Sair da Família */}
      <Modal isOpen={showLeaveFamilyModal} onClose={() => setShowLeaveFamilyModal(false)} title={t('leaveModal.title')} maxWidth={400} center zIndex={9999}>
        <div style={{ textAlign: 'center' }}>
          {isOnlyFamilyAdmin && members.length > 1 && (
            <div style={{ background: 'rgba(245, 158, 11, 0.1)', border: '1px solid rgba(245, 158, 11, 0.4)', borderRadius: 'var(--border-radius-md)', padding: '10px 14px', marginBottom: 'var(--space-md)', textAlign: 'left' }}>
              <p style={{ color: '#f59e0b', fontSize: '0.82rem', margin: 0, lineHeight: 1.5 }}>
                {t('leaveModal.adminWarn')}
              </p>
            </div>
          )}

          {isOnlyFamilyAdmin && members.length === 1 && (
            <div style={{ background: 'rgba(239, 68, 68, 0.1)', border: '1px solid rgba(239, 68, 68, 0.4)', borderRadius: 'var(--border-radius-md)', padding: '10px 14px', marginBottom: 'var(--space-md)', textAlign: 'left' }}>
              <p style={{ color: 'var(--danger)', fontSize: '0.82rem', margin: 0, lineHeight: 1.5 }}>
                {t('leaveModal.deleteWarn')}
              </p>
            </div>
          )}

          <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-lg)', fontSize: '0.9rem', lineHeight: '1.5' }}>
            {t('leaveModal.desc')}
          </p>
          <div className="flex gap-md">
            <Button variant="secondary" style={{ flex: 1 }} onClick={() => setShowLeaveFamilyModal(false)} disabled={leavingLoading}>{t('leaveModal.cancelBtn')}</Button>
            <Button variant="danger" style={{ flex: 1 }} onClick={handleLeaveFamily} disabled={leavingLoading}>
              {leavingLoading ? t('leaveModal.leavingBtn') : t('leaveModal.confirmBtn')}
            </Button>
          </div>
        </div>
      </Modal>
    </>
  );
}
