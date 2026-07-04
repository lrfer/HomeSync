import { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { fetchTables, fetchTableRows } from '../services/api';

interface Props {
  onReportBug: (opts: { title: string; description: string; logId: string | null }) => void;
}

/** Extrai o identificador de um registro bruto (SQL ou legado Mongo `_id.$oid`). */
function getRecordId(record: Record<string, unknown>): string {
  const direct = record.Id ?? record.id;
  if (typeof direct === 'string' || typeof direct === 'number') return String(direct);
  const underscore = record._id;
  if (typeof underscore === 'string') return underscore;
  if (underscore && typeof underscore === 'object' && '$oid' in underscore) {
    const oid = (underscore as { $oid?: unknown }).$oid;
    if (typeof oid === 'string') return oid;
  }
  return 'N/A';
}

export default function DatabasePage({ onReportBug }: Props) {
  const { currentUser } = useAuth();
  const [tables, setTables] = useState<string[]>([]);
  const [selectedTable, setSelectedTable] = useState('');
  const [tableData, setTableData] = useState<Record<string, unknown>[]>([]);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [totalItems, setTotalItems] = useState(0);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState('');
  const [selectedRecord, setSelectedRecord] = useState<Record<string, unknown> | null>(null);

  useEffect(() => {
    if (!currentUser) return;
    fetchTables()
      .then(data => {
        setTables(data);
        if (data.length > 0) setSelectedTable(data[0]);
      })
      .catch(err => setError(err.message));
  }, [currentUser]);

  useEffect(() => {
    if (!currentUser || !selectedTable) return;
    let isMounted = true;
    Promise.resolve().then(() => {
      if (!isMounted) return;
      setIsLoading(true);
      setError('');
    });
    fetchTableRows(selectedTable, page)
      .then(data => {
        setTableData(data.items || []);
        setTotalPages(data.totalPages || 1);
        setTotalItems(data.totalItems || 0);
      })
      .catch(err => setError(err.message))
      .finally(() => {
        if (isMounted) setIsLoading(false);
      });
    return () => { isMounted = false; };
  }, [currentUser, selectedTable, page]);

  const selectTable = (name: string) => {
    setSelectedTable(name);
    setPage(1);
  };

  return (
    <>
      <div className="animate-fade-in u-display-flex u-gap-24px" style={{ minHeight: '60vh', flexWrap: 'wrap' }}>
        {/* Tables sidebar */}
        <div className="u-bg-card-subtle u-border-subtle u-padding-16px" style={{ flex: '1 1 250px', borderRadius: '12px' }}>
          <h3 className="u-font-size-15px u-font-weight-600 u-margin-bottom-12px u-color-text-muted" style={{ textTransform: 'uppercase', letterSpacing: '0.5px' }}>
            🗄️ Tabelas PostgreSQL
          </h3>
          <div className="u-display-flex u-gap-6px" style={{ flexDirection: 'column' }}>
            {tables.map(name => (
              <button
                key={name}
                onClick={() => selectTable(name)}
                style={{
                  textAlign: 'left', padding: '10px 14px', borderRadius: '8px', border: 'none',
                  backgroundColor: selectedTable === name ? 'hsla(24, 95%, 53%, 0.15)' : 'transparent',
                  color: selectedTable === name ? '#f97316' : 'inherit',
                  fontWeight: selectedTable === name ? 600 : 500,
                  cursor: 'pointer', transition: 'all 0.2s',
                  display: 'flex', alignItems: 'center', justifyContent: 'space-between',
                }}
              >
                <span>📄 {name}</span>
                <span style={{ fontSize: '11px', opacity: 0.6 }}>➔</span>
              </button>
            ))}
            {tables.length === 0 && (
              <p className="u-font-style-italic u-font-size-13px u-color-text-dim">Carregando tabelas...</p>
            )}
          </div>
        </div>

        {/* Data view */}
        <div className="table-container u-display-flex" style={{ flex: '3 1 600px', flexDirection: 'column' }}>
          <div className="table-header-toolbar u-display-flex u-align-items-center" style={{ backgroundColor: 'hsla(224, 18%, 15%, 0.2)', justifyContent: 'space-between' }}>
            <div className="u-font-weight-600" style={{ fontSize: '15px' }}>
              Tabela: <code className="u-color-cyan" style={{ fontSize: '16px' }}>{selectedTable || 'Nenhuma'}</code>
            </div>
            <div className="u-color-text-muted" style={{ fontSize: '13px' }}>
              Total de registros: <strong>{totalItems}</strong>
            </div>
          </div>

          {error && <div className="alert-error">{error}</div>}

          {isLoading ? (
            <div className="u-text-align-center u-color-text-dim" style={{ padding: '60px' }}>
              <div className="spinner" style={{ border: '4px solid rgba(255,255,255,0.1)', width: '36px', height: '36px', borderRadius: '50%', borderLeftColor: '#f97316', animation: 'spin 1s linear infinite', margin: '0 auto 12px auto' }} />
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
                    {tableData.map((record, idx) => {
                      const recordId = getRecordId(record);
                      const summaryFields = Object.entries(record)
                        .filter(([k]) => k !== '_id' && k !== 'id' && k !== 'passwordHash' && k !== 'stackTrace')
                        .slice(0, 4)
                        .map(([k, v]) => {
                          const valStr = typeof v === 'object' ? JSON.stringify(v) : String(v);
                          return `${k}: ${valStr.length > 30 ? valStr.substring(0, 30) + '...' : valStr}`;
                        })
                        .join(' | ');
                      return (
                        <tr key={recordId}>
                          <td style={{ color: 'hsl(var(--text-muted))', fontWeight: 600 }}>{(page - 1) * 10 + idx + 1}</td>
                          <td><code style={{ fontSize: '12px', color: '#a78bfa', fontFamily: 'monospace' }}>{recordId}</code></td>
                          <td>
                            <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))', maxWidth: '450px', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={summaryFields}>
                              {summaryFields || <span style={{ fontStyle: 'italic', opacity: 0.5 }}>Registro vazio</span>}
                            </div>
                          </td>
                          <td style={{ textAlign: 'center' }}>
                            <button className="btn-action" title="Ver JSON Completo" onClick={() => setSelectedRecord(record)} style={{ padding: '6px 12px', fontSize: '13px', display: 'inline-flex', alignItems: 'center', gap: '4px' }}>
                              <span>🔍</span> Exibir
                            </button>
                          </td>
                        </tr>
                      );
                    })}
                    {tableData.length === 0 && (
                      <tr><td colSpan={4} className="u-text-align-center u-color-text-dim u-padding-40px">Nenhum registro encontrado nesta tabela.</td></tr>
                    )}
                  </tbody>
                </table>
              </div>

              {totalPages > 1 && (
                <div style={{ padding: '16px 24px', display: 'flex', justifyContent: 'center', alignItems: 'center', gap: '8px', borderTop: '1px solid hsl(var(--border-subtle))' }}>
                  <button onClick={() => setPage(p => Math.max(1, p - 1))} disabled={page === 1} className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '12px', opacity: page === 1 ? 0.4 : 1 }}>Anterior</button>
                  <span style={{ fontSize: '13px' }}>Página {page} de {totalPages}</span>
                  <button onClick={() => setPage(p => Math.min(totalPages, p + 1))} disabled={page === totalPages} className="btn btn-secondary" style={{ padding: '6px 12px', fontSize: '12px', opacity: page === totalPages ? 0.4 : 1 }}>Próximo</button>
                </div>
              )}
            </>
          )}
        </div>
      </div>

      {/* DB Record JSON Viewer Modal */}
      {selectedRecord && (
        <div className="modal-overlay" style={{ display: 'flex' }}>
          <div className="modal-content" style={{ maxWidth: '750px', width: '90%' }}>
            <div className="modal-header">
              <h3 className="modal-title">📄 Registro SQL Bruto (JSON)</h3>
              <button className="btn-close-modal" onClick={() => setSelectedRecord(null)}>✕</button>
            </div>
            <div className="modal-body" style={{ maxHeight: '70vh', overflowY: 'auto' }}>
              <pre style={{ backgroundColor: 'rgba(0,0,0,0.4)', padding: '16px', borderRadius: '6px', fontFamily: 'Consolas, monospace', fontSize: '12px', overflowX: 'auto', whiteSpace: 'pre-wrap', border: '1px solid rgba(255,255,255,0.05)', color: '#e5e7eb', textAlign: 'left' }}>
                {JSON.stringify(selectedRecord, null, 2)}
              </pre>
            </div>
            <div className="modal-footer" style={{ display: 'flex', justifyContent: 'space-between', width: '100%' }}>
              <button
                type="button"
                className="btn btn-primary"
                style={{ backgroundColor: '#ea580c', borderColor: '#ea580c', display: 'flex', alignItems: 'center', gap: '6px' }}
                onClick={() => {
                  const recordId = getRecordId(selectedRecord);
                  onReportBug({
                    title: `[BUG] Tabela: ${selectedTable} - Registro ID: ${recordId}`,
                    description: `Inspecionei o registro na tabela \`${selectedTable}\` e encontrei comportamento anômalo:\n\n\`\`\`json\n${JSON.stringify(selectedRecord, null, 2)}\n\`\`\``,
                    logId: null,
                  });
                  setSelectedRecord(null);
                }}
              >
                <span>🐞</span> Reportar Bug Deste Registro
              </button>
              <button type="button" className="btn btn-secondary" onClick={() => setSelectedRecord(null)}>Fechar</button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}
