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
      <div className="drawer-content u-max-width-520px" onClick={(e) => e.stopPropagation()}>
        <div className="drawer-header">
          <h3>{t('members.title')}</h3>
          <button className="drawer-close" onClick={onClose}>✕</button>
        </div>

        {loading ? (
          <div className="skeleton u-w-full u-height-250" />
        ) : (
          <div className="flex flex-col gap-md u-flex-1 u-overflow-y-auto">
            <h4>{t('members.countTitle', { count: members.length })}</h4>
            <div className="flex flex-col gap-sm">
              {members.map(member => {
                const isSelf = member.id === currentUser.id;
                return (
                  <div key={member.id} className="glass-card u-p-sm u-background-rgba-255-255-255-0-01 u-border-1px-solid-rgba-255-255-255-0-03">
                    <div className="flex justify-between items-center">
                      <div>
                        <h4 className="u-m-0 u-font-size-0-95rem">{member.name} {isSelf && t('members.you')}</h4>
                        <span className="u-text-secondary u-font-size-0-78rem">{member.email}</span>
                      </div>
                      <span className="u-text-xs u-font-bold u-text-accent u-text-transform-uppercase">
                        {member.role === 'SystemAdmin' ? t('roles.SysAdmin') : member.role === 'FamilyAdmin' ? t('roles.FamilyAdmin') : t('roles.Member')}
                      </span>
                    </div>

                    {isAdmin && !isSelf && (
                      <div className="u-margin-top-10px u-padding-top-8px u-border-top-1px-solid-rgba-255-255-255-0-05">
                        <div className="flex justify-between items-center u-margin-bottom-8px">
                          <span className="u-text-sm">{t('members.roleLabel')}</span>
                          <select value={member.role} onChange={(e) => onUpdateMemberRole(member.id!, e.target.value, member.allowedTabs)} className="u-text-sm u-padding-4px">
                            <option value="Member">{t('roles.Member')}</option>
                            <option value="FamilyAdmin">{t('roles.FamilyAdmin')}</option>
                          </select>
                        </div>
                        <div className="flex flex-col gap-xs">
                          <span className="u-text-sm">{t('members.permsLabel')}</span>
                          <div className="u-flex u-flex-wrap u-gap-6px u-margin-top-4px">
                            {TABS.map(tab => {
                              const isChecked = member.allowedTabs?.includes(tab.key);
                              return (
                                <label key={tab.key} className="custom-checkbox-container u-text-xs u-padding-4px-8px">
                                  <input type="checkbox" checked={isChecked} onChange={() => {
                                    const nextTabs = isChecked
                                      ? member.allowedTabs.filter(k => k !== tab.key)
                                      : [...(member.allowedTabs || []), tab.key];
                                    onUpdateMemberRole(member.id!, member.role, nextTabs);
                                  }} />
                                  <span className="custom-checkbox-indicator u-width-14px u-height-14px u-font-size-0-55rem" />
                                  <span>{tab.label}</span>
                                </label>
                              );
                            })}
                          </div>
                        </div>
                        {(currentUser.role === 'SystemAdmin' || (currentUser.role === 'FamilyAdmin' && currentUser.allowedTabs?.includes('remove_member'))) && (
                          <Button variant="danger" size="sm" className="u-w-full u-margin-top-10px" onClick={() => onRemoveFromFamily(member.id!)}>
                            {t('members.removeBtn')}
                          </Button>
                        )}
                      </div>
                    )}
                  </div>
                );
              })}
            </div>

            <h4 className="u-mt-md">{t('members.historyTitle')}</h4>
            <div className="u-flex u-overflow-y-auto u-max-height-250px u-flex-direction-column u-gap-8px">
              {familyLogs.length > 0 ? (
                familyLogs.map(log => (
                  <div key={log.id} className="u-text-sm u-padding-8px u-border-radius-border-radius-sm u-background-bg-secondary u-border-1px-solid-rgba-255-255-255-0-03">
                    <div className="flex justify-between u-text-secondary u-margin-bottom-4px u-font-size-0-72rem">
                      <span><strong>{log.userName}</strong></span>
                      <span>{new Date(log.createdAt).toLocaleString('pt-BR')}</span>
                    </div>
                    <div className="u-text-primary">{log.action}</div>
                  </div>
                ))
              ) : (
                <p className="u-text-secondary u-text-center u-font-size-0-82rem u-margin-10px-0">{t('members.noActivity')}</p>
              )}
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
