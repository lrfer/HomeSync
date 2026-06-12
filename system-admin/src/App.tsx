import React, { useState, useEffect } from 'react';
import type { User, Family, SystemLog } from './types';

const API_BASE = 'http://localhost:5000/api/v1';

// Interceptor global do fetch para injetar o token JWT
const originalFetch = window.fetch;
window.fetch = async (input, init) => {
  const token = localStorage.getItem('system_admin_token');
  if (token && typeof input === 'string' && input.includes('/api/v1/')) {
    const headers = new Headers(init?.headers);
    if (!headers.has('Authorization')) {
      headers.set('Authorization', `Bearer ${token}`);
    }
    return originalFetch(input, { ...init, headers });
  }
  return originalFetch(input, init);
};

export default function App() {
  const [currentUser, setCurrentUser] = useState<User | null>(() => {
    const saved = localStorage.getItem('system_admin_user');
    return saved ? JSON.parse(saved) : null;
  });

  const [emailInput, setEmailInput] = useState('');
  const [passwordInput, setPasswordInput] = useState('');
  const [loginError, setLoginError] = useState('');
  const [activeTab, setActiveTab] = useState<'dashboard' | 'users' | 'families' | 'logs'>('users'); // Start directly at users to show table
  const [isRegisterMode, setIsRegisterMode] = useState(false);

  // Backend data states
  const [users, setUsers] = useState<User[]>([]);
  const [families, setFamilies] = useState<Family[]>([]);
  const [isLoading, setIsLoading] = useState(false);
  const [errorMsg, setErrorMsg] = useState('');
  const [dbStats, setDbStats] = useState<any>(null);

  // Logs states
  const [logs, setLogs] = useState<SystemLog[]>([]);
  const [logsTotalItems, setLogsTotalItems] = useState(0);
  const [logsTotalPages, setLogsTotalPages] = useState(1);
  const [logsCurrentPage, setLogsCurrentPage] = useState(1);
  const [logsFilterLevel, setLogsFilterLevel] = useState<string>('all');
  const [logsFilterSource, setLogsFilterSource] = useState<string>('all');
  const [logsFilterSearch, setLogsFilterSearch] = useState('');
  const [logsFilterFrom, setLogsFilterFrom] = useState('');
  const [logsFilterTo, setLogsFilterTo] = useState('');
  const [selectedLog, setSelectedLog] = useState<SystemLog | null>(null);
  const [isClearingLogs, setIsClearingLogs] = useState(false);

  // Editing state
  const [editingUser, setEditingUser] = useState<User | null>(null);
  const [deletingUser, setDeletingUser] = useState<User | null>(null);

  // Search/Filters states
  const [searchTerm, setSearchTerm] = useState('');
  const [roleFilter, setRoleFilter] = useState<string>('all');
  const [familyFilter, setFamilyFilter] = useState<string>('all');

  // Pagination states
  const [currentPage, setCurrentPage] = useState(1);
  const itemsPerPage = 7;

  useEffect(() => {
    if (currentUser) {
      fetchData();
    }
  }, [currentUser]);

  // Reset page when filters change
  useEffect(() => {
    setCurrentPage(1);
  }, [searchTerm, roleFilter, familyFilter]);

  useEffect(() => {
    setLogsCurrentPage(1);
  }, [logsFilterLevel, logsFilterSource, logsFilterSearch, logsFilterFrom, logsFilterTo]);

  const fetchData = async () => {
    if (!currentUser) return;
    setIsLoading(true);
    setErrorMsg('');
    try {
      if (activeTab === 'logs') {
        await fetchLogs();
        return;
      }
      
      const uRes = await fetch(`${API_BASE}/auth/users?requestingUserId=${currentUser.id}`);
      if (!uRes.ok) throw new Error('Não foi possível carregar os usuários.');
      const uData = await uRes.json();
      setUsers(uData);

      const fRes = await fetch(`${API_BASE}/auth/families?requestingUserId=${currentUser.id}`);
      if (!fRes.ok) throw new Error('Não foi possível carregar as famílias.');
      const fData = await fRes.json();
      setFamilies(fData);

      const dbStatsRes = await fetch(`${API_BASE}/logs/db-stats?requestingUserId=${currentUser.id}`);
      if (dbStatsRes.ok) {
        const dbStatsData = await dbStatsRes.json();
        setDbStats(dbStatsData);
      }
    } catch (err: any) {
      setErrorMsg(err.message || 'Erro de rede.');
    } finally {
      setIsLoading(false);
    }
  };

  const fetchLogs = async () => {
    if (!currentUser) return;
    setIsLoading(true);
    setErrorMsg('');
    try {
      const res = await fetch(
        `${API_BASE}/logs?requestingUserId=${currentUser.id}&level=${logsFilterLevel}&source=${logsFilterSource}&search=${logsFilterSearch}&from=${logsFilterFrom}&to=${logsFilterTo}&page=${logsCurrentPage}&pageSize=${itemsPerPage}`
      );
      if (!res.ok) throw new Error('Não foi possível carregar os logs de auditoria.');
      const data = await res.json();
      setLogs(data.logs);
      setLogsTotalItems(data.totalItems);
      setLogsTotalPages(data.totalPages);
    } catch (err: any) {
      setErrorMsg(err.message || 'Erro ao carregar logs.');
    } finally {
      setIsLoading(false);
    }
  };

  useEffect(() => {
    if (currentUser && activeTab === 'logs') {
      fetchLogs();
    }
  }, [currentUser, activeTab, logsCurrentPage, logsFilterLevel, logsFilterSource, logsFilterSearch, logsFilterFrom, logsFilterTo]);

  const handleClearLogs = async () => {
    if (!currentUser) return;
    if (!window.confirm('Tem certeza de que deseja limpar todos os logs do banco de dados?')) return;
    
    setIsClearingLogs(true);
    try {
      const res = await fetch(`${API_BASE}/logs?requestingUserId=${currentUser.id}`, {
        method: 'DELETE'
      });
      if (!res.ok) throw new Error('Erro ao limpar os logs.');
      setLogs([]);
      setLogsTotalItems(0);
      setLogsTotalPages(1);
      setLogsCurrentPage(1);
    } catch (err: any) {
      alert(err.message || 'Erro de rede.');
    } finally {
      setIsClearingLogs(false);
    }
  };

  const handleLogin = async (e: React.FormEvent) => {
    e.preventDefault();
    setLoginError('');
    if (!emailInput.trim()) {
      setLoginError('Por favor, informe seu e-mail.');
      return;
    }
    if (!passwordInput.trim()) {
      setLoginError('Por favor, informe sua senha.');
      return;
    }

    try {
      const endpoint = isRegisterMode ? 'register' : 'login';
      const bodyPayload = isRegisterMode
        ? { email: emailInput.trim(), password: passwordInput, name: 'System Admin' }
        : { email: emailInput.trim(), password: passwordInput };

      const res = await fetch(`${API_BASE}/auth/${endpoint}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(bodyPayload)
      });

      if (!res.ok) {
        const errorData = await res.json().catch(() => ({}));
        throw new Error(errorData.message || 'Erro na autenticação.');
      }

      const resData = await res.json();
      const user: User = resData.user;
      const token: string = resData.token;

      if (user.role !== 'SystemAdmin') {
        setLoginError('Apenas Administradores do Sistema (SystemAdmin) têm acesso a este painel.');
        return;
      }

      setCurrentUser(user);
      localStorage.setItem('system_admin_user', JSON.stringify(user));
      localStorage.setItem('system_admin_token', token);
    } catch (err: any) {
      setLoginError(err.message || 'Falha ao conectar com o backend. O servidor está rodando?');
    }
  };

  const handleLogout = () => {
    setCurrentUser(null);
    localStorage.removeItem('system_admin_user');
    localStorage.removeItem('system_admin_token');
  };

  const handleSaveUserPermissions = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingUser || !editingUser.id || !currentUser) return;

    try {
      const res = await fetch(`${API_BASE}/auth/update-member-role/${editingUser.id}?requestingUserId=${currentUser.id}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          role: editingUser.role,
          allowedTabs: editingUser.allowedTabs
        })
      });

      if (!res.ok) {
        const errData = await res.json().catch(() => ({}));
        throw new Error(errData.message || 'Falha ao atualizar permissões.');
      }

      // Update local state
      setUsers(prev => prev.map(u => u.id === editingUser.id ? editingUser : u));
      setEditingUser(null);
      fetchData(); // Sync with backend
    } catch (err: any) {
      alert(err.message || 'Erro ao salvar alterações.');
    }
  };

  const handleDeleteUser = async () => {
    if (!deletingUser || !deletingUser.id || !currentUser) return;

    try {
      const res = await fetch(`${API_BASE}/auth/users/${deletingUser.id}?requestingUserId=${currentUser.id}`, {
        method: 'DELETE'
      });

      if (!res.ok) {
        throw new Error('Falha ao excluir usuário.');
      }

      setUsers(prev => prev.filter(u => u.id !== deletingUser.id));
      setDeletingUser(null);
    } catch (err: any) {
      alert(err.message || 'Erro ao excluir.');
    }
  };

  // Toggle tab in allowedTabs array
  const toggleAllowedTab = (tabName: string) => {
    if (!editingUser) return;
    const currentTabs = editingUser.allowedTabs || [];
    const newTabs = currentTabs.includes(tabName)
      ? currentTabs.filter(t => t !== tabName)
      : [...currentTabs, tabName];
    setEditingUser({ ...editingUser, allowedTabs: newTabs });
  };

  // Filter lists
  const filteredUsers = users.filter(u => {
    const matchesSearch = u.name.toLowerCase().includes(searchTerm.toLowerCase()) || 
                          u.email.toLowerCase().includes(searchTerm.toLowerCase());
    const matchesRole = roleFilter === 'all' || u.role === roleFilter;
    const matchesFamily = familyFilter === 'all' || 
                          (familyFilter === 'none' && !u.familyId) ||
                          u.familyId === familyFilter;
    return matchesSearch && matchesRole && matchesFamily;
  });

  // Pagination calculations
  const totalItems = filteredUsers.length;
  const totalPages = Math.ceil(totalItems / itemsPerPage) || 1;
  const startIndex = (currentPage - 1) * itemsPerPage;
  const paginatedUsers = filteredUsers.slice(startIndex, startIndex + itemsPerPage);

  const handlePrevPage = () => {
    if (currentPage > 1) setCurrentPage(currentPage - 1);
  };

  const handleNextPage = () => {
    if (currentPage < totalPages) setCurrentPage(currentPage + 1);
  };

  // Calculations
  const totalUsersCount = users.length;
  const totalFamiliesCount = families.length;
  const totalSystemAdminsCount = users.filter(u => u.role === 'SystemAdmin').length;
  const avgMembersCount = totalFamiliesCount > 0 ? (totalUsersCount / totalFamiliesCount).toFixed(1) : '0';

  if (!currentUser) {
    return (
      <div className="auth-page">
        <div className="auth-card">
          <div className="auth-header">
            <div className="auth-logo">⚜</div>
            <h1 className="auth-title">System Admin</h1>
            <p className="auth-subtitle">Painel de Controle HomeSync</p>
          </div>
          
          <div style={{ display: 'flex', justifyContent: 'space-around', marginBottom: '16px', borderBottom: '1px solid rgba(255,255,255,0.08)', paddingBottom: '10px' }}>
            <button 
              type="button" 
              onClick={() => setIsRegisterMode(false)} 
              style={{ background: 'none', border: 'none', color: !isRegisterMode ? '#f97316' : '#a3a3a3', fontWeight: !isRegisterMode ? 'bold' : 'normal', cursor: 'pointer', fontSize: '1rem' }}
            >
              Login
            </button>
            <button 
              type="button" 
              onClick={() => setIsRegisterMode(true)} 
              style={{ background: 'none', border: 'none', color: isRegisterMode ? '#f97316' : '#a3a3a3', fontWeight: isRegisterMode ? 'bold' : 'normal', cursor: 'pointer', fontSize: '1rem' }}
            >
              Cadastrar-se
            </button>
          </div>

          {loginError && <div className="alert-error">{loginError}</div>}
          <form onSubmit={handleLogin}>
            <div className="form-group" style={{ marginBottom: '16px' }}>
              <label className="form-label" htmlFor="email">E-mail Administrativo</label>
              <input
                id="email"
                type="email"
                className="search-input"
                style={{ paddingLeft: '16px' }}
                placeholder="Ex: lr_fernando@hotmail.com"
                value={emailInput}
                onChange={e => setEmailInput(e.target.value)}
                required
              />
            </div>
            <div className="form-group" style={{ marginBottom: '24px' }}>
              <label className="form-label" htmlFor="password">Senha</label>
              <input
                id="password"
                type="password"
                className="search-input"
                style={{ paddingLeft: '16px' }}
                placeholder="Informe sua senha"
                value={passwordInput}
                onChange={e => setPasswordInput(e.target.value)}
                required
              />
            </div>
            <button type="submit" className="btn btn-primary" style={{ width: '100%', padding: '14px' }}>
              {isRegisterMode ? 'Registrar e Acessar' : 'Acessar Painel'}
            </button>
          </form>
        </div>
      </div>
    );
  }

  return (
    <div className="admin-layout">
      {/* Sidebar - Inspired by print screen */}
      <aside className="sidebar">
        <div className="brand-section">
          <div className="brand-logo" style={{ background: 'linear-gradient(135deg, #f97316, #ea580c)' }}>H</div>
          <div>
            <span className="brand-title" style={{ fontSize: '18px', background: 'none', color: '#fff', WebkitTextFillColor: 'initial' }}>HomeSync</span>
            <div style={{ display: 'flex', alignItems: 'center', gap: '4px', marginTop: '2px' }}>
              <span style={{ width: '8px', height: '8px', borderRadius: '50%', backgroundColor: '#22c55e', display: 'inline-block' }}></span>
              <span style={{ fontSize: '11px', color: '#a3a3a3' }}>{currentUser.email.split('@')[0]}</span>
            </div>
          </div>
        </div>

        <div style={{ fontSize: '11px', fontWeight: 600, color: '#525252', letterSpacing: '1px', textTransform: 'uppercase', marginBottom: '10px' }}>Menu Principal</div>
        <nav className="nav-links">
          <button
            onClick={() => setActiveTab('dashboard')}
            className={`nav-link ${activeTab === 'dashboard' ? 'active' : ''}`}
          >
            📊 Dashboard
          </button>
          <button
            onClick={() => setActiveTab('users')}
            className={`nav-link ${activeTab === 'users' ? 'active' : ''}`}
          >
            👥 Gerenciar Usuários
          </button>
          <button
            onClick={() => setActiveTab('families')}
            className={`nav-link ${activeTab === 'families' ? 'active' : ''}`}
          >
            🏠 Controle de Famílias
          </button>
        </nav>

        <div style={{ fontSize: '11px', fontWeight: 600, color: '#525252', letterSpacing: '1px', textTransform: 'uppercase', marginTop: '20px', marginBottom: '10px' }}>Sistema</div>
        <div className="nav-links" style={{ flexGrow: 0 }}>
          <button
            onClick={() => setActiveTab('logs')}
            className={`nav-link ${activeTab === 'logs' ? 'active' : ''}`}
          >
            📂 Logs de Auditoria
          </button>
          <div className="nav-link" style={{ cursor: 'default', opacity: 0.6 }}>⚙️ Configurações</div>
        </div>

        <div className="user-profile-widget">
          <div className="profile-widget-img" style={{ background: 'linear-gradient(135deg, #f97316, #ea580c)' }}>
            {currentUser.email.substring(0, 2).toUpperCase()}
          </div>
          <div className="profile-widget-info">
            <div className="profile-widget-name">{currentUser.name || currentUser.email}</div>
            <div className="profile-widget-role">Master Admin</div>
          </div>
          <button className="btn-logout" onClick={handleLogout} title="Sair do painel">
            🚪
          </button>
        </div>
      </aside>

      {/* Main Content */}
      <main className="main-content">
        {/* Top Header Bar */}
        <header className="page-header" style={{ borderBottom: '1px solid hsl(var(--border-subtle))', paddingBottom: '20px', marginBottom: '30px' }}>
          <div>
            <h2 className="page-title">
              {activeTab === 'dashboard' && 'Status do Sistema'}
              {activeTab === 'users' && 'Lista de Usuários'}
              {activeTab === 'families' && 'Famílias Registradas'}
              {activeTab === 'logs' && 'Logs de Auditoria & Erros'}
            </h2>
            <p className="page-subtitle">
              {activeTab === 'dashboard' && 'Monitore a integridade, volumes de dados e chaves do banco de dados.'}
              {activeTab === 'users' && 'Visualize permissões, modifique acessos, adicione ou remova permissões de exclusão.'}
              {activeTab === 'families' && 'Controle e gerencie os núcleos de famílias cadastrados e chaves de convite.'}
              {activeTab === 'logs' && 'Audite logs de ações, erros do sistema e logs de travamento/crash do app móvel.'}
            </p>
          </div>
          <div style={{ display: 'flex', gap: '12px' }}>
            {activeTab === 'logs' && (
              <button className="btn btn-danger" onClick={handleClearLogs} disabled={isLoading || isClearingLogs}>
                🗑️ Limpar Logs
              </button>
            )}
            <button className="btn btn-secondary" onClick={fetchData} disabled={isLoading}>
              {isLoading ? 'Sincronizando...' : '🔄 Sincronizar'}
            </button>
          </div>
        </header>

        {errorMsg && <div className="alert-error">{errorMsg}</div>}

        {/* Dashboard Tab */}
        {activeTab === 'dashboard' && (
          <div className="animate-fade-in">
            <div className="stats-grid">
              <div className="stat-card">
                <div className="stat-icon">👥</div>
                <div className="stat-info">
                  <span className="stat-value">{totalUsersCount}</span>
                  <span className="stat-label">Usuários Ativos</span>
                </div>
              </div>
              <div className="stat-card cyan">
                <div className="stat-icon">🏠</div>
                <div className="stat-info">
                  <span className="stat-value">{totalFamiliesCount}</span>
                  <span className="stat-label">Famílias Ativas</span>
                </div>
              </div>
              <div className="stat-card">
                <div className="stat-icon">🛡️</div>
                <div className="stat-info">
                  <span className="stat-value">{totalSystemAdminsCount}</span>
                  <span className="stat-label">Master Admins</span>
                </div>
              </div>
              <div className="stat-card cyan">
                <div className="stat-icon">📈</div>
                <div className="stat-info">
                  <span className="stat-value">{avgMembersCount}</span>
                  <span className="stat-label">Usuários / Família</span>
                </div>
              </div>
            </div>

            <div className="table-container" style={{ padding: '24px' }}>
              <h3 style={{ marginBottom: '16px', fontSize: '18px', fontWeight: 600 }}>Status do Servidor</h3>
              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: '16px' }}>
                <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                  <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>API Endpoint</p>
                  <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '14px' }}>{API_BASE}</p>
                </div>
                <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                  <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>Status da Conexão</p>
                  <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '14px', color: '#22c55e' }}>● Conectado</p>
                </div>
                <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                  <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>Database</p>
                  <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '14px' }}>MongoDB Atlas (users / families)</p>
                </div>
              </div>
            </div>

            {dbStats && (
              <div className="table-container" style={{ padding: '24px', marginTop: '20px' }}>
                <h3 style={{ marginBottom: '16px', fontSize: '18px', fontWeight: 600 }}>📦 Uso de Armazenamento do Banco de Dados</h3>
                
                {dbStats.storageSizeMb / dbStats.storageLimitMb > 0.8 && (
                  <div className="alert-error" style={{ marginBottom: '20px', display: 'flex', alignItems: 'center', gap: '8px' }}>
                    <span>⚠️</span>
                    <span><strong>Atenção:</strong> O uso de armazenamento do banco de dados excedeu 80%! Limite total: {dbStats.storageLimitMb} MB.</span>
                  </div>
                )}

                <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: '16px' }}>
                  <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                    <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>Espaço em Disco Utilizado</p>
                    <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '18px', color: '#f97316' }}>{dbStats.storageSizeMb} MB <span style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>/ {dbStats.storageLimitMb} MB</span></p>
                  </div>
                  <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                    <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>Tamanho dos Dados (Bruto)</p>
                    <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '18px' }}>{dbStats.dataSizeMb} MB</p>
                  </div>
                  <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                    <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>Tamanho dos Índices</p>
                    <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '18px' }}>{dbStats.indexSizeMb} MB</p>
                  </div>
                  <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.03)', padding: '16px', borderRadius: '10px', border: '1px solid hsl(var(--border-subtle))' }}>
                    <p style={{ color: 'hsl(var(--text-muted))', fontSize: '12px' }}>Total de Coleções</p>
                    <p style={{ fontWeight: 600, marginTop: '4px', fontSize: '18px', color: '#22d3ee' }}>{dbStats.collectionsCount}</p>
                  </div>
                </div>
                {dbStats.isFallback && (
                  <p style={{ fontSize: '11px', color: 'hsl(var(--text-muted))', marginTop: '12px', fontStyle: 'italic' }}>* Estatísticas aproximadas exibidas devido a restrições de sandbox do cluster.</p>
                )}
              </div>
            )}
          </div>
        )}

        {/* Users Tab with Premium Table matching the print */}
        {activeTab === 'users' && (
          <div className="table-container animate-fade-in">
            {/* Toolbar - Filters and search mimicking layout */}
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

                <select
                  className="filter-select"
                  value={roleFilter}
                  onChange={e => setRoleFilter(e.target.value)}
                >
                  <option value="all">Filtrar: Todos Cargos</option>
                  <option value="SystemAdmin">SystemAdmin</option>
                  <option value="FamilyAdmin">FamilyAdmin</option>
                  <option value="Member">Member</option>
                </select>

                <select
                  className="filter-select"
                  value={familyFilter}
                  onChange={e => setFamilyFilter(e.target.value)}
                >
                  <option value="all">Filtrar: Todas Famílias</option>
                  <option value="none">Sem Família</option>
                  {families.map(f => (
                    <option key={f.id} value={f.id}>{f.name}</option>
                  ))}
                </select>
              </div>

              <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))', fontWeight: 500 }}>
                Mostrando <strong>{Math.min(totalItems, startIndex + 1)}-{Math.min(totalItems, startIndex + itemsPerPage)}</strong> de <strong>{totalItems}</strong>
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
                  const itemIndex = startIndex + index + 1;
                  return (
                    <tr key={u.id}>
                      <td style={{ color: 'hsl(var(--text-muted))', fontWeight: 600 }}>{itemIndex}</td>
                      <td>
                        <div className="user-cell">
                          <div className="user-avatar" style={{ background: u.role === 'SystemAdmin' ? 'linear-gradient(135deg, #f97316, #ea580c)' : u.role === 'FamilyAdmin' ? 'linear-gradient(135deg, #a78bfa, #7c3aed)' : 'linear-gradient(135deg, #0ea5e9, #0284c7)' }}>
                            {u.name ? u.name.substring(0, 2).toUpperCase() : 'US'}
                          </div>
                          <div>
                            <div className="user-info-name">{u.name || 'Sem Nome'}</div>
                            <div className="user-info-email">{u.email}</div>
                            <div className="user-info-id" style={{ fontSize: '11px', color: 'rgba(255,255,255,0.4)', fontFamily: 'monospace', marginTop: '2px' }}>ID: {u.id}</div>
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
                          {u.allowedTabs && u.allowedTabs.map(tab => (
                            <span key={tab} className="allowed-tab-tag" style={{ fontSize: '10px', padding: '2px 6px', borderRadius: '4px', backgroundColor: 'rgba(255,255,255,0.05)', border: '1px solid rgba(255,255,255,0.1)' }}>
                              {tab === 'recipes' && '🍳 Receitas'}
                              {tab === 'shopping' && '🛒 Compras'}
                              {tab === 'pantry' && '🥫 Dispensa'}
                              {tab === 'diet' && '🥗 Dieta'}
                              {tab === 'dashboard' && '📊 Dashboard'}
                              {tab === 'remove_member' && '❌ Remover'}
                            </span>
                          ))}
                          {(!u.allowedTabs || u.allowedTabs.length === 0) && (
                            <span style={{ fontSize: '11px', color: '#ef4444' }}>Nenhum acesso</span>
                          )}
                        </div>
                      </td>
                      <td>
                        <div className="actions-cell" style={{ justifyContent: 'center' }}>
                          <button
                            className="btn-action"
                            title="Editar Cargo/Abas"
                            onClick={() => setEditingUser({ ...u })}
                            style={{ padding: '6px 10px', fontSize: '14px' }}
                          >
                            ✏️
                          </button>
                          {u.id !== currentUser.id && (
                            <button
                              className="btn-action danger"
                              title="Excluir Usuário"
                              onClick={() => setDeletingUser(u)}
                              style={{ padding: '6px 10px', fontSize: '14px' }}
                            >
                              🗑️
                            </button>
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

            {/* Pagination Controls mimicking the design */}
            <div style={{ padding: '16px 24px', display: 'flex', justifyContent: 'center', alignItems: 'center', gap: '8px', borderTop: '1px solid hsl(var(--border-subtle))' }}>
              <button 
                onClick={handlePrevPage} 
                disabled={currentPage === 1}
                className="btn btn-secondary" 
                style={{ padding: '6px 12px', fontSize: '12px', opacity: currentPage === 1 ? 0.4 : 1 }}
              >
                Anterior
              </button>
              
              <div style={{ display: 'flex', gap: '6px' }}>
                {Array.from({ length: totalPages }, (_, i) => i + 1).map(page => (
                  <button
                    key={page}
                    onClick={() => setCurrentPage(page)}
                    style={{
                      padding: '6px 12px',
                      borderRadius: '6px',
                      border: '1px solid hsl(var(--border-subtle))',
                      fontSize: '12px',
                      fontWeight: 600,
                      cursor: 'pointer',
                      backgroundColor: currentPage === page ? 'hsl(var(--color-primary))' : 'hsl(var(--bg-surface-elevated))',
                      color: '#ffffff',
                      transition: 'all 0.2s'
                    }}
                  >
                    {page}
                  </button>
                ))}
              </div>

              <button 
                onClick={handleNextPage} 
                disabled={currentPage === totalPages}
                className="btn btn-secondary" 
                style={{ padding: '6px 12px', fontSize: '12px', opacity: currentPage === totalPages ? 0.4 : 1 }}
              >
                Próximo
              </button>
            </div>
          </div>
        )}

        {/* Families Tab */}
        {activeTab === 'families' && (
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
                      <td style={{ fontSize: '12px', fontFamily: 'monospace', color: 'hsl(var(--text-muted))' }}>
                        {f.creatorUserId}
                      </td>
                      <td>
                        {f.createdAt ? new Date(f.createdAt).toLocaleDateString('pt-BR') : '-'}
                      </td>
                      <td>
                        <span className="badge member">{memberCount} membro(s)</span>
                      </td>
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
        )}

        {/* Logs Tab */}
        {activeTab === 'logs' && (
          <div className="table-container animate-fade-in">
            <div className="table-header-toolbar" style={{ backgroundColor: 'hsla(224, 18%, 15%, 0.2)' }}>
              <div style={{ display: 'flex', gap: '12px', flexGrow: 1, flexWrap: 'wrap', alignItems: 'center' }}>
                <div className="search-input-wrapper" style={{ minWidth: '280px' }}>
                  <span className="search-icon">🔍</span>
                  <input
                    type="text"
                    className="search-input"
                    placeholder="Buscar nos logs..."
                    value={logsFilterSearch}
                    onChange={e => setLogsFilterSearch(e.target.value)}
                  />
                </div>

                <select
                  className="filter-select"
                  value={logsFilterLevel}
                  onChange={e => setLogsFilterLevel(e.target.value)}
                >
                  <option value="all">Severidade: Todas</option>
                  <option value="Info">Info</option>
                  <option value="Warning">Warning</option>
                  <option value="Error">Error</option>
                  <option value="Fatal">Fatal</option>
                </select>

                <select
                  className="filter-select"
                  value={logsFilterSource}
                  onChange={e => setLogsFilterSource(e.target.value)}
                >
                  <option value="all">Fonte: Todas</option>
                  <option value="Backend">Backend</option>
                  <option value="Frontend-Web">Frontend-Web</option>
                  <option value="Frontend-Mobile">Frontend-Mobile</option>
                </select>

                <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                  <span style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>De:</span>
                  <input
                    type="date"
                    className="filter-select"
                    style={{ padding: '6px 10px', height: 'auto', border: '1px solid hsl(var(--border-subtle))' }}
                    value={logsFilterFrom}
                    onChange={e => setLogsFilterFrom(e.target.value)}
                  />
                </div>

                <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                  <span style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>Até:</span>
                  <input
                    type="date"
                    className="filter-select"
                    style={{ padding: '6px 10px', height: 'auto', border: '1px solid hsl(var(--border-subtle))' }}
                    value={logsFilterTo}
                    onChange={e => setLogsFilterTo(e.target.value)}
                  />
                </div>
              </div>

              <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))', fontWeight: 500 }}>
                Total: <strong>{logsTotalItems}</strong> log(s)
              </div>
            </div>

            <table className="admin-table">
              <thead>
                <tr>
                  <th style={{ width: '180px' }}>Data / Hora</th>
                  <th style={{ width: '100px' }}>Severidade</th>
                  <th style={{ width: '150px' }}>Fonte</th>
                  <th>Mensagem</th>
                  <th style={{ width: '100px', textAlign: 'center' }}>Detalhes</th>
                </tr>
              </thead>
              <tbody>
                {logs.map(log => (
                  <tr key={log.id}>
                    <td style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>
                      {new Date(log.createdAt).toLocaleString('pt-BR')}
                    </td>
                    <td>
                      <span className={`badge ${log.level === 'Fatal' || log.level === 'Error' ? 'system-admin' : log.level === 'Warning' ? 'family-admin' : 'member'}`} style={{ textTransform: 'uppercase', fontSize: '10px' }}>
                        {log.level}
                      </span>
                    </td>
                    <td>
                      <span style={{ fontSize: '12px', fontWeight: 600, color: log.source === 'Backend' ? '#38bdf8' : '#a78bfa' }}>
                        {log.source}
                      </span>
                    </td>
                    <td>
                      <div style={{ maxWidth: '400px', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', fontSize: '13px' }} title={log.message}>
                        {log.message}
                      </div>
                    </td>
                    <td style={{ textAlign: 'center' }}>
                      <button className="btn-action" onClick={() => setSelectedLog(log)} title="Ver Stack Trace" style={{ padding: '4px 8px' }}>
                        🔍
                      </button>
                    </td>
                  </tr>
                ))}
                {logs.length === 0 && (
                  <tr>
                    <td colSpan={5} style={{ textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '40px' }}>
                      Nenhum log encontrado para os filtros selecionados.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>

            {/* Pagination */}
            {logsTotalPages > 1 && (
              <div style={{ padding: '16px 24px', display: 'flex', justifyContent: 'center', alignItems: 'center', gap: '8px', borderTop: '1px solid hsl(var(--border-subtle))' }}>
                <button
                  onClick={() => setLogsCurrentPage(p => Math.max(1, p - 1))}
                  disabled={logsCurrentPage === 1}
                  className="btn btn-secondary"
                  style={{ padding: '6px 12px', fontSize: '12px', opacity: logsCurrentPage === 1 ? 0.4 : 1 }}
                >
                  Anterior
                </button>
                <span style={{ fontSize: '13px' }}>Página {logsCurrentPage} de {logsTotalPages}</span>
                <button
                  onClick={() => setLogsCurrentPage(p => Math.min(logsTotalPages, p + 1))}
                  disabled={logsCurrentPage === logsTotalPages}
                  className="btn btn-secondary"
                  style={{ padding: '6px 12px', fontSize: '12px', opacity: logsCurrentPage === logsTotalPages ? 0.4 : 1 }}
                >
                  Próximo
                </button>
              </div>
            )}
          </div>
        )}
      </main>

      {/* Edit User Modal */}
      {editingUser && (
        <div className="modal-overlay">
          <div className="modal-content">
            <div className="modal-header">
              <h3 className="modal-title">Editar Permissões & Cargos</h3>
              <button className="btn-close-modal" onClick={() => setEditingUser(null)}>✕</button>
            </div>
            <form onSubmit={handleSaveUserPermissions}>
              <div className="modal-body">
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
                  <select
                    id="role-select"
                    className="filter-select"
                    style={{ width: '100%' }}
                    value={editingUser.role}
                    onChange={e => setEditingUser({ ...editingUser, role: e.target.value as any })}
                  >
                    <option value="Member">Membro (Membro da Família)</option>
                    <option value="FamilyAdmin">Admin Família (Administrador da Família)</option>
                    <option value="SystemAdmin">SysAdmin (Administrador Geral)</option>
                  </select>
                </div>

                <div className="form-group">
                  <label className="form-label">Abas Permitidas no Aplicativo</label>
                  <div className="tabs-checkbox-grid" style={{ display: 'grid', gridTemplateColumns: '1fr', gap: '8px', background: 'none', border: 'none', padding: 0 }}>
                    <label className="custom-checkbox-container">
                      <input
                        type="checkbox"
                        checked={editingUser.allowedTabs?.includes('recipes')}
                        onChange={() => toggleAllowedTab('recipes')}
                      />
                      <span className="custom-checkbox-indicator" />
                      <span>🍳 Receitas</span>
                    </label>
                    <label className="custom-checkbox-container">
                      <input
                        type="checkbox"
                        checked={editingUser.allowedTabs?.includes('shopping')}
                        onChange={() => toggleAllowedTab('shopping')}
                      />
                      <span className="custom-checkbox-indicator" />
                      <span>🛒 Compras</span>
                    </label>
                    <label className="custom-checkbox-container">
                      <input
                        type="checkbox"
                        checked={editingUser.allowedTabs?.includes('pantry')}
                        onChange={() => toggleAllowedTab('pantry')}
                      />
                      <span className="custom-checkbox-indicator" />
                      <span>🥫 Dispensa</span>
                    </label>
                    <label className="custom-checkbox-container">
                      <input
                        type="checkbox"
                        checked={editingUser.allowedTabs?.includes('diet')}
                        onChange={() => toggleAllowedTab('diet')}
                      />
                      <span className="custom-checkbox-indicator" />
                      <span>🥗 Dieta</span>
                    </label>
                    <label className="custom-checkbox-container">
                      <input
                        type="checkbox"
                        checked={editingUser.allowedTabs?.includes('dashboard')}
                        onChange={() => toggleAllowedTab('dashboard')}
                      />
                      <span className="custom-checkbox-indicator" />
                      <span>📊 Dashboard</span>
                    </label>
                    <label className="custom-checkbox-container">
                      <input
                        type="checkbox"
                        checked={editingUser.allowedTabs?.includes('remove_member')}
                        onChange={() => toggleAllowedTab('remove_member')}
                      />
                      <span className="custom-checkbox-indicator" />
                      <span>❌ Remover Membros (Familiar)</span>
                    </label>
                  </div>
                </div>
              </div>
              <div className="modal-footer">
                <button type="button" className="btn btn-secondary" onClick={() => setEditingUser(null)}>
                  Cancelar
                </button>
                <button type="submit" className="btn btn-primary">
                  Salvar Alterações
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Delete User Safety Confirmation Modal */}
      {deletingUser && (
        <div className="modal-overlay">
          <div className="modal-content" style={{ maxWidth: '450px' }}>
            <div className="modal-header">
              <h3 className="modal-title" style={{ color: '#ef4444' }}>⚠️ Confirmar Exclusão</h3>
              <button className="btn-close-modal" onClick={() => setDeletingUser(null)}>✕</button>
            </div>
            <div className="modal-body">
              <p>Tem certeza que deseja excluir o usuário <strong>{deletingUser.name || 'Sem Nome'}</strong> ({deletingUser.email})?</p>
              <p style={{ color: 'hsl(var(--text-muted))', fontSize: '13px' }}>
                Esta ação é permanente e removerá o registro do usuário de toda a base de dados.
              </p>
            </div>
            <div className="modal-footer">
              <button type="button" className="btn btn-secondary" onClick={() => setDeletingUser(null)}>
                Cancelar
              </button>
              <button type="button" className="btn btn-danger" onClick={handleDeleteUser}>
                Sim, Excluir Usuário
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Log Detail Modal */}
      {selectedLog && (
        <div className="modal-overlay" style={{ display: 'flex' }}>
          <div className="modal-content" style={{ maxWidth: '800px', width: '90%' }}>
            <div className="modal-header">
              <h3 className="modal-title">Detalhes do Log de Erro</h3>
              <button className="btn-close-modal" onClick={() => setSelectedLog(null)}>✕</button>
            </div>
            <div className="modal-body" style={{ maxHeight: '70vh', overflowY: 'auto', textAlign: 'left' }}>
              <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: '16px', marginBottom: '20px', borderBottom: '1px solid rgba(255,255,255,0.08)', paddingBottom: '16px' }}>
                <div>
                  <div style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>Data / Hora</div>
                  <div style={{ fontWeight: 600 }}>{new Date(selectedLog.createdAt).toLocaleString('pt-BR')}</div>
                </div>
                <div>
                  <div style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>Severidade / Fonte</div>
                  <div>
                    <span className="badge system-admin" style={{ marginRight: '8px' }}>{selectedLog.level}</span>
                    <span style={{ fontWeight: 600 }}>{selectedLog.source}</span>
                  </div>
                </div>
                {selectedLog.requestMethod && (
                  <div>
                    <div style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>Requisição HTTP</div>
                    <div style={{ fontWeight: 600, color: '#22d3ee' }}>{selectedLog.requestMethod} {selectedLog.requestPath}</div>
                  </div>
                )}
                {selectedLog.userEmail && (
                  <div>
                    <div style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>Usuário</div>
                    <div style={{ fontWeight: 600 }}>{selectedLog.userEmail} ({selectedLog.userId})</div>
                  </div>
                )}
                {selectedLog.deviceDetails && (
                  <div style={{ gridColumn: 'span 2' }}>
                    <div style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>Dispositivo / Resolução</div>
                    <div style={{ fontFamily: 'monospace', fontSize: '12px', backgroundColor: 'rgba(0,0,0,0.2)', padding: '8px', borderRadius: '4px' }}>{selectedLog.deviceDetails}</div>
                  </div>
                )}
                {selectedLog.userAgent && (
                  <div style={{ gridColumn: 'span 2' }}>
                    <div style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>User Agent</div>
                    <div style={{ fontFamily: 'monospace', fontSize: '11px', backgroundColor: 'rgba(0,0,0,0.2)', padding: '8px', borderRadius: '4px', wordBreak: 'break-all' }}>{selectedLog.userAgent}</div>
                  </div>
                )}
              </div>

              <div>
                <div style={{ fontSize: '14px', fontWeight: 700, marginBottom: '6px' }}>Mensagem:</div>
                <div style={{ backgroundColor: 'rgba(239, 68, 68, 0.05)', borderLeft: '4px solid #ef4444', padding: '12px', borderRadius: '4px', fontFamily: 'monospace', fontSize: '13px', marginBottom: '20px', color: '#fca5a5' }}>
                  {selectedLog.message}
                </div>
              </div>

              {selectedLog.stackTrace && (
                <div>
                  <div style={{ fontSize: '14px', fontWeight: 700, marginBottom: '6px' }}>Stack Trace / Localização:</div>
                  <pre style={{ backgroundColor: 'rgba(0, 0, 0, 0.4)', padding: '16px', borderRadius: '6px', fontFamily: 'Consolas, monospace', fontSize: '12px', overflowX: 'auto', whiteSpace: 'pre-wrap', border: '1px solid rgba(255,255,255,0.05)', color: '#e5e7eb', maxHeight: '250px' }}>
                    {selectedLog.stackTrace}
                  </pre>
                </div>
              )}
            </div>
            <div className="modal-footer">
              <button type="button" className="btn btn-secondary" onClick={() => setSelectedLog(null)}>
                Fechar
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
