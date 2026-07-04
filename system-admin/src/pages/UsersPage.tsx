import React, { useEffect, useState, useDeferredValue, useMemo } from 'react';
import { useAuth } from '../context/AuthContext';
import { fetchUsers, fetchFamilies, updateUserRole, deleteUser } from '../services/api';
import type { User, Family } from '../types';
import { getErrorMessage } from '../utils/errors';
import styles from './UsersPage.module.css';
import { EditUserModal } from '../components/EditUserModal';
import { DeleteUserModal } from '../components/DeleteUserModal';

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
  const deferredSearchTerm = useDeferredValue(searchTerm);
  const [roleFilter, setRoleFilter] = useState('all');
  const [familyFilter, setFamilyFilter] = useState('all');
  const [currentPage, setCurrentPage] = useState(1);

  // Modals
  const [editingUser, setEditingUser] = useState<User | null>(null);
  const [deletingUser, setDeletingUser] = useState<User | null>(null);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setCurrentPage(1);
  }, [deferredSearchTerm, roleFilter, familyFilter]);

  useEffect(() => {
    if (!currentUser) return;
    let isMounted = true;
    Promise.resolve().then(() => {
      if (!isMounted) return;
      setIsLoading(true);
      setError('');
    });

    const controller = new AbortController();

    Promise.all([
      fetchUsers(controller.signal),
      fetchFamilies(controller.signal)
    ])
      .then(([u, f]) => {
        setUsers(u);
        setFamilies(f);
      })
      .catch(err => {
        if (err.name !== 'AbortError') {
          setError(err.message || 'Erro ao carregar dados.');
        }
      })
      .finally(() => {
        if (!controller.signal.aborted && isMounted) {
          setIsLoading(false);
        }
      });

    return () => {
      isMounted = false;
      controller.abort();
    };
  }, [currentUser]);

  // R18-UI2: memoiza a filtragem O(n) para não repetir o loop em re-renders
  // não relacionados (ex.: abrir/fechar modal de edição).
  const filteredUsers = useMemo(() => users.filter(u => {
    const matchesSearch = (u.name ?? '').toLowerCase().includes(deferredSearchTerm.toLowerCase()) ||
      u.email.toLowerCase().includes(deferredSearchTerm.toLowerCase());
    const matchesRole = roleFilter === 'all' || u.role === roleFilter;
    const matchesFamily = familyFilter === 'all' ||
      (familyFilter === 'none' && !u.familyId) ||
      u.familyId === familyFilter;
    return matchesSearch && matchesRole && matchesFamily;
  }), [users, deferredSearchTerm, roleFilter, familyFilter]);

  const totalItems = filteredUsers.length;
  const totalPages = Math.ceil(totalItems / ITEMS_PER_PAGE) || 1;
  const startIndex = (currentPage - 1) * ITEMS_PER_PAGE;
  const paginatedUsers = useMemo(
    () => filteredUsers.slice(startIndex, startIndex + ITEMS_PER_PAGE),
    [filteredUsers, startIndex]
  );

  const handleUserChange = (updatedUser: User) => {
    setEditingUser(updatedUser);
  };

  const handleSavePermissions = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingUser?.id || !currentUser) return;
    try {
      await updateUserRole(editingUser.id, {
        role: editingUser.role,
        allowedTabs: editingUser.allowedTabs,
      });
      setUsers(prev => prev.map(u => u.id === editingUser.id ? editingUser : u));
      setEditingUser(null);
    } catch (err: unknown) {
      alert(getErrorMessage(err, 'Erro ao salvar alterações.'));
    }
  };

  const handleDeleteUser = async () => {
    if (!deletingUser?.id || !currentUser) return;
    try {
      await deleteUser(deletingUser.id);
      setUsers(prev => prev.filter(u => u.id !== deletingUser.id));
      setDeletingUser(null);
    } catch (err: unknown) {
      alert(getErrorMessage(err, 'Erro ao excluir.'));
    }
  };

  if (isLoading) return <div className={styles.loadingContainer}>Carregando...</div>;
  if (error) return <div className="alert-error">{error}</div>;

  return (
    <>
      <div className="table-container animate-fade-in">
        <div className={styles.toolbar}>
          <div className={styles.filtersWrapper}>
            <div className={`search-input-wrapper ${styles.searchInputWrapper}`}>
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
          <div className={styles.toolbarCount}>
            Mostrando <strong>{Math.min(totalItems, startIndex + 1)}-{Math.min(totalItems, startIndex + ITEMS_PER_PAGE)}</strong> de <strong>{totalItems}</strong>
          </div>
        </div>

        <table className="admin-table">
          <thead>
            <tr>
              <th className={styles.indexHeader}>#</th>
              <th>Usuário</th>
              <th>Cargo / Status</th>
              <th>Família / Grupo</th>
              <th>Abas Permitidas</th>
              <th className={styles.actionsHeader}>Ações</th>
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
                  <td className={styles.indexCell}>{startIndex + index + 1}</td>
                  <td>
                    <div className="user-cell">
                      <div className="user-avatar" style={{ background: avatarBg }}>
                        {u.name ? u.name.substring(0, 2).toUpperCase() : 'US'}
                      </div>
                      <div>
                        <div className="user-info-name">{u.name || 'Sem Nome'}</div>
                        <div className="user-info-email">{u.email}</div>
                        <div className={styles.userId}>ID: {u.id}</div>
                      </div>
                    </div>
                  </td>
                  <td>
                    <span className={`badge ${u.role === 'SystemAdmin' ? 'system-admin' : u.role === 'FamilyAdmin' ? 'family-admin' : 'member'} ${styles.badgeRole}`}>
                      {u.role === 'SystemAdmin' ? '🛡️ Master Admin' : u.role === 'FamilyAdmin' ? '🏠 Admin Família' : '👥 Membro'}
                    </span>
                  </td>
                  <td>
                    <span className={`${styles.groupCell} ${!userFamily ? styles.groupCellNone : ''}`}>
                      {userFamily ? `🏠 ${userFamily.name}` : 'Nenhum grupo'}
                    </span>
                  </td>
                  <td>
                    <div className={styles.tabsContainer}>
                      {u.allowedTabs?.map(tab => (
                        <span key={tab} className={styles.tabBadge}>
                          {TAB_LABELS[tab] ?? tab}
                        </span>
                      ))}
                      {(!u.allowedTabs || u.allowedTabs.length === 0) && (
                        <span className={styles.noAccessBadge}>Nenhum acesso</span>
                      )}
                    </div>
                  </td>
                  <td>
                    <div className={styles.actionsCell}>
                      <button className={`btn-action ${styles.btnAction}`} title="Editar Cargo/Abas" onClick={() => setEditingUser({ ...u })}>✏️</button>
                      {u.id !== currentUser?.id && (
                        <button className={`btn-action danger ${styles.btnAction}`} title="Excluir Usuário" onClick={() => setDeletingUser(u)}>🗑️</button>
                      )}
                    </div>
                  </td>
                </tr>
              );
            })}
            {paginatedUsers.length === 0 && (
              <tr>
                <td colSpan={6} className={styles.noResultsCell}>
                  Nenhum usuário correspondente aos filtros.
                </td>
              </tr>
            )}
          </tbody>
        </table>

        <div className={styles.paginationContainer}>
          <button 
            onClick={() => setCurrentPage(p => Math.max(1, p - 1))} 
            disabled={currentPage === 1} 
            className={`btn btn-secondary ${styles.paginationBtn} ${currentPage === 1 ? styles.paginationBtnDisabled : ''}`}
          >
            Anterior
          </button>
          <div className={styles.paginationPages}>
            {Array.from({ length: totalPages }, (_, i) => i + 1).map(page => (
              <button 
                key={page} 
                onClick={() => setCurrentPage(page)} 
                className={`${styles.pageBtn} ${currentPage === page ? styles.pageBtnActive : ''}`}
              >
                {page}
              </button>
            ))}
          </div>
          <button 
            onClick={() => setCurrentPage(p => Math.min(totalPages, p + 1))} 
            disabled={currentPage === totalPages} 
            className={`btn btn-secondary ${styles.paginationBtn} ${currentPage === totalPages ? styles.paginationBtnDisabled : ''}`}
          >
            Próximo
          </button>
        </div>
      </div>

      {/* Edit User Modal */}
      {editingUser && (
        <EditUserModal 
          user={editingUser}
          onUserChange={handleUserChange}
          onSubmit={handleSavePermissions}
          onClose={() => setEditingUser(null)}
        />
      )}

      {/* Delete User Modal */}
      {deletingUser && (
        <DeleteUserModal 
          user={deletingUser}
          onConfirm={handleDeleteUser}
          onClose={() => setDeletingUser(null)}
        />
      )}
    </>
  );
}
