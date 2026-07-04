import React, { useEffect, useState } from 'react';
import { useAuth } from '../context/AuthContext';
import {
  fetchGithubIssues,
  fetchIssueTimeline,
  closeIssue,
  reopenIssue,
  fetchIssueComments,
  addIssueComment,
} from '../services/api';
import type { GithubIssue, GithubTimelineEvent, GithubComment } from '../types';
import { getErrorMessage } from '../utils/errors';

export default function IssuesPage() {
  const { currentUser } = useAuth();
  const [issues, setIssues] = useState<GithubIssue[]>([]);
  const [isLoading, setIsLoading] = useState(false);
  const [error, setError] = useState('');

  // Filters
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<'all' | 'open' | 'closed'>('all');
  const [labelFilter, setLabelFilter] = useState('all');

  // Selected issue detail
  const [selectedIssue, setSelectedIssue] = useState<GithubIssue | null>(null);
  const [timeline, setTimeline] = useState<GithubTimelineEvent[]>([]);
  const [isTimelineLoading, setIsTimelineLoading] = useState(false);
  const [isClosing, setIsClosing] = useState(false);
  const [isReopening, setIsReopening] = useState(false);

  // Comments drawer
  const [isCommentsOpen, setIsCommentsOpen] = useState(false);
  const [isCommentsMaximized, setIsCommentsMaximized] = useState(false);
  const [comments, setComments] = useState<GithubComment[]>([]);
  const [isCommentsLoading, setIsCommentsLoading] = useState(false);
  const [newCommentText, setNewCommentText] = useState('');
  const [isSubmitting, setIsSubmitting] = useState(false);

  useEffect(() => {
    if (!currentUser) return;
    let isMounted = true;
    Promise.resolve().then(() => {
      if (!isMounted) return;
      setIsLoading(true);
      setError('');
    });
    fetchGithubIssues()
      .then(setIssues)
      .catch(err => setError(err.message))
      .finally(() => {
        if (isMounted) setIsLoading(false);
      });
    return () => { isMounted = false; };
  }, [currentUser]);

  const loadTimeline = async (number: number) => {
    if (!currentUser) return;
    setIsTimelineLoading(true);
    try {
      setTimeline(await fetchIssueTimeline(number));
    } catch {
      // non-critical
    } finally {
      setIsTimelineLoading(false);
    }
  };

  const selectIssue = (issue: GithubIssue) => {
    setSelectedIssue(issue);
    loadTimeline(issue.number);
    setIsCommentsOpen(false);
  };

  const handleClose = async (number: number, reason: string) => {
    if (!currentUser) return;
    setIsClosing(true);
    try {
      await closeIssue(number, reason);
      setIssues(prev => prev.map(i => i.number === number ? { ...i, state: 'closed', state_reason: reason } : i));
      if (selectedIssue?.number === number) {
        setSelectedIssue(prev => prev ? { ...prev, state: 'closed', state_reason: reason } : prev);
      }
      await loadTimeline(number);
    } catch (err: unknown) {
      setError(getErrorMessage(err));
    } finally {
      setIsClosing(false);
    }
  };

  const handleReopen = async (number: number) => {
    if (!currentUser) return;
    setIsReopening(true);
    try {
      await reopenIssue(number);
      setIssues(prev => prev.map(i => i.number === number ? { ...i, state: 'open', state_reason: null } : i));
      if (selectedIssue?.number === number) {
        setSelectedIssue(prev => prev ? { ...prev, state: 'open', state_reason: null } : prev);
      }
      await loadTimeline(number);
    } catch (err: unknown) {
      setError(getErrorMessage(err));
    } finally {
      setIsReopening(false);
    }
  };

  const openComments = async (number: number) => {
    if (!currentUser) return;
    setIsCommentsOpen(true);
    setIsCommentsLoading(true);
    try {
      setComments(await fetchIssueComments(number));
    } catch {
      // non-critical
    } finally {
      setIsCommentsLoading(false);
    }
  };

  const handleAddComment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!currentUser || !selectedIssue || !newCommentText.trim() || isSubmitting) return;
    setIsSubmitting(true);
    try {
      const newComment = await addIssueComment(selectedIssue.number, newCommentText.trim());
      setComments(prev => [...prev, newComment]);
      setNewCommentText('');
    } catch (err: unknown) {
      alert(getErrorMessage(err));
    } finally {
      setIsSubmitting(false);
    }
  };

  // Derived
  const allLabels = Array.from(new Set<string>(issues.flatMap(i => i.labels?.map(l => l.name) ?? [])));
  const filteredIssues = issues.filter(issue => {
    const matchSearch = issue.title?.toLowerCase().includes(search.toLowerCase()) ||
      (issue.body && issue.body.toLowerCase().includes(search.toLowerCase())) ||
      String(issue.number).includes(search);
    const matchStatus = statusFilter === 'all' || issue.state === statusFilter;
    const matchLabel = labelFilter === 'all' || issue.labels?.some(l => l.name === labelFilter);
    return matchSearch && matchStatus && matchLabel;
  });

  return (
    <div className="animate-fade-in" style={{ display: 'flex', gap: '24px', minHeight: '65vh', flexWrap: 'wrap', alignItems: 'stretch', position: 'relative' }}>
      {error && <div className="alert-error" style={{ width: '100%' }}>{error}</div>}

      {/* Left: Issues list */}
      <div className="table-container" style={{ flex: '1 1 380px', display: 'flex', flexDirection: 'column', maxHeight: '75vh', overflowY: 'auto' }}>
        <div className="table-header-toolbar" style={{ backgroundColor: 'hsla(224, 18%, 15%, 0.2)', padding: '16px', display: 'flex', flexDirection: 'column', gap: '12px' }}>
          <span style={{ fontWeight: 600, fontSize: '15px' }}>📋 Tarefas e Issues ({filteredIssues.length})</span>
          <div style={{ display: 'flex', flexDirection: 'column', gap: '8px' }}>
            <input
              type="text"
              placeholder="Buscar por título, desc. ou #..."
              value={search}
              onChange={e => setSearch(e.target.value)}
              style={{ padding: '8px 12px', borderRadius: '6px', border: '1px solid hsla(0,0%,100%,0.1)', backgroundColor: 'hsla(0,0%,0%,0.2)', color: '#fff', fontSize: '13px', outline: 'none' }}
            />
            <div style={{ display: 'flex', gap: '8px' }}>
              {[
                { value: statusFilter, onChange: (v: string) => setStatusFilter(v as 'all' | 'open' | 'closed'), options: [['all', 'Todos Status'], ['open', 'Abertas (Open)'], ['closed', 'Fechadas (Closed)']] },
                { value: labelFilter, onChange: setLabelFilter, options: [['all', 'Todas Labels'], ...allLabels.map(l => [l, l])] },
              ].map((sel, si) => (
                <select key={si} value={sel.value} onChange={e => sel.onChange(e.target.value)} style={{ flex: 1, padding: '6px 10px', borderRadius: '6px', border: '1px solid hsla(0,0%,100%,0.1)', backgroundColor: 'hsla(0,0%,0%,0.2)', color: '#fff', fontSize: '12px', cursor: 'pointer' }}>
                  {sel.options.map(([v, l]) => <option key={v} value={v}>{l}</option>)}
                </select>
              ))}
            </div>
          </div>
        </div>

        {isLoading ? (
          <div style={{ padding: '40px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>
            <div className="spinner" style={{ border: '4px solid rgba(255,255,255,0.1)', width: '32px', height: '32px', borderRadius: '50%', borderLeftColor: '#f97316', animation: 'spin 1s linear infinite', margin: '0 auto 12px auto' }} />
            Sincronizando com GitHub...
          </div>
        ) : (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '1px', backgroundColor: 'hsl(var(--border-subtle))' }}>
            {filteredIssues.map(issue => {
              const isSelected = selectedIssue?.number === issue.number;
              return (
                <div
                  key={issue.number}
                  onClick={() => selectIssue(issue)}
                  style={{ padding: '16px', backgroundColor: isSelected ? 'hsla(24, 95%, 53%, 0.08)' : 'hsla(224, 15%, 12%, 0.4)', borderLeft: isSelected ? '4px solid #f97316' : '4px solid transparent', cursor: 'pointer', transition: 'all 0.2s', display: 'flex', flexDirection: 'column', gap: '8px' }}
                >
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', gap: '10px' }}>
                    <span style={{ fontSize: '14px', fontWeight: 600, color: isSelected ? '#f97316' : 'hsl(var(--text-primary))', lineHeight: '1.3' }}>
                      #{issue.number} - {issue.title}
                    </span>
                    <span className={`badge ${issue.state === 'open' ? 'member' : 'system-admin'}`} style={{ fontSize: '9px', textTransform: 'uppercase', padding: '2px 6px' }}>{issue.state}</span>
                  </div>
                  <div style={{ display: 'flex', flexWrap: 'wrap', gap: '6px' }}>
                    {issue.labels?.map(label => (
                      <span key={label.name} style={{ fontSize: '10px', padding: '1px 6px', borderRadius: '4px', border: '1px solid hsla(0,0%,100%,0.08)', backgroundColor: `#${label.color}18`, color: `#${label.color}`, fontWeight: 500 }}>
                        {label.name}
                      </span>
                    ))}
                  </div>
                  <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', fontSize: '11px', color: 'hsl(var(--text-muted))', marginTop: '4px' }}>
                    <span>Criado em: {new Date(issue.created_at).toLocaleDateString('pt-BR')}</span>
                    {issue.assignee && (
                      <div style={{ display: 'flex', alignItems: 'center', gap: '4px' }}>
                        <img src={issue.assignee.avatar_url} alt={issue.assignee.login} style={{ width: '16px', height: '16px', borderRadius: '50%', border: '1px solid rgba(255,255,255,0.2)' }} />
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

      {/* Right: Issue detail panel */}
      <div className="table-container" style={{ flex: '2 1 500px', padding: '24px', display: 'flex', flexDirection: 'column', gap: '20px', minHeight: '60vh', maxHeight: '75vh', position: 'relative', overflow: 'hidden' }}>
        {selectedIssue ? (
          <div style={{ display: 'flex', flexDirection: 'column', gap: '20px', flex: 1, overflowY: 'auto', paddingRight: '8px' }}>
            {/* Header */}
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: '16px', borderBottom: '1px solid hsl(var(--border-subtle))', paddingBottom: '16px' }}>
              <div style={{ flex: 1, minWidth: '200px' }}>
                <div style={{ display: 'flex', alignItems: 'center', gap: '8px', marginBottom: '4px' }}>
                  <span style={{ fontSize: '12px', color: 'hsl(var(--text-muted))', fontFamily: 'monospace' }}>ISSUE #{selectedIssue.number}</span>
                  <span className={`badge ${selectedIssue.state === 'open' ? 'member' : 'system-admin'}`} style={{ textTransform: 'uppercase', fontSize: '10px' }}>{selectedIssue.state}</span>
                  {selectedIssue.state_reason && <span style={{ fontSize: '11px', color: 'hsl(var(--text-muted))', fontStyle: 'italic' }}>({selectedIssue.state_reason})</span>}
                </div>
                <h3 style={{ fontSize: '20px', fontWeight: 700, color: 'hsl(var(--text-primary))' }}>{selectedIssue.title}</h3>
              </div>
              <div style={{ display: 'flex', gap: '8px', alignItems: 'center' }}>
                <button
                  className="btn btn-secondary"
                  onClick={() => isCommentsOpen ? setIsCommentsOpen(false) : openComments(selectedIssue.number)}
                  style={{ fontSize: '13px', padding: '6px 12px', display: 'flex', alignItems: 'center', gap: '6px', backgroundColor: isCommentsOpen ? 'hsla(24, 95%, 53%, 0.15)' : 'transparent', color: isCommentsOpen ? '#f97316' : 'inherit', borderColor: isCommentsOpen ? '#f97316' : 'hsl(var(--border-subtle))' }}
                >
                  💬 Comentários {selectedIssue.comments !== undefined ? `(${selectedIssue.comments})` : ''}
                </button>
                {selectedIssue.state === 'open' ? (
                  <>
                    <button className="btn btn-primary" onClick={() => handleClose(selectedIssue.number, 'completed')} disabled={isClosing} style={{ backgroundColor: '#10b981', borderColor: '#10b981', fontSize: '13px', padding: '6px 12px' }}>
                      {isClosing ? 'Processando...' : '✓ Concluída'}
                    </button>
                    <button className="btn btn-secondary" onClick={() => handleClose(selectedIssue.number, 'not_planned')} disabled={isClosing} style={{ fontSize: '13px', padding: '6px 12px' }}>Ignorar</button>
                  </>
                ) : (
                  <button className="btn btn-primary" onClick={() => handleReopen(selectedIssue.number)} disabled={isReopening} style={{ backgroundColor: '#f97316', borderColor: '#f97316', fontSize: '13px', padding: '6px 12px' }}>
                    {isReopening ? 'Processando...' : '↺ Reabrir Issue'}
                  </button>
                )}
              </div>
            </div>

            {/* Description */}
            <div>
              <h4 style={{ fontSize: '14px', fontWeight: 600, color: 'hsl(var(--text-muted))', marginBottom: '8px', textTransform: 'uppercase', letterSpacing: '0.5px' }}>Descrição</h4>
              <div style={{ backgroundColor: 'rgba(0,0,0,0.15)', padding: '16px', borderRadius: '8px', border: '1px solid hsl(var(--border-subtle))', fontSize: '13.5px', lineHeight: '1.6', color: 'hsl(var(--text-muted))', whiteSpace: 'pre-wrap' }}>
                {selectedIssue.body || <span style={{ fontStyle: 'italic', opacity: 0.5 }}>Sem descrição fornecida.</span>}
              </div>
            </div>

            {/* Meta grid */}
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(200px, 1fr))', gap: '16px' }}>
              <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.02)', padding: '12px', borderRadius: '8px', border: '1px solid hsl(var(--border-subtle))' }}>
                <span style={{ fontSize: '11px', color: 'hsl(var(--text-muted))' }}>Link Externo</span>
                <div style={{ marginTop: '4px' }}>
                  <a href={selectedIssue.html_url} target="_blank" rel="noopener noreferrer" style={{ color: '#f97316', fontSize: '13px', fontWeight: 500, textDecoration: 'underline' }}>Abrir no GitHub ↗</a>
                </div>
              </div>
              <div style={{ backgroundColor: 'hsla(220, 20%, 98%, 0.02)', padding: '12px', borderRadius: '8px', border: '1px solid hsl(var(--border-subtle))' }}>
                <span style={{ fontSize: '11px', color: 'hsl(var(--text-muted))' }}>Responsável</span>
                <div style={{ marginTop: '4px', fontSize: '13px', fontWeight: 500, display: 'flex', alignItems: 'center', gap: '6px' }}>
                  {selectedIssue.assignee ? (
                    <><img src={selectedIssue.assignee.avatar_url} alt="" style={{ width: '18px', height: '18px', borderRadius: '50%' }} /><span>{selectedIssue.assignee.login}</span></>
                  ) : <span style={{ color: 'hsl(var(--text-dim))', fontStyle: 'italic' }}>Não atribuído</span>}
                </div>
              </div>
            </div>

            {/* Timeline */}
            <div style={{ borderTop: '1px solid hsl(var(--border-subtle))', paddingTop: '20px' }}>
              <h4 style={{ fontSize: '14px', fontWeight: 600, color: 'hsl(var(--text-muted))', marginBottom: '16px', textTransform: 'uppercase', letterSpacing: '0.5px' }}>
                🛠️ Linha do Tempo e Correções (Branches / Commits)
              </h4>
              {isTimelineLoading ? (
                <div style={{ padding: '20px', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>
                  <div className="spinner" style={{ border: '3px solid rgba(255,255,255,0.1)', width: '24px', height: '24px', borderRadius: '50%', borderLeftColor: '#f97316', animation: 'spin 1s linear infinite', margin: '0 auto 8px auto' }} />
                  Buscando referências do Git...
                </div>
              ) : (
                <div style={{ display: 'flex', flexDirection: 'column', gap: '16px', paddingLeft: '8px' }}>
                  {timeline.filter(e => e.event === 'referenced' || e.event === 'closed').map((event, idx, arr) => {
                    const isCommit = event.event === 'referenced' && event.commit_id;
                    return (
                      <div key={idx} style={{ display: 'flex', gap: '12px', position: 'relative' }}>
                        {idx < arr.length - 1 && <div style={{ position: 'absolute', left: '7px', top: '16px', bottom: '-20px', width: '2px', backgroundColor: 'hsl(var(--border-subtle))' }} />}
                        <div style={{ width: '16px', height: '16px', borderRadius: '50%', backgroundColor: isCommit ? '#10b981' : '#ef4444', display: 'flex', alignItems: 'center', justifyContent: 'center', fontSize: '8px', color: '#fff', zIndex: 2, marginTop: '4px' }}>
                          {isCommit ? '✓' : '✖'}
                        </div>
                        <div style={{ flexGrow: 1 }}>
                          <div style={{ fontSize: '13px', color: 'hsl(var(--text-primary))' }}>
                            <strong>{event.actor?.login}</strong> {isCommit ? 'vinculou um commit de correção' : 'encerrou a issue'}
                          </div>
                          {isCommit && (
                            <div style={{ marginTop: '6px', padding: '8px 12px', backgroundColor: 'rgba(0,0,0,0.1)', border: '1px solid rgba(255,255,255,0.04)', borderRadius: '6px', fontFamily: 'monospace', fontSize: '12px' }}>
                              <span style={{ color: '#38bdf8' }}>[{event.commit_id?.substring(0, 7)}]</span> {event.message || 'Sem mensagem de commit'}
                            </div>
                          )}
                          <div style={{ fontSize: '11px', color: 'hsl(var(--text-muted))', marginTop: '4px' }}>{new Date(event.created_at).toLocaleString('pt-BR')}</div>
                        </div>
                      </div>
                    );
                  })}
                  {timeline.filter(e => e.event === 'referenced' || e.event === 'closed').length === 0 && (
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

        {/* Comments Drawer */}
        {selectedIssue && (
          <div style={{ position: 'absolute', top: 0, right: 0, width: isCommentsMaximized ? '90%' : '380px', height: '100%', backgroundColor: 'hsl(var(--bg-glass-heavy) / 98%)', backdropFilter: 'blur(16px)', borderLeft: '1px solid hsl(var(--border-subtle))', transform: isCommentsOpen ? 'translateX(0)' : 'translateX(100%)', transition: 'transform 0.3s cubic-bezier(0.4, 0, 0.2, 1), width 0.3s cubic-bezier(0.4, 0, 0.2, 1)', display: 'flex', flexDirection: 'column', zIndex: 10, boxShadow: '-8px 0 24px rgba(0,0,0,0.3)' }}>
            <div style={{ padding: '18px 20px', borderBottom: '1px solid hsl(var(--border-subtle))', display: 'flex', justifyContent: 'space-between', alignItems: 'center', backgroundColor: 'rgba(0,0,0,0.1)' }}>
              <span style={{ fontWeight: 600, fontSize: '15px' }}>💬 Comentários (#{selectedIssue.number})</span>
              <div style={{ display: 'flex', alignItems: 'center', gap: '12px' }}>
                <button type="button" onClick={() => setIsCommentsMaximized(!isCommentsMaximized)} style={{ background: 'none', border: 'none', color: 'hsl(var(--text-muted))', fontSize: '14px', cursor: 'pointer', padding: '4px' }} title={isCommentsMaximized ? 'Minimizar' : 'Maximizar'}>
                  {isCommentsMaximized ? '🗗' : '🗖'}
                </button>
                <button onClick={() => setIsCommentsOpen(false)} style={{ background: 'none', border: 'none', color: 'hsl(var(--text-muted))', fontSize: '18px', cursor: 'pointer', padding: '4px' }}>✕</button>
              </div>
            </div>

            <div style={{ flex: 1, overflowY: 'auto', padding: '20px', display: 'flex', flexDirection: 'column', gap: '16px' }}>
              {isCommentsLoading ? (
                <div style={{ padding: '40px 0', textAlign: 'center', color: 'hsl(var(--text-dim))' }}>
                  <div className="spinner" style={{ border: '3px solid rgba(255,255,255,0.1)', width: '24px', height: '24px', borderRadius: '50%', borderLeftColor: '#f97316', animation: 'spin 1s linear infinite', margin: '0 auto 8px auto' }} />
                  Buscando comentários...
                </div>
              ) : comments.length === 0 ? (
                <div style={{ textAlign: 'center', color: 'hsl(var(--text-dim))', padding: '30px 10px', fontStyle: 'italic', fontSize: '13px' }}>Nenhum comentário nesta issue ainda.</div>
              ) : (
                comments.map(comment => (
                  <div key={comment.id} style={{ display: 'flex', flexDirection: 'column', gap: '6px', backgroundColor: 'hsla(0,0%,100%,0.02)', border: '1px solid hsla(0,0%,100%,0.04)', borderRadius: '8px', padding: '12px' }}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center' }}>
                      <div style={{ display: 'flex', alignItems: 'center', gap: '6px' }}>
                        <img src={comment.user?.avatar_url} alt="" style={{ width: '16px', height: '16px', borderRadius: '50%' }} />
                        <span style={{ fontSize: '12px', fontWeight: 600, color: '#f97316' }}>{comment.user?.login}</span>
                      </div>
                      <span style={{ fontSize: '10px', color: 'hsl(var(--text-muted))' }}>{new Date(comment.created_at).toLocaleString('pt-BR')}</span>
                    </div>
                    <p style={{ fontSize: '13px', color: 'hsl(var(--text-primary))', lineHeight: '1.4', whiteSpace: 'pre-wrap', margin: 0 }}>{comment.body}</p>
                  </div>
                ))
              )}
            </div>

            <form onSubmit={handleAddComment} style={{ padding: '16px 20px', borderTop: '1px solid hsl(var(--border-subtle))', backgroundColor: 'rgba(0,0,0,0.15)', display: 'flex', flexDirection: 'column', gap: '10px' }}>
              <textarea
                placeholder="Escreva um comentário (suporta markdown)..."
                value={newCommentText}
                onChange={e => setNewCommentText(e.target.value)}
                required
                rows={3}
                style={{ width: '100%', padding: '10px 12px', borderRadius: '6px', border: '1px solid hsla(0,0%,100%,0.1)', backgroundColor: 'hsla(0,0%,0%,0.2)', color: '#fff', fontSize: '13px', outline: 'none', resize: 'vertical', fontFamily: 'inherit' }}
              />
              <button type="submit" disabled={isSubmitting || !newCommentText.trim()} className="btn btn-primary" style={{ alignSelf: 'flex-end', fontSize: '12px', padding: '6px 16px', backgroundColor: '#f97316', borderColor: '#f97316', opacity: (isSubmitting || !newCommentText.trim()) ? 0.5 : 1 }}>
                {isSubmitting ? 'Enviando...' : 'Comentar'}
              </button>
            </form>
          </div>
        )}
      </div>
    </div>
  );
}
