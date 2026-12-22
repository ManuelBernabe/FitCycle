// FitCycle — the week in review (#week or #week/yyyy-MM-dd): workouts against the plan with
// a day strip, sets / volume / time against the week before, records of the week and sets
// per muscle group. Home shows a short card on Sunday (this week) and Monday–Tuesday (last
// week); the server can also push it on Sunday evening (see WeeklySummary.cs).

import { t, currentLanguage, exerciseName as exTranslate, muscleGroup } from '../l10n.js';
import { api } from '../api.js';
import { escapeHtml, skeleton } from '../utils.js';
import { icon } from '../icons.js';

const HOME_DISMISS_KEY = 'fc_week_card_dismissed';
const DAY_LETTERS = {
  es: ['L', 'M', 'X', 'J', 'V', 'S', 'D'],
  en: ['M', 'T', 'W', 'T', 'F', 'S', 'S'],
  fr: ['L', 'M', 'M', 'J', 'V', 'S', 'D'],
};

function locale() {
  const l = currentLanguage();
  return l === 'en' ? 'en-GB' : l === 'fr' ? 'fr-FR' : 'es-ES';
}

function zone() {
  try { return Intl.DateTimeFormat().resolvedOptions().timeZone || ''; } catch { return ''; }
}

const num = (v, digits = 0) => Number(v || 0).toLocaleString(locale(), { maximumFractionDigits: digits, useGrouping: 'always' });

/** "yyyy-MM-dd" → local Date at noon (safe from DST edges). */
function parseDay(s) {
  const [y, m, d] = String(s).split('-').map(Number);
  return new Date(y, m - 1, d, 12);
}

function isoDay(date) {
  const p = n => String(n).padStart(2, '0');
  return `${date.getFullYear()}-${p(date.getMonth() + 1)}-${p(date.getDate())}`;
}

function addDays(s, n) {
  const d = parseDay(s);
  d.setDate(d.getDate() + n);
  return isoDay(d);
}

/** "14 – 20 dic" or "28 dic – 3 ene". */
function rangeLabel(start, end) {
  const a = parseDay(start), b = parseDay(end);
  const day = { day: 'numeric' };
  const dm = { day: 'numeric', month: 'short' };
  return a.getMonth() === b.getMonth()
    ? `${a.toLocaleDateString(locale(), day)} – ${b.toLocaleDateString(locale(), dm)}`
    : `${a.toLocaleDateString(locale(), dm)} – ${b.toLocaleDateString(locale(), dm)}`;
}

function duration(minutes) {
  const h = Math.floor(minutes / 60), m = minutes % 60;
  return h > 0 ? `${h} h ${m ? m + ' min' : ''}`.trim() : `${m} min`;
}

/** Change against last week: "+12 %", "−8 %", "=" — null when there's nothing to compare. */
function delta(now, before) {
  if (!before) return null;
  const pct = Math.round(((now - before) / before) * 100);
  if (pct === 0) return { text: '=', cls: 'same' };
  return { text: `${pct > 0 ? '+' : '−'}${Math.abs(pct)} %`, cls: pct > 0 ? 'up' : 'down' };
}

export function fetchWeek(date) {
  const q = new URLSearchParams({ tz: zone() });
  if (date) q.set('date', date);
  return api.get(`/workouts/week-summary?${q}`);
}

function workoutsLabel(w) {
  const n = w.week.workouts;
  if (w.planned > 0) return t('WeekWorkoutsOfPlanned', n, w.planned);
  return n === 1 ? t('WeekWorkoutOne') : t('WeekWorkouts', n);
}

function dayStrip(w) {
  const letters = DAY_LETTERS[currentLanguage()] || DAY_LETTERS.es;
  const todayIso = isoDay(new Date());
  return `<div class="week-days">${w.days.map((on, i) => {
    const iso = addDays(w.weekStart, i);
    const future = iso > todayIso;
    return `<span class="week-day${on ? ' on' : ''}${future ? ' future' : ''}${iso === todayIso ? ' today' : ''}">${letters[i]}</span>`;
  }).join('')}</div>`;
}

// ── Page ─────────────────────────────────────────────────────────────────────

let gen = 0;

export function render() {
  return `<div class="page"><div class="page-content" id="week-page">${skeleton('card')}${skeleton('list')}</div></div>`;
}

export async function mount(date) {
  const root = document.getElementById('week-page');
  if (!root) return;
  const my = ++gen;
  let w;
  try {
    w = await fetchWeek(/^\d{4}-\d{2}-\d{2}$/.test(date || '') ? date : '');
  } catch (err) {
    if (my === gen) root.innerHTML = `<div class="empty-state"><div class="empty-state-text">${t('ErrorFmt', escapeHtml(err.message))}</div></div>`;
    return;
  }
  if (my !== gen) return;
  root.innerHTML = page(w);
  root.querySelector('[data-week-prev]')?.addEventListener('click', () => { location.hash = `#week/${addDays(w.weekStart, -7)}`; });
  root.querySelector('[data-week-next]')?.addEventListener('click', () => { location.hash = `#week/${addDays(w.weekStart, 7)}`; });
}

export function destroy() { gen++; }

