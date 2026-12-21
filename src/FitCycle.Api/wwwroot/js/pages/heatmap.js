// FitCycle — annual training heatmap (Stats): one square per day for the last 53 weeks,
// shaded by how much was trained (exercise count). Scrolls horizontally on phones and
// opens on the most recent weeks. Tap a day to see what was trained.

import { t, currentLanguage, muscleGroup as mgTranslate } from '../l10n.js';
import { api } from '../api.js';
import { escapeHtml } from '../utils.js';

const WEEKS = 53;

function locale() {
  const l = currentLanguage();
  return l === 'en' ? 'en-GB' : l === 'fr' ? 'fr-FR' : 'es-ES';
}

// Sessions are stored in UTC; a timestamp without zone info is UTC, not local.
function parseUtc(s) {
  const str = String(s);
  return new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(str) ? str : str + 'Z');
}

function key(d) {
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

function level(exercises) {
  if (exercises <= 0) return 0;
  if (exercises <= 3) return 1;
  if (exercises <= 5) return 2;
  return 3;
}

export async function mountHeatmap(el) {
  if (!el) return;
  const today = new Date();
  today.setHours(0, 0, 0, 0);
  // Monday-based weeks; the grid starts on the Monday WEEKS-1 weeks before this week's.
  const start = new Date(today);
  start.setDate(start.getDate() - ((start.getDay() + 6) % 7) - (WEEKS - 1) * 7);

  let sessions = [];
  try {
    const res = await api.get(`/workouts/calendar?from=${new Date(start.getTime() - 86400000).toISOString()}&to=${new Date(today.getTime() + 2 * 86400000).toISOString()}`);
    sessions = res?.sessions || [];
  } catch {
    el.remove();
    return;
  }

  const byDay = new Map();
  for (const s of sessions) {
    const k = key(parseUtc(s.date));
    const cur = byDay.get(k) || { exercises: 0, sessions: 0, groups: new Set() };
    cur.exercises += s.exerciseCount || 0;
    cur.sessions += 1;
    (s.muscleGroups || []).forEach(g => cur.groups.add(g));
    byDay.set(k, cur);
  }

  // Columns = weeks, rows = Mon..Sun.
  const cells = [];
  const months = [];
  let lastMonth = -1;
  let daysTrained = 0;
  let activeWeeks = 0;
  for (let w = 0; w < WEEKS; w++) {
    let weekActive = false;
    for (let r = 0; r < 7; r++) {
      const d = new Date(start);
      d.setDate(start.getDate() + w * 7 + r);
      if (d > today) { cells.push('<span class="hm-cell future"></span>'); continue; }
      const k = key(d);
      const info = byDay.get(k);
      if (info) { daysTrained++; weekActive = true; }
      if (d.getDate() === 1 || (w === 0 && r === 0)) {
        if (d.getMonth() !== lastMonth) {
          months.push({ col: w, label: d.toLocaleDateString(locale(), { month: 'short' }).replace('.', '') });
          lastMonth = d.getMonth();
        }
      }
      cells.push(`<button type="button" class="hm-cell l${level(info?.exercises || 0)}${k === key(today) ? ' today' : ''}" data-day="${k}" aria-label="${k}"></button>`);
    }
    if (weekActive) activeWeeks++;
  }
  // Drop a month label that would overlap the next one (first partial month).
  const monthLabels = months.filter((m, i) => !(i === 0 && months[1] && months[1].col - m.col < 3));

  const dayLetters = [0, 2, 4].map(i => {
    const d = new Date(2024, 0, 1 + i); // 1 Jan 2024 was a Monday
    return { row: i, label: d.toLocaleDateString(locale(), { weekday: 'narrow' }) };
  });

  el.innerHTML = `
    <div class="card-title" style="margin-bottom:4px;">${t('HeatmapTitle')}</div>
    <div class="hm-summary">${t('HeatmapSummary', daysTrained, activeWeeks, WEEKS)}</div>
    <div class="hm-wrap">
      <div class="hm-days">${dayLetters.map(d => `<span style="grid-row:${d.row + 2}">${escapeHtml(d.label)}</span>`).join('')}</div>
      <div class="hm-scroll">
        <div class="hm-months" style="grid-template-columns:repeat(${WEEKS}, var(--hm-cell));">
          ${monthLabels.map(m => `<span style="grid-column:${m.col + 1}">${escapeHtml(m.label)}</span>`).join('')}
        </div>
        <div class="hm-grid" style="grid-template-columns:repeat(${WEEKS}, var(--hm-cell));">${cells.join('')}</div>
      </div>
    </div>
    <div class="hm-foot">
      <span class="hm-info" id="hm-info">${t('HeatmapTapHint')}</span>
      <span class="hm-legend">${t('Less')} <i class="hm-cell l0"></i><i class="hm-cell l1"></i><i class="hm-cell l2"></i><i class="hm-cell l3"></i> ${t('More')}</span>
    </div>`;

  const scroller = el.querySelector('.hm-scroll');
  scroller.scrollLeft = scroller.scrollWidth; // open on the latest weeks

  const infoEl = el.querySelector('#hm-info');
  el.querySelector('.hm-grid').addEventListener('click', (ev) => {
    const cell = ev.target.closest('[data-day]');
    if (!cell) return;
    el.querySelectorAll('.hm-cell.sel').forEach(c => c.classList.remove('sel'));
    cell.classList.add('sel');
    const k = cell.dataset.day;
    const d = new Date(k + 'T12:00:00');
    const label = d.toLocaleDateString(locale(), { weekday: 'short', day: 'numeric', month: 'short' });
    const info = byDay.get(k);
    infoEl.textContent = info
      ? `${label}: ${[...info.groups].map(mgTranslate).join(', ') || t('Workout')} · ${t('HeatmapExercises', info.exercises)}`
      : `${label}: ${t('HeatmapRest')}`;
  });
}
