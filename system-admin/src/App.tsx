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
  const [activeTab, setActiveTab] = useState<'dashboard' | 'users' | 'families' | 'logs' | 'database' | 'issues'>('users'); // Start directly at users to show table
  const [isRegisterMode, setIsRegisterMode] = useState(false);

  // GitHub Issues States
  const [githubIssues, setGithubIssues] = useState<any[]>([]);
  const [isIssuesLoading, setIsIssuesLoading] = useState(false);
  const [selectedIssue, setSelectedIssue] = useState<any | null>(null);
  const [issueTimeline, setIssueTimeline] = useState<any[]>([]);
  const [isTimelineLoading, setIsTimelineLoading] = useState(false);
  const [isClosingIssue, setIsClosingIssue] = useState(false);
  const [isReopeningIssue, setIsReopeningIssue] = useState(false);

  // Issues Filters & Comments Drawer States
  const [issuesSearch, setIssuesSearch] = useState('');
  const [issuesStatusFilter, setIssuesStatusFilter] = useState<'all' | 'open' | 'closed'>('all');
  const [issuesLabelFilter, setIssuesLabelFilter] = useState('all');
  const [isCommentsOpen, setIsCommentsOpen] = useState(false);
  const [isCommentsMaximized, setIsCommentsMaximized] = useState(false);
  const [issueComments, setIssueComments] = useState<any[]>([]);
  const [isCommentsLoading, setIsCommentsLoading] = useState(false);
  const [newCommentText, setNewCommentText] = useState('');
  const [isSubmittingComment, setIsSubmittingComment] = useState(false);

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

  // Bug Report states
  const [isBugReportOpen, setIsBugReportOpen] = useState(false);
  const [bugTitle, setBugTitle] = useState('');
  const [bugDescription, setBugDescription] = useState('');
  const [bugLogId, setBugLogId] = useState<string | null>(null);
  const [isSendingBugReport, setIsSendingBugReport] = useState(false);
  const [bugReportResult, setBugReportResult] = useState<{ success: boolean; message: string; issueUrl?: string; issueNumber?: number } | null>(null);

  // Database Manager states
  const [collections, setCollections] = useState<string[]>([]);
  const [selectedCollection, setSelectedCollection] = useState<string>('');
  const [collectionData, setCollectionData] = useState<any[]>([]);
  const [dbPage, setDbPage] = useState(1);
  const [dbTotalPages, setDbTotalPages] = useState(1);
  const [dbTotalItems, setDbTotalItems] = useState(0);
  const [isDbLoading, setIsDbLoading] = useState(false);
  const [selectedDbDoc, setSelectedDbDoc] = useState<any>(null);

  // Recent logs state for Bug Report modal dropdown picker
  const [recentErrorLogs, setRecentErrorLogs] = useState<SystemLog[]>([]);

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
      if (activeTab === 'issues') {
        await fetchIssues();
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

  const fetchCollections = async () => {
    if (!currentUser) return;
    try {
      const res = await fetch(`${API_BASE}/logs/db-collections?requestingUserId=${currentUser.id}`);
      if (!res.ok) throw new Error('Não foi possível carregar as coleções.');
      const data = await res.json();
      setCollections(data);
      if (data.length > 0 && !selectedCollection) {
        setSelectedCollection(data[0]);
      }
    } catch (err: any) {
      setErrorMsg(err.message || 'Erro ao carregar coleções.');
    }
  };

  const fetchCollectionData = async (collName: string, pageNum: number) => {
    if (!currentUser || !collName) return;
    setIsDbLoading(true);
    try {
      const res = await fetch(`${API_BASE}/logs/db-collections/${collName}?requestingUserId=${currentUser.id}&page=${pageNum}&pageSize=10`);
      if (!res.ok) throw new Error('Não foi possível carregar os registros.');
      const data = await res.json();
      setCollectionData(data.items || []);
      setDbTotalPages(data.totalPages || 1);
      setDbTotalItems(data.totalItems || 0);
    } catch (err: any) {
      setErrorMsg(err.message || 'Erro ao carregar registros.');
    } finally {
      setIsDbLoading(false);
    }
  };

  const fetchRecentErrorLogs = async () => {
    if (!currentUser) return;
    try {
      const res = await fetch(`${API_BASE}/logs?requestingUserId=${currentUser.id}&level=all&pageSize=30`);
      if (res.ok) {
        const data = await res.json();
        setRecentErrorLogs(data.logs || []);
      }
    } catch (e) {
      // Silent error
    }
  };

  const fetchIssues = async () => {
    if (!currentUser) return;
    setIsIssuesLoading(true);
    setErrorMsg('');
    try {
      const res = await fetch(`${API_BASE}/logs/github-issues?requestingUserId=${currentUser.id}`);
      if (!res.ok) throw new Error('Não foi possível carregar as issues do GitHub.');
      const data = await res.json();
      setGithubIssues(data);
    } catch (err: any) {
      setErrorMsg(err.message || 'Erro ao buscar issues.');
    } finally {
      setIsIssuesLoading(false);
    }
  };

  const fetchIssueTimeline = async (issueNumber: number) => {
    if (!currentUser) return;
    setIsTimelineLoading(true);
    try {
      const res = await fetch(`${API_BASE}/logs/github-issues/${issueNumber}/timeline?requestingUserId=${currentUser.id}`);
      if (!res.ok) throw new Error('Não foi possível carregar a linha do tempo da issue.');
      const data = await res.json();
      setIssueTimeline(data);
    } catch (err: any) {
      console.error('Erro ao buscar timeline:', err);
    } finally {
      setIsTimelineLoading(false);
    }
  };

  const handleCloseIssue = async (issueNumber: number, reason: string = 'completed') => {
    if (!currentUser) return;
    setIsClosingIssue(true);
    try {
      const res = await fetch(`${API_BASE}/logs/github-issues/${issueNumber}/close?stateReason=${reason}&requestingUserId=${currentUser.id}`, {
        method: 'PATCH'
      });
      if (!res.ok) throw new Error('Erro ao fechar a issue.');
      await res.json();
      
      // Update local issues list state
      setGithubIssues(prev => prev.map(issue => 
        issue.number === issueNumber ? { ...issue, state: 'closed', state_reason: reason } : issue
      ));
      
      if (selectedIssue && selectedIssue.number === issueNumber) {
        setSelectedIssue((prev: any) => ({ ...prev, state: 'closed', state_reason: reason }));
      }
      
      // Reload timeline
      await fetchIssueTimeline(issueNumber);
    } catch (err: any) {
      setErrorMsg(err.message || 'Erro ao fechar issue.');
    } finally {
      setIsClosingIssue(false);
    }
  };

  const handleReopenIssue = async (issueNumber: number) => {
    if (!currentUser) return;
    setIsReopeningIssue(true);
    try {
      const res = await fetch(`${API_BASE}/logs/github-issues/${issueNumber}/reopen?requestingUserId=${currentUser.id}`, {
        method: 'PATCH'
      });
      if (!res.ok) throw new Error('Erro ao reabrir a issue.');
      await res.json();
      
      // Update local issues list state
      setGithubIssues(prev => prev.map(issue => 
        issue.number === issueNumber ? { ...issue, state: 'open', state_reason: null } : issue
      ));
      
      if (selectedIssue && selectedIssue.number === issueNumber) {
        setSelectedIssue((prev: any) => ({ ...prev, state: 'open', state_reason: null }));
      }
      
      // Reload timeline
      await fetchIssueTimeline(issueNumber);
    } catch (err: any) {
      setErrorMsg(err.message || 'Erro ao reabrir issue.');
    } finally {
      setIsReopeningIssue(false);
    }
  };

  const fetchComments = async (issueNumber: number) => {
    if (!currentUser) return;
    setIsCommentsLoading(true);
    try {
      const res = await fetch(`${API_BASE}/logs/github-issues/${issueNumber}/comments?requestingUserId=${currentUser.id}`);
      if (!res.ok) throw new Error('Não foi possível carregar os comentários.');
      const data = await res.json();
      setIssueComments(data);
    } catch (err: any) {
      console.error('Erro ao buscar comentários:', err);
    } finally {
      setIsCommentsLoading(false);
    }
  };

  const handleAddComment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!currentUser || !selectedIssue || !newCommentText.trim() || isSubmittingComment) return;

    setIsSubmittingComment(true);
    try {
      const res = await fetch(`${API_BASE}/logs/github-issues/${selectedIssue.number}/comments?requestingUserId=${currentUser.id}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ body: newCommentText.trim() })
      });

      if (!res.ok) throw new Error('Erro ao publicar comentário.');
      const newComment = await res.json();

      setIssueComments(prev => [...prev, newComment]);
      setNewCommentText('');
    } catch (err: any) {
      alert(err.message || 'Erro ao enviar comentário.');
    } finally {
      setIsSubmittingComment(false);
    }
  };

  useEffect(() => {
    if (currentUser && activeTab === 'issues') {
      fetchIssues();
    }
  }, [currentUser, activeTab]);

  useEffect(() => {
    if (currentUser && activeTab === 'database') {
      fetchCollections();
    }
  }, [currentUser, activeTab]);

  useEffect(() => {
    if (currentUser && activeTab === 'database' && selectedCollection) {
      fetchCollectionData(selectedCollection, dbPage);
    }
  }, [currentUser, activeTab, selectedCollection, dbPage]);

  useEffect(() => {
    if (currentUser && isBugReportOpen) {
      fetchRecentErrorLogs();
    }
  }, [currentUser, isBugReportOpen]);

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

  const handleSendBugReport = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!bugTitle.trim() || !currentUser) return;
    setIsSendingBugReport(true);
    setBugReportResult(null);

    try {
      const res = await fetch(`${API_BASE}/logs/report-bug?requestingUserId=${currentUser.id}`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          title: bugTitle.trim(),
          description: bugDescription,
          logId: bugLogId
        })
      });

      const data = await res.json();
      if (!res.ok) {
        throw new Error(data.message || 'Erro ao enviar relato de bug.');
      }

      setBugReportResult({
        success: true,
        message: data.message,
        issueUrl: data.issueUrl,
        issueNumber: data.issueNumber
      });
    } catch (err: any) {
      setBugReportResult({
        success: false,
        message: err.message || 'Erro de conexão.'
      });
    } finally {
      setIsSendingBugReport(false);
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
          <button
            onClick={() => {
              setActiveTab('database');
              setDbPage(1);
            }}
            className={`nav-link ${activeTab === 'database' ? 'active' : ''}`}
          >
            🗄️ Database Manager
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
          <button
            onClick={() => setActiveTab('issues')}
            className={`nav-link ${activeTab === 'issues' ? 'active' : ''}`}
          >
            🐛 GitHub Issues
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
              {activeTab === 'database' && 'Database Manager'}
              {activeTab === 'issues' && 'GitHub Issues'}
            </h2>
            <p className="page-subtitle">
              {activeTab === 'dashboard' && 'Monitore a integridade, volumes de dados e chaves do banco de dados.'}
              {activeTab === 'users' && 'Visualize permissões, modifique acessos, adicione ou remova permissões de exclusão.'}
              {activeTab === 'families' && 'Controle e gerencie os núcleos de famílias cadastrados e chaves de convite.'}
              {activeTab === 'logs' && 'Audite logs de ações, erros do sistema e logs de travamento/crash do app móvel.'}
              {activeTab === 'database' && 'Gerencie e inspecione as coleções brutas do MongoDB.'}
              {activeTab === 'issues' && 'Visualize, gerencie, acompanhe commits/branches e finalize tarefas do repositório.'}
            </p>
          </div>
          <div style={{ display: 'flex', gap: '12px' }}>
            <button className="btn btn-primary" onClick={() => {
              setBugTitle('');
              setBugDescription('');
              setBugLogId(null);
              setBugReportResult(null);
              setIsBugReportOpen(true);
            }} style={{ backgroundColor: '#ea580c', borderColor: '#ea580c', display: 'flex', alignItems: 'center', gap: '6px' }}>
              <span>🐛</span> Reportar Bug
            </button>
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

        {/* Database Manager Tab */}
        {activeTab === 'database' && (
          <div className="animate-fade-in" style={{ display: 'flex', gap: '24px', minHeight: '60vh', flexWrap: 'wrap' }}>
            {/* Left Sidebar: Collections list */}
            <div style={{ flex: '1 1 250px', backgroundColor: 'hsla(220, 20%, 98%, 0.02)', border: '1px solid hsl(var(--border-subtle))', borderRadius: '12px', padding: '16px' }}>
              <h3 style={{ fontSize: '15px', fontWeight: 600, marginBottom: '12px', color: 'hsl(var(--text-muted))', textTransform: 'uppercase', letterSpacing: '0.5px' }}>
                🗄️ Tabelas PostgreSQL
              </h3>
              <div style={{ display: 'flex', flexDirection: 'column', gap: '6px' }}>
                {collections.map(collName => (
                  <button
                    key={collName}
                    onClick={() => {
                      setSelectedCollection(collName);
                      setDbPage(1);
                    }}
                    style={{
                      textAlign: 'left',
                      padding: '10px 14px',
                      borderRadius: '8px',
                      border: 'none',
                      backgroundColor: selectedCollection === collName ? 'hsla(24, 95%, 53%, 0.15)' : 'transparent',
                      color: selectedCollection === collName ? '#f97316' : 'inherit',
                      fontWeight: selectedCollection === collName ? 600 : 500,
                      cursor: 'pointer',
                      transition: 'all 0.2s',
                      display: 'flex',
                      alignItems: 'center',
                      justifyContent: 'space-between'
                    }}
                  >
                    <span>📄 {collName}</span>
                    <span style={{ fontSize: '11px', opacity: 0.6 }}>➔</span>
                  </button>
                ))}
                {collections.length === 0 && (
                  <p style={{ fontSize: '13px', color: 'hsl(var(--text-dim))', fontStyle: 'italic' }}>Carregando tabelas...</p>
                )}
              </div>
            </div>

            {/* Right Side: Data view */}
            <div className="table-container" style={{ flex: '3 1 600px', display: 'flex', flexDirection: 'column' }}>
              <div className="table-header-toolbar" style={{ backgroundColor: 'hsla(224, 18%, 15%, 0.2)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                <div style={{ fontWeight: 600, fontSize: '15px' }}>
                  Tabela: <code style={{ color: '#22d3ee', fontSize: '16px' }}>{selectedCollection || 'Nenhuma'}</code>
                </div>
                <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))' }}>
                  Total de registros: <strong>{dbTotalItems}</strong>
                </div>
              </div>

              {isDbLoading ? (
                <div style={{ padding: '60px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>
                  <div className="spinner" style={{ border: '4px solid rgba(255,255,255,0.1)', width: '36px', height: '36px', borderRadius: '50%', borderLeftColor: '#f97316', animation: 'spin 1s linear infinite', margin: '0 auto 12px auto' }}></div>
                  Carregando registros...
                </div>
              ) : (
                <>
                  <div style={{ overflowX: 'auto', width: '100%' }}>
                    <table className="admin-table">
                      <thead>
                        <tr>
                          <th style={{ width: '80px' }}>Index</th>
                          <th style={{ width: '220px' }}>ID do Registro</th>
                          <th>Resumo dos Dados</th>
                          <th style={{ width: '120px', textAlign: 'center' }}>Ações</th>
                        </tr>
                      </thead>
                      <tbody>
                        {collectionData.map((doc, idx) => {
                          const docId = doc._id?.$oid || doc._id || doc.Id || doc.id || 'N/A';
                          
                          // Criar um resumo descritivo excluindo id e campos gigantes
                          const summaryFields = Object.entries(doc)
                            .filter(([k]) => k !== '_id' && k !== 'id' && k !== 'passwordHash' && k !== 'stackTrace')
                            .slice(0, 4)
                            .map(([k, v]) => {
                              const valStr = typeof v === 'object' ? JSON.stringify(v) : String(v);
                              const truncatedVal = valStr.length > 30 ? valStr.substring(0, 30) + '...' : valStr;
                              return `${k}: ${truncatedVal}`;
                            })
                            .join(' | ');

                          return (
                            <tr key={docId}>
                              <td style={{ color: 'hsl(var(--text-muted))', fontWeight: 600 }}>
                                {(dbPage - 1) * 10 + idx + 1}
                              </td>
                              <td>
                                <code style={{ fontSize: '12px', color: '#a78bfa', fontFamily: 'monospace' }}>{docId}</code>
                              </td>
                              <td>
                                <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))', maxWidth: '450px', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={summaryFields}>
                                  {summaryFields || <span style={{ fontStyle: 'italic', opacity: 0.5 }}>Registro vazio</span>}
                                </div>
                              </td>
                              <td style={{ textAlign: 'center' }}>
                                <button
                                  className="btn-action"
                                  title="Ver JSON Completo"
                                  onClick={() => setSelectedDbDoc(doc)}
                                  style={{ padding: '6px 12px', fontSize: '13px', display: 'inline-flex', alignItems: 'center', gap: '4px' }}
                                >
                                  <span>🔍</span> Exibir
                                </button>
                              </td>
                            </tr>
                          );
                        })}
                        {collectionData.length === 0 && (
                          <tr>
                            <td colSpan={4} style={{ textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '40px' }}>
                              Nenhum registro encontrado nesta tabela.
                            </td>
                          </tr>
                        )}
                      </tbody>
                    </table>
                  </div>

                  {/* Pagination */}
                  {dbTotalPages > 1 && (
                    <div style={{ padding: '16px 24px', display: 'flex', justifyContent: 'center', alignItems: 'center', gap: '8px', borderTop: '1px solid hsl(var(--border-subtle))' }}>
                      <button
                        onClick={() => setDbPage(p => Math.max(1, p - 1))}
                        disabled={dbPage === 1}
                        className="btn btn-secondary"
                        style={{ padding: '6px 12px', fontSize: '12px', opacity: dbPage === 1 ? 0.4 : 1 }}
                      >
                        Anterior
                      </button>
                      <span style={{ fontSize: '13px' }}>Página {dbPage} de {dbTotalPages}</span>
                      <button
                        onClick={() => setDbPage(p => Math.min(dbTotalPages, p + 1))}
                        disabled={dbPage === dbTotalPages}
                        className="btn btn-secondary"
                        style={{ padding: '6px 12px', fontSize: '12px', opacity: dbPage === dbTotalPages ? 0.4 : 1 }}
                      >
                        Próximo
                      </button>
                    </div>
                  )}
                </>
              )}
            </div>
          </div>
        )}

        {/* GitHub Issues Tab */}
        {activeTab === 'issues' && (() => {
          // Extract dynamic labels from issues
          const allLabelsSet = new Set<string>();
          githubIssues.forEach(issue => {
            issue.labels?.forEach((l: any) => allLabelsSet.add(l.name));
          });
          const labelList = Array.from(allLabelsSet);

          // Apply filters
          const filteredIssues = githubIssues.filter(issue => {
            const matchesSearch = 
              issue.title?.toLowerCase().includes(issuesSearch.toLowerCase()) || 
              (issue.body && issue.body.toLowerCase().includes(issuesSearch.toLowerCase())) ||
              String(issue.number).includes(issuesSearch);
            
            const matchesStatus = 
              issuesStatusFilter === 'all' || 
              issue.state === issuesStatusFilter;
            
            const matchesLabel = 
              issuesLabelFilter === 'all' || 
              (issue.labels && issue.labels.some((l: any) => l.name === issuesLabelFilter));

            return matchesSearch && matchesStatus && matchesLabel;
          });

          return (
            <div className="animate-fade-in" style={{ display: 'flex', gap: '24px', minHeight: '65vh', flexWrap: 'wrap', alignItems: 'stretch', position: 'relative' }}>
              
              {/* Left Side: Issues List & Filters */}
              <div className="table-container" style={{ flex: '1 1 380px', display: 'flex', flexDirection: 'column', maxHeight: '75vh', overflowY: 'auto' }}>
                <div className="table-header-toolbar" style={{ backgroundColor: 'hsla(224, 18%, 15%, 0.2)', padding: '16px', display: 'flex', flexDirection: 'column', gap: '12px' }}>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                    <span style={{ fontWeight: 600, fontSize: '15px' }}>📋 Tarefas e Issues ({filteredIssues.length})</span>
                  </div>
                  
                  {/* Filters UI */}
                  <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
                    <input 
                      type="text" 
                      placeholder="Buscar por título, desc. ou #..." 
                      value={issuesSearch} 
                      onChange={e => setIssuesSearch(e.target.value)}
                      style={{
                        padding: '8px 12px',
                        borderRadius: '6px',
                        border: '1px solid hsla(0,0%,100%,0.1)',
                        backgroundColor: 'hsla(0,0%,0%,0.2)',
                        color: '#fff',
                        fontSize: '13px',
                        outline: 'none'
                      }}
                    />
                    <div style={{ display: 'flex', gap: '8px' }}>
                      <select
                        value={issuesStatusFilter}
                        onChange={e => setIssuesStatusFilter(e.target.value as any)}
                        style={{
                          flex: 1,
                          padding: '6px 10px',
                          borderRadius: '6px',
                          border: '1px solid hsla(0,0%,100%,0.1)',
                          backgroundColor: 'hsla(0,0%,0%,0.2)',
                          color: '#fff',
                          fontSize: '12px',
                          cursor: 'pointer'
                        }}
                      >
                        <option value="all">Todos Status</option>
                        <option value="open">Abertas (Open)</option>
                        <option value="closed">Fechadas (Closed)</option>
                      </select>
                      <select
                        value={issuesLabelFilter}
                        onChange={e => setIssuesLabelFilter(e.target.value)}
                        style={{
                          flex: 1,
                          padding: '6px 10px',
                          borderRadius: '6px',
                          border: '1px solid hsla(0,0%,100%,0.1)',
                          backgroundColor: 'hsla(0,0%,0%,0.2)',
                          color: '#fff',
                          fontSize: '12px',
                          cursor: 'pointer'
                        }}
                      >
                        <option value="all">Todas Labels</option>
                        {labelList.map(lbl => (
                          <option key={lbl} value={lbl}>{lbl}</option>
                        ))}
                      </select>
                    </div>
                  </div>
                </div>
                
                {isIssuesLoading ? (
                  <div style={{ padding: '40px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>
                    <div className="spinner" style={{ border: '4px solid rgba(255,255,255,0.1)', width: '32px', height: '32px', borderRadius: '50%', borderLeftColor: '#f97316', animation: 'spin 1s linear infinite', margin: '0 auto 12px auto' }}></div>
                    Sincronizando com GitHub...
                  </div>
                ) : (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: '1px', backgroundColor: 'hsl(var(--border-subtle))' }}>
                    {filteredIssues.map(issue => {
                      const isSelected = selectedIssue?.number === issue.number;
                      const dateStr = new Date(issue.created_at).toLocaleDateString('pt-BR');
                      return (
                        <div
                          key={issue.number}
                          onClick={() => {
                            setSelectedIssue(issue);
                            fetchIssueTimeline(issue.number);
                            // Close comments drawer when switching issues
                            setIsCommentsOpen(false);
                          }}
                          style={{
                            padding: '16px',
                            backgroundColor: isSelected ? 'hsla(24, 95%, 53%, 0.08)' : 'hsla(224, 15%, 12%, 0.4)',
                            borderLeft: isSelected ? '4px solid #f97316' : '4px solid transparent',
                            cursor: 'pointer',
                            transition: 'all 0.2s',
                            display: 'flex',
                            flexDirection: 'column',
                            gap: '8px'
                          }}
                        >
                          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '10px' }}>
                            <span style={{ fontSize: '14px', fontWeight: 600, color: isSelected ? '#f97316' : 'hsl(var(--text-primary))', lineHeight: '1.3' }}>
                              #{issue.number} - {issue.title}
                            </span>
                            <span className={`badge ${issue.state === 'open' ? 'member' : 'system-admin'}`} style={{ fontSize: '9px', textTransform: 'uppercase', padding: '2px 6px' }}>
                              {issue.state}
                            </span>
                          </div>

                          <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px' }}>
                            {issue.labels?.map((label: any) => (
                              <span 
                                key={label.name} 
                                style={{ 
                                  fontSize: '10px', 
                                  padding: '1px 6px', 
                                  borderRadius: '4px', 
                                  border: '1px solid hsla(0,0%,100%,0.08)',
                                  backgroundColor: `#${label.color}18`, 
                                  color: `#${label.color}`,
                                  fontWeight: 500
                                }}
                              >
                                {label.name}
                              </span>
                            ))}
                          </div>

                          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', fontSize: '11px', color: 'hsl(var(--text-muted))', marginTop: '4px' }}>
                            <span>Criado em: {dateStr}</span>
                            {issue.assignee && (
                              <div style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
                                <img 
                                  src={issue.assignee.avatar_url} 
                                  alt={issue.assignee.login} 
                                  style={{ width: '16px', height: '16px', borderRadius: '50%', border: '1px solid rgba(255,255,255,0.2)' }} 
                                />
                                <span>{issue.assignee.login}</span>
                              </div>
                            )}
                          </div>
                        </div>
                      );
                    })}
                    {filteredIssues.length === 0 && (
                      <div style={{ padding: '40px', textAlign: 'center', color: 'hsl(var(--text-dim))', backgroundColor: 'hsla(224, 15%, 12%, 0.4)' }}>
                        Nenhuma issue encontrada com os filtros selecionados.
                      </div>
                    )}
                  </div>
                )}
              </div>

              {/* Right Side: Issue Details Panel */}
              <div className="table-container" style={{ flex: '2 1 500px', padding: '24px', display: 'flex', flexDirection: 'column', gap: '20px', minHeight: '60vh', maxHeight: '75vh', position: 'relative', overflow: 'hidden' }}>
                {selectedIssue ? (
                  <div style={{ display: 'flex', flexDirection: 'column', gap: '20px', flex: 1, overflowY: 'auto', paddingRight: '8px' }}>
                    
                    {/* Title and State Action */}
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: '16px', borderBottom: '1px solid hsl(var(--border-subtle))', paddingBottom: '16px' }}>
                      <div style={{ flex: 1, minWidth: '200px' }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: '8px', marginBottom: '4px' }}>
                          <span style={{ fontSize: '12px', color: 'hsl(var(--text-muted))', fontFamily: 'monospace' }}>ISSUE #{selectedIssue.number}</span>
                          <span className={`badge ${selectedIssue.state === 'open' ? 'member' : 'system-admin'}`} style={{ textTransform: 'uppercase', fontSize: '10px' }}>
                            {selectedIssue.state}
                          </span>
                          {selectedIssue.state_reason && (
                            <span style={{ fontSize: '11px', color: 'hsl(var(--text-muted))', fontStyle: 'italic' }}>
                              ({selectedIssue.state_reason})
                            </span>
                          )}
                        </div>
                        <h3 style={{ fontSize: '20px', fontWeight: 700, color: 'hsl(var(--text-primary))' }}>{selectedIssue.title}</h3>
                      </div>

                      <div style={{ display: 'flex', gap: '8px', alignItems: 'center' }}>
                        <button
                          className="btn btn-secondary"
                          onClick={() => {
                            if (!isCommentsOpen) {
                              fetchComments(selectedIssue.number);
                            }
                            setIsCommentsOpen(!isCommentsOpen);
                          }}
                          style={{
                            fontSize: '13px',
                            padding: '6px 12px',
                            display: 'flex',
                            alignItems: 'center',
                            gap: '6px',
                            backgroundColor: isCommentsOpen ? 'hsla(24, 95%, 53%, 0.15)' : 'transparent',
                            color: isCommentsOpen ? '#f97316' : 'inherit',
                            borderColor: isCommentsOpen ? '#f97316' : 'hsl(var(--border-subtle))'
                          }}
                        >
                          💬 Comentários {selectedIssue.comments !== undefined ? `(${selectedIssue.comments})` : ''}
                        </button>

                        {selectedIssue.state === 'open' ? (
                          <>
                            <button
                              className="btn btn-primary"
                              onClick={() => handleCloseIssue(selectedIssue.number, 'completed')}
                              disabled={isClosingIssue}
                              style={{ backgroundColor: '#10b981', borderColor: '#10b981', fontSize: '13px', padding: '6px 12px' }}
                            >
                              {isClosingIssue ? 'Processando...' : '✓ Concluída'}
                            </button>
                            <button
                              className="btn btn-secondary"
                              onClick={() => handleCloseIssue(selectedIssue.number, 'not_planned')}
                              disabled={isClosingIssue}
                              style={{ fontSize: '13px', padding: '6px 12px' }}
                            >
                              Ignorar
                            </button>
                          </>
                        ) : (
                          <button
                            className="btn btn-primary"
                            onClick={() => handleReopenIssue(selectedIssue.number)}
                            disabled={isReopeningIssue}
                            style={{ backgroundColor: '#f97316', borderColor: '#f97316', fontSize: '13px', padding: '6px 12px' }}
                          >
                            {isReopeningIssue ? 'Processando...' : '↺ Reabrir Issue'}
                          </button>
                        )}
                      </div>
                    </div>

                    {/* Description */}
                    <div>
                      <h4 style={{ fontSize: '14px', fontWeight: 600, color: 'hsl(var(--text-muted))', marginBottom: '8px', textTransform: 'uppercase', letterSpacing: '0.5px' }}>Descrição</h4>
                      <div style={{ 
                        backgroundColor: 'rgba(0,0,0,0.15)', 
                        padding: '16px', 
                        borderRadius: '8px', 
                        border: '1px solid hsl(var(--border-subtle))', 
                        fontSize: '13.5px', 
                        lineHeight: '1.6',
                        color: 'hsl(var(--text-muted))',
                        whiteSpace: 'pre-wrap'
                      }}>
                        {selectedIssue.body || <span style={{ fontStyle: 'italic', opacity: 0.5 }}>Sem descrição fornecida.</span>}
                      </div>
                    </div>

                    {/* GitHub Info Grid */}
                    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: '16px' }}>
                      <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.02)', padding: '12px', borderRadius: '8px', border: '1px solid hsl(var(--border-subtle))' }}>
                        <span style={{ fontSize: '11px', color: 'hsl(var(--text-muted))' }}>Link Externo</span>
                        <div style={{ marginTop: '4px' }}>
                          <a href={selectedIssue.html_url} target="_blank" rel="noopener noreferrer" style={{ color: '#f97316', fontSize: '13px', fontWeight: 500, textDecoration: 'underline' }}>
                            Abrir no GitHub ↗
                          </a>
                        </div>
                      </div>
                      <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.02)', padding: '12px', borderRadius: '8px', border: '1px solid hsl(var(--border-subtle))' }}>
                        <span style={{ fontSize: '11px', color: 'hsl(var(--text-muted))' }}>Responsável</span>
                        <div style={{ marginTop: '4px', fontSize: '13px', fontWeight: 500, display: 'flex', alignItems: 'center', gap: '6px' }}>
                          {selectedIssue.assignee ? (
                            <>
                              <img src={selectedIssue.assignee.avatar_url} alt="" style={{ width: '18px', height: '18px', borderRadius: '50%' }} />
                              <span>{selectedIssue.assignee.login}</span>
                            </>
                          ) : (
                            <span style={{ color: 'hsl(var(--text-dim))', fontStyle: 'italic' }}>Não atribuído</span>
                          )}
                        </div>
                      </div>
                    </div>

                    {/* Timeline / Correction History */}
                    <div style={{ borderTop: '1px solid hsl(var(--border-subtle))', paddingTop: '20px' }}>
                      <h4 style={{ fontSize: '14px', fontWeight: 600, color: 'hsl(var(--text-muted))', marginBottom: '16px', textTransform: 'uppercase', letterSpacing: '0.5px' }}>
                        🛠️ Linha do Tempo e Correções (Branches / Commits)
                      </h4>
                      
                      {isTimelineLoading ? (
                        <div style={{ padding: '20px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>
                          <div className="spinner" style={{ border: '3px solid rgba(255,255,255,0.1)', width: '24px', height: '24px', borderRadius: '50%', borderLeftColor: '#f97316', animation: 'spin 1s linear infinite', margin: '0 auto 8px auto' }}></div>
                          Buscando referências do Git...
                        </div>
                      ) : (
                        <div style={{ display: 'flex', flexDirection: 'column', gap: '16px', paddingLeft: '8px' }}>
                          {issueTimeline.filter(event => event.event === 'referenced' || event.event === 'closed').map((event, idx) => {
                            const isCommit = event.event === 'referenced' && event.commit_id;
                            return (
                              <div key={idx} style={{ display: 'flex', gap: '12px', position: 'relative' }}>
                                {/* Connector line */}
                                {idx < issueTimeline.filter(e => e.event === 'referenced' || e.event === 'closed').length - 1 && (
                                  <div style={{ position: 'absolute', left: '7px', top: '16px', bottom: '-20px', width: '2px', backgroundColor: 'hsl(var(--border-subtle))' }} />
                                )}
                                
                                <div style={{ 
                                  width: '16px', 
                                  height: '16px', 
                                  borderRadius: '50%', 
                                  backgroundColor: isCommit ? '#10b981' : '#ef4444', 
                                  display: 'flex', 
                                  alignItems: 'center', 
                                  justifyContent: 'center',
                                  fontSize: '8px',
                                  color: '#fff',
                                  zIndex: 2,
                                  marginTop: '4px'
                                }}>
                                  {isCommit ? '✓' : '✖'}
                                </div>

                                <div style={{ flexGrow: 1 }}>
                                  <div style={{ fontSize: '13px', color: 'hsl(var(--text-primary))' }}>
                                    <strong>{event.actor?.login}</strong> {isCommit ? 'vinculou um commit de correção' : 'encerrou a issue'}
                                  </div>
                                  {isCommit && (
                                    <div style={{ 
                                      marginTop: '6px', 
                                      padding: '8px 12px', 
                                      backgroundColor: 'rgba(0,0,0,0.1)', 
                                      border: '1px solid rgba(255,255,255,0.04)', 
                                      borderRadius: '6px',
                                      fontFamily: 'monospace',
                                      fontSize: '12px'
                                    }}>
                                      <span style={{ color: '#38bdf8' }}>[{event.commit_id.substring(0, 7)}]</span> {event.message || 'Sem mensagem de commit'}
                                    </div>
                                  )}
                                  <div style={{ fontSize: '11px', color: 'hsl(var(--text-muted))', marginTop: '4px' }}>
                                    {new Date(event.created_at).toLocaleString('pt-BR')}
                                  </div>
                                </div>
                              </div>
                            );
                          })}

                          {issueTimeline.filter(e => e.event === 'referenced' || e.event === 'closed').length === 0 && (
                            <div style={{ fontSize: '13px', color: 'hsl(var(--text-dim))', fontStyle: 'italic', padding: '10px 0' }}>
                              Nenhum commit, branch ou pull request foi associado a esta issue ainda.
                            </div>
                          )}
                        </div>
                      )}
                    </div>

                  </div>
                ) : (
                  <div style={{ margin: 'auto', textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '40px' }}>
                    <span style={{ fontSize: '48px', display: 'block', marginBottom: '16px' }}>👈</span>
                    Selecione uma issue ao lado para visualizar os detalhes, commits vinculados, branches correlacionadas e histórico de fechamento.
                  </div>
                )}

                {/* Overlaid Comments Drawer */}
                {selectedIssue && (
                  <div style={{
                    position: 'absolute',
                    top: 0,
                    right: 0,
                    width: isCommentsMaximized ? '90%' : '380px',
                    height: '100%',
                    backgroundColor: 'hsl(var(--bg-glass-heavy) / 98%)',
                    backdropFilter: 'blur(16px)',
                    borderLeft: '1px solid hsl(var(--border-subtle))',
                    transform: isCommentsOpen ? 'translateX(0)' : 'translateX(100%)',
                    transition: 'transform 0.3s cubic-bezier(0.4, 0, 0.2, 1), width 0.3s cubic-bezier(0.4, 0, 0.2, 1)',
                    display: 'flex',
                    flexDirection: 'column',
                    zIndex: 10,
                    boxShadow: '-8px 0 24px rgba(0, 0, 0, 0.3)'
                  }}>
                    {/* Drawer Header */}
                    <div style={{
                      padding: '18px 20px',
                      borderBottom: '1px solid hsl(var(--border-subtle))',
                      display: 'flex',
                      justifyContent: 'space-between',
                      alignItems: 'center',
                      backgroundColor: 'rgba(0,0,0,0.1)'
                    }}>
                      <span style={{ fontWeight: 600, fontSize: '15px', display: 'flex', alignItems: 'center', gap: '8px' }}>
                        💬 Comentários (#{selectedIssue.number})
                      </span>
                      <div style={{ display: 'flex', alignItems: 'center', gap: '12px' }}>
                        <button
                          type="button"
                          onClick={() => setIsCommentsMaximized(!isCommentsMaximized)}
                          style={{
                            background: 'none',
                            border: 'none',
                            color: 'hsl(var(--text-muted))',
                            fontSize: '14px',
                            cursor: 'pointer',
                            padding: '4px',
                            display: 'flex',
                            alignItems: 'center',
                            justifyContent: 'center'
                          }}
                          title={isCommentsMaximized ? "Minimizar" : "Maximizar"}
                        >
                          {isCommentsMaximized ? "🗗" : "🗖"}
                        </button>
                        <button 
                          onClick={() => setIsCommentsOpen(false)}
                          style={{
                            background: 'none',
                            border: 'none',
                            color: 'hsl(var(--text-muted))',
                            fontSize: '18px',
                            cursor: 'pointer',
                            padding: '4px',
                            display: 'flex',
                            alignItems: 'center',
                            justifyContent: 'center'
                          }}
                        >
                          ✕
                        </button>
                      </div>
                    </div>

                    {/* Drawer Body - Comment List */}
                    <div style={{
                      flex: 1,
                      overflowY: 'auto',
                      padding: '20px',
                      display: 'flex',
                      flexDirection: 'column',
                      gap: '16px'
                    }}>
                      {isCommentsLoading ? (
                        <div style={{ padding: '40px 0', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>
                          <div className="spinner" style={{ border: '3px solid rgba(255,255,255,0.1)', width: '24px', height: '24px', borderRadius: '50%', borderLeftColor: '#f97316', animation: 'spin 1s linear infinite', margin: '0 auto 8px auto' }}></div>
                          Buscando comentários...
                        </div>
                      ) : issueComments.length === 0 ? (
                        <div style={{ textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '30px 10px', fontStyle: 'italic', fontSize: '13px' }}>
                          Nenhum comentário nesta issue ainda.
                        </div>
                      ) : (
                        issueComments.map(comment => {
                          const cDate = new Date(comment.created_at).toLocaleString('pt-BR');
                          return (
                            <div key={comment.id} style={{
                              display: 'flex',
                              flexDirection: 'column',
                              gap: '6px',
                              backgroundColor: 'hsla(0, 0%, 100%, 0.02)',
                              border: '1px solid hsla(0, 0%, 100%, 0.04)',
                              borderRadius: '8px',
                              padding: '12px'
                            }}>
                              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                                <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                                  <img 
                                    src={comment.user?.avatar_url} 
                                    alt="" 
                                    style={{ width: '16px', height: '16px', borderRadius: '50%' }}
                                  />
                                  <span style={{ fontSize: '12px', fontWeight: 600, color: '#f97316' }}>
                                    {comment.user?.login}
                                  </span>
                                </div>
                                <span style={{ fontSize: '10px', color: 'hsl(var(--text-muted))' }}>
                                  {cDate}
                                </span>
                              </div>
                              <p style={{
                                fontSize: '13px',
                                color: 'hsl(var(--text-primary))',
                                lineHeight: '1.4',
                                whiteSpace: 'pre-wrap',
                                margin: 0
                              }}>
                                {comment.body}
                              </p>
                            </div>
                          );
                        })
                      )}
                    </div>

                    {/* Drawer Footer - Add Comment Form */}
                    <form onSubmit={handleAddComment} style={{
                      padding: '16px 20px',
                      borderTop: '1px solid hsl(var(--border-subtle))',
                      backgroundColor: 'rgba(0,0,0,0.15)',
                      display: 'flex',
                      flexDirection: 'column',
                      gap: '10px'
                    }}>
                      <textarea
                        placeholder="Escreva um comentário (suporta markdown)..."
                        value={newCommentText}
                        onChange={e => setNewCommentText(e.target.value)}
                        required
                        rows={3}
                        style={{
                          width: '100%',
                          padding: '10px 12px',
                          borderRadius: '6px',
                          border: '1px solid hsla(0,0%,100%,0.1)',
                          backgroundColor: 'hsla(0,0%,0%,0.2)',
                          color: '#fff',
                          fontSize: '13px',
                          outline: 'none',
                          resize: 'vertical',
                          fontFamily: 'inherit'
                        }}
                      />
                      <button
                        type="submit"
                        disabled={isSubmittingComment || !newCommentText.trim()}
                        className="btn btn-primary"
                        style={{
                          alignSelf: 'flex-end',
                          fontSize: '12px',
                          padding: '6px 16px',
                          backgroundColor: '#f97316',
                          borderColor: '#f97316',
                          opacity: (isSubmittingComment || !newCommentText.trim()) ? 0.5 : 1
                        }}
                      >
                        {isSubmittingComment ? 'Enviando...' : 'Comentar'}
                      </button>
                    </form>
                  </div>
                )}
              </div>

            </div>
          );
        })()}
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
                  <div className="tabs-checkbox-grid">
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
            <div className="modal-footer" style={{ display: 'flex', justifyContent: 'space-between', width: '100%' }}>
              <button type="button" className="btn btn-primary" style={{ backgroundColor: '#ea580c', borderColor: '#ea580c', display: 'flex', alignItems: 'center', gap: '6px' }} onClick={() => {
                setBugTitle(`[BUG] ${selectedLog.level} - ${selectedLog.message.substring(0, 50)}${selectedLog.message.length > 50 ? '...' : ''}`);
                setBugDescription(`Ocorrência no componente:\n\n* **Mensagem:** ${selectedLog.message}\n* **Fonte:** ${selectedLog.source}`);
                setBugLogId(selectedLog.id || null);
                setBugReportResult(null);
                setIsBugReportOpen(true);
                setSelectedLog(null);
              }}>
                <span>🐞</span> Reportar no GitHub
              </button>
              <button type="button" className="btn btn-secondary" onClick={() => setSelectedLog(null)}>
                Fechar
              </button>
            </div>
          </div>
        </div>
      )}
      {/* Bug Report Modal */}
      {isBugReportOpen && (
        <div className="modal-overlay" style={{ display: 'flex' }}>
          <div className="modal-content" style={{ maxWidth: '600px', width: '90%' }}>
            <div className="modal-header">
              <h3 className="modal-title">🐛 Reportar Bug no GitHub</h3>
              <button className="btn-close-modal" onClick={() => setIsBugReportOpen(false)}>✕</button>
            </div>
            <form onSubmit={handleSendBugReport}>
              <div className="modal-body" style={{ textAlign: 'left' }}>
                {bugReportResult && (
                  <div className={`alert-${bugReportResult.success ? 'success' : 'error'}`} style={{ marginBottom: '16px' }}>
                    {bugReportResult.message}
                    {bugReportResult.success && bugReportResult.issueUrl && (
                      <div style={{ marginTop: '8px' }}>
                        <a 
                          href={bugReportResult.issueUrl} 
                          target="_blank" 
                          rel="noopener noreferrer" 
                          style={{ color: '#22d3ee', textDecoration: 'underline', fontWeight: 600 }}
                        >
                          Ver Issue #{bugReportResult.issueNumber} no GitHub ↗
                        </a>
                      </div>
                    )}
                  </div>
                )}

                <div className="form-group">
                  <label className="form-label" htmlFor="bug-log-select">Vincular Log de Erro Recente (Opcional)</label>
                  <select
                    id="bug-log-select"
                    className="filter-select"
                    style={{ width: '100%', paddingLeft: '10px' }}
                    value={bugLogId || ''}
                    onChange={e => {
                      const val = e.target.value;
                      setBugLogId(val || null);
                      if (val) {
                        const foundLog = recentErrorLogs.find(l => l.id === val);
                        if (foundLog) {
                          setBugTitle(`[BUG] ${foundLog.level} - ${foundLog.message.substring(0, 50)}${foundLog.message.length > 50 ? '...' : ''}`);
                          setBugDescription(`Ocorrência no componente:\n\n* **Mensagem:** ${foundLog.message}\n* **Fonte:** ${foundLog.source}`);
                        }
                      }
                    }}
                    disabled={isSendingBugReport}
                  >
                    <option value="">-- Selecione um log para anexar (opcional) --</option>
                    {recentErrorLogs.map(l => (
                      <option key={l.id} value={l.id}>
                        [{new Date(l.createdAt).toLocaleTimeString()}] {l.level} | {l.source} - {l.message.substring(0, 65)}...
                      </option>
                    ))}
                  </select>
                </div>

                <div className="form-group">
                  <label className="form-label" htmlFor="bug-title">Título do Bug / Issue</label>
                  <input
                    id="bug-title"
                    type="text"
                    className="search-input"
                    style={{ paddingLeft: '16px' }}
                    placeholder="Ex: [BUG] Falha na sincronização do painel"
                    value={bugTitle}
                    onChange={e => setBugTitle(e.target.value)}
                    required
                    disabled={isSendingBugReport}
                  />
                </div>

                <div className="form-group">
                  <label className="form-label" htmlFor="bug-desc">Descrição / Comentários adicionais</label>
                  <textarea
                    id="bug-desc"
                    className="search-input"
                    style={{ 
                      padding: '12px 16px', 
                      height: '120px', 
                      resize: 'vertical', 
                      fontFamily: 'inherit',
                      backgroundColor: 'rgba(0,0,0,0.2)',
                      border: '1px solid hsl(var(--border-subtle))',
                      borderRadius: '6px',
                      color: 'inherit',
                      width: '100%'
                    }}
                    placeholder="Descreva o que ocorreu ou passos para reproduzir..."
                    value={bugDescription}
                    onChange={e => setBugDescription(e.target.value)}
                    disabled={isSendingBugReport}
                  />
                </div>

                {bugLogId && (
                  <div style={{ 
                    fontSize: '11px', 
                    color: 'hsl(var(--text-muted))', 
                    backgroundColor: 'rgba(255,255,255,0.03)', 
                    padding: '8px 12px', 
                    borderRadius: '4px',
                    border: '1px solid rgba(255,255,255,0.05)',
                    display: 'flex',
                    alignItems: 'center',
                    gap: '6px'
                  }}>
                    <span>📎</span>
                    <span>Log de erro ID <code>{bugLogId}</code> será anexado automaticamente a esta Issue.</span>
                  </div>
                )}
              </div>
              <div className="modal-footer">
                <button 
                  type="button" 
                  className="btn btn-secondary" 
                  onClick={() => setIsBugReportOpen(false)}
                  disabled={isSendingBugReport}
                >
                  Fechar
                </button>
                <button 
                  type="submit" 
                  className="btn btn-primary" 
                  style={{ backgroundColor: '#ea580c', borderColor: '#ea580c' }}
                  disabled={isSendingBugReport || !bugTitle.trim()}
                >
                  {isSendingBugReport ? 'Enviando...' : 'Enviar para o GitHub'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* DB Document JSON Viewer Modal */}
      {selectedDbDoc && (
        <div className="modal-overlay" style={{ display: 'flex' }}>
          <div className="modal-content" style={{ maxWidth: '750px', width: '90%' }}>
            <div className="modal-header">
              <h3 className="modal-title">📄 Documento MongoDB Bruto</h3>
              <button className="btn-close-modal" onClick={() => setSelectedDbDoc(null)}>✕</button>
            </div>
            <div className="modal-body" style={{ maxHeight: '70vh', overflowY: 'auto' }}>
              <pre style={{ 
                backgroundColor: 'rgba(0, 0, 0, 0.4)', 
                padding: '16px', 
                borderRadius: '6px', 
                fontFamily: 'Consolas, monospace', 
                fontSize: '12px', 
                overflowX: 'auto', 
                whiteSpace: 'pre-wrap', 
                border: '1px solid rgba(255,255,255,0.05)', 
                color: '#e5e7eb',
                textAlign: 'left'
              }}>
                {JSON.stringify(selectedDbDoc, null, 2)}
              </pre>
            </div>
            <div className="modal-footer" style={{ display: 'flex', justifyContent: 'space-between', width: '100%' }}>
              <button
                type="button"
                className="btn btn-primary"
                style={{ backgroundColor: '#ea580c', borderColor: '#ea580c', display: 'flex', alignItems: 'center', gap: '6px' }}
                onClick={() => {
                  const docId = selectedDbDoc._id?.$oid || selectedDbDoc._id || selectedDbDoc.id || 'N/A';
                  setBugTitle(`[BUG] Coleção: ${selectedCollection} - Doc ID: ${docId}`);
                  setBugDescription(`Inspecionei o documento na coleção \`${selectedCollection}\` e encontrei comportamento anômalo:\n\n\`\`\`json\n${JSON.stringify(selectedDbDoc, null, 2)}\n\`\`\``);
                  setBugLogId(null);
                  setBugReportResult(null);
                  setIsBugReportOpen(true);
                  setSelectedDbDoc(null);
                }}
              >
                <span>🐞</span> Reportar Bug Deste Documento
              </button>
              <button type="button" className="btn btn-secondary" onClick={() => setSelectedDbDoc(null)}>
                Fechar
              </button>
            </div>
          </div>
        </div>
      )}
    </div>
  );
}