function page(w) {
  const nav = `
    <div class="week-nav">
      <button type="button" class="week-nav-btn" data-week-prev aria-label="${t('WeekPrev')}">‹</button>
      <div class="week-nav-label">
        <div class="week-nav-title">${w.isCurrent ? t('WeekThis') : t('WeekTitle')}</div>
        <div class="week-nav-range">${rangeLabel(w.weekStart, w.weekEnd)}</div>
      </div>
      <button type="button" class="week-nav-btn" data-week-next aria-label="${t('WeekNext')}" ${w.isCurrent ? 'disabled' : ''}>›</button>
    </div>`;

  if (w.week.workouts === 0) {
    return `${nav}
      <div class="card week-hero">
        ${dayStrip(w)}
        <div class="week-empty">${w.isCurrent ? t('WeekEmptyCurrent') : t('WeekEmpty')}</div>
        ${w.isCurrent ? `<a class="btn btn-primary btn-block" href="#home">${t('WeekGoTrain')}</a>` : ''}
      </div>`;
  }

  const stat = (value, label, d) => `
    <div class="week-stat">
      <strong>${value}</strong>
      <span>${label}</span>
      ${d ? `<em class="${d.cls}">${d.text}</em>` : '<em class="none">&nbsp;</em>'}
    </div>`;

  const records = w.records.length ? `
    <div class="card week-block">
      <div class="week-block-title">${icon('trophy')} ${w.records.length === 1 ? t('WeekRecordOne') : t('WeekRecords', w.records.length)}</div>
      ${w.records.map(r => `
        <div class="week-rec">
          <div class="week-rec-name">${escapeHtml(exTranslate(r.name))}</div>
          <div class="week-rec-val"><strong>${num(r.e1rm, 1)} kg</strong> <span class="up">+${num(r.e1rm - r.previous, 1)}</span></div>
          <div class="week-rec-sub">${t('WeekRecordSet', num(r.weight, 1), r.reps)}</div>
        </div>`).join('')}
      <div class="week-note">${t('WeekRecordNote')}</div>
    </div>` : '';

  const maxSets = Math.max(...w.groups.map(g => g.sets), 1);
  const groups = w.groups.length ? `
    <div class="card week-block">
      <div class="week-block-title">${icon('bars')} ${t('WeekGroups')}</div>
      ${w.groups.map(g => `
        <div class="week-group">
          <span class="week-group-name">${escapeHtml(muscleGroup(g.name))}</span>
          <span class="week-group-bar"><i style="width:${Math.max(6, Math.round(g.sets / maxSets * 100))}%"></i></span>
          <span class="week-group-sets">${g.sets}</span>
        </div>`).join('')}
    </div>` : '';

  const streak = w.streakWeeks >= 2 ? `<div class="week-streak">${icon('flame')} ${t('WeekStreak', w.streakWeeks)}</div>` : '';

  return `${nav}
    <div class="card week-hero">
      <div class="week-hero-main">${workoutsLabel(w)}</div>
      ${dayStrip(w)}
      ${streak}
    </div>
    <div class="week-stats">
      ${stat(num(w.week.sets), t('WeekSets'), delta(w.week.sets, w.previous.sets))}
      ${stat(w.week.volume > 0 ? `${num(w.week.volume)}<small> kg</small>` : '–', t('WeekVolume'), w.week.volume > 0 ? delta(w.week.volume, w.previous.volume) : null)}
      ${stat(w.week.minutes > 0 ? duration(w.week.minutes) : '–', t('WeekTime'), w.week.minutes > 0 ? delta(w.week.minutes, w.previous.minutes) : null)}
    </div>
    ${w.previous.workouts > 0 ? `<div class="week-note center">${w.isCurrent ? t('WeekVsLastSoFar') : t('WeekVsLast')}</div>` : ''}
    ${records}
    ${groups}
    ${w.isCurrent ? `<div class="week-note center">${t('WeekInProgress')}</div>` : ''}
  `;
}

// ── Home card ────────────────────────────────────────────────────────────────

/**
 * On Sunday: this week so far. On Monday and Tuesday: the week that just ended. Hidden
 * when that week had no workouts or the card was closed for it.
 */
export async function mountWeekCard(el) {
  if (!el) return;
  const dow = new Date().getDay(); // 0 = Sunday
  if (dow !== 0 && dow !== 1 && dow !== 2) return;
  const target = dow === 0 ? '' : addDays(isoDay(new Date()), -7);
  let w;
  try { w = await fetchWeek(target); } catch { return; }
  if (!w || w.week.workouts === 0) return;
  try { if (localStorage.getItem(HOME_DISMISS_KEY) === w.weekStart) return; } catch { /* */ }

  const bits = [t('WeekSetsCount', num(w.week.sets))];
  if (w.week.volume > 0) bits.push(`${num(w.week.volume)} kg`);
  if (w.records.length) bits.push(w.records.length === 1 ? t('WeekRecordOne') : t('WeekRecords', w.records.length));
  el.innerHTML = `
    <button type="button" class="week-card-close" aria-label="${t('Close')}">×</button>
    <a class="week-card-link" href="#week/${w.weekStart}">
      <div class="week-card-kicker">${w.isCurrent ? t('WeekThis') : t('WeekLast')}</div>
      <div class="week-card-main">${workoutsLabel(w)}</div>
      <div class="week-card-sub">${bits.join(' · ')}</div>
      ${dayStrip(w)}
      <div class="week-card-cta">${t('WeekSeeSummary')} ›</div>
    </a>`;
  el.querySelector('.week-card-close').addEventListener('click', () => {
    try { localStorage.setItem(HOME_DISMISS_KEY, w.weekStart); } catch { /* */ }
    el.innerHTML = '';
  });
}
