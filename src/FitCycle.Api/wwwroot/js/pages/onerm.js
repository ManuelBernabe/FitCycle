// FitCycle — estimated 1RM chart (Stats). One point per session: the best set's Epley
// estimate, computed server-side (/workouts/one-rm). Pick the exercise and the period;
// tap a point to see the set it came from. Remembers the last exercise viewed.

import { t, currentLanguage, exerciseName as exTranslate } from '../l10n.js';
import { api } from '../api.js';
import { escapeHtml, isBodyweightExercise } from '../utils.js';

const RANGES = [
  { key: '3m', months: 3 },
  { key: '6m', months: 6 },
  { key: '1y', months: 12 },
  { key: 'all', months: 0 },
];
const STORE_EX = 'fc_onerm_ex';
const STORE_RANGE = 'fc_onerm_range';

let el = null;
let data = [];
let exKey = '';
let rangeKey = '6m';
let selIdx = -1;

function locale() {
  const l = currentLanguage();
  return l === 'en' ? 'en-GB' : l === 'fr' ? 'fr-FR' : 'es-ES';
}

function parseUtc(s) {
  const str = String(s);
  return new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(str) ? str : str + 'Z');
}

const kg = (v) => Number(v).toLocaleString(locale(), { maximumFractionDigits: 1 });
const keyOf = (name) => String(name || '').trim().toLowerCase();

export async function mountOneRm(container) {
  el = container;
  if (!el) return;
  el.innerHTML = `<div class="card-title mb-8">${t('OneRmTitle')}</div><div class="skeleton" style="height:180px;border-radius:12px;"></div>`;
  try {
    data = await api.get('/workouts/one-rm') || [];
  } catch (err) {
    el.innerHTML = `<div class="card-title mb-8">${t('OneRmTitle')}</div><div class="orm-empty">${t('ErrorFmt', escapeHtml(err.message))}</div>`;
    return;
  }
  const saved = localStorage.getItem(STORE_EX) || '';
  exKey = data.some(e => keyOf(e.name) === saved) ? saved : (data[0] ? keyOf(data[0].name) : '');
  const savedRange = localStorage.getItem(STORE_RANGE);
  if (RANGES.some(r => r.key === savedRange)) rangeKey = savedRange;
  el.addEventListener('change', onChange);
  el.addEventListener('click', onClick);
  render();
}

/** Show a given exercise (e.g. tapped in "Most frequent") and bring the card into view. */
export function selectOneRmExercise(name) {
  if (!el) return;
  const k = keyOf(name);
  if (!data.some(e => keyOf(e.name) === k)) return false;
  exKey = k;
  selIdx = -1;
  localStorage.setItem(STORE_EX, k);
  render();
  el.scrollIntoView({ behavior: 'smooth', block: 'start' });
  return true;
}

function onChange(e) {
  if (e.target.id !== 'orm-ex') return;
  exKey = e.target.value;
  selIdx = -1;
  localStorage.setItem(STORE_EX, exKey);
  render();
}

function onClick(e) {
  const r = e.target.closest('[data-range]');
  if (r) {
    rangeKey = r.dataset.range;
    selIdx = -1;
    localStorage.setItem(STORE_RANGE, rangeKey);
    render();
    return;
  }
  const p = e.target.closest('[data-pt]');
  if (p) {
    const i = Number(p.dataset.pt);
    selIdx = selIdx === i ? -1 : i;
    render();
  }
}

function visiblePoints(ex) {
  const all = (ex?.points || []).map(p => ({ ...p, d: parseUtc(p.date) }));
  const range = RANGES.find(r => r.key === rangeKey);
  if (!range || !range.months) return all;
  const from = new Date();
  from.setMonth(from.getMonth() - range.months);
  return all.filter(p => p.d >= from);
}

