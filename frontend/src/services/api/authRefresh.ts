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
