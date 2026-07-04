import { useState } from 'react';
import { AuthProvider, useAuth } from './context/AuthContext';
import { clearLogs } from './services/api';
import { getErrorMessage } from './utils/errors';
import LoginPage from './pages/LoginPage';
import DashboardPage from './pages/DashboardPage';
import UsersPage from './pages/UsersPage';
import FamiliesPage from './pages/FamiliesPage';
import LogsPage from './pages/LogsPage';
import DatabasePage from './pages/DatabasePage';
import IssuesPage from './pages/IssuesPage';
import BugReportModal from './components/BugReportModal';

type Tab = 'dashboard' | 'users' | 'families' | 'logs' | 'database' | 'issues';

const TAB_TITLES: Record<Tab, string> = {
  dashboard: 'Status do Sistema',
  users: 'Lista de Usuários',
  families: 'Famílias Registradas',
  logs: 'Logs de Auditoria & Erros',
  database: 'Database Manager',
  issues: 'GitHub Issues',
};

const TAB_SUBTITLES: Record<Tab, string> = {
  dashboard: 'Monitore a integridade, volumes de dados e chaves do banco de dados.',
  users: 'Visualize permissões, modifique acessos, adicione ou remova permissões de exclusão.',
  families: 'Controle e gerencie os núcleos de famílias cadastrados e chaves de convite.',
  logs: 'Audite logs de ações, erros do sistema e logs de travamento/crash do app móvel.',
  database: 'Gerencie e inspecione as tabelas brutas do PostgreSQL.',
  issues: 'Visualize, gerencie, acompanhe commits/branches e finalize tarefas do repositório.',
};

interface BugReportState {
  title: string;
  description: string;
  logId: string | null;
}

function AdminShell() {
  const { currentUser, logout } = useAuth();
  const [activeTab, setActiveTab] = useState<Tab>('users');
  const [isClearingLogs, setIsClearingLogs] = useState(false);
  const [bugReport, setBugReport] = useState<BugReportState | null>(null);

  if (!currentUser) return <LoginPage />;

  const openBugReport = (opts: BugReportState) => setBugReport(opts);
  const openEmptyBugReport = () => setBugReport({ title: '', description: '', logId: null });

  const handleClearLogs = async () => {
    if (!window.confirm('Tem certeza de que deseja limpar todos os logs do banco de dados?')) return;
    setIsClearingLogs(true);
    try {
      await clearLogs();
    } catch (err: unknown) {
      alert(getErrorMessage(err, 'Erro de rede.'));
    } finally {
      setIsClearingLogs(false);
    }
  };

  return (
    <div className="admin-layout">
      <aside className="sidebar">
        <div className="brand-section">
          <div className="brand-logo" style={{ background: 'linear-gradient(135deg, #f97316, #ea580c)' }}>H</div>
          <div>
            <span className="brand-title" style={{ fontSize: '18px', background: 'none', color: '#fff', WebkitTextFillColor: 'initial' }}>HomeSync</span>
            <div style={{ display: 'flex', alignItems: 'center', gap: '4px', marginTop: '2px' }}>
              <span style={{ width: '8px', height: '8px', borderRadius: '50%', backgroundColor: '#22c55e', display: 'inline-block' }} />
              <span style={{ fontSize: '11px', color: '#a3a3a3' }}>{currentUser.email.split('@')[0]}</span>
            </div>
          </div>
        </div>

        <div style={{ fontSize: '11px', fontWeight: 600, color: '#525252', letterSpacing: '1px', textTransform: 'uppercase', marginBottom: '10px' }}>Menu Principal</div>
        <nav className="nav-links">
          {(['dashboard', 'users', 'families', 'database'] as Tab[]).map(tab => (
            <button key={tab} onClick={() => setActiveTab(tab)} className={`nav-link ${activeTab === tab ? 'active' : ''}`}>
              {tab === 'dashboard' && '📊 Dashboard'}
              {tab === 'users' && '👥 Gerenciar Usuários'}
              {tab === 'families' && '🏠 Controle de Famílias'}
              {tab === 'database' && '🗄️ Database Manager'}
            </button>
          ))}
        </nav>

        <div style={{ fontSize: '11px', fontWeight: 600, color: '#525252', letterSpacing: '1px', textTransform: 'uppercase', marginTop: '20px', marginBottom: '10px' }}>Sistema</div>
        <div className="nav-links" style={{ flexGrow: 0 }}>
          {(['logs', 'issues'] as Tab[]).map(tab => (
            <button key={tab} onClick={() => setActiveTab(tab)} className={`nav-link ${activeTab === tab ? 'active' : ''}`}>
              {tab === 'logs' && '📂 Logs de Auditoria'}
              {tab === 'issues' && '🐛 GitHub Issues'}
            </button>
          ))}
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
          <button className="btn-logout" onClick={logout} title="Sair do painel">🚪</button>
        </div>
      </aside>

      <main className="main-content">
        <header className="page-header" style={{ borderBottom: '1px solid hsl(var(--border-subtle))', paddingBottom: '20px', marginBottom: '30px' }}>
          <div>
            <h2 className="page-title">{TAB_TITLES[activeTab]}</h2>
            <p className="page-subtitle">{TAB_SUBTITLES[activeTab]}</p>
          </div>
          <div style={{ display: 'flex', gap: '12px' }}>
            <button className="btn btn-primary" onClick={openEmptyBugReport} style={{ backgroundColor: '#ea580c', borderColor: '#ea580c', display: 'flex', alignItems: 'center', gap: '6px' }}>
              <span>🐛</span> Reportar Bug
            </button>
            {activeTab === 'logs' && (
              <button className="btn btn-danger" onClick={handleClearLogs} disabled={isClearingLogs}>
                🗑️ {isClearingLogs ? 'Limpando...' : 'Limpar Logs'}
              </button>
            )}
          </div>
        </header>

        {activeTab === 'dashboard' && <DashboardPage />}
        {activeTab === 'users' && <UsersPage />}
        {activeTab === 'families' && <FamiliesPage />}
        {activeTab === 'logs' && <LogsPage onReportBug={openBugReport} />}
        {activeTab === 'database' && <DatabasePage onReportBug={openBugReport} />}
        {activeTab === 'issues' && <IssuesPage />}
      </main>

      <BugReportModal
        isOpen={bugReport !== null}
        initialTitle={bugReport?.title}
        initialDescription={bugReport?.description}
        initialLogId={bugReport?.logId}
        onClose={() => setBugReport(null)}
      />
    </div>
  );
}

export default function App() {
  return (
    <AuthProvider>
      <AdminShell />
    </AuthProvider>
  );
}
