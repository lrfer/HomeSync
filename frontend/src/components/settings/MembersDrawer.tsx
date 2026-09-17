import { useAuth } from '../../context/AuthContext';
import { User, FamilyAuditLog } from '../../types';
import { Button, Dialog, FormField } from '../ui';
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
  const { t } = useTranslation(['settings', 'common']);

  if (!currentUser?.familyId) return null;

  const isAdmin = currentUser.role === 'FamilyAdmin' || currentUser.role === 'SystemAdmin';
  const canRemove = currentUser.role === 'SystemAdmin' || (currentUser.role === 'FamilyAdmin' && currentUser.allowedTabs?.includes('remove_member'));

  const TABS = [
    { key: 'recipes', label: t('members.tabs.recipes') },
    { key: 'shopping', label: t('members.tabs.shopping') },
    { key: 'pantry', label: t('members.tabs.pantry') },
    { key: 'diet', label: t('members.tabs.diet') },
    { key: 'dashboard', label: t('members.tabs.dashboard') },
    ...(currentUser.role === 'SystemAdmin' ? [{ key: 'remove_member', label: t('members.tabs.remove_member') }] : [])
  ];

  const roleLabel = (role: User['role']) =>
    role === 'SystemAdmin' ? t('roles.SysAdmin') : role === 'FamilyAdmin' ? t('roles.FamilyAdmin') : t('roles.Member');

  return (
    <Dialog open={isOpen} onClose={onClose} title={t('members.title')} variant="drawer" size="lg" closeLabel={t('common:action.close')}>
      {loading ? (
        <div className="skeleton w-full" style={{ height: 250 }} />
      ) : (
        <div className="stack stack--md">
          <h4 className="m-0">{t('members.countTitle', { count: members.length })}</h4>
          <div className="stack">
            {members.map(member => {
              const isSelf = member.id === currentUser.id;
              return (
                <div key={member.id} className="member-card">
                  <div className="row row--between">
                    <div className="grow">
                      <h4 className="m-0 text-base text-truncate">{member.name} {isSelf && t('members.you')}</h4>
                      <span className="text-secondary text-sm text-truncate" style={{ display: 'block' }}>{member.email}</span>
                    </div>
                    <span className="tag shrink-0">{roleLabel(member.role)}</span>
                  </div>

                  {isAdmin && !isSelf && (
                    <div className="stack mt-sm" style={{ paddingTop: 8, borderTop: 'var(--border-subtle)' }}>
                      <FormField label={t('members.roleLabel')}>
                        <select value={member.role} onChange={(e) => onUpdateMemberRole(member.id!, e.target.value, member.allowedTabs)} className="control-sm">
                          <option value="Member">{t('roles.Member')}</option>
                          <option value="FamilyAdmin">{t('roles.FamilyAdmin')}</option>
                        </select>
                      </FormField>
                      <FormField label={t('members.permsLabel')}>
                        <div className="row row--wrap" style={{ gap: 6 }}>
                          {TABS.map(tab => {
                            const isChecked = member.allowedTabs?.includes(tab.key);
                            return (
                              <label key={tab.key} className="custom-checkbox-container text-xs" style={{ padding: '4px 8px' }}>
                                <input type="checkbox" checked={isChecked} onChange={() => {
                                  const nextTabs = isChecked
                                    ? member.allowedTabs.filter(k => k !== tab.key)
                                    : [...(member.allowedTabs || []), tab.key];
                                  onUpdateMemberRole(member.id!, member.role, nextTabs);
                                }} />
                                <span className="custom-checkbox-indicator" style={{ width: 14, height: 14, fontSize: 9 }} />
                                <span>{tab.label}</span>
                              </label>
                            );
                          })}
                        </div>
                      </FormField>
                      {canRemove && (
                        <Button variant="danger" size="sm" className="w-full" onClick={() => onRemoveFromFamily(member.id!)}>
                          {t('members.removeBtn')}
                        </Button>
                      )}
                    </div>
                  )}
                </div>
              );
            })}
          </div>

          <h4 className="m-0 mt-sm">{t('members.historyTitle')}</h4>
          <div className="stack scroll-y max-h-300">
            {familyLogs.length > 0 ? (
              familyLogs.map(log => (
                <div key={log.id} className="log-entry">
                  <div className="log-entry-head">
                    <strong className="text-truncate">{log.userName}</strong>
                    <span className="shrink-0">{new Date(log.createdAt).toLocaleString('pt-BR')}</span>
                  </div>
                  <div className="text-wrap">{log.action}</div>
                </div>
              ))
            ) : (
              <p className="text-secondary text-center text-sm">{t('members.noActivity')}</p>
            )}
          </div>
        </div>
      )}
    </Dialog>
  );
}
