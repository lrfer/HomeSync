export interface AuthTokens {
  jwtKey: string;
  refreshKey: string;
}

let _refreshPromise: Promise<string | null> | null = null;

export async function tryRefreshToken(
  apiBase: string,
  tokens: AuthTokens
): Promise<string | null> {
  if (_refreshPromise) return _refreshPromise;

  const refreshToken = localStorage.getItem(tokens.refreshKey);
  if (!refreshToken) return null;

  _refreshPromise = fetch(`${apiBase}/auth/refresh`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ refreshToken })
  })
    .then(async (res) => {
      if (!res.ok) return null;
      const data = await res.json();
      if (data.token) {
        localStorage.setItem(tokens.jwtKey, data.token);
        if (data.refreshToken) {
          localStorage.setItem(tokens.refreshKey, data.refreshToken);
        }
        return data.token as string;
      }
      return null;
    })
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
