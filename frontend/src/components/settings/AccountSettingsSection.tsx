import { useState } from 'react';
import { authApi } from '../../services/api';
import { useSnackbar } from '../../context/SnackbarContext';

interface AccountSettingsSectionProps {
  isOpen: boolean;
  onClose: () => void;
}

export function AccountSettingsSection({ isOpen, onClose }: AccountSettingsSectionProps) {
  const { showSnackbar } = useSnackbar();
  const [currentPassword, setCurrentPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');
  const [passwordLoading, setPasswordLoading] = useState(false);

  if (!isOpen) return null;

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
        onClose();
      } else {
        showSnackbar(response.message || 'Erro ao alterar a senha.', 'error');
      }
    } catch (err: any) {
      showSnackbar('Erro ao alterar senha: ' + err.message, 'error');
    } finally {
      setPasswordLoading(false);
    }
  }

  return (
    <div className="drawer-overlay" onClick={onClose}>
      <div className="drawer-content" onClick={(e) => e.stopPropagation()}>
        <div className="drawer-header">
          <h3>🔒 Alterar Senha</h3>
          <button className="drawer-close" onClick={onClose}>✕</button>
        </div>
        <form onSubmit={handleChangePassword} className="flex flex-col gap-sm" style={{ marginTop: 'var(--space-sm)' }}>
          <div>
            <label className="form-label" style={{ fontSize: '0.85rem' }}>Senha Atual</label>
            <input type="password" value={currentPassword} onChange={(e) => setCurrentPassword(e.target.value)} required style={{ width: '100%', padding: '10px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }} />
          </div>
          <div>
            <label className="form-label" style={{ fontSize: '0.85rem' }}>Nova Senha</label>
            <input type="password" value={newPassword} onChange={(e) => setNewPassword(e.target.value)} required style={{ width: '100%', padding: '10px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }} />
          </div>
          <div>
            <label className="form-label" style={{ fontSize: '0.85rem' }}>Confirmar Nova Senha</label>
            <input type="password" value={confirmPassword} onChange={(e) => setConfirmPassword(e.target.value)} required style={{ width: '100%', padding: '10px', background: 'var(--bg-secondary)', border: '1px solid rgba(255,255,255,0.08)', borderRadius: 'var(--border-radius-sm)', color: 'var(--text-primary)', outline: 'none' }} />
          </div>
          <button type="submit" className="btn btn-primary" style={{ width: '100%', padding: '12px', fontWeight: 'bold', marginTop: 'var(--space-sm)' }} disabled={passwordLoading}>
            {passwordLoading ? 'Alterando...' : 'Atualizar Senha'}
          </button>
        </form>
      </div>
    </div>
  );
}
