// FitCycle — Web Push for the "rest is over" notice.
//
// iOS suspends a PWA as soon as the phone is locked, so the in-app countdown can't beep.
// When this is enabled, each rest also asks the server to send a push notification at its
// end; the service worker shows it even with the screen locked. If the app is still open
// when the rest ends, it cancels the push (the server waits a 1.5 s grace) so you don't get
// both. Opt-in from Account (localStorage fc_rest_push = 'on').

import { api } from './api.js';

const PREF = 'fc_rest_push';

export function isIOS() {
  return /iP(hone|ad|od)/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
}

export function isStandalone() {
  return window.matchMedia?.('(display-mode: standalone)').matches || navigator.standalone === true;
}

/** 'ok' | 'install' (iOS Safari tab: only installed apps get push) | 'unsupported' */
export function pushSupport() {
  const has = 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
  if (has) return 'ok';
  return isIOS() && !isStandalone() ? 'install' : 'unsupported';
}

export function isRestPushOn() {
  return localStorage.getItem(PREF) === 'on' && pushSupport() === 'ok' && Notification.permission === 'granted';
}

function keyToBytes(b64url) {
  const b64 = b64url.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - b64url.length % 4) % 4);
  return Uint8Array.from(atob(b64), c => c.charCodeAt(0));
}

async function registration() {
  return navigator.serviceWorker.ready;
}

/** Subscribes this device (re-using an existing subscription) and registers it on the server. */
async function subscribe() {
  const reg = await registration();
  const { publicKey } = await api.get('/push/vapid-public-key');
  let sub = await reg.pushManager.getSubscription();
  // A subscription made with another server key (key rotated) can't be used: replace it.
  if (sub && sub.options?.applicationServerKey) {
    const cur = new Uint8Array(sub.options.applicationServerKey);
    const want = keyToBytes(publicKey);
    if (cur.length !== want.length || cur.some((b, i) => b !== want[i])) { await sub.unsubscribe(); sub = null; }
  }
  if (!sub) sub = await reg.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: keyToBytes(publicKey) });
  const json = sub.toJSON();
  await api.post('/push/subscribe', { endpoint: json.endpoint, p256dh: json.keys.p256dh, auth: json.keys.auth });
  return json.endpoint;
}

async function currentEndpoint() {
  const sub = await (await registration()).pushManager.getSubscription();
  return sub?.endpoint || null;
}

/**
 * Turns the notices on. Must run inside a tap (iOS only shows the permission prompt then).
 * Returns 'on' | 'denied' | 'install' | 'unsupported'; throws on network/server errors.
 */
export async function enableRestPush() {
  const support = pushSupport();
  if (support !== 'ok') return support;
  const perm = Notification.permission === 'granted' ? 'granted' : await Notification.requestPermission();
  if (perm !== 'granted') { localStorage.setItem(PREF, 'off'); return 'denied'; }
  await subscribe();
  localStorage.setItem(PREF, 'on');
  return 'on';
}

export async function disableRestPush() {
  localStorage.setItem(PREF, 'off');
  try {
    const sub = await (await registration()).pushManager.getSubscription();
    if (sub) {
      await api.post('/push/unsubscribe', { endpoint: sub.endpoint }).catch(() => {});
      await sub.unsubscribe();
    }
  } catch { /* best effort */ }
}

export async function sendTestPush(title, body) {
  let endpoint = await currentEndpoint();
  if (!endpoint) endpoint = await subscribe();
  try {
    return await api.post('/push/test', { endpoint, title, body });
  } catch (err) {
    if (err.status !== 404) throw err;
    endpoint = await subscribe(); // server forgot this device (expired) — register again
    return api.post('/push/test', { endpoint, title, body });
  }
}

let scheduled = false;

/** Schedules the end-of-rest notification for this device. Never throws. */
export async function scheduleRestPush(seconds, title, body) {
  if (!isRestPushOn() || !(seconds >= 1)) return;
  try {
    let endpoint = await currentEndpoint();
    if (!endpoint) endpoint = await subscribe();
    scheduled = true;
    try {
      await api.post('/push/rest', { endpoint, seconds: Math.round(seconds), title, body });
    } catch (err) {
      if (err.status !== 404) throw err;
      endpoint = await subscribe();
      await api.post('/push/rest', { endpoint, seconds: Math.round(seconds), title, body });
    }
  } catch (err) {
    scheduled = false;
    console.warn('[push] schedule failed', err);
  }
}

/** Cancels the pending notice (rest skipped, or ended while the app was on screen). */
export async function cancelRestPush() {
  if (!scheduled) return;
  scheduled = false;
  try {
    const endpoint = await currentEndpoint();
    if (endpoint) await api.post('/push/rest/cancel', { endpoint });
  } catch { /* the server's push is short-lived anyway */ }
}
