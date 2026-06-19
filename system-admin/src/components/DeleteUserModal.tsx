import { useState } from 'react';
import type { User } from '../types';

interface DeleteUserModalProps {
  user: User;
  onConfirm: () => void;
  onClose: () => void;
}

export function DeleteUserModal({ user, onConfirm, onClose }: DeleteUserModalProps) {
  const [confirmText, setConfirmText] = useState('');
  const targetName = user.name || 'Sem Nome';

  return (
    <div className="modal-overlay">
      <div className="modal-content" style={{ maxWidth: '450px' }}>
        <div className="modal-header">
          <h3 className="modal-title" style={{ color: '#ef4444' }}>⚠️ Confirmar Exclusão</h3>
          <button className="btn-close-modal" onClick={onClose}>✕</button>
        </div>
        <div className="modal-body">
          <p>Tem certeza que deseja excluir o usuário <strong>{targetName}</strong> ({user.email})?</p>
          <p style={{ color: 'hsl(var(--text-muted))', fontSize: '13px', marginBottom: '16px' }}>
            Esta ação é permanente e removerá o registro do usuário de toda a base de dados.
          </p>
          
          <div className="form-group" style={{ marginBottom: 0 }}>
            <label className="form-label" style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>
              Digite o nome do usuário para confirmar: <strong>{targetName}</strong>
            </label>
            <input 
              type="text" 
              className="search-input" 
              style={{ width: '100%', border: '1px solid hsl(var(--border-subtle))', padding: '8px 12px' }}
              placeholder="Digite o nome aqui"
              value={confirmText}
              onChange={e => setConfirmText(e.target.value)}
            />
          </div>
        </div>
        <div className="modal-footer">
          <button type="button" className="btn btn-secondary" onClick={onClose}>Cancelar</button>
          <button 
            type="button" 
            className="btn btn-danger" 
            onClick={onConfirm}
            disabled={confirmText.trim().toLowerCase() !== targetName.trim().toLowerCase()}
            style={{ opacity: confirmText.trim().toLowerCase() === targetName.trim().toLowerCase() ? 1 : 0.5 }}
          >
            Sim, Excluir Usuário
          </button>
        </div>
      </div>
    </div>
  );
}
