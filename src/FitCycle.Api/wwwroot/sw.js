const CACHE = 'fitcycle-v173';
// v2: bumped so every client drops the stale-while-revalidate copies of
// /workouts/last-weights/* that were hiding freshly saved weights (v1.4.5 fix).
const API_CACHE = 'fitcycle-api-v2';
const IMG_CACHE = 'fitcycle-img-v1';
const IMG_CACHE_MAX = 100; // LRU cap for exercise images

const SHELL = ['/', '/css/app.css', '/js/app.js', '/js/api.js', '/js/auth.js', '/js/l10n.js', '/js/exercises.js', '/js/utils.js',
  '/js/qrcode.min.js', '/js/offline.js', '/js/version.js',
  '/js/pages/login.js', '/js/pages/home.js', '/js/pages/routines.js', '/js/pages/editday.js', '/js/pages/workout.js',
  '/js/pages/summary.js', '/js/pages/stats.js', '/js/pages/account.js', '/js/pages/measurements.js',
  '/js/pages/templates.js', '/js/pages/admin.js', '/js/pages/tutorial.js', '/js/pages/ai.js',
  '/js/pages/calendar.js', '/js/pages/onboarding.js', '/js/pages/progress-photos.js', '/js/push.js', '/js/pages/goals.js', '/js/pages/heatmap.js', '/js/share-card.js', '/js/icons.js', '/js/exercise-anim.js', '/js/exercise-anim-data.js', '/js/pages/onerm.js', '/js/pages/import-history.js', '/js/pages/plateaus.js', '/js/pages/share.js', '/js/pages/week.js', '/js/pages/exercise-picker.js', '/js/deload.js',
  '/fonts/space-grotesk-latin.woff2', '/icons/icon-192.svg'];

// GET API paths to cache for offline reading
const CACHEABLE_API = ['/routines', '/musclegroups', '/exercises', '/workouts', '/measurements', '/achievements'];

function isApiCall(url) {
  return url.includes('/auth/') || url.includes('/routines') ||
    url.includes('/workouts') || url.includes('/exercises') ||
    url.includes('/musclegroups') || url.includes('/users') ||
    url.includes('/measurements') || url.includes('/admin/') ||
    url.includes('/templates') || url.includes('/me/2fa') ||
    url.includes('/achievements') || url.includes('/ai/') || url.includes('/export/') ||
    // Apple Watch live session: never cached (network only — stale state = wrong set)
    url.includes('/watch');
}

function isCacheableApi(request) {
  if (request.method !== 'GET') return false;
  const url = new URL(request.url);
  return CACHEABLE_API.some(p => url.pathname === p || url.pathname.startsWith(p + '/'));
}

// Paths where serving a stale cached copy is WORSE than a slower load. The workout
// prefill reads /workouts/last-weights/{day} right after finishing a session — with
// stale-while-revalidate it got the PRE-workout response (weights = 0) and only the
// background refresh saw the new data. These must always hit the network first.
function isFreshnessCriticalApi(request) {
  const url = new URL(request.url);
  return url.pathname === '/workouts' || url.pathname.startsWith('/workouts/');
}

// After a successful write to an API resource, every cached GET under that resource
// is out of date. Purge them so the next read (network-first or SWR) can't resurrect
// pre-write data. Covers both the live finishWorkout POST and offline queue replays.
async function purgeApiCache(pathPrefix) {
  try {
    const cache = await caches.open(API_CACHE);
    const keys = await cache.keys();
    await Promise.all(
      keys
        .filter(req => {
          const p = new URL(req.url).pathname;
          return p === pathPrefix || p.startsWith(pathPrefix + '/');
        })
        .map(req => cache.delete(req))
    );
  } catch { /* best-effort */ }
}

function isImageRequest(request) {
  if (request.method !== 'GET') return false;
  const url = new URL(request.url);
  // wger.de exercise images, our own /uploads, or any image extension
  return url.hostname.includes('wger.de')
    || url.pathname.startsWith('/uploads/')
    || /\.(png|jpg|jpeg|webp|gif|svg)(\?.*)?$/i.test(url.pathname);
}