function render() {
  if (!el) return;
  const title = `<div class="card-title mb-8">${t('OneRmTitle')}</div>`;
  if (data.length === 0) {
    el.innerHTML = `${title}<div class="orm-empty">${t('OneRmEmpty')}</div>`;
    return;
  }
  const ex = data.find(e => keyOf(e.name) === exKey) || data[0];
  const pts = visiblePoints(ex);

  const options = data.map(e =>
    `<option value="${escapeHtml(keyOf(e.name))}"${keyOf(e.name) === keyOf(ex.name) ? ' selected' : ''}>${escapeHtml(exTranslate(e.name))}</option>`
  ).join('');
  const chips = RANGES.map(r =>
    `<button type="button" class="orm-range${r.key === rangeKey ? ' active' : ''}" data-range="${r.key}">${t('OneRmRange_' + r.key)}</button>`
  ).join('');

  let body;
  if (pts.length === 0) {
    body = `<div class="orm-empty">${t('OneRmNoneInRange')}</div>`;
  } else {
    const last = pts[pts.length - 1];
    const first = pts[0];
    const best = pts.reduce((b, p) => (p.e1rm > b.e1rm ? p : b), first);
    const diff = Math.round((last.e1rm - first.e1rm) * 10) / 10;
    const pct = first.e1rm > 0 ? Math.round((diff / first.e1rm) * 100) : 0;
    const trend = pts.length < 2 ? ''
      : `<span class="orm-delta ${diff > 0 ? 'up' : diff < 0 ? 'down' : ''}">${diff > 0 ? '+' : ''}${kg(diff)} kg${pct ? ` (${pct > 0 ? '+' : ''}${pct}%)` : ''}</span>`;
    const sel = selIdx >= 0 && selIdx < pts.length ? pts[selIdx] : null;
    const detail = sel
      ? `<div class="orm-detail">${sel.d.toLocaleDateString(locale(), { day: 'numeric', month: 'short', year: 'numeric' })} · ${kg(sel.weight)} kg × ${sel.reps} → <strong>${kg(sel.e1rm)} kg</strong></div>`
      : `<div class="orm-detail muted">${t('OneRmTapHint')}</div>`;
    body = `
      <div class="orm-head">
        <div>
          <div class="orm-now">${kg(last.e1rm)} <small>kg</small></div>
          <div class="orm-sub">${t('OneRmCurrent')} ${trend}</div>
        </div>
        <div class="orm-best">
          <div class="orm-best-val">${kg(best.e1rm)} kg</div>
          <div class="orm-sub">${t('OneRmBest')}</div>
        </div>
      </div>
      ${chart(pts, best)}
      ${detail}
    `;
  }

  el.innerHTML = `
    ${title}
    <select id="orm-ex" class="form-input orm-select" aria-label="${t('OneRmExercise')}">${options}</select>
    <div class="orm-ranges">${chips}</div>
    ${body}
    ${recordsTable(ex)}
    ${ex && isBodyweightExercise(ex.name) ? `<div class="orm-foot">${t('OneRmBodyweightNote')}</div>` : ''}
    <div class="orm-foot">${t('OneRmFootnote')}</div>
  `;
}

// All-time records by reps (independent of the period chips): heaviest weight done for
// at least N reps. Ones set in the last 30 days are flagged as new.
function recordsTable(ex) {
  // One set can hold several targets (83 kg × 9 is the 1-, 3-, 5- and 8-rep record):
  // merge consecutive targets that point at the same set into one row ("1–8 reps").
  const recs = [];
  for (const r of ex?.records || []) {
    const prev = recs[recs.length - 1];
    if (prev && prev.weight === r.weight && prev.actualReps === r.actualReps && prev.date === r.date) prev.to = r.reps;
    else recs.push({ ...r, to: r.reps });
  }
  if (!recs.length) return '';
  const fresh = Date.now() - 30 * 864e5;
  const fmt = { day: 'numeric', month: 'short', year: 'numeric' };
  const rows = recs.map(r => {
    const d = parseUtc(r.date);
    const isNew = d.getTime() >= fresh;
    const extra = r.actualReps > r.to ? ` · ${t('RepRecordDid', r.actualReps)}` : '';
    const label = r.to > r.reps ? t('RepRecordN', `${r.reps}–${r.to}`) : r.reps === 1 ? t('RepRecordOne') : t('RepRecordN', r.reps);
    return `<div class="orm-rec-row${isNew ? ' new' : ''}">
      <span class="orm-rec-n">${label}</span>
      <span class="orm-rec-w">${kg(r.weight)} kg</span>
      <span class="orm-rec-meta">${d.toLocaleDateString(locale(), fmt)}${extra}${isNew ? ` <span class="orm-rec-new">${t('RepRecordNew')}</span>` : ''}</span>
    </div>`;
  }).join('');
  return `<div class="orm-rec">
    <div class="orm-rec-title">${t('RepRecordsTitle')} <span>${t('RepRecordsAllTime')}</span></div>
    ${rows}
  </div>`;
}

