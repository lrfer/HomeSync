import React, { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import { sendBugReport, fetchLogs } from '../services/api';
import type { SystemLog } from '../types';
import { getErrorMessage } from '../utils/errors';

interface Props {
  isOpen: boolean;
  initialTitle?: string;
  initialDescription?: string;
  initialLogId?: string | null;
  onClose: () => void;
}

export default function BugReportModal({ isOpen, initialTitle = '', initialDescription = '', initialLogId = null, onClose }: Props) {
  const { currentUser } = useAuth();
  const [title, setTitle] = useState(initialTitle);
  const [description, setDescription] = useState(initialDescription);
  const [logId, setLogId] = useState<string | null>(initialLogId);
  const [recentLogs, setRecentLogs] = useState<SystemLog[]>([]);
  const [isSending, setIsSending] = useState(false);
  const [result, setResult] = useState<{ success: boolean; message: string; issueUrl?: string; issueNumber?: number } | null>(null);

  useEffect(() => {
    if (isOpen) {
      setTitle(initialTitle);
      setDescription(initialDescription);
      setLogId(initialLogId);
      setResult(null);
    }
  }, [isOpen, initialTitle, initialDescription, initialLogId]);

  useEffect(() => {
    if (!isOpen || !currentUser) return;
    fetchLogs({ level: 'all', pageSize: 30 })
      .then(data => setRecentLogs(data.logs || []))
      .catch(() => {});
  }, [isOpen, currentUser]);

  const handleLogSelect = (val: string) => {
    setLogId(val || null);
    if (val) {
      const found = recentLogs.find(l => l.id === val);
      if (found) {
        setTitle(`[BUG] ${found.level} - ${found.message.substring(0, 50)}${found.message.length > 50 ? '...' : ''}`);
        setDescription(`Ocorrência no componente:\n\n* **Mensagem:** ${found.message}\n* **Fonte:** ${found.source}`);
      }
    }
  };

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!title.trim() || !currentUser) return;
    setIsSending(true);
    setResult(null);
    try {
      const data = await sendBugReport({ title: title.trim(), description, logId });
      setResult({ success: true, message: data.message, issueUrl: data.issueUrl, issueNumber: data.issueNumber });
    } catch (err: unknown) {
      setResult({ success: false, message: getErrorMessage(err, 'Erro de conexão.') });
    } finally {
      setIsSending(false);
    }
  };

  if (!isOpen) return null;

  return (
    <div className="modal-overlay" style={{ display: 'flex' }}>
      <div className="modal-content" style={{ maxWidth: '600px', width: '90%' }}>
        <div className="modal-header">
          <h3 className="modal-title">🐛 Reportar Bug no GitHub</h3>
          <button className="btn-close-modal" onClick={onClose}>✕</button>
        </div>
        <form onSubmit={handleSubmit}>
          <div className="modal-body" style={{ textAlign: 'left' }}>
            {result && (
              <div className={`alert-${result.success ? 'success' : 'error'}`} style={{ marginBottom: '16px' }}>
                {result.message}
                {result.success && result.issueUrl && (
                  <div style={{ marginTop: '8px' }}>
                    <a href={result.issueUrl} target="_blank" rel="noopener noreferrer" style={{ color: '#22d3ee', textDecoration: 'underline', fontWeight: 600 }}>
                      Ver Issue #{result.issueNumber} no GitHub ↗
                    </a>
                  </div>
                )}
              </div>
            )}

            <div className="form-group">
              <label className="form-label" htmlFor="bug-log-select">Vincular Log de Erro Recente (Opcional)</label>
              <select id="bug-log-select" className="filter-select" style={{ width: '100%', paddingLeft: '10px' }} value={logId || ''} onChange={e => handleLogSelect(e.target.value)} disabled={isSending}>
                <option value="">-- Selecione um log para anexar (opcional) --</option>
                {recentLogs.map(l => (
                  <option key={l.id} value={l.id}>
                    [{new Date(l.createdAt).toLocaleTimeString()}] {l.level} | {l.source} - {l.message.substring(0, 65)}...
                  </option>
                ))}
              </select>
            </div>

            <div className="form-group">
              <label className="form-label" htmlFor="bug-title">Título do Bug / Issue</label>
              <input id="bug-title" type="text" className="search-input" style={{ paddingLeft: '16px' }} placeholder="Ex: [BUG] Falha na sincronização do painel" value={title} onChange={e => setTitle(e.target.value)} required disabled={isSending} />
            </div>

            <div className="form-group">
              <label className="form-label" htmlFor="bug-desc">Descrição / Comentários adicionais</label>
              <textarea id="bug-desc" className="search-input" style={{ padding: '12px 16px', height: '120px', resize: 'vertical', fontFamily: 'inherit', backgroundColor: 'rgba(0,0,0,0.2)', border: '1px solid hsl(var(--border-subtle))', borderRadius: '6px', color: 'inherit', width: '100%' }} placeholder="Descreva o que ocorreu ou passos para reproduzir..." value={description} onChange={e => setDescription(e.target.value)} disabled={isSending} />
            </div>

            {logId && (
              <div style={{ fontSize: '11px', color: 'hsl(var(--text-muted))', backgroundColor: 'rgba(255,255,255,0.03)', padding: '8px 12px', borderRadius: '4px', border: '1px solid rgba(255,255,255,0.05)', display: 'flex', alignItems: 'center', gap: '6px' }}>
                <span>📎</span>
                <span>Log de erro ID <code>{logId}</code> será anexado automaticamente a esta Issue.</span>
              </div>
            )}
          </div>
          <div className="modal-footer">
            <button type="button" className="btn btn-secondary" onClick={onClose} disabled={isSending}>Fechar</button>
            <button type="submit" className="btn btn-primary" style={{ backgroundColor: '#ea580c', borderColor: '#ea580c' }} disabled={isSending || !title.trim()}>
              {isSending ? 'Enviando...' : 'Enviar para o GitHub'}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}
