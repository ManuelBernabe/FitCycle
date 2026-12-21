// FitCycle API client — handles HTTP requests with JWT auth, token refresh, and offline support

import { auth } from './auth.js';
import { offline } from './offline.js';

const BASE = ''; // same origin

async function request(method, path, body, isRetry = false) {
  const headers = {};
  const token = auth.getAccessToken();
  if (token) {
    headers['Authorization'] = `Bearer ${token}`;
  }

  const opts = { method, headers };

  if (body !== undefined && body !== null) {
    headers['Content-Type'] = 'application/json';
    opts.body = JSON.stringify(body);
  }

  try {
    const res = await fetch(`${BASE}${path}`, opts);

    // On 401 — attempt token refresh (once)
    // /auth/* 401s (wrong password, bad 2FA code) carry their own message — no refresh.
    if (res.status === 401 && !isRetry && !/^\/auth\/(login|register|verify-2fa|refresh)/.test(path)) {
      const outcome = await refreshSession(token);
      if (outcome === 'ok') {
        return request(method, path, body, true);
      }
      if (outcome === 'network') {
        // Couldn't reach the server to refresh (gym Wi-Fi, iOS waking up, Railway
        // redeploying). That is NOT a reason to log out — keep the session and surface
        // it as a network error so the offline cache / sync queue take over.
        throw new TypeError('Failed to fetch');
      }
      sessionExpired();
      throw new Error('Unauthorized');
    }

    if (!res.ok) {
      // SW returns 503 with {"error":"offline"} when network is down —
      // try localStorage cache before throwing
      if (method === 'GET' && res.status === 503) {
        const cached = offline.getCached(path);
        if (cached !== null) return cached;
      }

      let errorData;
      try {
        errorData = await res.json();
      } catch (e) {
        errorData = { error: res.statusText };
      }
      const err = new Error(errorData.error || errorData.message || `HTTP ${res.status}`);
      err.status = res.status;
      err.data = errorData;
      throw err;
    }

    // 204 No Content or empty body
    const text = await res.text();
    const data = text ? JSON.parse(text) : null;

    // Cache successful GET responses for offline use
    if (method === 'GET' && offline.isCacheableGet(path)) {
      offline.setCache(path, data);
    }

    return data;
  } catch (err) {
    // Network error (offline) — serve from cache for GETs
    if (method === 'GET' && isNetworkError(err)) {
      const cached = offline.getCached(path);
      if (cached !== null) {
        return cached;
      }
    }
    throw err;
  }
}

function isNetworkError(err) {
  return err instanceof TypeError && err.message.includes('fetch');
}

// Single in-flight refresh shared by every request that hits 401 at the same time.
// Before this, the workout page (Apple Watch poll every 2.5 s + background loads) fired
// several refreshes in parallel with the same token once the 60-min access token expired:
// the first rotated it, the rest got 401 and the app dropped the user to #login mid-set.
let refreshPromise = null;

/**
 * Returns 'ok' (new tokens stored), 'network' (server unreachable — keep the session)
 * or 'rejected' (refresh token really invalid — log out).
 * `failedToken` is the access token the 401'd request used: if another request already
 * refreshed in the meantime we just retry with the newer token.
 */
async function refreshSession(failedToken) {
  const current = auth.getAccessToken();
  if (current && current !== failedToken) return 'ok';
  if (!refreshPromise) {
    refreshPromise = doRefresh().finally(() => { refreshPromise = null; });
  }
  return refreshPromise;
}

async function doRefresh() {
  const refreshToken = auth.getRefreshToken();
  if (!refreshToken) return 'rejected';
  try {
    const res = await fetch(`${BASE}/auth/refresh`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ refreshToken }),
    });
    // Only an explicit 400/401 from the server means the token is dead. The SW answers
    // 503 when offline and Railway answers 502/503 while redeploying — keep the session.
    if (res.status === 401 || res.status === 400) return 'rejected';
    if (!res.ok) return 'network';
    const data = await res.json();
    auth.store(data);
    return 'ok';
  } catch (e) {
    return 'network';
  }
}