function chart(pts, best) {
  const W = 340, H = 170, L = 34, R = 12, T = 12, B = 22;
  const vals = pts.map(p => p.e1rm);
  let min = Math.min(...vals), max = Math.max(...vals);
  const pad = Math.max((max - min) * 0.15, 2.5);
  min = Math.max(0, min - pad);
  max = max + pad;
  const t0 = pts[0].d.getTime();
  const t1 = pts[pts.length - 1].d.getTime();
  const span = t1 - t0;
  const x = (p) => (span > 0 ? L + ((p.d.getTime() - t0) / span) * (W - L - R) : L + (W - L - R) / 2);
  const y = (v) => T + (H - T - B) - ((v - min) / (max - min)) * (H - T - B);

  const grid = [0, 0.5, 1].map(f => {
    const v = min + (max - min) * f;
    const gy = y(v).toFixed(1);
    return `<line x1="${L}" x2="${W - R}" y1="${gy}" y2="${gy}" class="orm-grid"/>
      <text x="${L - 6}" y="${(+gy + 3.5).toFixed(1)}" text-anchor="end" class="orm-axis">${Math.round(v)}</text>`;
  }).join('');

  const fmt = { day: 'numeric', month: 'short' };
  const xLabels = pts.length > 1
    ? `<text x="${L}" y="${H - 5}" class="orm-axis">${pts[0].d.toLocaleDateString(locale(), fmt)}</text>
       <text x="${W - R}" y="${H - 5}" text-anchor="end" class="orm-axis">${pts[pts.length - 1].d.toLocaleDateString(locale(), fmt)}</text>`
    : `<text x="${W / 2}" y="${H - 5}" text-anchor="middle" class="orm-axis">${pts[0].d.toLocaleDateString(locale(), fmt)}</text>`;

  const coords = pts.map(p => [x(p), y(p.e1rm)]);
  const line = coords.map(([cx, cy]) => `${cx.toFixed(1)},${cy.toFixed(1)}`).join(' ');
  const base = (H - B).toFixed(1);
  const area = pts.length > 1
    ? `<polygon class="orm-area" points="${coords[0][0].toFixed(1)},${base} ${line} ${coords[coords.length - 1][0].toFixed(1)},${base}"/>`
    : '';
  const dense = pts.length > 40;
  const dots = coords.map(([cx, cy], i) => {
    const isBest = pts[i] === best;
    const isSel = i === selIdx;
    const r = isSel ? 6 : isBest ? 5 : dense ? 2 : 3.5;
    return `<circle cx="${cx.toFixed(1)}" cy="${cy.toFixed(1)}" r="${r}" class="orm-dot${isBest ? ' best' : ''}${isSel ? ' sel' : ''}"/>
      <circle cx="${cx.toFixed(1)}" cy="${cy.toFixed(1)}" r="12" class="orm-hit" data-pt="${i}"/>`;
  }).join('');

  return `
    <svg class="orm-chart" viewBox="0 0 ${W} ${H}" role="img" aria-label="${t('OneRmTitle')}">
      ${grid}${area}
      ${pts.length > 1 ? `<polyline class="orm-line" points="${line}"/>` : ''}
      ${dots}${xLabels}
    </svg>
  `;
}
