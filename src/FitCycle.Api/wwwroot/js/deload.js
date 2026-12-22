// FitCycle — one-tap deload week.
//
// The user turns it on for the current week (their local Monday–Sunday) and it ends by
// itself next Monday. While it's on, the workout serves half the sets (rounded up) at
// ~90 % of the usual weight, without progression hints; those workouts are saved with
// `deload: true` so they don't feed next week's weights or the plateau warnings.

import { api } from './api.js';
import { t } from './l10n.js';
import { icon } from './icons.js';
import { haptic } from './utils.js';

let cache = null; // { at, promise }
const TTL = 60 * 1000;

function tz() {
  try { return Intl.DateTimeFormat().resolvedOptions().timeZone || 'UTC'; } catch { return 'UTC'; }
}

/** Current deload state: { active, weekStart, until, setsFactor, weightFactor }. Never throws. */
export function getDeload(force = false) {
  if (force || !cache || Date.now() - cache.at > TTL) {
    cache = { at: Date.now(), promise: api.get(`/deload?tz=${encodeURIComponent(tz())}`).catch(() => ({ active: false })) };
  }
  return cache.promise;
}

export async function setDeload(active) {
  const state = await api.put('/deload', { active, timeZone: tz() });
  cache = { at: Date.now(), promise: Promise.resolve(state) };
  try { await api.invalidateCache('/deload'); } catch { /* best-effort */ }
  return state;
}

/** Deload weight: ~90 %, rounded DOWN to a loadable step (0.5 kg < 15, 1 kg < 40, else 2.5 kg). */
export function deloadWeight(w, factor = 0.9) {
  const v = Number(w) || 0;
  if (v <= 0) return 0;
  const target = v * factor;
  const step = v < 15 ? 0.5 : v < 40 ? 1 : 2.5;
  return Math.max(step, Math.floor(target / step + 1e-9) * step);
}

/** Half the sets, rounded up (5 → 3, 4 → 2, 1 → 1). */
export function deloadSets(n, factor = 0.5) {
  return Math.max(1, Math.ceil((Number(n) || 0) * factor));
}

function untilLabel(state) {
  try {
    const d = new Date(state.until + 'T12:00:00');
    return d.toLocaleDateString(undefined, { weekday: 'long', day: 'numeric', month: 'short' });
  } catch { return ''; }
}

/**
 * The one-tap control: an outline button when off, a banner with "Terminar" when on.
 * Used on Home (Today card), Routines and the plateau card. `compact` drops the subtitle.
 */
export async function mountDeloadToggle(el, { compact = false, onChange } = {}) {
  if (!el) return;
  let state = await getDeload();
  const draw = () => {
    el.innerHTML = state.active
      ? `<div class="deload-on">
          <div class="deload-on-text">
            <strong>${icon('battery')} ${t('DeloadActive')}</strong>
            <span>${t('DeloadActiveDesc', untilLabel(state))}</span>
          </div>
          <button type="button" class="deload-end" data-deload="off">${t('DeloadEnd')}</button>
        </div>`
      : `<button type="button" class="deload-start" data-deload="on">
          ${icon('battery')} <span><strong>${t('DeloadStart')}</strong>${compact ? '' : `<small>${t('DeloadStartDesc')}</small>`}</span>
        </button>`;
  };
  draw();
  el.onclick = async (e) => {
    const b = e.target.closest('[data-deload]');
    if (!b || b.disabled) return;
    b.disabled = true;
    try {
      state = await setDeload(b.dataset.deload === 'on');
      haptic('success');
      draw();
      onChange?.(state);
    } catch {
      b.disabled = false;
    }
  };
}
