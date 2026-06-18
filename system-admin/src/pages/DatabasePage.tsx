import React, { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { fetchCollections, fetchCollectionData } from '../services/api';

interface Props {
  onReportBug: (opts: { title: string; description: string; logId: string | null }) => void;
}

export default function DatabasePage({ onReportBug }: Props) {
  const { currentUser } = useAuth();
  const [collections, setCollections] = useState<string[]>([]);
  const [selectedCollection, setSelectedCollection] = useState('');
  const [collectionData, setCollectionData] = useState<any[]>([]);
  const [page, setPage] = useState(1);
  const [totalPages, setTotalPages] = useState(1);
  const [totalItems, setTotalItems] = useState(0);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState('');
  const [selectedDoc, setSelectedDoc] = useState<any>(null);

  useEffect(() => {
    if (!currentUser) return;
    fetchCollections(currentUser.id!)
      .then(data => {
        setCollections(data);
        if (data.length > 0) setSelectedCollection(data[0]);
      })
      .catch(err => setError(err.message));
  }, [currentUser]);

  useEffect(() => {
    if (!currentUser || !selectedCollection) return;
    setIsLoading(true);
    setError('');
    fetchCollectionData(selectedCollection, currentUser.id!, page)
      .then(data => {
        setCollectionData(data.items || []);
        setTotalPages(data.totalPages || 1);
        setTotalItems(data.totalItems || 0);
      })
      .catch(err => setError(err.message))
      .finally(() => setIsLoading(false));
  }, [currentUser, selectedCollection, page]);

  const selectCollection = (name: string) => {
    setSelectedCollection(name);
    setPage(1);
  };

  return (
    <>
      <div className="animate-fade-in" style={{ display: 'flex', gap: '24px', minHeight: '60vh', flexWrap: 'wrap' }}>
        {/* Collections sidebar */}
        <div style={{ flex: '1 1 250px', backgroundColor: 'hsla(220, 20%, 98%, 0.02)', border: '1px solid hsl(var(--border-subtle))', borderRadius: '12px', padding: '16px' }}>
          <h3 style={{ fontSize: '15px', fontWeight: 600, marginBottom: '12px', color: 'hsl(var(--text-muted))', textTransform: 'uppercase', letterSpacing: '0.5px' }}>
            🗄️ Tabelas PostgreSQL
          </h3>
          <div style={{ display: 'flex', flexDirection: 'column', gap: '6px' }}>
            {collections.map(name => (
              <button
                key={name}
                onClick={() => selectCollection(name)}
                style={{
                  textAlign: 'left', padding: '10px 14px', borderRadius: '8px', border: 'none',
                  backgroundColor: selectedCollection === name ? 'hsla(24, 95%, 53%, 0.15)' : 'transparent',
                  color: selectedCollection === name ? '#f97316' : 'inherit',
                  fontWeight: selectedCollection === name ? 600 : 500,
                  cursor: 'pointer', transition: 'all 0.2s',
                  display: 'flex', alignItems: 'center', justifyContent: 'space-between',
                }}
              >
                <span>📄 {name}</span>
                <span style={{ fontSize: '11px', opacity: 0.6 }}>➔</span>
              </button>
            ))}
            {collections.length === 0 && (
              <p style={{ fontSize: '13px', color: 'hsl(var(--text-dim))', fontStyle: 'italic' }}>Carregando tabelas...</p>
            )}
          </div>
        </div>

        {/* Data view */}
        <div className="table-container" style={{ flex: '3 1 600px', display: 'flex', flexDirection: 'column' }}>
          <div className="table-header-toolbar" style={{ backgroundColor: 'hsla(224, 18%, 15%, 0.2)', display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
            <div style={{ fontWeight: 600, fontSize: '15px' }}>
              Tabela: <code style={{ color: '#22d3ee', fontSize: '16px' }}>{selectedCollection || 'Nenhuma'}</code>
            </div>
            <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))' }}>
              Total de registros: <strong>{totalItems}</strong>
            </div>
          </div>

          {error && <div className="alert-error">{error}</div>}

          {isLoading ? (
            <div style={{ padding: '60px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>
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
                    {collectionData.map((doc, idx) => {
                      const docId = doc._id?.$oid || doc._id || doc.Id || doc.id || 'N/A';
                      const summaryFields = Object.entries(doc)
                        .filter(([k]) => k !== '_id' && k !== 'id' && k !== 'passwordHash' && k !== 'stackTrace')
                        .slice(0, 4)
                        .map(([k, v]) => {
                          const valStr = typeof v === 'object' ? JSON.stringify(v) : String(v);
                          return `${k}: ${valStr.length > 30 ? valStr.substring(0, 30) + '...' : valStr}`;
                        })
                        .join(' | ');
                      return (
                        <tr key={docId}>
                          <td style={{ color: 'hsl(var(--text-muted))', fontWeight: 600 }}>{(page - 1) * 10 + idx + 1}</td>
                          <td><code style={{ fontSize: '12px', color: '#a78bfa', fontFamily: 'monospace' }}>{docId}</code></td>
                          <td>
                            <div style={{ fontSize: '13px', color: 'hsl(var(--text-muted))', maxWidth: '450px', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }} title={summaryFields}>
                              {summaryFields || <span style={{ fontStyle: 'italic', opacity: 0.5 }}>Registro vazio</span>}
                            </div>
                          </td>
                          <td style={{ textAlign: 'center' }}>
                            <button className="btn-action" title="Ver JSON Completo" onClick={() => setSelectedDoc(doc)} style={{ padding: '6px 12px', fontSize: '13px', display: 'inline-flex', alignItems: 'center', gap: '4px' }}>
                              <span>🔍</span> Exibir
                            </button>
                          </td>
                        </tr>
                      );
                    })}
                    {collectionData.length === 0 && (
                      <tr><td colSpan={4} style={{ textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '40px' }}>Nenhum registro encontrado nesta tabela.</td></tr>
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

      {/* DB Document JSON Viewer Modal */}
      {selectedDoc && (
        <div className="modal-overlay" style={{ display: 'flex' }}>
          <div className="modal-content" style={{ maxWidth: '750px', width: '90%' }}>
            <div className="modal-header">
              <h3 className="modal-title">📄 Documento MongoDB Bruto</h3>
              <button className="btn-close-modal" onClick={() => setSelectedDoc(null)}>✕</button>
            </div>
            <div className="modal-body" style={{ maxHeight: '70vh', overflowY: 'auto' }}>
              <pre style={{ backgroundColor: 'rgba(0,0,0,0.4)', padding: '16px', borderRadius: '6px', fontFamily: 'Consolas, monospace', fontSize: '12px', overflowX: 'auto', whiteSpace: 'pre-wrap', border: '1px solid rgba(255,255,255,0.05)', color: '#e5e7eb', textAlign: 'left' }}>
                {JSON.stringify(selectedDoc, null, 2)}
              </pre>
            </div>
            <div className="modal-footer" style={{ display: 'flex', justifyContent: 'space-between', width: '100%' }}>
              <button
                type="button"
                className="btn btn-primary"
                style={{ backgroundColor: '#ea580c', borderColor: '#ea580c', display: 'flex', alignItems: 'center', gap: '6px' }}
                onClick={() => {
                  const docId = selectedDoc._id?.$oid || selectedDoc._id || selectedDoc.id || 'N/A';
                  onReportBug({
                    title: `[BUG] Coleção: ${selectedCollection} - Doc ID: ${docId}`,
                    description: `Inspecionei o documento na coleção \`${selectedCollection}\` e encontrei comportamento anômalo:\n\n\`\`\`json\n${JSON.stringify(selectedDoc, null, 2)}\n\`\`\``,
                    logId: null,
                  });
                  setSelectedDoc(null);
                }}
              >
                <span>🐞</span> Reportar Bug Deste Documento
              </button>
              <button type="button" className="btn btn-secondary" onClick={() => setSelectedDoc(null)}>Fechar</button>
            </div>
          </div>
        </div>
      )}
    </>
  );
}
