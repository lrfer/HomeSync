import React from 'react';
import type { User } from '../types';

interface UserFormProps {
  user: User;
  onUserChange: (user: User) => void;
  onSubmit: (e: React.FormEvent) => void;
  onCancel: () => void;
}

const TAB_LABELS: Record<string, string> = {
  recipes: '🍳 Receitas',
  shopping: '🛒 Compras',
  pantry: '🥫 Dispensa',
  diet: '🥗 Dieta',
  dashboard: '📊 Dashboard',
  remove_member: '❌ Remover',
};

export function UserForm({ user, onUserChange, onSubmit, onCancel }: UserFormProps) {
  const toggleAllowedTab = (tabName: string) => {
    const tabs = user.allowedTabs || [];
    onUserChange({
      ...user,
      allowedTabs: tabs.includes(tabName) ? tabs.filter(t => t !== tabName) : [...tabs, tabName],
    });
  };

  return (
    <form onSubmit={onSubmit}>
      <div className="modal-body" style={{ maxHeight: '70vh', overflowY: 'auto' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: '12px', marginBottom: '10px' }}>
          <div className="user-avatar" style={{ width: '48px', height: '48px', fontSize: '16px', background: 'linear-gradient(135deg, #f97316, #ea580c)' }}>
            {user.name ? user.name.substring(0, 2).toUpperCase() : 'US'}
          </div>
          <div>
            <div style={{ fontWeight: 700 }}>{user.name || 'Sem Nome'}</div>
            <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))' }}>{user.email}</div>
            <div style={{ fontSize: '11px', color: 'rgba(255,255,255,0.4)', fontFamily: 'monospace', marginTop: '2px' }}>ID: {user.id}</div>
          </div>
        </div>
        <div className="form-group">
          <label className="form-label" htmlFor="role-select">Cargo (Perfil de Acesso)</label>
          <select 
            id="role-select" 
            className="filter-select" 
            style={{ width: '100%' }} 
            value={user.role} 
            onChange={e => onUserChange({ ...user, role: e.target.value as User['role'] })}
          >
            <option value="Member">Membro (Membro da Família)</option>
            <option value="FamilyAdmin">Admin Família (Administrador da Família)</option>
            <option value="SystemAdmin">SysAdmin (Administrador Geral)</option>
          </select>
        </div>
        <div className="form-group">
          <label className="form-label">Abas Permitidas no Aplicativo</label>
          <div className="tabs-checkbox-grid">
            {Object.entries(TAB_LABELS).map(([key, label]) => (
              <label key={key} className="custom-checkbox-container">
                <input 
                  type="checkbox" 
                  checked={user.allowedTabs?.includes(key)} 
                  onChange={() => toggleAllowedTab(key)} 
                />
                <span className="custom-checkbox-indicator" />
                <span>{label}</span>
              </label>
            ))}
          </div>
        </div>
      </div>
      <div className="modal-footer">
        <button type="button" className="btn btn-secondary" onClick={onCancel}>Cancelar</button>
        <button type="submit" className="btn btn-primary">Salvar Alterações</button>
      </div>
    </form>
  );
}
