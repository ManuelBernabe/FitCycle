// FitCycle smoke test — opens every page of the SPA in headless Chrome (phone and tablet
// sizes) against a running API and fails if any page throws a JavaScript error, logs a
// console.error, gets a 5xx from the server, or never gets past the loading state.
//
// No npm dependencies: drives Chrome through the DevTools protocol (Node 22+ for WebSocket).
//
//   node tests/smoke/smoke.mjs [baseUrl] [screenshotDir]
//     baseUrl        default http://127.0.0.1:5399
//     screenshotDir  where failing pages are saved (default ./smoke-shots)
//   env CHROME_PATH  Chrome/Chromium binary (auto-detected otherwise)
//
// Needs the seeded admin account (admin / Admin123!), i.e. a fresh test database.

import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';

const BASE = (process.argv[2] || 'http://127.0.0.1:5399').replace(/\/$/, '');
const SHOTS = path.resolve(process.argv[3] || 'smoke-shots');
const PORT = 9339;
const sleep = ms => new Promise(r => setTimeout(r, ms));

const VIEWPORTS = [
  { name: 'phone', width: 390, height: 844, scale: 2, mobile: true },
  { name: 'tablet', width: 1180, height: 820, scale: 1, mobile: true },
];

// [route hash, what must be on screen once loaded]
const ROUTES = [
  ['home', '.home-page'],
  ['routines', '#routines-list .day-card'],
  ['editday/1', '.page-content'],
  ['workout/1', '.workout-exercise'],
  ['summary', '.summary-hero'],
  ['stats', '#stats-content .stat-grid'],
  ['calendar', '.cal-grid'],
  ['measurements', '.page-content'],
  ['templates', '#templates-list'],
  ['ai', '.page-content'],
  ['account', '#reminder-setting'],
  ['admin', '.page-content'],
  ['tutorial', '#tut-1'],
  ['share/nolinkhere', '#share-page .empty-state'],
  ['week', '#week-page .week-nav'],
  ['workout/free', '.free-start'],
];

// Console errors that are expected in a headless test browser.
const IGNORED_CONSOLE = [
  /Failed to load resource: the server responded with a status of 4\d\d/i, // 404 images etc.
  /\[push\]/i,
];

function findChrome() {
  if (process.env.CHROME_PATH) return process.env.CHROME_PATH;
  const candidates = process.platform === 'win32'
    ? ['C:/Program Files/Google/Chrome/Application/chrome.exe', 'C:/Program Files (x86)/Google/Chrome/Application/chrome.exe']
    : process.platform === 'darwin'
      ? ['/Applications/Google Chrome.app/Contents/MacOS/Google Chrome']
      : ['/usr/bin/google-chrome', '/usr/bin/google-chrome-stable', '/usr/bin/chromium', '/usr/bin/chromium-browser'];
  const hit = candidates.find(p => fs.existsSync(p));
  if (!hit) throw new Error('Chrome not found: set CHROME_PATH');
  return hit;
}