self.addEventListener('install', e => {
  self.skipWaiting();
  // cache:'reload' bypasses the browser's HTTP cache. With plain addAll(), iOS could
  // satisfy some SHELL fetches from a stale HTTP cache and bake an OLD file into the
  // NEW version's cache (seen live: v127 shipped with a v123-era l10n.js — untranslated
  // keys showing while the rest of the app was current). Every file must come from
  // the network on install; a single failure aborts so we never go live half-updated.
  e.waitUntil(caches.open(CACHE).then(c =>
    Promise.all(SHELL.map(async url => {
      const res = await fetch(new Request(url, { cache: 'reload' }));
      if (!res.ok) throw new Error(`precache ${url}: ${res.status}`);
      await c.put(url, res);
    }))
  ));
});

self.addEventListener('activate', e => {
  e.waitUntil((async () => {
    // Purge every cache that doesn't match the current versions — this is what removes
    // the old fitcycle-v90 / v91 / v92 / v93 entries when v94+ activates.
    const keys = await caches.keys();
    await Promise.all(keys.filter(k => k !== CACHE && k !== API_CACHE && k !== IMG_CACHE).map(k => caches.delete(k)));
    await self.clients.claim();
    // Notify every open client a new version activated. Use BOTH mechanisms:
    //   1. postMessage — picked up by the listener in index.html (v95+).
    //   2. client.navigate(url) — works even when the client is running an OLD index.html
    //      that doesn't have the message listener yet (the exact lock-in scenario where
    //      installed PWAs sit on a stale SW indefinitely).
    const clients = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    for (const client of clients) {
      try { client.postMessage({ type: 'sw-activated', cache: CACHE }); } catch { /* ignore */ }
      // navigate() forcibly reloads the document, even with no client-side listener.
      // Gate on focus state so we only reload visible windows (avoid kicking a workout in
      // the background mid-session). The next focus event will refresh it instead.
      try {
        if (client.focused && client.navigate) await client.navigate(client.url);
      } catch { /* ignore */ }
    }
  })());
});

/**
 * Trims a cache to a maximum number of entries (oldest first removed).
 */
async function trimCache(cacheName, maxItems) {
  try {
    const cache = await caches.open(cacheName);
    const keys = await cache.keys();
    if (keys.length <= maxItems) return;
    const toDelete = keys.length - maxItems;
    for (let i = 0; i < toDelete; i++) await cache.delete(keys[i]);
  } catch { /* ignore */ }
}

// ── Web Push: "rest is over" (rings with the phone locked, when the app itself can't) ──
self.addEventListener('push', e => {
  let data = {};
  try { data = e.data ? e.data.json() : {}; } catch { data = { body: e.data?.text() || '' }; }
  e.waitUntil(self.registration.showNotification(data.title || 'FitCycle', {
    body: data.body || '',
    tag: data.tag || 'fc-rest',
    renotify: true,
    requireInteraction: false,
    icon: '/icons/icon-192.svg',
    badge: '/icons/icon-192.svg',
    vibrate: [200, 100, 200, 100, 200],
    data: { url: data.url || '/#workout' },
  }));
});

self.addEventListener('notificationclick', e => {
  e.notification.close();
  const url = e.notification.data?.url || '/#workout';
  e.waitUntil((async () => {
    const wins = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
    const win = wins.find(w => new URL(w.url).origin === self.location.origin);
    if (win) { try { await win.focus(); } catch { /* */ } return; }
    await self.clients.openWindow(url);
  })());
});

