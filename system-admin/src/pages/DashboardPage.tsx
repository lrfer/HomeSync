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
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const [dbStats, setDbStats] = useState<any>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState('');

  useEffect(() => {
    if (!currentUser) return;
    let isMounted = true;
    Promise.resolve().then(() => {
      if (!isMounted) return;
      setIsLoading(true);
      setError('');
    });
    Promise.all([
      fetchUsers(),
      fetchFamilies(),
      fetchDbStats(),
    ])
      .then(([users, families, stats]) => {
        setTotalUsers(users.length);
        setTotalFamilies(families.length);
        setTotalAdmins(users.filter(u => u.role === 'SystemAdmin').length);
        setAvgMembers(families.length > 0 ? (users.length / families.length).toFixed(1) : '0');
        setDbStats(stats);
      })
      .catch(err => setError(err.message || 'Erro ao carregar dados.'))
      .finally(() => {
        if (isMounted) setIsLoading(false);
      });
    return () => { isMounted = false; };
  }, [currentUser]);

  if (isLoading) return <div className="u-padding-40px u-text-align-center u-color-text-dim">Carregando...</div>;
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

      <div className="table-container u-padding-24px">
        <h3 className="u-margin-bottom-16px u-font-size-18px u-font-weight-600">Status do Servidor</h3>
        <div className="u-display-grid u-grid-template-columns-auto-fit u-gap-16px">
          {[
            { label: 'API Endpoint', value: API_BASE },
            { label: 'Status da Conexão', value: '● Conectado', color: '#22c55e' },
            { label: 'Database', value: 'PostgreSQL (EF Core / Npgsql)' },
          ].map(item => (
            <div key={item.label} className="u-bg-card-subtle u-padding-16px u-border-radius-10px u-border-subtle">
              <p className="u-color-text-muted u-font-size-12px">{item.label}</p>
              <p className="u-font-weight-600 u-margin-top-4px u-font-size-14px" style={item.color ? { color: item.color } : {}}>{item.value}</p>
            </div>
          ))}
        </div>
      </div>

      {dbStats && (
        <div className="table-container u-padding-24px u-margin-top-20px">
          <h3 className="u-margin-bottom-16px u-font-size-18px u-font-weight-600">📦 Uso de Armazenamento — Tabelas PostgreSQL</h3>

          {dbStats.storageSizeMb / dbStats.storageLimitMb > 0.8 && (
            <div className="alert-error u-margin-bottom-20px u-display-flex u-align-items-center u-gap-8px">
              <span>⚠️</span>
              <span><strong>Atenção:</strong> O uso de armazenamento do banco de dados excedeu 80%! Limite total: {dbStats.storageLimitMb} MB.</span>
            </div>
          )}

          <div className="u-display-grid u-grid-template-columns-auto-fit u-gap-16px">
            {[
              { label: 'Espaço em Disco Utilizado', value: `${dbStats.storageSizeMb} MB`, sub: `/ ${dbStats.storageLimitMb} MB`, colorClass: 'u-color-warning-orange' },
              { label: 'Tamanho dos Dados (Bruto)', value: `${dbStats.dataSizeMb} MB` },
              { label: 'Tamanho dos Índices', value: `${dbStats.indexSizeMb} MB` },
              { label: 'Total de Tabelas', value: `${dbStats.tablesCount}`, colorClass: 'u-color-cyan' },
            ].map(item => (
              <div key={item.label} className="u-bg-card-subtle u-padding-16px u-border-radius-10px u-border-subtle">
                <p className="u-color-text-muted u-font-size-12px">{item.label}</p>
                <p className={`u-font-weight-600 u-margin-top-4px u-font-size-18px ${item.colorClass || ''}`}>
                  {item.value}
                  {item.sub && <span className="u-font-size-12px u-color-text-muted"> {item.sub}</span>}
                </p>
              </div>
            ))}
          </div>

          <h3 className="u-margin-24px-0-16px-0 u-font-size-18px u-font-weight-600">📊 Métricas de Dados Operacionais</h3>
          <div className="u-display-grid u-grid-template-columns-auto-fit u-gap-16px">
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
              <div key={item.label} className="u-bg-card-subtle u-padding-16px u-border-radius-10px u-border-subtle">
                <p className="u-color-text-muted u-font-size-12px">{item.label}</p>
                <p className="u-font-weight-600 u-margin-top-4px u-font-size-20px" style={item.color ? { color: item.color } : {}}>{item.value}</p>
              </div>
            ))}
          </div>

          {dbStats.isFallback && (
            <p className="u-font-size-11px u-color-text-muted u-margin-top-12px u-font-style-italic">
              * Estatísticas aproximadas exibidas devido a falha de conexão com o banco.
            </p>
          )}
        </div>
      )}
    </div>
  );
}
