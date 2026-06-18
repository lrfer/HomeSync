import { useState, useEffect } from 'react';
import { QRCodeSVG } from 'qrcode.react';
import { authApi, shoppingApi } from '../services/api';
import { User, Family } from '../types';
import { useSnackbar } from '../context/SnackbarContext';
import { useAuth } from '../context/AuthContext';
import { ConfirmDialog } from '../components/ConfirmDialog';

export default function SettingsPage() {
  const { showSnackbar } = useSnackbar();
  const { currentUser, activeProfile, setCurrentUser, setActiveProfile, logout: handleLogout } = useAuth();
  if (!currentUser) return null; // guarda: nunca renderizado sem sessão ativa
  const [confirmState, setConfirmState] = useState<{ title: string; message: string; onConfirm: () => void } | null>(null);
  const [family, setFamily] = useState<Family | null>(null);
  const [members, setMembers] = useState<User[]>([]);
  const [familyName, setFamilyName] = useState('');
  const [familyCode, setFamilyCode] = useState('');
  const [loading, setLoading] = useState(true);
  const [familyLogs, setFamilyLogs] = useState<any[]>([]);

  // LGPD and Family Management state
  const [showLeaveFamilyModal, setShowLeaveFamilyModal] = useState(false);
  const [showDeleteAccountModal, setShowDeleteAccountModal] = useState(false);
  const [exportBeforeDelete, setExportBeforeDelete] = useState(true);
  const [deletePasswordConfirm, setDeletePasswordConfirm] = useState('');
  const [deletingLoading, setDeletingLoading] = useState(false);
  const [leavingLoading, setLeavingLoading] = useState(false);
  const [createFamilyLoading, setCreateFamilyLoading] = useState(false);
  const [joinFamilyLoading, setJoinFamilyLoading] = useState(false);

  // Derived: is this user the only FamilyAdmin in the family?
  const isOnlyFamilyAdmin = currentUser.role === 'FamilyAdmin' &&
    members.filter(m => m.role === 'FamilyAdmin').length <= 1;

  // Drawer state
  const [activeDrawer, setActiveDrawer] = useState<'family' | 'members' | 'password' | 'privacy' | null>(null);

  async function handleExportData() {
    try {
      showSnackbar('Iniciando exportação de dados...', 'info');
      await authApi.exportData();
      showSnackbar('Dados exportados com sucesso!', 'success');
    } catch (err: any) {
      showSnackbar('Erro ao exportar dados: ' + err.message, 'error');
    }
  }

  async function handleLeaveFamily() {
    setLeavingLoading(true);
    try {
      const updatedUser = await authApi.leaveFamily();
      setCurrentUser(updatedUser);
      setActiveProfile(updatedUser.id || null);
      showSnackbar('Você saiu da família com sucesso!', 'success');
      setShowLeaveFamilyModal(false);
      setActiveDrawer(null);
    } catch (err: any) {
      showSnackbar('Erro ao sair da família: ' + err.message, 'error');
    } finally {
      setLeavingLoading(false);
    }
  }

  async function handleDeleteAccount() {
    if (!deletePasswordConfirm.trim()) {
      showSnackbar('Confirme sua senha atual para prosseguir com a exclusão.', 'error');
      return;
    }
    if (exportBeforeDelete) {
      try {
        await authApi.exportData();
      } catch (err) {
        console.error("Falha ao exportar antes de deletar:", err);
      }
    }
    setDeletingLoading(true);
    try {
      await authApi.deleteAccount(deletePasswordConfirm);
      showSnackbar('Sua conta e todos os dados foram excluídos permanentemente (LGPD).', 'info');
      setShowDeleteAccountModal(false);
      setDeletePasswordConfirm('');
      handleLogout();
    } catch (err: any) {
      showSnackbar('Erro ao excluir conta: ' + err.message, 'error');
    } finally {
      setDeletingLoading(false);
    }
  }

  // States for password change
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [passwordLoading, setPasswordLoading] = useState(false);

  async function handleChangePassword(e: React.FormEvent) {
    e.preventDefault();
    if (newPassword !== confirmPassword) {
      showSnackbar('A nova senha e a confirmação não conferem.', 'error');
      return;
    }
    if (newPassword.length < 6) {
      showSnackbar('A nova senha deve ter pelo menos 6 caracteres.', 'error');
      return;
    }
    setPasswordLoading(true);
    try {
      const response = await authApi.changePassword(currentPassword, newPassword);
      if (response.success) {
        showSnackbar('Senha alterada com sucesso!', 'success');
        setCurrentPassword('');
        setNewPassword('');
        setConfirmPassword('');
        setActiveDrawer(null);
      } else {
        showSnackbar(response.message || 'Erro ao alterar a senha.', 'error');
      }
    } catch (err: any) {
      showSnackbar('Erro ao alterar senha: ' + err.message, 'error');
    } finally {
      setPasswordLoading(false);
    }
  }

  // States for SystemAdmin global monitoring
  const [allUsers, setAllUsers] = useState<User[]>([]);

  useEffect(() => {
    loadSettingsData();
  }, [currentUser?.familyId, currentUser?.role]);

  async function loadSettingsData(silent = false) {
    if (!silent) setLoading(true);
    try {
      // Fetch latest profile of current user to ensure role/permissions are updated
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
          console.error("Erro ao sincronizar perfil do usuário logado:", err);
        }
      }

      if (currentUser?.familyId) {
        // Load members list
        const membersList = await authApi.getFamilyMembers(currentUser.familyId);
        setMembers(membersList || []);
        
        // Load the actual family details from the backend
        try {
          const realFamily = await authApi.getFamily(currentUser.familyId);
          setFamily(realFamily);
        } catch (err) {
          console.error("Erro ao carregar código real da família:", err);
          // Fallback seguro caso falhe
          setFamily({
            id: currentUser.familyId,
            name: "Minha Família",
            familyCode: currentUser.familyId.substring(0, 6).toUpperCase(),
            creatorUserId: ''
          });
        }

        // Load family activity logs
        try {
          const logsList = await shoppingApi.getFamilyLogs(currentUser.familyId);
          setFamilyLogs(logsList || []);
        } catch (err) {
          console.error("Erro ao carregar logs da família:", err);
        }
      }

      if (currentUser?.role === 'SystemAdmin') {
        const users = await authApi.getAllUsers();
        setAllUsers(users || []);
      }
    } catch (err) {
      console.error("Erro ao carregar dados de configurações:", err);
    }
    if (!silent) setLoading(false);
  }

  async function handleCreateFamily(e: React.FormEvent) {
    e.preventDefault();
    if (!familyName.trim() || createFamilyLoading) return;

    setCreateFamilyLoading(true);
    try {
      const newFamily = await authApi.createFamily(familyName.trim());
      // Fetch updated user details
      const updatedUser: User = { ...currentUser, familyId: newFamily.id, role: 'FamilyAdmin' };
      setCurrentUser(updatedUser);
      localStorage.setItem('currentUser', JSON.stringify(updatedUser));
      setActiveProfile(newFamily.id || null);
      showSnackbar(`Família criada com sucesso! Use o código ${newFamily.familyCode} para convidar membros.`, 'success');
      setActiveDrawer(null);
    } catch (err: any) {
      showSnackbar('Erro ao criar família: ' + err.message, 'error');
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
      showSnackbar('Você entrou na família com sucesso!', 'success');
      setActiveDrawer(null);
    } catch (err: any) {
      showSnackbar('Erro ao entrar na família: ' + err.message, 'error');
    } finally {
      setJoinFamilyLoading(false);
    }
  }

  async function handleUpdateMemberRole(memberId: string, role: any, allowedTabs: string[]) {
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
      <style>{`
        .settings-list {
          display: flex;
          flex-direction: column;
          gap: 12px;
          margin-top: var(--space-md);
        }
        .settings-item {
          display: flex;
          align-items: center;
          justify-content: space-between;
          padding: var(--space-md);
          background: rgba(255, 255, 255, 0.02);
          border: 1px solid rgba(255, 255, 255, 0.05);
          border-radius: var(--border-radius-md);
          cursor: pointer;
          transition: all var(--transition-fast);
        }
        .settings-item:hover {
          background: rgba(255, 255, 255, 0.04);
          border-color: rgba(255, 255, 255, 0.1);
          transform: translateY(-2px);
        }
        .settings-item-content {
          display: flex;
          align-items: center;
          gap: var(--space-md);
        }
        .settings-item-icon {
          font-size: 1.5rem;
        }
        .settings-item-info h4 {
          margin: 0 0 4px 0;
          font-size: 1rem;
          color: var(--text-primary);
        }
        .settings-item-info p {
          margin: 0;
          font-size: 0.8rem;
          color: var(--text-secondary);
        }
        .settings-item-arrow {
          color: var(--text-secondary);
          font-size: 1rem;
          transition: transform var(--transition-fast);
        }
        .settings-item:hover .settings-item-arrow {
          transform: translateX(4px);
        }
        /* Drawer Overlay */
        .drawer-overlay {
          position: fixed;
          top: 0;
          right: 0;
          bottom: 0;
          left: 0;
          background: rgba(0, 0, 0, 0.6);
          backdrop-filter: blur(4px);
          z-index: 999;
          display: flex;
          justify-content: flex-end;
          animation: drawerFadeIn 0.2s ease-out;
        }
        .drawer-content {
          width: 100%;
          max-width: 480px;
          background: var(--bg-primary);
          border-left: 1px solid rgba(255, 255, 255, 0.08);
          height: 100%;
          display: flex;
          flex-direction: column;
          box-shadow: -10px 0 25px rgba(0, 0, 0, 0.5);
          animation: drawerSlideInRight 0.25s cubic-bezier(0.16, 1, 0.3, 1);
          padding: var(--space-lg);
          overflow-y: auto;
          position: relative;
        }
        .drawer-header {
          display: flex;
          align-items: center;
          justify-content: space-between;
          border-bottom: 1px solid rgba(255, 255, 255, 0.05);
          padding-bottom: 12px;
          margin-bottom: var(--space-md);
        }
        .drawer-header h3 {
          margin: 0;
        }
        .drawer-close {
          background: none;
          border: none;
          color: var(--text-secondary);
          font-size: 1.5rem;
          cursor: pointer;
        }
        @keyframes drawerFadeIn {
          from { opacity: 0; }
          to { opacity: 1; }
        }
        @keyframes drawerSlideInRight {
          from { transform: translateX(100%); }
          to { transform: translateX(0); }
        }
      `}</style>

      <h1 className="section-title">
        <span className="text-gradient">Configurações & Perfil</span>
      </h1>

      <div className="grid grid-2" style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
        {/* Lado Esquerdo: Perfil e Lista de Opções */}
        <div className="flex flex-col gap-md">
          {/* Card do Usuário */}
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
            <button className="btn btn-danger" style={{ marginTop: 'var(--space-md)', width: '100%' }} onClick={handleLogout}>
              🚪 Sair da Conta
            </button>
          </div>

          {/* Lista de Opções */}
          <div className="settings-list">
            {/* Opção Grupo Familiar */}
            <div className="settings-item" onClick={() => setActiveDrawer('family')}>
              <div className="settings-item-content">
                <span className="settings-item-icon">🏠</span>
                <div className="settings-item-info">
                  <h4>Grupo Familiar</h4>
                  <p>{currentUser.familyId ? 'Código da família e QR Code' : 'Criar ou entrar em uma família'}</p>
                </div>
              </div>
              <span className="settings-item-arrow">➔</span>
            </div>

            {/* Opção Membros da Família */}
            {currentUser.familyId && (
              <div className="settings-item" onClick={() => setActiveDrawer('members')}>
                <div className="settings-item-content">
                  <span className="settings-item-icon">👥</span>
                  <div className="settings-item-info">
                    <h4>Membros & Atividades</h4>
                    <p>Membros do grupo e histórico de ações</p>
                  </div>
                </div>
                <span className="settings-item-arrow">➔</span>
              </div>
            )}

            {/* Opção Alterar Senha */}
            <div className="settings-item" onClick={() => setActiveDrawer('password')}>
              <div className="settings-item-content">
                <span className="settings-item-icon">🔒</span>
                <div className="settings-item-info">
                  <h4>Alterar Senha</h4>
                  <p>Atualize a senha de acesso da sua conta</p>
                </div>
              </div>
              <span className="settings-item-arrow">➔</span>
            </div>

            {/* Opção Privacidade */}
            <div className="settings-item" onClick={() => setActiveDrawer('privacy')}>
              <div className="settings-item-content">
                <span className="settings-item-icon">🛡️</span>
                <div className="settings-item-info">
                  <h4>Privacidade & LGPD</h4>
                  <p>Exportar dados e gerenciamento de conta</p>
                </div>
              </div>
              <span className="settings-item-arrow">➔</span>
            </div>
          </div>
        </div>

        {/* Lado Direito: Global Admin Painel (Se houver) */}
        <div className="flex flex-col gap-md">
          {/* Exclusivo para SystemAdmin */}
          {currentUser.role === 'SystemAdmin' && !(window as any).Capacitor && (
            <div className="glass-card" style={{ padding: 'var(--space-md)', border: '1px solid var(--accent-success)' }}>
              <h3 style={{ color: 'var(--accent-success)' }}>⚙️ Painel Global (SystemAdmin)</h3>
              <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>Visão de administração geral (Não empacotado no APK móvel)</p>
              
              <div style={{ maxHeight: '400px', overflowY: 'auto', marginTop: 'var(--space-md)' }}>
                {allUsers.map(user => (
                  <div key={user.id} style={{ fontSize: '0.85rem', padding: '6px 0', borderBottom: '1px solid rgba(255,255,255,0.05)' }}>
                    <strong>{user.name}</strong> ({user.email}) - {user.role}
                    <div style={{ fontSize: '0.75rem', color: 'var(--text-secondary)' }}>Família: {user.familyId || "Sem Família"}</div>
                  </div>
                ))}
              </div>
            </div>
          )}
        </div>
      </div>

      {/* DRAWER: GRUPO FAMILIAR */}
      {activeDrawer === 'family' && (
        <div className="drawer-overlay" onClick={() => setActiveDrawer(null)}>
          <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
            <div className="drawer-header">
              <h3>🏠 Grupo Familiar</h3>
              <button className="drawer-close" onClick={() => setActiveDrawer(null)}>✕</button>
            </div>
            
            {loading ? (
              <div className="skeleton" style={{ height: 100, width: '100%' }} />
            ) : currentUser.familyId ? (
              <div className="flex flex-col gap-md" style={{ marginTop: 'var(--space-sm)' }}>
                <p><strong>Código de Acesso da Família:</strong></p>
                <div style={{ display: 'flex', gap: '8px', alignItems: 'center' }}>
                  <code style={{ fontSize: '1.4rem', fontWeight: 'bold', background: 'var(--bg-secondary)', padding: '6px 12px', borderRadius: 'var(--border-radius-sm)', color: 'var(--accent-primary)', fontFamily: 'monospace', width: '100%', textAlign: 'center' }}>
                    {family?.familyCode || currentUser.familyId.substring(0, 6).toUpperCase()}
                  </code>
                </div>
                <button 
                  className="btn btn-secondary" 
                  style={{ width: '100%', padding: '10px' }}
                  onClick={() => {
                    navigator.clipboard.writeText(family?.familyCode || currentUser.familyId!.substring(0, 6).toUpperCase());
                    showSnackbar('Código copiado para a área de transferência!', 'success');
                  }}
                >
                  📋 Copiar Código
                </button>
                
                <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', marginTop: 'var(--space-md)', padding: 'var(--space-md)', background: 'rgba(255, 255, 255, 0.02)', borderRadius: 'var(--border-radius-md)', border: '1px solid rgba(255, 255, 255, 0.05)' }}>
                  <span style={{ fontSize: '0.85rem', marginBottom: 'var(--space-sm)', color: 'var(--text-secondary)' }}>Escanear QR Code:</span>
                  <div style={{ background: '#FFFFFF', padding: '12px', borderRadius: '8px', display: 'inline-block' }}>
                    <QRCodeSVG 
                      value={family?.familyCode || currentUser.familyId.substring(0, 6).toUpperCase()} 
                      size={150}
                      bgColor={"#FFFFFF"}
                      fgColor={"#000000"}
                      level={"H"}
                    />
                  </div>
                </div>

                <p style={{ fontSize: '0.82rem', color: 'var(--text-secondary)', lineHeight: '1.4' }}>Compartilhe este código ou o QR Code com membros da sua família para que eles se juntem e compartilhem a dispensa, receitas e listas de compras!</p>
                
                <button 
                  className="btn btn-secondary" 
                  style={{ marginTop: 'var(--space-md)', width: '100%', border: '1px solid rgba(239,68,68,0.2)', color: 'var(--danger)', background: 'rgba(239,68,68,0.05)' }} 
                  onClick={() => setShowLeaveFamilyModal(true)}
                >
                  🚪 Sair da Família
                </button>
              </div>
            ) : (
              <div className="flex flex-col gap-md" style={{ marginTop: 'var(--space-sm)' }}>
                <p style={{ fontSize: '0.9rem', color: 'var(--text-secondary)' }}>Você não faz parte de nenhuma família ainda. Escolha uma opção abaixo:</p>
                
                {/* Criar Família */}
                <form onSubmit={handleCreateFamily} className="flex flex-col gap-xs" style={{ borderTop: '1px solid rgba(255,255,255,0.05)', paddingTop: '16px' }}>
                  <label className="form-label">Nome da Família</label>
                  <div style={{ display: 'flex', gap: '8px' }}>
                    <input 
                      type="text" 
                      placeholder="Ex: Família Silva" 
                      value={familyName} 
                      onChange={(e) => setFamilyName(e.target.value)} 
                      style={{ flex: 1, padding: '8px' }}
                      disabled={createFamilyLoading || joinFamilyLoading}
                      required
                    />
                    <button type="submit" className="btn btn-primary" disabled={createFamilyLoading || joinFamilyLoading}>
                      {createFamilyLoading ? 'Criando...' : 'Criar'}
                    </button>
                  </div>
                </form>

                {/* Entrar em Família */}
                <form onSubmit={handleJoinFamily} className="flex flex-col gap-xs" style={{ borderTop: '1px solid rgba(255,255,255,0.05)', paddingTop: '16px' }}>
                  <label className="form-label">Código da Família</label>
                  <div style={{ display: 'flex', gap: '8px' }}>
                    <input 
                      type="text" 
                      placeholder="Ex: AB12CD" 
                      value={familyCode} 
                      onChange={(e) => setFamilyCode(e.target.value)} 
                      style={{ flex: 1, padding: '8px' }}
                      disabled={createFamilyLoading || joinFamilyLoading}
                      required
                    />
                    <button type="submit" className="btn btn-primary" disabled={createFamilyLoading || joinFamilyLoading}>
                      {joinFamilyLoading ? 'Entrando...' : 'Entrar'}
                    </button>
                  </div>
                </form>
              </div>
            )}
          </div>
        </div>
      )}

      {/* DRAWER: MEMBROS & ATIVIDADES */}
      {activeDrawer === 'members' && currentUser.familyId && (
        <div className="drawer-overlay" onClick={() => setActiveDrawer(null)}>
          <div className="drawer-content" onClick={(e) => e.stopPropagation()} style={{ maxWidth: '520px' }}>
            <div className="drawer-header">
              <h3>👥 Membros & Atividades</h3>
              <button className="drawer-close" onClick={() => setActiveDrawer(null)}>✕</button>
            </div>
            
            {loading ? (
              <div className="skeleton" style={{ height: 250, width: '100%' }} />
            ) : (
              <div className="flex flex-col gap-md" style={{ overflowY: 'auto', flex: 1 }}>
                <h4>Membros da Família ({members.length})</h4>
                <div className="flex flex-col gap-sm">
                  {members.map(member => {
                    const isSelf = member.id === currentUser.id;
                    const isAdmin = currentUser.role === 'FamilyAdmin' || currentUser.role === 'SystemAdmin';
                    return (
                      <div key={member.id} className="glass-card" style={{ padding: 'var(--space-sm)', background: 'rgba(255,255,255,0.01)', border: '1px solid rgba(255,255,255,0.03)' }}>
                        <div className="flex justify-between items-center">
                          <div>
                            <h4 style={{ margin: 0, fontSize: '0.95rem' }}>{member.name} {isSelf && "(Você)"}</h4>
                            <span style={{ fontSize: '0.78rem', color: 'var(--text-secondary)' }}>{member.email}</span>
                          </div>
                          <span style={{ fontSize: '0.75rem', fontWeight: 'bold', color: 'var(--accent-primary)', textTransform: 'uppercase' }}>
                            {member.role === 'SystemAdmin' ? 'SysAdmin' : member.role === 'FamilyAdmin' ? 'Admin' : 'Membro'}
                          </span>
                        </div>

                        {isAdmin && !isSelf && (
                          <div style={{ marginTop: '10px', paddingTop: '8px', borderTop: '1px solid rgba(255,255,255,0.05)' }}>
                            <div className="flex justify-between items-center" style={{ marginBottom: '8px' }}>
                              <span style={{ fontSize: '0.8rem' }}>Função:</span>
                              <select 
                                value={member.role} 
                                onChange={(e) => handleUpdateMemberRole(member.id!, e.target.value, member.allowedTabs)}
                                style={{ padding: '4px', fontSize: '0.8rem' }}
                              >
                                <option value="Member">Membro</option>
                                <option value="FamilyAdmin">Admin Família</option>
                              </select>
                            </div>
                            <div className="flex flex-col gap-xs">
                              <span style={{ fontSize: '0.8rem' }}>Permissões:</span>
                              <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px', marginTop: '4px' }}>
                                {[
                                  { key: 'recipes', label: '🍳 Receitas' },
                                  { key: 'shopping', label: '🛒 Compras' },
                                  { key: 'pantry', label: '🥫 Despensa' },
                                  { key: 'diet', label: '🥗 Dieta' },
                                  { key: 'dashboard', label: '📊 Dashboard' },
                                  ...(currentUser.role === 'SystemAdmin' ? [{ key: 'remove_member', label: '❌ Remover Membros' }] : [])
                                ].map(tab => {
                                  const isChecked = member.allowedTabs?.includes(tab.key);
                                  return (
                                    <label key={tab.key} className="custom-checkbox-container" style={{ padding: '4px 8px', fontSize: '0.75rem' }}>
                                      <input 
                                        type="checkbox" 
                                        checked={isChecked} 
                                        onChange={() => {
                                          const nextTabs = isChecked 
                                            ? member.allowedTabs.filter(t => t !== tab.key) 
                                            : [...(member.allowedTabs || []), tab.key];
                                          handleUpdateMemberRole(member.id!, member.role, nextTabs);
                                        }}
                                      />
                                      <span className="custom-checkbox-indicator" style={{ width: '14px', height: '14px', fontSize: '0.55rem' }} />
                                      <span>{tab.label}</span>
                                    </label>
                                  );
                                })}
                              </div>
                            </div>
                            {(currentUser.role === 'SystemAdmin' || (currentUser.role === 'FamilyAdmin' && currentUser.allowedTabs?.includes('remove_member'))) && (
                              <button
                                className="btn btn-danger"
                                style={{ padding: '4px 8px', fontSize: '0.72rem', marginTop: '10px', width: '100%' }}
                                onClick={() => handleRemoveFromFamily(member.id!)}
                              >
                                ❌ Remover da Família
                              </button>
                            )}
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>

                <h4 style={{ marginTop: 'var(--space-md)' }}>📋 Histórico de Atividades</h4>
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
                    <p style={{ fontSize: '0.82rem', color: 'var(--text-secondary)', textAlign: 'center', margin: '10px 0' }}>Nenhuma atividade registrada.</p>
                  )}
                </div>
              </div>
            )}
          </div>
        </div>
      )}

      {/* DRAWER: ALTERAR SENHA */}
      {activeDrawer === 'password' && (
        <div className="drawer-overlay" onClick={() => setActiveDrawer(null)}>
          <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
            <div className="drawer-header">
              <h3>🔒 Alterar Senha</h3>
              <button className="drawer-close" onClick={() => setActiveDrawer(null)}>✕</button>
            </div>
            <form onSubmit={handleChangePassword} className="flex flex-col gap-sm" style={{ marginTop: 'var(--space-sm)' }}>
              <div>
                <label className="form-label" style={{ fontSize: '0.85rem' }}>Senha Atual</label>
                <input 
                  type="password" 
                  value={currentPassword} 
                  onChange={(e) => setCurrentPassword(e.target.value)} 
                  required 
                  style={{ width: '100%', padding: '10px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.85rem' }}>Nova Senha</label>
                <input 
                  type="password" 
                  value={newPassword} 
                  onChange={(e) => setNewPassword(e.target.value)} 
                  required 
                  style={{ width: '100%', padding: '10px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.85rem' }}>Confirmar Nova Senha</label>
                <input 
                  type="password" 
                  value={confirmPassword} 
                  onChange={(e) => setConfirmPassword(e.target.value)} 
                  required 
                  style={{ width: '100%', padding: '10px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }}
                />
              </div>
              <button type="submit" className="btn btn-primary" style={{ width: '100%', padding: '12px', fontWeight: 'bold', marginTop: 'var(--space-sm)' }} disabled={passwordLoading}>
                {passwordLoading ? 'Alterando...' : 'Atualizar Senha'}
              </button>
            </form>
          </div>
        </div>
      )}

      {/* DRAWER: PRIVACIDADE & LGPD */}
      {activeDrawer === 'privacy' && (
        <div className="drawer-overlay" onClick={() => setActiveDrawer(null)}>
          <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
            <div className="drawer-header">
              <h3>🛡️ Privacidade & LGPD</h3>
              <button className="drawer-close" onClick={() => setActiveDrawer(null)}>✕</button>
            </div>
            
            <div className="flex flex-col gap-md" style={{ marginTop: 'var(--space-sm)' }}>
              <p style={{ fontSize: '0.88rem', color: 'var(--text-secondary)', lineHeight: '1.5' }}>
                Gerencie seus direitos de privacidade, portabilidade e exclusão de dados sob a lei LGPD brasileira.
              </p>
              
              <div style={{ display: 'flex', flexDirection: 'column', gap: '12px', marginTop: 'var(--space-sm)' }}>
                <button 
                  className="btn btn-secondary" 
                  style={{ width: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', padding: '12px' }}
                  onClick={handleExportData}
                >
                  📋 Exportar Meus Dados (Portabilidade)
                </button>
                <button 
                  className="btn btn-danger" 
                  style={{ width: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', background: 'rgba(239,68,68,0.15)', border: '1px solid var(--danger)', color: '#fff', padding: '12px' }}
                  onClick={() => setShowDeleteAccountModal(true)}
                >
                  ⚠️ Excluir Minha Conta & Dados
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Modal para Sair da Família */}
      {showLeaveFamilyModal && (
        <div className="modal-overlay" style={{ display: 'flex', zIndex: 9999 }} onClick={() => setShowLeaveFamilyModal(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ padding: 'var(--space-lg)', borderRadius: 'var(--border-radius-lg)', background: 'var(--bg-secondary)', border: 'var(--glass-border)', maxWidth: 400, textAlign: 'center', boxShadow: 'var(--shadow-lg)', width: '90%' }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)', color: 'var(--text-primary)' }}>Sair da Família?</h3>

            {isOnlyFamilyAdmin && members.length > 1 && (
              <div style={{ background: 'rgba(245, 158, 11, 0.1)', border: '1px solid rgba(245, 158, 11, 0.4)', borderRadius: 'var(--border-radius-md)', padding: '10px 14px', marginBottom: 'var(--space-md)', textAlign: 'left' }}>
                <p style={{ color: '#f59e0b', fontSize: '0.82rem', margin: 0, lineHeight: 1.5 }}>
                  ⚠️ <strong>Você é o único administrador</strong> desta família. Ao sair, o membro mais antigo será promovido automaticamente a administrador.
                </p>
              </div>
            )}

            {isOnlyFamilyAdmin && members.length === 1 && (
              <div style={{ background: 'rgba(239, 68, 68, 0.1)', border: '1px solid rgba(239, 68, 68, 0.4)', borderRadius: 'var(--border-radius-md)', padding: '10px 14px', marginBottom: 'var(--space-md)', textAlign: 'left' }}>
                <p style={{ color: 'var(--danger)', fontSize: '0.82rem', margin: 0, lineHeight: 1.5 }}>
                  🗑️ <strong>Você é o único membro</strong> desta família. Ao sair, <strong>o grupo familiar será excluído permanentemente</strong>.
                </p>
              </div>
            )}

            <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-lg)', fontSize: '0.9rem', lineHeight: '1.5' }}>
              Você perderá acesso à dispensa compartilhada, receitas e listas de compras da família. Seus dados pessoais criados fora da família serão mantidos.
            </p>
            <div className="flex gap-md">
              <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setShowLeaveFamilyModal(false)} disabled={leavingLoading}>
                Cancelar
              </button>
              <button className="btn btn-primary" style={{ flex: 1, background: 'var(--danger)', borderColor: 'var(--danger)', color: '#fff' }} onClick={handleLeaveFamily} disabled={leavingLoading}>
                {leavingLoading ? 'Saindo...' : 'Confirmar Sair'}
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Modal para Excluir Conta (LGPD) */}
      {showDeleteAccountModal && (
        <div className="modal-overlay" style={{ display: 'flex', zIndex: 9999 }} onClick={() => { setShowDeleteAccountModal(false); setDeletePasswordConfirm(''); }}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ padding: 'var(--space-lg)', borderRadius: 'var(--border-radius-lg)', background: 'var(--bg-secondary)', border: 'var(--glass-border)', maxWidth: 450, textAlign: 'center', boxShadow: 'var(--shadow-lg)', width: '90%' }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)', color: 'var(--danger)' }}>⚠️ Excluir Conta Permanentemente?</h3>
            <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-md)', fontSize: '0.9rem', lineHeight: '1.5', textAlign: 'left' }}>
              Sob os termos da LGPD, esta ação é <strong>definitiva</strong> e apagará permanentemente:
            </p>
            <ul style={{ color: 'var(--text-secondary)', fontSize: '0.85rem', textAlign: 'left', marginBottom: 'var(--space-md)', paddingLeft: '20px', lineHeight: '1.4' }}>
              <li>Seu perfil de usuário (nome, e-mail, senha).</li>
              <li>Suas receitas e dietas individuais.</li>
              <li>Seus itens de dispensa e listas de compras pessoais.</li>
              {currentUser.role === 'FamilyAdmin' && <li>Se for o único administrador da família, o cargo será transferido automaticamente.</li>}
            </ul>

            {/* Confirmação de senha */}
            <div style={{ textAlign: 'left', marginBottom: 'var(--space-md)' }}>
              <label className="form-label" style={{ fontSize: '0.85rem' }}>Confirme sua senha para continuar</label>
              <input
                id="delete-account-password-confirm"
                type="password"
                placeholder="Sua senha atual"
                value={deletePasswordConfirm}
                onChange={(e) => setDeletePasswordConfirm(e.target.value)}
                style={{ width: '100%', padding: '10px', background: 'var(--bg-primary)', border: '1px solid rgba(239,68,68,0.4)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none', boxSizing: 'border-box' }}
                autoComplete="current-password"
              />
            </div>
            
            <div style={{ background: 'rgba(255,255,255,0.02)', padding: '12px', borderRadius: 'var(--border-radius-md)', border: '1px solid rgba(255,255,255,0.05)', marginBottom: 'var(--space-lg)', textAlign: 'left' }}>
              <label className="custom-checkbox-container" style={{ fontSize: '0.85rem', display: 'flex', alignItems: 'center', gap: '8px' }}>
                <input 
                  type="checkbox" 
                  checked={exportBeforeDelete} 
                  onChange={(e) => setExportBeforeDelete(e.target.checked)} 
                />
                <span className="custom-checkbox-indicator" style={{ width: '16px', height: '16px' }} />
                <span>Exportar e baixar meus dados antes de excluir</span>
              </label>
            </div>

            <div className="flex gap-md">
              <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => { setShowDeleteAccountModal(false); setDeletePasswordConfirm(''); }} disabled={deletingLoading}>
                Cancelar
              </button>
              <button
                className="btn btn-primary"
                style={{ flex: 1, background: 'var(--danger)', borderColor: 'var(--danger)', color: '#fff' }}
                onClick={handleDeleteAccount}
                disabled={deletingLoading || !deletePasswordConfirm.trim()}
              >
                {deletingLoading ? 'Excluindo...' : 'Excluir Definitivamente'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
