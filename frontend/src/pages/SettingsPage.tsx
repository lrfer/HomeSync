import { useState, useEffect } from 'react';
import { QRCodeSVG } from 'qrcode.react';
import { authApi, shoppingApi } from '../services/api';
import { User, Family } from '../types';
import { useSnackbar } from '../context/SnackbarContext';

interface SettingsPageProps {
  activeProfile: string | null;
  setActiveProfile: (profile: string | null) => void;
  currentUser: User;
  setCurrentUser: (user: User) => void;
  handleLogout: () => void;
}

export default function SettingsPage({ activeProfile, setActiveProfile, currentUser, setCurrentUser, handleLogout }: SettingsPageProps) {
  const { showSnackbar } = useSnackbar();
  const [family, setFamily] = useState<Family | null>(null);
  const [members, setMembers] = useState<User[]>([]);
  const [familyName, setFamilyName] = useState('');
  const [familyCode, setFamilyCode] = useState('');
  const [loading, setLoading] = useState(true);
  const [familyLogs, setFamilyLogs] = useState<any[]>([]);

  const [isLight, setIsLight] = useState(() => {
    return document.documentElement.classList.contains('light-theme');
  });

  // LGPD and Family Management state
  const [showLeaveFamilyModal, setShowLeaveFamilyModal] = useState(false);
  const [showDeleteAccountModal, setShowDeleteAccountModal] = useState(false);
  const [exportBeforeDelete, setExportBeforeDelete] = useState(true);
  const [deletingLoading, setDeletingLoading] = useState(false);
  const [leavingLoading, setLeavingLoading] = useState(false);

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
      localStorage.setItem('currentUser', JSON.stringify(updatedUser));
      setActiveProfile(updatedUser.id || null);
      showSnackbar('Você saiu da família com sucesso!', 'success');
      setShowLeaveFamilyModal(false);
    } catch (err: any) {
      showSnackbar('Erro ao sair da família: ' + err.message, 'error');
    } finally {
      setLeavingLoading(false);
    }
  }

  async function handleDeleteAccount() {
    if (exportBeforeDelete) {
      try {
        await authApi.exportData();
      } catch (err) {
        console.error("Falha ao exportar antes de deletar:", err);
      }
    }
    setDeletingLoading(true);
    try {
      await authApi.deleteAccount();
      showSnackbar('Sua conta e todos os dados foram excluídos permanentemente (LGPD).', 'info');
      setShowDeleteAccountModal(false);
      handleLogout();
    } catch (err: any) {
      showSnackbar('Erro ao excluir conta: ' + err.message, 'error');
    } finally {
      setDeletingLoading(false);
    }
  }

  function toggleTheme(light: boolean) {
    if (light) {
      document.documentElement.classList.add('light-theme');
      localStorage.setItem('theme', 'light');
    } else {
      document.documentElement.classList.remove('light-theme');
      localStorage.setItem('theme', 'dark');
    }
    setIsLight(light);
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
        const users = await authApi.getAllUsers(currentUser.id!);
        setAllUsers(users || []);
      }
    } catch (err) {
      console.error("Erro ao carregar dados de configurações:", err);
    }
    if (!silent) setLoading(false);
  }

  async function handleCreateFamily(e: React.FormEvent) {
    e.preventDefault();
    if (!familyName.trim()) return;

    try {
      const newFamily = await authApi.createFamily(familyName.trim(), currentUser.id!);
      // Fetch updated user details
      const updatedUser: User = { ...currentUser, familyId: newFamily.id, role: 'FamilyAdmin' };
      setCurrentUser(updatedUser);
      localStorage.setItem('currentUser', JSON.stringify(updatedUser));
      setActiveProfile(newFamily.id || null);
      showSnackbar(`Família criada com sucesso! Use o código ${newFamily.familyCode} para convidar membros.`, 'success');
    } catch (err: any) {
      showSnackbar('Erro ao criar família: ' + err.message, 'error');
    }
  }

  async function handleJoinFamily(e: React.FormEvent) {
    e.preventDefault();
    if (!familyCode.trim()) return;

    try {
      const updatedUser = await authApi.joinFamily(familyCode.trim().toUpperCase(), currentUser.id!);
      setCurrentUser(updatedUser);
      localStorage.setItem('currentUser', JSON.stringify(updatedUser));
      setActiveProfile(updatedUser.familyId || null);
      showSnackbar('Você entrou na família com sucesso!', 'success');
    } catch (err: any) {
      showSnackbar('Erro ao entrar na família: ' + err.message, 'error');
    }
  }

  async function handleUpdateMemberRole(memberId: string, role: any, allowedTabs: string[]) {
    try {
      await authApi.updateMemberRole(memberId, role, allowedTabs);
      // Recarregar os dados de forma silenciosa para evitar que a lista pisque
      loadSettingsData(true);
      showSnackbar('Permissões atualizadas com sucesso!', 'success');
    } catch (err: any) {
      showSnackbar('Erro ao atualizar permissões: ' + err.message, 'error');
    }
  }

  async function handleRemoveFromFamily(memberId: string) {
    if (!window.confirm('Tem certeza de que deseja remover este membro da família?')) return;
    try {
      await authApi.removeFromFamily(memberId, currentUser.id!);
      loadSettingsData(true);
      showSnackbar('Membro removido da família com sucesso!', 'success');
    } catch (err: any) {
      showSnackbar('Erro ao remover membro: ' + err.message, 'error');
    }
  }

  return (
    <div>
      <h1 className="section-title">
        <span className="text-gradient">Configurações & Perfil</span>
      </h1>

      <div className="grid grid-2" style={{ gap: 'var(--space-lg)', alignItems: 'start' }}>
        
        {/* Lado Esquerdo: Perfil e Família */}
        <div className="flex flex-col gap-md">
          {/* Card do Usuário */}
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>👤 Meu Perfil</h3>
            <div style={{ marginTop: 'var(--space-md)', fontSize: '0.95rem' }}>
              <p><strong>Nome:</strong> {currentUser.name}</p>
              <p><strong>E-mail:</strong> {currentUser.email}</p>
              <p><strong>Função:</strong> {currentUser.role === 'SystemAdmin' ? 'SysAdmin' : currentUser.role === 'FamilyAdmin' ? 'Admin Família' : 'Membro'}</p>
            </div>
            <button className="btn btn-danger" style={{ marginTop: 'var(--space-md)', width: '100%' }} onClick={handleLogout}>
              🚪 Sair da Conta
            </button>
          </div>

          {/* Card de Tema */}
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>🎨 Tema da Aplicação</h3>
            <div style={{ marginTop: 'var(--space-md)', display: 'flex', gap: '10px' }}>
              <button 
                className="btn btn-secondary" 
                style={{ flex: 1, display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', background: !isLight ? 'var(--accent-primary)' : 'rgba(255,255,255,0.03)', color: '#fff' }}
                onClick={() => toggleTheme(false)}
              >
                🌙 Escuro
              </button>
              <button 
                className="btn btn-secondary" 
                style={{ flex: 1, display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', background: isLight ? 'var(--accent-primary)' : 'rgba(255,255,255,0.03)', color: isLight ? '#fff' : 'var(--text-primary)' }}
                onClick={() => toggleTheme(true)}
              >
                ☀️ Claro
              </button>
            </div>
          </div>

          {/* Card de Alteração de Senha */}
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>🔒 Alterar Senha</h3>
            <form onSubmit={handleChangePassword} className="flex flex-col gap-sm" style={{ marginTop: 'var(--space-md)' }}>
              <div>
                <label className="form-label" style={{ fontSize: '0.85rem' }}>Senha Atual</label>
                <input 
                  type="password" 
                  value={currentPassword} 
                  onChange={(e) => setCurrentPassword(e.target.value)} 
                  required 
                  style={{ width: '100%', padding: '8px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.85rem' }}>Nova Senha</label>
                <input 
                  type="password" 
                  value={newPassword} 
                  onChange={(e) => setNewPassword(e.target.value)} 
                  required 
                  style={{ width: '100%', padding: '8px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }}
                />
              </div>
              <div>
                <label className="form-label" style={{ fontSize: '0.85rem' }}>Confirmar Nova Senha</label>
                <input 
                  type="password" 
                  value={confirmPassword} 
                  onChange={(e) => setConfirmPassword(e.target.value)} 
                  required 
                  style={{ width: '100%', padding: '8px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }}
                />
              </div>
              <button type="submit" className="btn btn-primary" style={{ width: '100%', padding: '10px', fontWeight: 'bold' }} disabled={passwordLoading}>
                {passwordLoading ? 'Alterando...' : 'Atualizar Senha'}
              </button>
            </form>
          </div>

          {/* Card de Privacidade e LGPD */}
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>🛡️ Privacidade & LGPD</h3>
            <p style={{ fontSize: '0.82rem', color: 'var(--text-secondary)', marginTop: 'var(--space-xs)' }}>
              Gerencie seus direitos de privacidade, portabilidade e exclusão de dados sob a lei LGPD.
            </p>
            <div style={{ marginTop: 'var(--space-md)', display: 'flex', flexDirection: 'column', gap: '10px' }}>
              <button 
                className="btn btn-secondary" 
                style={{ width: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px' }}
                onClick={handleExportData}
              >
                📋 Exportar Meus Dados (Portabilidade)
              </button>
              <button 
                className="btn btn-danger" 
                style={{ width: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', background: 'rgba(239,68,68,0.15)', border: '1px solid var(--danger)', color: '#fff' }}
                onClick={() => setShowDeleteAccountModal(true)}
              >
                ⚠️ Excluir Minha Conta & Dados
              </button>
            </div>
          </div>

          {/* Card da Família */}
          <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
            <h3>🏠 Grupo Familiar</h3>

            {loading ? (
              <div className="skeleton" style={{ height: 100, width: '100%', marginTop: 'var(--space-md)' }} />
            ) : currentUser.familyId ? (
              <div style={{ marginTop: 'var(--space-md)', display: 'flex', flexDirection: 'column', gap: 'var(--space-sm)' }}>
                <p><strong>Código de Acesso da Família:</strong></p>
                <div style={{ display: 'flex', gap: '8px', alignItems: 'center' }}>
                  <code style={{ fontSize: '1.4rem', fontWeight: 'bold', background: 'var(--bg-secondary)', padding: '6px 12px', borderRadius: 'var(--border-radius-sm)', color: 'var(--accent-primary)', fontFamily: 'monospace' }}>
                    {family?.familyCode || currentUser.familyId.substring(0, 6).toUpperCase()}
                  </code>
                  <button 
                    className="btn btn-secondary" 
                    style={{ padding: '8px 12px' }}
                    onClick={() => {
                      navigator.clipboard.writeText(family?.familyCode || currentUser.familyId!.substring(0, 6).toUpperCase());
                      showSnackbar('Código copiado para a área de transferência!', 'success');
                    }}
                  >
                    📋 Copiar
                  </button>
                </div>
                
                <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', marginTop: 'var(--space-md)', padding: 'var(--space-md)', background: 'rgba(255, 255, 255, 0.02)', borderRadius: 'var(--border-radius-md)', border: '1px solid rgba(255, 255, 255, 0.05)' }}>
                  <span style={{ fontSize: '0.85rem', marginBottom: 'var(--space-sm)', color: 'var(--text-secondary)' }}>Escanear Código da Família:</span>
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

                <p style={{ fontSize: '0.82rem', color: 'var(--text-secondary)' }}>Compartilhe este código ou o QR Code com membros da sua família para que eles se juntem e compartilhem a dispensa, receitas e listas de compras!</p>
                
                {currentUser.familyId && (
                  <button 
                    className="btn btn-secondary" 
                    style={{ marginTop: 'var(--space-md)', width: '100%', border: '1px solid rgba(239,68,68,0.2)', color: 'var(--danger)', background: 'rgba(239,68,68,0.05)' }} 
                    onClick={() => setShowLeaveFamilyModal(true)}
                  >
                    🚪 Sair da Família
                  </button>
                )}
              </div>
            ) : (
              <div style={{ marginTop: 'var(--space-md)', display: 'flex', flexDirection: 'column', gap: 'var(--space-md)' }}>
                <p style={{ fontSize: '0.9rem', color: 'var(--text-secondary)' }}>Você não faz parte de nenhuma família ainda. Escolha uma opção abaixo:</p>
                
                {/* Criar Família */}
                <form onSubmit={handleCreateFamily} className="flex flex-col gap-xs" style={{ borderTop: '1px solid rgba(255,255,255,0.05)', paddingTop: '12px' }}>
                  <label className="form-label">Nome da Família</label>
                  <div style={{ display: 'flex', gap: '8px' }}>
                    <input 
                      type="text" 
                      placeholder="Ex: Família Silva" 
                      value={familyName} 
                      onChange={(e) => setFamilyName(e.target.value)} 
                      style={{ flex: 1, padding: '8px' }}
                      required
                    />
                    <button type="submit" className="btn btn-primary">Criar</button>
                  </div>
                </form>

                {/* Entrar em Família */}
                <form onSubmit={handleJoinFamily} className="flex flex-col gap-xs" style={{ borderTop: '1px solid rgba(255,255,255,0.05)', paddingTop: '12px' }}>
                  <label className="form-label">Código da Família</label>
                  <div style={{ display: 'flex', gap: '8px' }}>
                    <input 
                      type="text" 
                      placeholder="Ex: AB12CD" 
                      value={familyCode} 
                      onChange={(e) => setFamilyCode(e.target.value)} 
                      style={{ flex: 1, padding: '8px' }}
                      required
                    />
                    <button type="submit" className="btn btn-primary">Entrar</button>
                  </div>
                </form>
              </div>
            )}
          </div>
        </div>

        {/* Lado Direito: Gerenciamento Familiar / Administração */}
        <div className="flex flex-col gap-md">
          {currentUser.familyId && (
            <div className="glass-card" style={{ padding: 'var(--space-md)' }}>
              <h3>👥 Membros da Família</h3>
              
              {loading ? (
                <div className="skeleton" style={{ height: 150, width: '100%', marginTop: 'var(--space-md)' }} />
              ) : (
                <div className="flex flex-col gap-md" style={{ marginTop: 'var(--space-md)' }}>
                  {members.map(member => {
                    const isSelf = member.id === currentUser.id;
                    const isAdmin = currentUser.role === 'FamilyAdmin' || currentUser.role === 'SystemAdmin';
                    return (
                      <div key={member.id} className="glass-card" style={{ padding: 'var(--space-sm)', background: 'rgba(255,255,255,0.01)', border: '1px solid rgba(255,255,255,0.03)' }}>
                        <div className="flex justify-between items-center">
                          <div>
                            <h4 style={{ margin: 0 }}>{member.name} {isSelf && "(Você)"}</h4>
                            <span style={{ fontSize: '0.8rem', color: 'var(--text-secondary)' }}>{member.email}</span>
                          </div>
                          <span style={{ fontSize: '0.8rem', fontWeight: 'bold', color: 'var(--accent-primary)', textTransform: 'uppercase' }}>
                            {member.role === 'SystemAdmin' ? 'SysAdmin' : member.role === 'FamilyAdmin' ? 'Admin Família' : 'Membro'}
                          </span>
                        </div>

                        {/* Modificador de Permissão (Disponível apenas para Admins sobre outros membros) */}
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
                              <span style={{ fontSize: '0.8rem' }}>Abas/Permissões Permitidas:</span>
                              <div style={{ display: 'flex', flexWrap: 'wrap', gap: '8px', marginTop: '4px' }}>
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
                                    <label key={tab.key} className="custom-checkbox-container" style={{ padding: '6px 10px', fontSize: '0.78rem' }}>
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
                                      <span className="custom-checkbox-indicator" style={{ width: '15px', height: '15px', fontSize: '0.6rem' }} />
                                      <span>{tab.label}</span>
                                    </label>
                                  );
                                })}
                              </div>
                            </div>
                            {(currentUser.role === 'SystemAdmin' || (currentUser.role === 'FamilyAdmin' && currentUser.allowedTabs?.includes('remove_member'))) && (
                              <button
                                className="btn btn-danger"
                                style={{ padding: '6px 12px', fontSize: '0.75rem', marginTop: '12px', width: '100%' }}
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
              )}
            </div>
          )}

          {currentUser.familyId && (
            <div className="glass-card" style={{ padding: 'var(--space-md)', marginTop: 'var(--space-md)' }}>
              <h3>📋 Histórico de Atividades (Família)</h3>
              <div style={{ maxHeight: '250px', overflowY: 'auto', marginTop: 'var(--space-md)', display: 'flex', flexDirection: 'column', gap: '8px' }}>
                {familyLogs.length > 0 ? (
                  familyLogs.map(log => (
                    <div key={log.id} style={{ fontSize: '0.82rem', padding: '8px', borderRadius: 'var(--border-radius-sm)', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.03)' }}>
                      <div className="flex justify-between" style={{ marginBottom: '4px', color: 'var(--text-secondary)', fontSize: '0.75rem' }}>
                        <span><strong>{log.userName}</strong></span>
                        <span>{new Date(log.createdAt).toLocaleString('pt-BR')}</span>
                      </div>
                      <div style={{ color: 'var(--text-primary)' }}>{log.action}</div>
                    </div>
                  ))
                ) : (
                  <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)', textAlign: 'center', margin: '20px 0' }}>Nenhuma atividade registrada.</p>
                )}
              </div>
            </div>
          )}

          {/* Exclusivo para SystemAdmin (Exibido apenas na Web) */}
          {currentUser.role === 'SystemAdmin' && !(window as any).Capacitor && (
            <div className="glass-card" style={{ padding: 'var(--space-md)', border: '1px solid var(--accent-success)' }}>
              <h3 style={{ color: 'var(--accent-success)' }}>⚙️ Painel Global (SystemAdmin)</h3>
              <p style={{ fontSize: '0.85rem', color: 'var(--text-secondary)' }}>Visão de administração geral (Não empacotado no APK móvel)</p>
              
              <div style={{ maxHeight: '200px', overflowY: 'auto', marginTop: 'var(--space-md)' }}>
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

      {/* Modal para Sair da Família */}
      {showLeaveFamilyModal && (
        <div className="modal-overlay" style={{ display: 'flex', zIndex: 9999 }} onClick={() => setShowLeaveFamilyModal(false)}>
          <div className="modal-content" onClick={(e) => e.stopPropagation()} style={{ padding: 'var(--space-lg)', borderRadius: 'var(--border-radius-lg)', background: 'var(--bg-secondary)', border: 'var(--glass-border)', maxWidth: 400, textAlign: 'center', boxShadow: 'var(--shadow-lg)', width: '90%' }}>
            <div className="modal-handle" />
            <h3 style={{ marginBottom: 'var(--space-md)', color: 'var(--text-primary)' }}>Sair da Família?</h3>
            <p style={{ color: 'var(--text-secondary)', marginBottom: 'var(--space-lg)', fontSize: '0.9rem', lineHeight: '1.5' }}>
              Tem certeza de que deseja sair do grupo familiar atual? Você perderá acesso à dispensa compartilhada, receitas e listas de compras da família.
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
        <div className="modal-overlay" style={{ display: 'flex', zIndex: 9999 }} onClick={() => setShowDeleteAccountModal(false)}>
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
            </ul>
            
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
              <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => setShowDeleteAccountModal(false)} disabled={deletingLoading}>
                Cancelar
              </button>
              <button className="btn btn-primary" style={{ flex: 1, background: 'var(--danger)', borderColor: 'var(--danger)', color: '#fff' }} onClick={handleDeleteAccount} disabled={deletingLoading}>
                {deletingLoading ? 'Excluindo...' : 'Excluir Definitivamente'}
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
