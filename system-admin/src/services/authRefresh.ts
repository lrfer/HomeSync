export interface AuthTokens {
  jwtKey: string;
  refreshKey: string;
}

let _refreshPromise: Promise<string | null> | null = null;

// R19-B4: duas abas com 401 simultâneo disparavam DOIS POST /auth/refresh com o MESMO refresh
// token — a detecção de reuso do backend (R17-B3) revoga a cadeia inteira e desloga tudo.
// O lock cross-aba (Web Locks API; _refreshPromise cobre a mesma aba e ambientes sem Locks)
// serializa os refreshes; a janela de "refresh recente" faz a aba perdedora reusar o JWT novo.
const REFRESH_LOCK_NAME = 'homesync-admin-auth-refresh';
const RECENT_REFRESH_WINDOW_MS = 10_000;

function refreshedAtKey(tokens: AuthTokens): string {
  return `${tokens.jwtKey}:refreshedAt`;
}

async function refreshUnderLock(apiBase: string, tokens: AuthTokens): Promise<string | null> {
  // Outra aba pode ter rotacionado o token enquanto esperávamos o lock: se o JWT foi
  // renovado há segundos, usa-o em vez de queimar o refresh token de novo.
  const refreshedAt = parseInt(localStorage.getItem(refreshedAtKey(tokens)) || '0', 10);
  if (refreshedAt && Date.now() - refreshedAt < RECENT_REFRESH_WINDOW_MS) {
    return localStorage.getItem(tokens.jwtKey);
  }

  const refreshToken = localStorage.getItem(tokens.refreshKey);
  if (!refreshToken) return null;

  try {
    const res = await fetch(`${apiBase}/auth/refresh`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken })
    });
    if (!res.ok) return null;
    const data = await res.json();
    if (data.token) {
      localStorage.setItem(tokens.jwtKey, data.token);
      localStorage.setItem(refreshedAtKey(tokens), String(Date.now()));
      if (data.refreshToken) {
        localStorage.setItem(tokens.refreshKey, data.refreshToken);
      }
      return data.token as string;
    }
    return null;
  } catch {
    return null;
  }
}

export async function tryRefreshToken(
  apiBase: string,
  tokens: AuthTokens
): Promise<string | null> {
  if (_refreshPromise) return _refreshPromise;

  const locks: LockManager | undefined =
    typeof navigator !== 'undefined' && 'locks' in navigator ? navigator.locks : undefined;

  _refreshPromise = (locks
    ? locks.request(REFRESH_LOCK_NAME, () => refreshUnderLock(apiBase, tokens))
    : refreshUnderLock(apiBase, tokens))
    .catch(() => null)
    .finally(() => {
      _refreshPromise = null;
    });

  return _refreshPromise;
}

export async function syncPermissionsPost403(
  apiBase: string,
  userKey: string,
  tokens: AuthTokens,
  handleAuthRefresh: (apiBase: string, url: string, config: RequestInit) => Promise<Response | null>,
  clearSessionAndLogout: () => Error
): Promise<void> {
  const u = localStorage.getItem(userKey);
  if (!u) return;

  const currentUser = JSON.parse(u);
  const permHeaders: Record<string, string> = { 'ngrok-skip-browser-warning': 'true' };
  const currentToken = localStorage.getItem(tokens.jwtKey);
  if (currentToken) permHeaders['Authorization'] = `Bearer ${currentToken}`;
  const permUrl = `${apiBase}/auth/user/${currentUser.id}`;
  const permConfig: RequestInit = { headers: permHeaders };

  let updatedRes = await fetch(permUrl, permConfig);

  if (updatedRes.status === 401) {
    const refreshed = await handleAuthRefresh(apiBase, permUrl, permConfig);
    if (refreshed && refreshed.ok) {
      updatedRes = refreshed;
    } else {
      throw clearSessionAndLogout();
    }
  }

  if (updatedRes.ok) {
    const updated = await updatedRes.json();
    if (updated && updated.allowedTabs) {
      localStorage.setItem(userKey, JSON.stringify(updated));
      window.dispatchEvent(new Event('user-permissions-changed'));
    }
  }
}
