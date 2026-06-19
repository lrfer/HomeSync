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
import { Button } from '../components/ui';

export default function SettingsPage() {
  const { showSnackbar } = useSnackbar();
  const { currentUser, setCurrentUser, logout: handleLogout } = useAuth();
  if (!currentUser) return null;

  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);
  const [family, setFamily] = useState<Family | null>(null);
  const [members, setMembers] = useState<User[]>([]);
  const [familyLogs, setFamilyLogs] = useState<any[]>([]);
  const [loading, setLoading] = useState(true);
  const [allUsers, setAllUsers] = useState<User[]>([]);
  const [activeDrawer, setActiveDrawer] = useState<'family' | 'members' | 'password' | 'privacy' | null>(null);

  const isOnlyFamilyAdmin = currentUser.role === 'FamilyAdmin' &&
    members.filter(m => m.role === 'FamilyAdmin').length <= 1;

  useEffect(() => {
    loadSettingsData();
  }, [currentUser?.familyId, currentUser?.role]);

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
    }
    if (!silent) setLoading(false);
  }

  async function handleUpdateMemberRole(memberId: string, role: string, allowedTabs: string[]) {
    try {
      await authApi.updateMemberRole(memberId, role, allowedTabs);
      loadSettingsData(true);
      showSnackbar('Permissões atualizadas com sucesso!', 'success');
    } catch (err: any) {
      showSnackbar('Erro ao atualizar permissões: ' + err.message, 'error');
    }
  }

  function handleRemoveFromFamily(memberId: string) {
    setConfirmState({
      title: 'Remover membro',
      message: 'Tem certeza de que deseja remover este membro da família?',
      onConfirm: async () => {
        setConfirmState(null);
        try {
          await authApi.removeFromFamily(memberId);
          loadSettingsData(true);
          showSnackbar('Membro removido da família com sucesso!', 'success');
        } catch (err: any) {
          showSnackbar('Erro ao remover membro: ' + err.message, 'error');
        }
      },
    });
  }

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
        <span className="text-gradient">Configurações & Perfil</span>
      </h1>

      <div className="grid grid-2" style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
        {/* Left: User card + settings list */}
        <div className="flex flex-col gap-md">
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 'var(--space-md)' }}>
              <div style={{ fontSize: '3rem' }}>👤</div>
              <div>
                <h3 style={{ margin: 0 }}>{currentUser.name}</h3>
                <span style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>{currentUser.email}</span>
                <div style={{ fontSize: '0.78rem', marginTop: '4px', textTransform: 'uppercase', color: 'var(--accent-primary)', fontWeight: 'bold' }}>
                  {currentUser.role === 'SystemAdmin' ? 'SysAdmin' : currentUser.role === 'FamilyAdmin' ? 'Admin Família' : 'Membro'}
                </div>
              </div>
            </div>
            <Button variant="danger" style={{ marginTop: 'var(--space-md)', width: '100%' }} onClick={handleLogout}>
              🚪 Sair da Conta
            </Button>
          </div>

          <div className="settings-list">
            {[
              { key: 'family' as const, icon: '🏠', label: 'Grupo Familiar', desc: currentUser.familyId ? 'Código da família e QR Code' : 'Criar ou entrar em uma família' },
              ...(currentUser.familyId ? [{ key: 'members' as const, icon: '👥', label: 'Membros & Atividades', desc: 'Membros do grupo e histórico de ações' }] : []),
              { key: 'password' as const, icon: '🔒', label: 'Alterar Senha', desc: 'Atualize a senha de acesso da sua conta' },
              { key: 'privacy' as const, icon: '🛡️', label: 'Privacidade & LGPD', desc: 'Exportar dados e gerenciamento de conta' },
            ].map((item) => (
              <div key={item.key} className="settings-item" onClick={() => setActiveDrawer(item.key)}>
                <div className="settings-item-content">
                  <span className="settings-item-icon">{item.icon}</span>
                  <div className="settings-item-info">
                    <h4>{item.label}</h4>
                    <p>{item.desc}</p>
                  </div>
                </div>
                <span className="settings-item-arrow">➔</span>
              </div>
            ))}
          </div>
        </div>

        {/* Right: SystemAdmin panel */}
        <div className="flex flex-col gap-md">
          {currentUser.role === 'SystemAdmin' && !isCapacitor() && (
            <div className="glass-card" style={{ padding: 'var(--space-md)', border: '1px solid var(--accent-success)' }}>
              <h3 style={{ color: 'var(--accent-success)' }}>⚙️ Painel Global (SystemAdmin)</h3>
              <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>Visão de administração geral (Não empacotado no APK móvel)</p>
              <div style={{ maxHeight: '400px', overflowY: 'auto', marginTop: 'var(--space-md)' }}>
                {allUsers.map(user => (
                  <div key={user.id} style={{ fontSize: '0.85rem', padding: '6px 0', borderBottom: '1px solid rgba(255,255,255,0.05)' }}>
                    <strong>{user.name}</strong> ({user.email}) - {user.role}
                    <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)' }}>Família: {user.familyId || 'Sem Família'}</div>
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
    </div>
  );
}
