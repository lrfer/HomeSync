import { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { fetchLogs } from '../services/api';
import type { SystemLog } from '../types';

interface Props {
  onReportBug: (opts: { title: string; description: string; logId: string | null }) => void;
}

const PAGE_SIZE = 7;

export default function LogsPage({ onReportBug }: Props) {
  const { currentUser } = useAuth();
  const [logs, setLogs] = useState<SystemLog[]>([]);
  const [totalItems, setTotalItems] = useState(0);
  const [totalPages, setTotalPages] = useState(1);
  const [currentPage, setCurrentPage] = useState(1);
  const [filterLevel, setFilterLevel] = useState('all');
  const [filterSource, setFilterSource] = useState('all');
  const [filterSearch, setFilterSearch] = useState('');
  const [filterFrom, setFilterFrom] = useState('');
  const [filterTo, setFilterTo] = useState('');
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState('');
  const [selectedLog, setSelectedLog] = useState<SystemLog | null>(null);

  useEffect(() => {
    // eslint-disable-next-line react-hooks/set-state-in-effect
    setCurrentPage(1);
  }, [filterLevel, filterSource, filterSearch, filterFrom, filterTo]);

  useEffect(() => {
    if (!currentUser) return;
    let isMounted = true;
    Promise.resolve().then(() => {
      if (!isMounted) return;
      setIsLoading(true);
      setError('');
    });
    fetchLogs({
      level: filterLevel,
      source: filterSource,
      search: filterSearch,
      from: filterFrom,
      to: filterTo,
      page: currentPage,
      pageSize: PAGE_SIZE,
    })
      .then(data => {
        setLogs(data.logs);
        setTotalItems(data.totalItems);
        setTotalPages(data.totalPages);
      })
      .catch(err => setError(err.message || 'Erro ao carregar logs.'))
      .finally(() => {
        if (isMounted) setIsLoading(false);
      });
    return () => { isMounted = false; };
  }, [currentUser, currentPage, filterLevel, filterSource, filterSearch, filterFrom, filterTo]);

  return (
    <>
      <div className="table-container animate-fade-in">
        <div className="table-header-toolbar" style={{ backgroundColor: 'hsla(224, 18%, 15%, 0.2)' }}>
          <div style={{ display: 'flex', gap: '12px', flexGrow: 1, flexWrap: 'wrap', alignItems: 'center' }}>
            <div className="search-input-wrapper" style={{ minWidth: '280px' }}>
              <span className="search-icon">🔍</span>
              <input type="text" className="search-input" placeholder="Buscar nos logs..." value={filterSearch} onChange={e => setFilterSearch(e.target.value)} />
            </div>
            <select className="filter-select" value={filterLevel} onChange={e => setFilterLevel(e.target.value)}>
              <option value="all">Severidade: Todas</option>
              <option value="Info">Info</option>
              <option value="Warning">Warning</option>
              <option value="Error">Error</option>
              <option value="Fatal">Fatal</option>
            </select>
            <select className="filter-select" value={filterSource} onChange={e => setFilterSource(e.target.value)}>
              <option value="all">Fonte: Todas</option>
              <option value="Backend">Backend</option>
              <option value="Frontend-Web">Frontend-Web</option>
              <option value="Frontend-Mobile">Frontend-Mobile</option>
            </select>
            <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
              <span style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>De:</span>
              <input type="date" className="filter-select" style={{ padding: '6px 10px', height: 'auto', border: '1px solid hsl(var(--border-subtle))' }} value={filterFrom} onChange={e => setFilterFrom(e.target.value)} />
            </div>
            <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
              <span style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>Até:</span>
              <input type="date" className="filter-select" style={{ padding: '6px 10px', height: 'auto', border: '1px solid hsl(var(--border-subtle))' }} value={filterTo} onChange={e => setFilterTo(e.target.value)} />
            </div>
          </div>
          <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))', fontWeight: 500 }}>
            Total: <strong>{totalItems}</strong> log(s)
          </div>
        </div>

        {error && <div className="alert-error">{error}</div>}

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
            {isLoading ? (
              <tr><td colSpan={5} style={{ textAlign: 'center', padding: '40px', color: 'hsl(var(--text-dim))' }}>Carregando...</td></tr>
            ) : logs.map(log => (
              <tr key={log.id}>
                <td style={{ fontSize: '12px', color: 'hsl(var(--text-muted))' }}>{new Date(log.createdAt).toLocaleString('pt-BR')}</td>
                <td>
                  <span className={`badge ${log.level === 'Fatal' || log.level === 'Error' ? 'system-admin' : log.level === 'Warning' ? 'family-admin' : 'member'}`} style={{ textTransform: 'uppercase', fontSize: '10px' }}>{log.level}</span>
                </td>
                <td>
                  <span style={{ fontSize: '12px', fontWeight: 600, color: log.source === 'Backend' ? '#38bdf8' : '#a78bfa' }}>{log.source}</span>
                </td>
                <td>
                  <div style={{ maxWidth: '400px', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap', fontSize: '13px' }} title={log.message}>{log.message}</div>
                </td>
                <td style={{ textAlign: 'center' }}>
                  <button className="btn-action" onClick={() => setSelectedLog(log)} title="Ver Stack Trace" style={{ padding: '4px 8px' }}>🔍</button>
                </td>
              </tr>
            ))}
            {!isLoading && logs.length === 0 && (
              <tr><td colSpan={5} style={{ textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '40px' }}>Nenhum log encontrado para os filtros selecionados.</td></tr>
            )}
          </tbody>
        </table>

        {totalPages > 1 && (
          <div style={{ padding: '16px 24px', display: 'flex', justifyContent: 'center', alignItems: 'center', gap: '8px', borderTop: '1px solid hsl(var(--border-subtle))' }}>
            <button onClick={() => setCurrentPage(p => Math.max(1, p - 1))} disabled={currentPage === 1} className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '12px', opacity: currentPage === 1 ? 0.4 : 1 }}>Anterior</button>
            <span style={{ fontSize: '13px' }}>Página {currentPage} de {totalPages}</span>
            <button onClick={() => setCurrentPage(p => Math.min(totalPages, p + 1))} disabled={currentPage === totalPages} className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '12px', opacity: currentPage === totalPages ? 0.4 : 1 }}>Próximo</button>
          </div>
        )}
      </div>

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
                  <pre style={{ backgroundColor: 'rgba(0,0,0,0.4)', padding: '16px', borderRadius: '6px', fontFamily: 'Consolas, monospace', fontSize: '12px', overflowX: 'auto', whiteSpace: 'pre-wrap', border: '1px solid rgba(255,255,255,0.05)', color: '#e5e7eb', maxHeight: '250px' }}>
                    {selectedLog.stackTrace}
                  </pre>
                </div>
              )}
            </div>
            <div className="modal-footer" style={{ display: 'flex', justifyContent: 'space-between', width: '100%' }}>
              <button
                type="button"
                className="btn btn-primary"
                style={{ backgroundColor: '#ea580c', borderColor: '#ea580c', display: 'flex', alignItems: 'center', gap: '6px' }}
                onClick={() => {
                  onReportBug({
                    title: `[BUG] ${selectedLog.level} - ${selectedLog.message.substring(0, 50)}${selectedLog.message.length > 50 ? '...' : ''}`,
                    description: `Ocorrência no componente:\n\n* **Mensagem:** ${selectedLog.message}\n* **Fonte:** ${selectedLog.source}`,
                    logId: selectedLog.id || null,
                  });
                  setSelectedLog(null);
                }}
              >
                <span>🐞</span> Reportar no GitHub
              </button>
              <button type="button" className="btn btn-secondary" onClick={() => setSelectedLog(null)}>Fechar</button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}