function sessionExpired() {
  auth.clear();
  // Remember where the user was (e.g. mid-workout) so login can send them straight back.
  const here = location.hash;
  if (here && !here.startsWith('#login')) sessionStorage.setItem('fc_return_to', here);
  location.hash = '#login';
}

async function requestForm(path, formData, isRetry = false) {
  const headers = {};
  const token = auth.getAccessToken();
  if (token) headers['Authorization'] = `Bearer ${token}`;

  const res = await fetch(`${BASE}${path}`, { method: 'POST', headers, body: formData });

  if (res.status === 401 && !isRetry) {
    const outcome = await refreshSession(token);
    if (outcome === 'ok') return requestForm(path, formData, true);
    if (outcome === 'network') throw new TypeError('Failed to fetch');
    sessionExpired();
    throw new Error('Unauthorized');
  }

  if (!res.ok) {
    let errorData;
    try { errorData = await res.json(); } catch (e) { errorData = { error: res.statusText }; }
    const err = new Error(errorData.error || errorData.message || `HTTP ${res.status}`);
    err.status = res.status;
    throw err;
  }

  const text = await res.text();
  if (!text) return null;
  return JSON.parse(text);
}

/** Authenticated GET returning a Blob (private images), with the usual token refresh. */
async function getBlob(path, isRetry = false) {
  const headers = {};
  const token = auth.getAccessToken();
  if (token) headers['Authorization'] = `Bearer ${token}`;
  const res = await fetch(`${BASE}${path}`, { headers });
  if (res.status === 401 && !isRetry) {
    const outcome = await refreshSession(token);
    if (outcome === 'ok') return getBlob(path, true);
    if (outcome === 'network') throw new TypeError('Failed to fetch');
    sessionExpired();
    throw new Error('Unauthorized');
  }
  if (!res.ok) throw new Error(`HTTP ${res.status}`);
  return res.blob();
}

async function downloadBlob(path, filename) {
  const headers = {};
  const token = auth.getAccessToken();
  if (token) headers['Authorization'] = `Bearer ${token}`;

  const res = await fetch(`${BASE}${path}`, { headers });
  if (!res.ok) throw new Error(`HTTP ${res.status}`);

  const blob = await res.blob();
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  URL.revokeObjectURL(url);
}

/**
 * Drops cached GET responses that match a substring. The service worker uses
 * stale-while-revalidate on `/routines/*` and `/exercises/*` — after the user
 * uploads a new image or saves a workout, the cached response is out of date
 * and would otherwise be served on the next navigation until the bg refresh
 * lands. Call this with e.g. `/routines` to force a fresh fetch next time.
 */
async function invalidateCache(pathSubstring) {
  if (!('caches' in window)) return;
  try {
    const cacheNames = await caches.keys();
    await Promise.all(cacheNames.map(async (name) => {
      if (!name.startsWith('fitcycle-api')) return;
      const cache = await caches.open(name);
      const keys = await cache.keys();
      await Promise.all(
        keys
          .filter(req => req.url.includes(pathSubstring))
          .map(req => cache.delete(req))
      );
    }));
  } catch { /* ignore — cache invalidation is best-effort */ }
}

/**
 * Real logout: revoke this device's refresh token on the server (best-effort, 3 s max —
 * offline still logs out locally), then clear local auth.
 */
async function logout() {
  const refreshToken = auth.getRefreshToken();
  if (refreshToken) {
    try {
      const ctrl = new AbortController();
      const timer = setTimeout(() => ctrl.abort(), 3000);
      await fetch(`${BASE}/auth/logout`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
        signal: ctrl.signal,
      });
      clearTimeout(timer);
    } catch { /* offline — the token just expires on its own */ }
  }
  auth.clear();
}

const api = {
  logout() { return logout(); },
  get(path)         { return request('GET',    path); },
  post(path, body)  { return request('POST',   path, body); },
  put(path, body)   { return request('PUT',    path, body); },
  del(path)         { return request('DELETE', path); },
  postForm(path, formData) { return requestForm(path, formData); },
  downloadBlob(path, filename) { return downloadBlob(path, filename); },
  getBlob(path) { return getBlob(path); },
  invalidateCache(pathSubstring) { return invalidateCache(pathSubstring); },
};

export { api };
