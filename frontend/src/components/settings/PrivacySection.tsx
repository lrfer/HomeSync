import { useState } from 'react';
import { authApi } from '../../services/api';
import { useAuth } from '../../context/AuthContext';
import { useSnackbar } from '../../context/SnackbarContext';
import { User } from '../../types';

interface PrivacySectionProps {
  isOpen: boolean;
  onClose: () => void;
}

export function PrivacySection({ isOpen, onClose }: PrivacySectionProps) {
  const { showSnackbar } = useSnackbar();
  const { currentUser, logout: handleLogout } = useAuth();

  const [showDeleteAccountModal, setShowDeleteAccountModal] = useState(false);
  const [deletePasswordConfirm, setDeletePasswordConfirm] = useState('');
  const [exportBeforeDelete, setExportBeforeDelete] = useState(true);
  const [deletingLoading, setDeletingLoading] = useState(false);

  if (!currentUser) return null;

  async function handleExportData() {
    try {
      showSnackbar('Iniciando exportação de dados...', 'info');
      await authApi.exportData();
      showSnackbar('Dados exportados com sucesso!', 'success');
    } catch (err: any) {
      showSnackbar('Erro ao exportar dados: ' + err.message, 'error');
    }
  }

  async function handleDeleteAccount() {
    if (!deletePasswordConfirm.trim()) {
      showSnackbar('Confirme sua senha atual para prosseguir com a exclusão.', 'error');
      return;
    }
    if (exportBeforeDelete) {
      try { await authApi.exportData(); } catch { /* Falha silenciosa na exportação */ }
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

  return (
    <>
      {isOpen && (
        <div className="drawer-overlay" onClick={onClose}>
          <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
            <div className="drawer-header">
              <h3>🛡️ Privacidade & LGPD</h3>
              <button className="drawer-close" onClick={onClose}>✕</button>
            </div>
            <div className="flex flex-col gap-md" style={{ marginTop: 'var(--space-sm)' }}>
              <p style={{ fontSize: '0.88rem', color: 'var(--text-secondary)', lineHeight: '1.5' }}>
                Gerencie seus direitos de privacidade, portabilidade e exclusão de dados sob a lei LGPD brasileira.
              </p>
              <div style={{ display: 'flex', flexDirection: 'column', gap: '12px', marginTop: 'var(--space-sm)' }}>
                <button className="btn btn-secondary" style={{ width: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', padding: '12px' }} onClick={handleExportData}>
                  📋 Exportar Meus Dados (Portabilidade)
                </button>
                <button className="btn btn-danger" style={{ width: '100%', display: 'flex', alignItems: 'center', justifyContent: 'center', gap: '8px', background: 'rgba(239,68,68,0.15)', border: '1px solid var(--danger)', color: '#fff', padding: '12px' }} onClick={() => setShowDeleteAccountModal(true)}>
                  ⚠️ Excluir Minha Conta & Dados
                </button>
              </div>
            </div>
          </div>
        </div>
      )}

      {/* Delete Account Modal */}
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

            <div style={{ textAlign: 'left', marginBottom: 'var(--space-md)' }}>
              <label className="form-label" style={{ fontSize: '0.85rem' }}>Confirme sua senha para continuar</label>
              <input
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
                <input type="checkbox" checked={exportBeforeDelete} onChange={(e) => setExportBeforeDelete(e.target.checked)} />
                <span className="custom-checkbox-indicator" style={{ width: '16px', height: '16px' }} />
                <span>Exportar e baixar meus dados antes de excluir</span>
              </label>
            </div>

            <div className="flex gap-md">
              <button className="btn btn-secondary" style={{ flex: 1 }} onClick={() => { setShowDeleteAccountModal(false); setDeletePasswordConfirm(''); }} disabled={deletingLoading}>Cancelar</button>
              <button className="btn btn-primary" style={{ flex: 1, background: 'var(--danger)', borderColor: 'var(--danger)', color: '#fff' }} onClick={handleDeleteAccount} disabled={deletingLoading || !deletePasswordConfirm.trim()}>
                {deletingLoading ? 'Excluindo...' : 'Excluir Definitivamente'}
              </button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}
