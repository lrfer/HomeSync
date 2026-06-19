import { useAuth } from '../../context/AuthContext';
import { User, FamilyAuditLog } from '../../types';
import { Button } from '../ui';
import { useTranslation } from 'react-i18next';

interface MembersDrawerProps {
  isOpen: boolean;
  onClose: () => void;
  members: User[];
  familyLogs: FamilyAuditLog[];
  loading: boolean;
  onUpdateMemberRole: (memberId: string, role: string, allowedTabs: string[]) => void;
  onRemoveFromFamily: (memberId: string) => void;
}

export function MembersDrawer({
  isOpen,
  onClose,
  members,
  familyLogs,
  loading,
  onUpdateMemberRole,
  onRemoveFromFamily,
}: MembersDrawerProps) {
  const { currentUser } = useAuth();
  const { t } = useTranslation(['settings']);

  if (!isOpen || !currentUser?.familyId) return null;

  const isAdmin = currentUser.role === 'FamilyAdmin' || currentUser.role === 'SystemAdmin';

  const TABS = [
    { key: 'recipes', label: t('members.tabs.recipes') },
    { key: 'shopping', label: t('members.tabs.shopping') },
    { key: 'pantry', label: t('members.tabs.pantry') },
    { key: 'diet', label: t('members.tabs.diet') },
    { key: 'dashboard', label: t('members.tabs.dashboard') },
    ...(currentUser.role === 'SystemAdmin' ? [{ key: 'remove_member', label: t('members.tabs.remove_member') }] : [])
  ];

  return (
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
                            {TABS.map(tab => {
                              const isChecked = member.allowedTabs?.includes(tab.key);
                              return (
                                <label key={tab.key} className="custom-checkbox-container" style={{ padding: '4px 8px', fontSize: '0.75rem' }}>
                                  <input type="checkbox" checked={isChecked} onChange={() => {
                                    const nextTabs = isChecked
                                      ? member.allowedTabs.filter(k => k !== tab.key)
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
  );
}
