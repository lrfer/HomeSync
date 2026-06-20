import { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { fetchFamilies, fetchUsers } from '../services/api';
import type { Family, User } from '../types';

export default function FamiliesPage() {
  const { currentUser } = useAuth();
  const [families, setFamilies] = useState<Family[]>([]);
  const [users, setUsers] = useState<User[]>([]);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    if (!currentUser) return;
    let isMounted = true;
    setIsLoading(true);
    setError('');
    Promise.all([fetchFamilies(), fetchUsers()])
      .then(([f, u]) => {
        if (isMounted) {
          setFamilies(f);
          setUsers(u);
        }
      })
      .catch(err => {
        if (isMounted) setError(err.message || 'Erro ao carregar dados.');
      })
      .finally(() => {
        if (isMounted) setIsLoading(false);
      });
    return () => { isMounted = false; };
  }, [currentUser]);

  if (isLoading) return <div style={{ padding: '40px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>Carregando...</div>;
  if (error) return <div className="alert-error">{error}</div>;

  return (
    <div className="table-container animate-fade-in">
      <table className="admin-table">
        <thead>
          <tr>
            <th>Nome da Família</th>
            <th>Código de Convite</th>
            <th>ID do Criador</th>
            <th>Criado Em</th>
            <th>Integrantes</th>
          </tr>
        </thead>
        <tbody>
          {families.map(f => {
            const memberCount = users.filter(u => u.familyId === f.id).length;
            return (
              <tr key={f.id}>
                <td style={{ fontWeight: 600 }}>🏠 {f.name}</td>
                <td>
                  <code style={{ fontSize: '15px', color: '#22d3ee', letterSpacing: '1px', fontWeight: 'bold' }}>{f.familyCode}</code>
                </td>
                <td style={{ fontSize: '12px', fontFamily: 'monospace', color: 'hsl(var(--text-muted))' }}>{f.creatorUserId}</td>
                <td>{f.createdAt ? new Date(f.createdAt).toLocaleDateString('pt-BR') : '-'}</td>
                <td><span className="badge member">{memberCount} membro(s)</span></td>
              </tr>
            );
          })}
          {families.length === 0 && (
            <tr>
              <td colSpan={5} style={{ textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '40px' }}>
                Nenhuma família cadastrada no sistema.
              </td>
            </tr>
          )}
        </tbody>
      </table>
    </div>
  );
}