self.addEventListener('fetch', e => {
  // Progress photos are private, and push calls are live control messages: never cached
  // or re-dispatched by the service worker.
  const path0 = new URL(e.request.url).pathname;
  if (path0.startsWith('/progress-photos') || path0.startsWith('/push/')) return;

  // Multipart uploads: do NOT intercept — let the browser send them natively. Safari can
  // drop the body of a POST that the service worker re-dispatches with fetch(e.request),
  // which made PDF imports arrive as 0-byte files. The client invalidates the relevant
  // caches itself after these calls succeed.
  if (e.request.method !== 'GET') {
    const p = new URL(e.request.url).pathname;
    if (p === '/routines/import-pdf' || p === '/admin/backup/upload' || /^\/exercises\/\d+\/image$/.test(p)) return;
  }

  // Images: cache-first with LRU eviction (long-lived assets)
  if (isImageRequest(e.request)) {
    e.respondWith(
      caches.open(IMG_CACHE).then(async cache => {
        const cached = await cache.match(e.request);
        if (cached) return cached;
        try {
          const res = await fetch(e.request);
          if (res.ok) {
            cache.put(e.request, res.clone());
            trimCache(IMG_CACHE, IMG_CACHE_MAX);
          }
          return res;
        } catch {
          return cached || new Response('', { status: 503 });
        }
      })
    );
    return;
  }

  if (isApiCall(e.request.url)) {
    if (isCacheableApi(e.request)) {
      if (isFreshnessCriticalApi(e.request)) {
        // Network-first: workout history feeds the prefill of the next session, so a
        // stale copy actively loses data from the user's point of view. The cache is
        // only a fallback for offline reads.
        e.respondWith(
          caches.open(API_CACHE).then(async cache => {
            try {
              const res = await fetch(e.request);
              if (res.ok) cache.put(e.request, res.clone());
              return res;
            } catch {
              const cached = await cache.match(e.request);
              return cached || new Response('{"error":"offline"}', { status: 503, headers: { 'Content-Type': 'application/json' } });
            }
          })
        );
        return;
      }
      // Stale-while-revalidate: return cache immediately, refresh in background.
      e.respondWith(
        caches.open(API_CACHE).then(async cache => {
          const cached = await cache.match(e.request);
          const networkFetch = fetch(e.request).then(res => {
            if (res.ok) cache.put(e.request, res.clone());
            return res;
          }).catch(() => null);

          if (cached) {
            networkFetch.then(() => { /* background refresh */ });
            return cached;
          }
          const fresh = await networkFetch;
          return fresh || new Response('{"error":"offline"}', { status: 503, headers: { 'Content-Type': 'application/json' } });
        })
      );
    } else {
      // Non-cacheable API (auth, POST, etc): network only. Successful writes also
      // purge the cached reads of the resource they just changed.
      const method = e.request.method;
      const pathname = new URL(e.request.url).pathname;
      e.respondWith(
        fetch(e.request).then(res => {
          if (res.ok && method !== 'GET') {
            for (const prefix of CACHEABLE_API) {
              if (pathname === prefix || pathname.startsWith(prefix + '/')) {
                try { e.waitUntil(purgeApiCache(prefix)); } catch { purgeApiCache(prefix); }
                break;
              }
            }
          }
          return res;
        }).catch(() =>
          new Response('{"error":"offline"}', { status: 503, headers: { 'Content-Type': 'application/json' } })
        )
      );
    }
  } else {
    // App shell: cache-first for SHELL members, network-first otherwise.
    const url = new URL(e.request.url);
    const isShellMember = SHELL.includes(url.pathname) || url.pathname === '/';
    if (isShellMember) {
      // Cache miss fallback also bypasses the HTTP cache — same staleness risk as install.
      e.respondWith(
        caches.match(e.request).then(cached => cached || fetch(new Request(e.request.url, { cache: 'reload' })).then(res => {
          if (res.ok) caches.open(CACHE).then(c => c.put(e.request, res.clone()));
          return res;
        })).catch(() => new Response('Not found', { status: 503 }))
      );
    } else {
      e.respondWith(
        fetch(e.request).then(res => {
          if (res.ok) {
            const clone = res.clone();
            caches.open(CACHE).then(c => c.put(e.request, clone));
          }
          return res;
        }).catch(() => caches.match(e.request).then(r => r || new Response('Not found', { status: 503 })))
      );
    }
  }
});
