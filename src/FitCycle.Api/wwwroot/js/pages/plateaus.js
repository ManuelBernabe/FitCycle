// FitCycle — plateau warning. The server flags lifts whose estimated 1RM has stopped going
// up ("stalled") or is clearly going down ("dropping") — see /workouts/plateaus. Home shows
// a card with advice (each warning can be dismissed for 14 days); the workout page shows a
// small chip on that exercise.

import { t, currentLanguage, exerciseName as exTranslate } from '../l10n.js';
import { api } from '../api.js';
import { escapeHtml, showAlert } from '../utils.js';
import { mountDeloadToggle } from '../deload.js';

const DISMISS_KEY = 'fc_plateau_dismissed';
const DISMISS_DAYS = 14;

let cache = null; // { at, promise }

function locale() {
  const l = currentLanguage();
  return l === 'en' ? 'en-GB' : l === 'fr' ? 'fr-FR' : 'es-ES';
}

const kg = (v) => Number(v).toLocaleString(locale(), { maximumFractionDigits: 1 });
const keyOf = (name) => String(name || '').trim().toLowerCase();

function parseUtc(s) {
  const str = String(s);
  return new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(str) ? str : str + 'Z');
}

/** Plateau data, fetched at most once a minute and shared by Home and the workout. */
export function getPlateaus() {
  if (!cache || Date.now() - cache.at > 60_000) {
    cache = { at: Date.now(), promise: api.get('/workouts/plateaus').catch(() => ({ exercises: [], deloadSuggested: false })) };
  }
  return cache.promise;
}

/** The plateau entry for an exercise name, or null. */
export async function plateauFor(name) {
  const data = await getPlateaus();
  return (data?.exercises || []).find(p => keyOf(p.name) === keyOf(name)) || null;
}

export function plateauAdvice(p) {
  const date = parseUtc(p.bestDate).toLocaleDateString(locale(), { day: 'numeric', month: 'short' });
  return p.status === 'dropping'
    ? t('PlateauDroppingAdvice', p.dropPct, kg(p.best), date)
    : t('PlateauStalledAdvice', p.sessionsSinceBest, kg(p.best), date);
}

export function plateauTitle(p) {
  return p.status === 'dropping' ? t('PlateauDropping') : t('PlateauStalled', p.sessionsSinceBest);
}

function dismissed() {
  try {
    const map = JSON.parse(localStorage.getItem(DISMISS_KEY) || '{}');
    const now = Date.now();
    for (const k of Object.keys(map)) if (map[k] < now) delete map[k];
    return map;
  } catch { return {}; }
}

function dismiss(name) {
  const map = dismissed();
  map[keyOf(name)] = Date.now() + DISMISS_DAYS * 864e5;
  localStorage.setItem(DISMISS_KEY, JSON.stringify(map));
}

/** Home card. Renders nothing (and stays hidden) when there is nothing to say. */
export async function mountPlateaus(el) {
  if (!el) return;
  const data = await getPlateaus();
  const draw = () => {
    const hidden = dismissed();
    const items = (data?.exercises || []).filter(p => !hidden[keyOf(p.name)]);
    if (!items.length) { el.innerHTML = ''; return; }
    const deload = data.deloadSuggested && items.some(p => p.status === 'dropping');
    el.innerHTML = `
      <div class="plateau-head">
        <span class="plateau-title">${t('PlateauCardTitle')}</span>
      </div>
      ${deload ? `<div class="plateau-deload">${t('PlateauDeload')}<div id="plateau-deload-btn" class="deload-wrap"></div></div>` : ''}
      ${items.slice(0, 4).map(p => `
        <div class="plateau-item ${p.status}">
          <div class="plateau-item-head">
            <strong>${escapeHtml(exTranslate(p.name))}</strong>
            <span class="plateau-badge">${plateauTitle(p)}</span>
          </div>
          <div class="plateau-advice">${plateauAdvice(p)}</div>
          <button type="button" class="plateau-dismiss" data-dismiss="${escapeHtml(p.name)}">${t('PlateauDismiss')}</button>
        </div>`).join('')}
    `;
    if (deload) mountDeloadToggle(el.querySelector('#plateau-deload-btn'), { compact: true });
  };
  draw();
  el.addEventListener('click', (e) => {
    const b = e.target.closest('[data-dismiss]');
    if (!b) return;
    dismiss(b.dataset.dismiss);
    draw();
  });
}

/** Small chip for the workout card; tapping it shows the advice. */
export function plateauChip(p) {
  return p ? `<button type="button" id="plateau-chip" class="plateau-chip ${p.status}">${p.status === 'dropping' ? '↘' : '→'} ${plateauTitle(p)}</button>` : '';
}

export function showPlateauAdvice(p) {
  if (p) showAlert(`${exTranslate(p.name)}: ${plateauAdvice(p)}`);
}
