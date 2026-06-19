import { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { fetchUsers, fetchFamilies, fetchDbStats } from '../services/api';
import { API_BASE } from '../services/authFetch';

export default function DashboardPage() {
  const { currentUser } = useAuth();
  const [totalUsers, setTotalUsers] = useState(0);
  const [totalFamilies, setTotalFamilies] = useState(0);
  const [totalAdmins, setTotalAdmins] = useState(0);
  const [avgMembers, setAvgMembers] = useState('0');
  const [dbStats, setDbStats] = useState<any>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    if (!currentUser) return;
    setIsLoading(true);
    setError('');
    Promise.all([
      fetchUsers(currentUser.id!),
      fetchFamilies(currentUser.id!),
      fetchDbStats(currentUser.id!),
    ])
      .then(([users, families, stats]) => {
        setTotalUsers(users.length);
        setTotalFamilies(families.length);
        setTotalAdmins(users.filter(u => u.role === 'SystemAdmin').length);
        setAvgMembers(families.length > 0 ? (users.length / families.length).toFixed(1) : '0');
        setDbStats(stats);
      })
      .catch(err => setError(err.message || 'Erro ao carregar dados.'))
      .finally(() => setIsLoading(false));
  }, [currentUser]);

  if (isLoading) return <div style={{ padding: '40px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>Carregando...</div>;
  if (error) return <div className="alert-error">{error}</div>;

  return (
    <div className="animate-fade-in">
      <div className="stats-grid">
        <div className="stat-card">
          <div className="stat-icon">👥</div>
          <div className="stat-info">
            <span className="stat-value">{totalUsers}</span>
            <span className="stat-label">Usuários Ativos</span>
          </div>
        </div>
        <div className="stat-card cyan">
          <div className="stat-icon">🏠</div>
          <div className="stat-info">
            <span className="stat-value">{totalFamilies}</span>
            <span className="stat-label">Famílias Ativas</span>
          </div>
        </div>
        <div className="stat-card">
          <div className="stat-icon">🛡️</div>
          <div className="stat-info">
            <span className="stat-value">{totalAdmins}</span>
            <span className="stat-label">Master Admins</span>
          </div>
        </div>
        <div className="stat-card cyan">
          <div className="stat-icon">📈</div>
          <div className="stat-info">
            <span className="stat-value">{avgMembers}</span>
            <span className="stat-label">Usuários / Família</span>
          </div>
        </div>
      </div>

      <div className="table-container" style={{ padding: '24px' }}>
        <h3 style={{ marginBottom: '16px', fontSize: '18px', fontWeight: 600 }}>Status do Servidor</h3>
        <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: '16px' }}>
          {[
            { label: 'API Endpoint', value: API_BASE },
            { label: 'Status da Conexão', value: '● Conectado', color: '#22c55e' },
            { label: 'Database', value: 'PostgreSQL (EF Core / Npgsql)' },
          ].map(item => (
            <div key={item.label} style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
              <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>{item.label}</p>
              <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '14px', color: item.color }}>{item.value}</p>
            </div>
          ))}
        </div>
      </div>

      {dbStats && (
        <div className="table-container" style={{ padding: '24px', marginTop: '20px' }}>
          <h3 style={{ marginBottom: '16px', fontSize: '18px', fontWeight: 600 }}>📦 Uso de Armazenamento — Tabelas PostgreSQL</h3>

          {dbStats.storageSizeMb / dbStats.storageLimitMb > 0.8 && (
            <div className="alert-error" style={{ marginBottom: '20px', display: 'flex', alignItems: 'center', gap: '8px' }}>
              <span>⚠️</span>
              <span><strong>Atenção:</strong> O uso de armazenamento do banco de dados excedeu 80%! Limite total: {dbStats.storageLimitMb} MB.</span>
            </div>
          )}

          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: '16px' }}>
            {[
              { label: 'Espaço em Disco Utilizado', value: `${dbStats.storageSizeMb} MB`, sub: `/ ${dbStats.storageLimitMb} MB`, color: '#f97316' },
              { label: 'Tamanho dos Dados (Bruto)', value: `${dbStats.dataSizeMb} MB` },
              { label: 'Tamanho dos Índices', value: `${dbStats.indexSizeMb} MB` },
              { label: 'Total de Tabelas', value: `${dbStats.tablesCount}`, color: '#22d3ee' },
            ].map(item => (
              <div key={item.label} style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>{item.label}</p>
                <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '18px', color: item.color }}>
                  {item.value}
                  {item.sub && <span style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}> {item.sub}</span>}
                </p>
              </div>
            ))}
          </div>

          <h3 style={{ margin: '24px 0 16px 0', fontSize: '18px', fontWeight: 600 }}>📊 Métricas de Dados Operacionais</h3>
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: '16px' }}>
            {[
              { label: 'Total de Receitas', value: `${dbStats.recipesCount ?? 0}`, color: '#a78bfa' },
              { label: 'Itens na Dispensa', value: `${dbStats.pantryCount ?? 0}`, color: '#34d399' },
              { label: 'Itens na Lista de Compras', value: `${dbStats.shoppingCount ?? 0}`, color: '#06b6d4' },
              { label: 'Planos Alimentares', value: `${dbStats.mealPlansCount ?? 0}`, color: '#fbbf24' },
              { label: 'Registros de Dieta', value: `${dbStats.dietLogsCount ?? 0}`, color: '#ec4899' },
              { label: 'Perfis de Usuários', value: `${dbStats.userProfilesCount ?? 0}`, color: '#3b82f6' },
              { label: 'Catálogo de Ingredientes', value: `${dbStats.ingredientesBasesCount ?? 0}`, color: '#10b981' },
              { label: 'Produtos Cadastrados', value: `${dbStats.produtosComerciaisCount ?? 0}`, color: '#f59e0b' },
              { label: 'Registros de Logs', value: `${dbStats.logsCount ?? 0}`, color: '#f87171' },
              { label: 'Conexões Ativas ao Banco', value: `${dbStats.activeConnectionsCount ?? 0}`, color: '#6366f1' },
            ].map(item => (
              <div key={item.label} style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>{item.label}</p>
                <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '20px', color: item.color }}>{item.value}</p>
              </div>
            ))}
          </div>

          {dbStats.isFallback && (
            <p style={{ fontSize: '11px', color: 'hsl(var(--text-muted))', marginTop: '12px', fontStyle: 'italic' }}>
              * Estatísticas aproximadas exibidas devido a falha de conexão com o banco.
            </p>
          )}
        </div>
      )}
    </div>
  );
}