async function api(method, url, token, body) {
  const res = await fetch(BASE + url, {
    method,
    headers: { 'Content-Type': 'application/json', ...(token ? { Authorization: `Bearer ${token}` } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  if (!res.ok) throw new Error(`${method} ${url} → ${res.status} ${await res.text()}`);
  return res.status === 204 ? null : res.json().catch(() => null);
}

/** Logs in and gives the account something to show: a Monday routine and a past workout. */
async function seed() {
  const login = await api('POST', '/auth/login', null, { username: 'admin', password: 'Admin123!' });
  const token = login.accessToken;
  await api('PUT', '/routines/1', token, {
    muscleGroupIds: [1],
    exercises: [
      { exerciseId: 1, sets: 3, reps: 8, weight: 60, restSeconds: 120 },
      { exerciseId: 2, sets: 3, reps: 10, weight: 20 },
    ],
  });
  const done = new Date(Date.now() - 2 * 864e5);
  const details = JSON.stringify([{ reps: 8, weight: 60 }, { reps: 8, weight: 60 }, { reps: 6, weight: 62.5 }]);
  await api('POST', '/workouts', token, {
    day: done.getDay(), startedAt: new Date(done - 3600e3).toISOString(), completedAt: done.toISOString(),
    exercises: [{ exerciseId: 1, exerciseName: 'Press banca', muscleGroupName: 'Pecho', sets: 3, reps: 8, weight: 62.5, setDetails: details }],
  });
  return login;
}

function summaryFixture() {
  const now = new Date();
  return JSON.stringify({
    day: now.getDay(), startedAt: new Date(now - 3600e3).toISOString(), completedAt: now.toISOString(), prs: [],
    exercises: [{ exerciseName: 'Press banca', muscleGroupName: 'Pecho', sets: 3, reps: 8, weight: 60,
      setDetails: JSON.stringify([{ reps: 8, weight: 60 }, { reps: 8, weight: 60 }, { reps: 8, weight: 60 }]) }],
  });
}

async function main() {
  const login = await seed();
  const profile = fs.mkdtempSync(path.join(os.tmpdir(), 'fc-smoke-'));
  const chrome = spawn(findChrome(), [
    '--headless=new', `--remote-debugging-port=${PORT}`, `--user-data-dir=${profile}`,
    '--no-first-run', '--no-default-browser-check', '--hide-scrollbars', '--no-sandbox', 'about:blank',
  ], { stdio: 'ignore' });

  let ws;
  for (let i = 0; i < 100 && !ws; i++) {
    try {
      const list = await (await fetch(`http://127.0.0.1:${PORT}/json`)).json();
      ws = list.find(t => t.type === 'page')?.webSocketDebuggerUrl;
    } catch { /* not up yet */ }
    if (!ws) await sleep(150);
  }
  if (!ws) throw new Error('Chrome did not start');

  const sock = new WebSocket(ws);
  await new Promise((res, rej) => { sock.onopen = res; sock.onerror = rej; });
  let id = 0;
  const pending = new Map();
  const problems = []; // collected for the page currently under test
  sock.onmessage = e => {
    const m = JSON.parse(e.data);
    if (m.id && pending.has(m.id)) { pending.get(m.id)(m); pending.delete(m.id); return; }
    if (m.method === 'Runtime.exceptionThrown') {
      const d = m.params.exceptionDetails;
      problems.push(`JS error: ${d.exception?.description || d.text}`.split('\n')[0]);
    } else if (m.method === 'Runtime.consoleAPICalled' && m.params.type === 'error') {
      const text = m.params.args.map(a => a.value ?? a.description ?? '').join(' ');
      if (!IGNORED_CONSOLE.some(re => re.test(text))) problems.push(`console.error: ${text}`.slice(0, 300));
    } else if (m.method === 'Log.entryAdded' && m.params.entry.level === 'error') {
      const text = m.params.entry.text || '';
      if (!IGNORED_CONSOLE.some(re => re.test(text))) problems.push(`browser error: ${text}`.slice(0, 300));
    } else if (m.method === 'Network.responseReceived') {
      const r = m.params.response;
      if (r.status >= 500 && r.url.startsWith(BASE)) problems.push(`HTTP ${r.status}: ${r.url.slice(BASE.length)}`);
    }
  };
  const send = (method, params = {}) => new Promise(res => {
    const i = ++id;
    pending.set(i, res);
    sock.send(JSON.stringify({ id: i, method, params }));
  });
  const evaluate = async expr => (await send('Runtime.evaluate', { expression: expr, awaitPromise: true, returnByValue: true })).result?.result?.value;

  await send('Page.enable');
  await send('Runtime.enable');
  await send('Log.enable');
  await send('Network.enable');
  // The service worker would serve cached files and may reload the page mid-check.
  await send('Network.setBypassServiceWorker', { bypass: true });

  await send('Page.navigate', { url: `${BASE}/index.html` });
  await sleep(1200);
  await evaluate(`(() => {
    localStorage.clear();
    localStorage.setItem('auth_access_token', ${JSON.stringify(login.accessToken)});
    localStorage.setItem('auth_refresh_token', ${JSON.stringify(login.refreshToken)});
    localStorage.setItem('auth_username', 'admin');
    localStorage.setItem('auth_role', ${JSON.stringify(login.user?.role || 'SuperUserMaster')});
    localStorage.setItem('auth_user_id', ${JSON.stringify(String(login.user?.id ?? 1))});
    localStorage.setItem('fitcycle_onboarding_done', 'true');
    localStorage.setItem('onboarding_done', 'true');
    localStorage.setItem('fitcycle_lang', 'es');
    sessionStorage.setItem('workout_summary', ${JSON.stringify(summaryFixture())});
  })()`);

  fs.mkdirSync(SHOTS, { recursive: true });
  const failures = [];
  let checks = 0;
  let broken = false; // the app doesn't even boot: no point waiting on every page

  for (const vp of VIEWPORTS) {
    if (broken) break;
    await send('Emulation.setDeviceMetricsOverride', { width: vp.width, height: vp.height, deviceScaleFactor: vp.scale, mobile: vp.mobile });
    for (const [route, mustSee] of ROUTES) {
      checks++;
      problems.length = 0;
      await evaluate(`localStorage.removeItem('workout_progress')`);
      await send('Page.navigate', { url: `${BASE}/index.html?smoke=${checks}#${route}` });

      // Wait until the page shows its key element and the skeletons are gone (max ~10 s).
      let state = null;
      for (let i = 0; i < 40; i++) {
        await sleep(250);
        state = await evaluate(`(() => ({
          seen: !!document.querySelector(${JSON.stringify(mustSee)}),
          loading: !!document.querySelector('#page-container .skeleton'),
          hash: location.hash,
        }))()`);
        if (state?.seen && !state.loading) break;
      }
      await sleep(600); // late async errors (charts, lazy cards)

      const issues = [...problems];
      if (!state?.seen) issues.push(`never showed "${mustSee}" (stuck loading or redirected to ${state?.hash || '?'})`);
      const label = `${vp.name.padEnd(6)} #${route}`;
      if (issues.length) {
        const file = path.join(SHOTS, `${vp.name}-${route.replace(/\W+/g, '_')}.png`);
        const shot = await send('Page.captureScreenshot', { format: 'png' });
        if (shot.result?.data) fs.writeFileSync(file, Buffer.from(shot.result.data, 'base64'));
        failures.push({ label, issues });
        console.log(`✗ ${label}`);
        issues.forEach(x => console.log(`    ${x}`));
        const booted = await evaluate(`!!document.querySelector('#page-container')`);
        if (!booted && issues.some(x => x.startsWith('JS error'))) {
          console.log('\nThe app does not start (JavaScript error while loading) — skipping the remaining pages.');
          broken = true;
          break;
        }
      } else {
        console.log(`✓ ${label}`);
      }
    }
  }

  // Logged out: the login screen must render too.
  if (!broken) {
  checks++;
  problems.length = 0;
  await evaluate(`localStorage.removeItem('auth_access_token'); localStorage.removeItem('auth_refresh_token')`);
  await send('Page.navigate', { url: `${BASE}/index.html?smoke=login#login` });
  let loginOk = false;
  for (let i = 0; i < 40 && !loginOk; i++) { await sleep(250); loginOk = await evaluate(`!!document.querySelector('input[type="password"]')`); }
  if (!loginOk || problems.length) {
    failures.push({ label: 'login', issues: [...problems, ...(loginOk ? [] : ['login form not shown'])] });
    console.log('✗ login');
  } else console.log('✓ login');
  }

  sock.close();
  chrome.kill();
  try { fs.rmSync(profile, { recursive: true, force: true }); } catch { /* Chrome may still hold files */ }

  console.log(`\n${checks - failures.length}/${checks} pages OK`);
  if (failures.length) {
    console.log(`Screenshots of failing pages: ${SHOTS}`);
    process.exit(1);
  }
}

main().catch(err => { console.error(err); process.exit(1); });
