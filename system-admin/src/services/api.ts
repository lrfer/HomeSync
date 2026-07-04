import { authFetch, API_BASE } from './authFetch';
import type {
  User, Family, SystemLog, DbStats,
  GithubIssue, GithubTimelineEvent, GithubComment,
} from '../types';

/**
 * R18-QA2: extrai a mensagem de erro de uma resposta só quando ela é JSON.
 * Um gateway/proxy pode devolver HTML (ex.: 502) — nesse caso `res.json()`
 * lançaria e mascararia o erro real; validamos o Content-Type antes de parsear
 * e sempre preservamos o status HTTP na mensagem para facilitar o debug.
 */
async function extractErrorMessage(res: Response, fallback: string): Promise<string> {
  const contentType = res.headers.get('content-type') ?? '';
  if (contentType.includes('application/json')) {
    try {
      const body: unknown = await res.json();
      if (body && typeof body === 'object' && 'message' in body) {
        const message = (body as { message?: unknown }).message;
        if (typeof message === 'string' && message) return message;
      }
    } catch {
      // corpo anunciado como JSON mas inválido → cai no fallback rico abaixo
    }
  }
  return `${fallback} (HTTP ${res.status})`;
}

// ── Auth ──────────────────────────────────────────────────────────────────────

export async function loginUser(email: string, password: string) {
  const res = await authFetch(`${API_BASE}/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password }),
  });
  if (!res.ok) {
    throw new Error(await extractErrorMessage(res, 'Erro na autenticação.'));
  }
  return res.json() as Promise<{ user: User; token: string; refreshToken?: string }>;
}

export async function registerUser(email: string, password: string) {
  const res = await authFetch(`${API_BASE}/auth/register`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ email, password, name: 'System Admin' }),
  });
  if (!res.ok) {
    throw new Error(await extractErrorMessage(res, 'Erro no cadastro.'));
  }
  return res.json() as Promise<{ user: User; token: string; refreshToken?: string }>;
}

// ── Users ─────────────────────────────────────────────────────────────────────

export async function fetchUsers(signal?: AbortSignal): Promise<User[]> {
  const res = await authFetch(`${API_BASE}/auth/users`, { signal });
  if (!res.ok) throw new Error('Não foi possível carregar os usuários.');
  return res.json();
}

export async function updateUserRole(
  userId: string,
  payload: { role: string; allowedTabs: string[] }
) {
  const res = await authFetch(
    `${API_BASE}/auth/update-member-role/${userId}`,
    { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) }
  );
  if (!res.ok) {
    throw new Error(await extractErrorMessage(res, 'Falha ao atualizar permissões.'));
  }
}

export async function deleteUser(userId: string) {
  const res = await authFetch(
    `${API_BASE}/auth/users/${userId}`,
    { method: 'DELETE' }
  );
  if (!res.ok) throw new Error('Falha ao excluir usuário.');
}

// ── Families ──────────────────────────────────────────────────────────────────

export async function fetchFamilies(signal?: AbortSignal): Promise<Family[]> {
  const res = await authFetch(`${API_BASE}/auth/families`, { signal });
  if (!res.ok) throw new Error('Não foi possível carregar as famílias.');
  return res.json();
}

// ── Logs ──────────────────────────────────────────────────────────────────────

export interface LogsQuery {
  level?: string;
  source?: string;
  search?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export interface LogsPage {
  logs: SystemLog[];
  totalItems: number;
  totalPages: number;
}

export async function fetchLogs(q: LogsQuery): Promise<LogsPage> {
  const params = new URLSearchParams({
    level: q.level || 'all',
    source: q.source || 'all',
    search: q.search || '',
    from: q.from || '',
    to: q.to || '',
    page: String(q.page ?? 1),
    pageSize: String(q.pageSize ?? 7),
  });
  const res = await authFetch(`${API_BASE}/logs?${params}`);
  if (!res.ok) throw new Error('Não foi possível carregar os logs.');
  return res.json();
}

export async function clearLogs() {
  const res = await authFetch(`${API_BASE}/logs`, { method: 'DELETE' });
  if (!res.ok) throw new Error('Erro ao limpar os logs.');
}

// ── DB Stats ──────────────────────────────────────────────────────────────────

export async function fetchDbStats(): Promise<DbStats | null> {
  const res = await authFetch(`${API_BASE}/logs/db-stats`);
  if (!res.ok) return null;
  return res.json() as Promise<DbStats>;
}

// ── Database Manager ──────────────────────────────────────────────────────────

export async function fetchTables(): Promise<string[]> {
  const res = await authFetch(`${API_BASE}/logs/db-tables`);
  if (!res.ok) throw new Error('Não foi possível carregar as tabelas.');
  return res.json();
}

export async function fetchTableRows(
  tableName: string,
  page: number,
  pageSize = 10
) {
  const res = await authFetch(
    `${API_BASE}/logs/db-tables/${tableName}?page=${page}&pageSize=${pageSize}`
  );
  if (!res.ok) throw new Error('Não foi possível carregar os registros.');
  return res.json() as Promise<{ items: Record<string, unknown>[]; totalPages: number; totalItems: number }>;
}

// ── Bug Report ────────────────────────────────────────────────────────────────

export async function sendBugReport(
  payload: { title: string; description: string; logId: string | null }
) {
  const res = await authFetch(`${API_BASE}/logs/report-bug`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  });
  if (!res.ok) {
    throw new Error(await extractErrorMessage(res, 'Erro ao enviar relato de bug.'));
  }
  return res.json() as Promise<{ message: string; issueUrl?: string; issueNumber?: number }>;
}

// ── GitHub Issues ─────────────────────────────────────────────────────────────

export async function fetchGithubIssues() {
  const res = await authFetch(`${API_BASE}/logs/github-issues`);
  if (!res.ok) throw new Error('Não foi possível carregar as issues do GitHub.');
  return res.json() as Promise<GithubIssue[]>;
}

export async function fetchIssueTimeline(issueNumber: number) {
  const res = await authFetch(
    `${API_BASE}/logs/github-issues/${issueNumber}/timeline`
  );
  if (!res.ok) throw new Error('Não foi possível carregar a linha do tempo.');
  return res.json() as Promise<GithubTimelineEvent[]>;
}

export async function closeIssue(issueNumber: number, reason: string) {
  const res = await authFetch(
    `${API_BASE}/logs/github-issues/${issueNumber}/close?stateReason=${reason}`,
    { method: 'PATCH' }
  );
  if (!res.ok) throw new Error('Erro ao fechar a issue.');
  return res.json();
}

export async function reopenIssue(issueNumber: number) {
  const res = await authFetch(
    `${API_BASE}/logs/github-issues/${issueNumber}/reopen`,
    { method: 'PATCH' }
  );
  if (!res.ok) throw new Error('Erro ao reabrir a issue.');
  return res.json();
}

export async function fetchIssueComments(issueNumber: number) {
  const res = await authFetch(
    `${API_BASE}/logs/github-issues/${issueNumber}/comments`
  );
  if (!res.ok) throw new Error('Não foi possível carregar os comentários.');
  return res.json() as Promise<GithubComment[]>;
}

export async function addIssueComment(issueNumber: number, body: string) {
  const res = await authFetch(
    `${API_BASE}/logs/github-issues/${issueNumber}/comments`,
    { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ body }) }
  );
  if (!res.ok) throw new Error('Erro ao publicar comentário.');
  return res.json() as Promise<GithubComment>;
}
