// In production the web server proxies /api to the API container. Local development
// keeps using VITE_API_URL from .env.example.
const baseUrl = import.meta.env.MODE === 'desktop' ? '' : (import.meta.env.VITE_API_URL ?? '').replace(/\/$/, '');

let accessToken: string | null = null;
let refreshPromise: Promise<string | null> | null = null;

export class ApiError extends Error {
  constructor(message: string, public readonly status: number) {
    super(message);
  }
}

export const setAccessToken = (token: string | null) => {
  accessToken = token;
};

export const refreshSession = async () => {
  if (!refreshPromise) {
    refreshPromise = fetch(`${baseUrl}/api/auth/refresh`, { method: 'POST', credentials: 'include' })
      .then(async response => {
        if (!response.ok) return null;
        const body = await response.json() as { accessToken: string };
        accessToken = body.accessToken;
        return body.accessToken;
      })
      .catch(() => null)
      .finally(() => { refreshPromise = null; });
  }
  return refreshPromise;
};

type RequestOptions = RequestInit & { retryAuth?: boolean };

export const request = async <T>(path: string, options: RequestOptions = {}): Promise<T> => {
  const headers = new Headers(options.headers);
  if (accessToken) headers.set('Authorization', `Bearer ${accessToken}`);
  if (options.body && !headers.has('Content-Type')) headers.set('Content-Type', 'application/json');

  let response = await fetch(`${baseUrl}${path}`, { ...options, headers });
  if (response.status === 401 && options.retryAuth !== false && await refreshSession()) {
    headers.set('Authorization', `Bearer ${accessToken}`);
    response = await fetch(`${baseUrl}${path}`, { ...options, headers, retryAuth: undefined } as RequestInit);
  }

  if (!response.ok) {
    let detail = '';
    try {
      const problem = await response.json() as { detail?: string; title?: string };
      detail = problem.detail ?? problem.title ?? '';
    } catch { /* Responses without a JSON body are valid API errors. */ }
    throw new ApiError(detail || `A operação falhou (${response.status}).`, response.status);
  }

  if (response.status === 204) return undefined as T;
  const text = await response.text();
  return (text ? JSON.parse(text) : undefined) as T;
};

export const authRequest = async (path: 'login' | 'register', email: string, password: string) =>
  request<{ accessToken: string } | void>(`/api/auth/${path}`, {
    method: 'POST',
    credentials: 'include',
    retryAuth: false,
    body: JSON.stringify({ email, password }),
  });

export const requestPasswordReset = (email: string) =>
  request<{ developmentResetToken?: string }>('/api/auth/forgot-password', {
    method: 'POST',
    retryAuth: false,
    body: JSON.stringify({ email }),
  });

export const resetPassword = (token: string, newPassword: string) =>
  request<void>('/api/auth/reset-password', {
    method: 'POST',
    retryAuth: false,
    body: JSON.stringify({ token, newPassword }),
  });

export const logoutSession = async () => {
  try {
    await request<void>('/api/auth/logout', { method: 'POST', credentials: 'include', retryAuth: false });
  } finally {
    accessToken = null;
  }
};
