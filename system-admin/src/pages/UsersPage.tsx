import React, { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { fetchUsers, fetchFamilies, updateUserRole, deleteUser } from '../services/api';
import type { User, Family } from '../types';

const ITEMS_PER_PAGE = 7;

const TAB_LABELS: Record<string, string> = {
  recipes: '🍳 Receitas',
  shopping: '🛒 Compras',
  pantry: '🥫 Dispensa',
  diet: '🥗 Dieta',
  dashboard: '📊 Dashboard',
  remove_member: '❌ Remover',
};

export default function UsersPage() {
  const { currentUser } = useAuth();
  const [users, setUsers] = useState<User[]>([]);
  const [families, setFamilies] = useState<Family[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  // Filters
  const [searchTerm, setSearchTerm] = useState('');
  const [roleFilter, setRoleFilter] = useState('all');
  const [familyFilter, setFamilyFilter] = useState('all');
  const [currentPage, setCurrentPage] = useState(1);

  // Modals
  const [editingUser, setEditingUser] = useState<User | null>(null);
  const [deletingUser, setDeletingUser] = useState<User | null>(null);

  useEffect(() => {
    setCurrentPage(1);
  }, [searchTerm, roleFilter, familyFilter]);

  useEffect(() => {
    if (!currentUser) return;
    setIsLoading(true);
    setError('');
    Promise.all([fetchUsers(currentUser.id!), fetchFamilies(currentUser.id!)])
      .then(([u, f]) => { setUsers(u); setFamilies(f); })
      .catch(err => setError(err.message || 'Erro ao carregar dados.'))
      .finally(() => setIsLoading(false));
  }, [currentUser]);

  const filteredUsers = users.filter(u => {
    const matchesSearch = (u.name ?? '').toLowerCase().includes(searchTerm.toLowerCase()) ||
      u.email.toLowerCase().includes(searchTerm.toLowerCase());
    const matchesRole = roleFilter === 'all' || u.role === roleFilter;
    const matchesFamily = familyFilter === 'all' ||
      (familyFilter === 'none' && !u.familyId) ||
      u.familyId === familyFilter;
    return matchesSearch && matchesRole && matchesFamily;
  });

  const totalItems = filteredUsers.length;
  const totalPages = Math.ceil(totalItems / ITEMS_PER_PAGE) || 1;
  const startIndex = (currentPage - 1) * ITEMS_PER_PAGE;
  const paginatedUsers = filteredUsers.slice(startIndex, startIndex + ITEMS_PER_PAGE);

  const toggleAllowedTab = (tabName: string) => {
    if (!editingUser) return;
    const tabs = editingUser.allowedTabs || [];
    setEditingUser({
      ...editingUser,
      allowedTabs: tabs.includes(tabName) ? tabs.filter(t => t !== tabName) : [...tabs, tabName],
    });
  };

  const handleSavePermissions = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingUser?.id || !currentUser) return;
    try {
      await updateUserRole(editingUser.id, currentUser.id!, {
        role: editingUser.role,
        allowedTabs: editingUser.allowedTabs,
      });
      setUsers(prev => prev.map(u => u.id === editingUser.id ? editingUser : u));
      setEditingUser(null);
    } catch (err: any) {
      alert(err.message || 'Erro ao salvar alterações.');
    }
  };

  const handleDeleteUser = async () => {
    if (!deletingUser?.id || !currentUser) return;
    try {
      await deleteUser(deletingUser.id, currentUser.id!);
      setUsers(prev => prev.filter(u => u.id !== deletingUser.id));
      setDeletingUser(null);
    } catch (err: any) {
      alert(err.message || 'Erro ao excluir.');
    }
  };

  if (isLoading) return <div style={{ padding: '40px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>Carregando...</div>;
  if (error) return <div className="alert-error">{error}</div>;

  return (
    <>
      <div className="table-container animate-fade-in">
        <div className="table-header-toolbar" style={{ backgroundColor: 'hsla(224, 18%, 15%, 0.2)' }}>
          <div style={{ display: 'flex', gap: '12px', flexGrow: 1, flexWrap: 'wrap' }}>
            <div className="search-input-wrapper" style={{ minWidth: '280px' }}>
              <span className="search-icon">🔍</span>
              <input
                type="text"
                className="search-input"
                placeholder="Buscar usuários..."
                value={searchTerm}
                onChange={e => setSearchTerm(e.target.value)}
              />
            </div>
            <select className="filter-select" value={roleFilter} onChange={e => setRoleFilter(e.target.value)}>
              <option value="all">Filtrar: Todos Cargos</option>
              <option value="SystemAdmin">SystemAdmin</option>
              <option value="FamilyAdmin">FamilyAdmin</option>
              <option value="Member">Member</option>
            </select>
            <select className="filter-select" value={familyFilter} onChange={e => setFamilyFilter(e.target.value)}>
              <option value="all">Filtrar: Todas Famílias</option>
              <option value="none">Sem Família</option>
              {families.map(f => <option key={f.id} value={f.id}>{f.name}</option>)}
            </select>
          </div>
          <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))', fontWeight: 500 }}>
            Mostrando <strong>{Math.min(totalItems, startIndex + 1)}-{Math.min(totalItems, startIndex + ITEMS_PER_PAGE)}</strong> de <strong>{totalItems}</strong>
          </div>
        </div>

        <table className="admin-table">
          <thead>
            <tr>
              <th style={{ width: '80px' }}>#</th>
              <th>Usuário</th>
              <th>Cargo / Status</th>
              <th>Família / Grupo</th>
              <th>Abas Permitidas</th>
              <th style={{ width: '120px', textAlign: 'center' }}>Ações</th>
            </tr>
          </thead>
          <tbody>
            {paginatedUsers.map((u, index) => {
              const userFamily = families.find(f => f.id === u.familyId);
              const avatarBg = u.role === 'SystemAdmin'
                ? 'linear-gradient(135deg, #f97316, #ea580c)'
                : u.role === 'FamilyAdmin'
                  ? 'linear-gradient(135deg, #a78bfa, #7c3aed)'
                  : 'linear-gradient(135deg, #0ea5e9, #0284c7)';
              return (
                <tr key={u.id}>
                  <td style={{ color: 'hsl(var(--text-muted))', fontWeight: 600 }}>{startIndex + index + 1}</td>
                  <td>
                    <div className="user-cell">
                      <div className="user-avatar" style={{ background: avatarBg }}>
                        {u.name ? u.name.substring(0, 2).toUpperCase() : 'US'}
                      </div>
                      <div>
                        <div className="user-info-name">{u.name || 'Sem Nome'}</div>
                        <div className="user-info-email">{u.email}</div>
                        <div style={{ fontSize: '11px', color: 'rgba(255,255,255,0.4)', fontFamily: 'monospace', marginTop: '2px' }}>ID: {u.id}</div>
                      </div>
                    </div>
                  </td>
                  <td>
                    <span className={`badge ${u.role === 'SystemAdmin' ? 'system-admin' : u.role === 'FamilyAdmin' ? 'family-admin' : 'member'}`} style={{ textTransform: 'uppercase', fontSize: '10px' }}>
                      {u.role === 'SystemAdmin' ? '🛡️ Master Admin' : u.role === 'FamilyAdmin' ? '🏠 Admin Família' : '👥 Membro'}
                    </span>
                  </td>
                  <td>
                    <span style={{ fontSize: '13px', fontWeight: 500, color: userFamily ? 'inherit' : 'hsl(var(--text-dim))' }}>
                      {userFamily ? `🏠 ${userFamily.name}` : 'Nenhum grupo'}
                    </span>
                  </td>
                  <td>
                    <div style={{ display: 'flex', flexWrap: 'wrap', gap: '4px' }}>
                      {u.allowedTabs?.map(tab => (
                        <span key={tab} style={{ fontSize: '10px', padding: '2px 6px', borderRadius: '4px', backgroundColor: 'rgba(255,255,255,0.05)', border: '1px solid rgba(255,255,255,0.1)' }}>
                          {TAB_LABELS[tab] ?? tab}
                        </span>
                      ))}
                      {(!u.allowedTabs || u.allowedTabs.length === 0) && (
                        <span style={{ fontSize: '11px', color: '#ef4444' }}>Nenhum acesso</span>
                      )}
                    </div>
                  </td>
                  <td>
                    <div className="actions-cell" style={{ justifyContent: 'center' }}>
                      <button className="btn-action" title="Editar Cargo/Abas" onClick={() => setEditingUser({ ...u })} style={{ padding: '6px 10px', fontSize: '14px' }}>✏️</button>
                      {u.id !== currentUser?.id && (
                        <button className="btn-action danger" title="Excluir Usuário" onClick={() => setDeletingUser(u)} style={{ padding: '6px 10px', fontSize: '14px' }}>🗑️</button>
                      )}
                    </div>
                  </td>
                </tr>
              );
            })}
            {paginatedUsers.length === 0 && (
              <tr>
                <td colSpan={6} style={{ textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '40px' }}>
                  Nenhum usuário correspondente aos filtros.
                </td>
              </tr>
            )}
          </tbody>
        </table>

        <div style={{ padding: '16px 24px', display: 'flex', justifyContent: 'center', alignItems: 'center', gap: '8px', borderTop: '1px solid hsl(var(--border-subtle))' }}>
          <button onClick={() => setCurrentPage(p => Math.max(1, p - 1))} disabled={currentPage === 1} className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '12px', opacity: currentPage === 1 ? 0.4 : 1 }}>Anterior</button>
          <div style={{ display: 'flex', gap: '6px' }}>
            {Array.from({ length: totalPages }, (_, i) => i + 1).map(page => (
              <button key={page} onClick={() => setCurrentPage(page)} style={{ padding: '6px 12px', borderRadius: '6px', border: '1px solid hsl(var(--border-subtle))', fontSize: '12px', fontWeight: 600, cursor: 'pointer', backgroundColor: currentPage === page ? 'hsl(var(--color-primary))' : 'hsl(var(--bg-surface-elevated))', color: '#ffffff', transition: 'all 0.2s' }}>{page}</button>
            ))}
          </div>
          <button onClick={() => setCurrentPage(p => Math.min(totalPages, p + 1))} disabled={currentPage === totalPages} className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '12px', opacity: currentPage === totalPages ? 0.4 : 1 }}>Próximo</button>
        </div>
      </div>

      {/* Edit User Modal */}
      {editingUser && (
        <div className="modal-overlay">
          <div className="modal-content">
            <div className="modal-header">
              <h3 className="modal-title">Editar Permissões & Cargos</h3>
              <button className="btn-close-modal" onClick={() => setEditingUser(null)}>✕</button>
            </div>
            <form onSubmit={handleSavePermissions}>
              <div className="modal-body" style={{ maxHeight: '70vh', overflowY: 'auto' }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: '12px', marginBottom: '10px' }}>
                  <div className="user-avatar" style={{ width: '48px', height: '48px', fontSize: '16px', background: 'linear-gradient(135deg, #f97316, #ea580c)' }}>
                    {editingUser.name ? editingUser.name.substring(0, 2).toUpperCase() : 'US'}
                  </div>
                  <div>
                    <div style={{ fontWeight: 700 }}>{editingUser.name || 'Sem Nome'}</div>
                    <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))' }}>{editingUser.email}</div>
                    <div style={{ fontSize: '11px', color: 'rgba(255,255,255,0.4)', fontFamily: 'monospace', marginTop: '2px' }}>ID: {editingUser.id}</div>
                  </div>
                </div>
                <div className="form-group">
                  <label className="form-label" htmlFor="role-select">Cargo (Perfil de Acesso)</label>
                  <select id="role-select" className="filter-select" style={{ width: '100%' }} value={editingUser.role} onChange={e => setEditingUser({ ...editingUser, role: e.target.value as any })}>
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
                        <input type="checkbox" checked={editingUser.allowedTabs?.includes(key)} onChange={() => toggleAllowedTab(key)} />
                        <span className="custom-checkbox-indicator" />
                        <span>{label}</span>
                      </label>
                    ))}
                  </div>
                </div>
              </div>
              <div className="modal-footer">
                <button type="button" className="btn btn-secondary" onClick={() => setEditingUser(null)}>Cancelar</button>
                <button type="submit" className="btn btn-primary">Salvar Alterações</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Delete User Modal */}
      {deletingUser && (
        <div className="modal-overlay">
          <div className="modal-content" style={{ maxWidth: '450px' }}>
            <div className="modal-header">
              <h3 className="modal-title" style={{ color: '#ef4444' }}>⚠️ Confirmar Exclusão</h3>
              <button className="btn-close-modal" onClick={() => setDeletingUser(null)}>✕</button>
            </div>
            <div className="modal-body">
              <p>Tem certeza que deseja excluir o usuário <strong>{deletingUser.name || 'Sem Nome'}</strong> ({deletingUser.email})?</p>
              <p style={{ color: 'hsl(var(--text-muted))', fontSize: '13px' }}>Esta ação é permanente e removerá o registro do usuário de toda a base de dados.</p>
            </div>
            <div className="modal-footer">
              <button type="button" className="btn btn-secondary" onClick={() => setDeletingUser(null)}>Cancelar</button>
              <button type="button" className="btn btn-danger" onClick={handleDeleteUser}>Sim, Excluir Usuário</button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}
