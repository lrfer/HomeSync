import { useState, useEffect } from 'react';
import { authApi, shoppingApi } from '../services/api';
import { User, Family } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { useAuth } from '../context/AuthContext';
import { ConfirmDialog } from '../components/ConfirmDialog';
import { isCapacitor } from '../utils/platform';
import { FamilySettingsSection } from '../components/settings/FamilySettingsSection';
import { AccountSettingsSection } from '../components/settings/AccountSettingsSection';
import { PrivacySection } from '../components/settings/PrivacySection';
import { PreferencesSection } from '../components/settings/PreferencesSection';
import { Button } from '../components/ui';
import { useTranslation } from 'react-i18next';

export default function SettingsPage() {
  const { showSnackbar } = useSnackbar();
  const { currentUser, setCurrentUser, logout: handleLogout } = useAuth();

  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);
  const [family, setFamily] = useState<Family | null>(null);
  const [members, setMembers] = useState<User[]>([]);
  const [familyLogs, setFamilyLogs] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [allUsers, setAllUsers] = useState<User[]>([]);
  const [activeDrawer, setActiveDrawer] = useState<'family' | 'members' | 'password' | 'privacy' | 'preferences' | null>(null);
  const { t } = useTranslation(['settings']);

  const isOnlyFamilyAdmin = currentUser.role === 'FamilyAdmin' &&
    members.filter(m => m.role === 'FamilyAdmin').length <= 1;

  async function loadSettingsData(silent = false) {
    if (!silent) setLoading(true);
    try {
      if (currentUser?.id) {
        try {
          const freshUser = await authApi.getUser(currentUser.id);
          if (freshUser) {
            const roleChanged = currentUser.role !== freshUser.role;
            const familyChanged = currentUser.familyId !== freshUser.familyId;
            const currentAllowed = currentUser.allowedTabs || [];
            const freshAllowed = freshUser.allowedTabs || [];
            const permsChanged = currentAllowed.length !== freshAllowed.length || !currentAllowed.every((val: string) => freshAllowed.includes(val));
            if (roleChanged || familyChanged || permsChanged) {
              setCurrentUser(freshUser);
              localStorage.setItem('currentUser', JSON.stringify(freshUser));
            }
          }
        } catch (err) {
          console.error('Erro ao sincronizar perfil do usuário logado:', err);
        }
      }

      if (currentUser?.familyId) {
        const membersList = await authApi.getFamilyMembers(currentUser.familyId);
        setMembers(membersList || []);

        try {
          const realFamily = await authApi.getFamily(currentUser.familyId);
          setFamily(realFamily);
        } catch (err) {
          console.error('Erro ao carregar código real da família:', err);
          setFamily({ id: currentUser.familyId, name: 'Minha Família', familyCode: currentUser.familyId.substring(0, 6).toUpperCase(), creatorUserId: '' });
        }

        try {
          const logsList = await shoppingApi.getFamilyLogs(currentUser.familyId);
          setFamilyLogs(logsList || []);
        } catch (err) {
          console.error('Erro ao carregar logs da família:', err);
        }
      }

      if (currentUser?.role === 'SystemAdmin') {
        const users = await authApi.getAllUsers();
        setAllUsers(users || []);
      }
    } catch (err) {
      console.error('Erro ao carregar dados de configurações:', err);
    } finally {
      if (!silent) setLoading(false);
    }
  }

  useEffect(() => {
    loadSettingsData();
    // Recarrega intencionalmente apenas quando a família/cargo muda; incluir
    // loadSettingsData (que pode chamar setCurrentUser) provocaria refetch em loop.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [currentUser?.familyId, currentUser?.role]);

  async function handleUpdateMemberRole(memberId: string, role: string, allowedTabs: string[]) {
    try {
      await authApi.updateMemberRole(memberId, role, allowedTabs);
      loadSettingsData(true);
      showSnackbar(t('members.updateSuccess'), 'success');
    } catch (err: any) {
      showSnackbar(t('members.updateErr') + err.message, 'error');
    }
  }

  function handleRemoveFromFamily(memberId: string) {
    setConfirmState({
      title: t('members.removeTitle'),
      message: t('members.removeMsg'),
      onConfirm: async () => {
        setConfirmState(null);
        try {
          await authApi.removeFromFamily(memberId);
          loadSettingsData(true);
          showSnackbar(t('members.removeSuccess'), 'success');
        } catch (err: any) {
          showSnackbar(t('members.removeErr') + err.message, 'error');
        }
      },
    });
  }

  if (!currentUser) return null;

  return (
    <div>
      {confirmState && (
        <ConfirmDialog
          title={confirmState.title}
          message={confirmState.message}
          danger
          onConfirm={confirmState.onConfirm}
          onCancel={() => setConfirmState(null)}
        />
      )}

      <h1 className="section-title">
        <span className="text-gradient">{t('title')}</span>
      </h1>

      <div className="grid grid-2 u-gap-lg u-items-start">
        {/* Left: User card + settings list */}
        <div className="flex flex-col gap-md">
          <div className="glass-card u-p-md">
            <div className="u-flex u-items-center u-gap-md">
              <div className="u-text-3xl">👤</div>
              <div>
                <h3 className="u-m-0">{currentUser.name}</h3>
                <span className="u-text-sm u-text-secondary">{currentUser.email}</span>
                <div className="u-text-accent u-font-bold" style={{ fontSize: '0.78rem', marginTop: '4px', textTransform: 'uppercase' }}>
                  {currentUser.role === 'SystemAdmin' ? t('roles.SysAdmin') : currentUser.role === 'FamilyAdmin' ? t('roles.FamilyAdmin') : t('roles.Member')}
                </div>
              </div>
            </div>
            <Button variant="danger" className="u-mt-md u-w-full" onClick={handleLogout}>
              {t('logout')}
            </Button>
          </div>

          <div className="settings-list">
            {[
              { key: 'family' as const, icon: '🏠', label: t('menu.family.title'), desc: currentUser.familyId ? t('menu.family.descWithId') : t('menu.family.descWithoutId') },
              ...(currentUser.familyId ? [{ key: 'members' as const, icon: '👥', label: t('menu.members.title'), desc: t('menu.members.desc') }] : []),
              { key: 'password' as const, icon: '🔒', label: t('menu.password.title'), desc: t('menu.password.desc') },
              { key: 'privacy' as const, icon: '🛡️', label: t('menu.privacy.title'), desc: t('menu.privacy.desc') },
              { key: 'preferences' as const, icon: '⚙️', label: t('menu.preferences.title'), desc: t('menu.preferences.desc') },
            ].map((item) => (
              <div key={item.key} className="settings-item" onClick={() => setActiveDrawer(item.key)}>
                <div className="settings-item-content">
                  <span className="settings-item-icon">{item.icon}</span>
                  <div className="settings-item-info">
                    <h4>{item.label}</h4>
                    <p>{item.desc}</p>
                  </div>
                </div>
                <span className="settings-item-arrow">{'\u2794'}</span>
              </div>
            ))}
          </div>
        </div>

        {/* Right: SystemAdmin panel */}
        <div className="flex flex-col gap-md">
          {currentUser.role === 'SystemAdmin' && !isCapacitor() && (
            <div className="glass-card u-p-md" style={{ border: '1px solid var(--accent-success)' }}>
              <h3 className="u-text-success">{t('admin.title')}</h3>
              <p className="u-text-sm u-text-secondary">{t('admin.desc')}</p>
              <div className="u-mt-md" style={{ maxHeight: '400px', overflowY: 'auto' }}>
                {allUsers.map(user => (
                  <div key={user.id} className="u-text-sm" style={{ padding: '6px 0', borderBottom: '1px solid rgba(255, 255, 255, 0.05)' }}>
                    <strong>{user.name}</strong> {`(${user.email}) - ${user.role}`}
                    <div className="u-text-xs u-text-secondary">{t('family.family')}: {user.familyId || t('admin.noFamily')}</div>
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      </div>

      <FamilySettingsSection
        activeFamilyDrawer={activeDrawer === 'family'}
        activeMembersDrawer={activeDrawer === 'members'}
        onClose={() => setActiveDrawer(null)}
        family={family}
        members={members}
        familyLogs={familyLogs}
        loading={loading}
        isOnlyFamilyAdmin={isOnlyFamilyAdmin}
        onFamilyChanged={() => loadSettingsData()}
        onUpdateMemberRole={handleUpdateMemberRole}
        onRemoveFromFamily={handleRemoveFromFamily}
      />

      <AccountSettingsSection isOpen={activeDrawer === 'password'} onClose={() => setActiveDrawer(null)} />

      <PrivacySection isOpen={activeDrawer === 'privacy'} onClose={() => setActiveDrawer(null)} />

      <PreferencesSection isOpen={activeDrawer === 'preferences'} onClose={() => setActiveDrawer(null)} />
    </div>
  );
}
