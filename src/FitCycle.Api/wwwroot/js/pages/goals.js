// FitCycle — Goals card (Home): "lift X kg on an exercise" or "reach a body measurement".
// Progress comes from the server, computed from the real logs (heaviest set actually lifted,
// latest measurement). A goal reached for the first time is flagged once → confetti.

import { t, currentLanguage, exerciseName as exTranslate } from '../l10n.js';
import { api } from '../api.js';
import { showAlert, showConfirm, escapeHtml, confetti, haptic } from '../utils.js';

const MEASURES = [
  { key: 'weight', label: 'MeasWeight', unit: 'kg' },
  { key: 'bodyFat', label: 'MeasBodyFat', unit: '%' },
  { key: 'waist', label: 'MeasWaist', unit: 'cm' },
  { key: 'chest', label: 'MeasChest', unit: 'cm' },
  { key: 'hips', label: 'MeasHips', unit: 'cm' },
  { key: 'neck', label: 'MeasNeck', unit: 'cm' },
  { key: 'bicepLeft', label: 'MeasBicepL', unit: 'cm' },
  { key: 'bicepRight', label: 'MeasBicepR', unit: 'cm' },
  { key: 'thighLeft', label: 'MeasThighL', unit: 'cm' },
  { key: 'thighRight', label: 'MeasThighR', unit: 'cm' },
  { key: 'calfLeft', label: 'MeasCalfL', unit: 'cm' },
  { key: 'calfRight', label: 'MeasCalfR', unit: 'cm' },
];
// Measurement labels carry their unit ("Peso (kg)"): drop it, the value shows it.
const measureName = (m) => t(m.label).replace(/\s*\([^)]*\)\s*$/, "");
const measureOf = (key) => MEASURES.find(m => m.key.toLowerCase() === String(key || '').toLowerCase()) || MEASURES[0];
const SHOW_MAX = 4;

let rootEl = null;
let goals = [];
let expanded = false;

function locale() {
  const l = currentLanguage();
  return l === 'en' ? 'en-GB' : l === 'fr' ? 'fr-FR' : 'es-ES';
}
function fmt(n) {
  return Number(n).toLocaleString(locale(), { maximumFractionDigits: 1 });
}
function fmtDate(iso) {
  const d = new Date(String(iso).slice(0, 10) + 'T12:00:00');
  return d.toLocaleDateString(locale(), { day: 'numeric', month: 'short' });
}
function todayInput() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}
function daysLeft(deadline) {
  const end = new Date(String(deadline).slice(0, 10) + 'T23:59:59');
  return Math.ceil((end - new Date()) / 86400000);
}

/** iOS Safari with es-ES can hand back "7,5" (or "" for step mismatches): read every way. */
function readDecimal(input) {
  if (!input) return NaN;
  if (Number.isFinite(input.valueAsNumber)) return input.valueAsNumber;
  const raw = String(input.value || '').trim().replace(',', '.');
  const n = parseFloat(raw);
  if (Number.isFinite(n)) return n;
  const m = raw.match(/\d+(?:\.\d+)?/);
  return m ? parseFloat(m[0]) : NaN;
}

function goalTitle(g) {
  if (g.kind === 'lift') return `${exTranslate(g.exerciseName || '')} · ${fmt(g.target)} kg`;
  const m = measureOf(g.field);
  return `${measureName(m)} · ${fmt(g.target)} ${m.unit}`;
}

function goalDetail(g) {
  if (g.achievedAt) return `🏆 ${t('GoalAchievedOn', fmtDate(g.achievedAt))}`;
  const unit = g.kind === 'lift' ? 'kg' : measureOf(g.field).unit;
  if (g.current == null) return g.kind === 'lift' ? t('GoalNoLiftYet') : t('GoalNoMeasureYet');
  const left = Math.abs(g.target - g.current);
  const pct = Math.round((g.progress || 0) * 100);
  return t('GoalProgressLine', `${fmt(g.current)} ${unit}`, `${fmt(left)} ${unit}`, pct);
}

function deadlineChip(g) {
  if (!g.deadline || g.achievedAt) return '';
  const d = daysLeft(g.deadline);
  if (d < 0) return `<span class="goal-chip late">${t('GoalOverdue')}</span>`;
  return `<span class="goal-chip">${d === 0 ? t('GoalDueToday') : t('GoalDaysLeft', d)}</span>`;
}

function render() {
  if (!rootEl) return;
  const active = goals.filter(g => !g.achievedAt);
  const done = goals.filter(g => g.achievedAt);
  const ordered = [...active, ...done];
  const shown = expanded ? ordered : ordered.slice(0, SHOW_MAX);
  rootEl.innerHTML = `
    <div class="goals-head">
      <div class="goals-title">🎯 ${t('Goals')}</div>
      <button class="btn btn-sm btn-outline" id="goal-add">+ ${t('AddGoal')}</button>
    </div>
    ${goals.length === 0 ? `<div class="goals-empty">${t('GoalsEmpty')}</div>` : ''}
    ${shown.map(g => `
      <button class="goal-row ${g.achievedAt ? 'done' : ''}" data-goal="${g.id}">
        <div class="goal-row-top">
          <span class="goal-name">${escapeHtml(goalTitle(g))}</span>
          ${deadlineChip(g)}
        </div>
        <div class="goal-bar"><div class="goal-bar-fill" style="width:${Math.round((g.progress || 0) * 100)}%"></div></div>
        <div class="goal-detail">${escapeHtml(goalDetail(g))}</div>
      </button>`).join('')}
    ${ordered.length > SHOW_MAX ? `<button class="goals-more" id="goal-more">${expanded ? t('ShowLess') : t('GoalsShowAll', ordered.length)}</button>` : ''}`;

  rootEl.querySelector('#goal-add')?.addEventListener('click', () => openEditor(null));
  rootEl.querySelector('#goal-more')?.addEventListener('click', () => { expanded = !expanded; render(); });
  rootEl.querySelectorAll('[data-goal]').forEach(b =>
    b.addEventListener('click', () => openEditor(goals.find(g => g.id === Number(b.dataset.goal)))));
}

async function load() {
  try {
    goals = await api.get('/goals') || [];
  } catch {
    if (rootEl) rootEl.innerHTML = '';
    return;
  }
  render();
  const fresh = goals.filter(g => g.celebrate);
  if (fresh.length) {
    confetti();
    haptic('finish');
    showAlert(`🏆 ${t('GoalReached')}\n\n${fresh.map(goalTitle).join('\n')}`);
  }
}

let optionsCache = null;
async function exerciseOptions() {
  if (!optionsCache) optionsCache = await api.get('/goals/exercise-options').catch(() => ({ logged: [], catalog: [] }));
  return optionsCache;
}

async function openEditor(goal) {
  const isNew = !goal;
  let kind = goal?.kind || 'lift';
  const opts = isNew ? await exerciseOptions() : null;
  const optionHtml = (names) => names.map(n => `<option value="${escapeHtml(n)}">${escapeHtml(exTranslate(n))}</option>`).join('');

  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.innerHTML = `
    <div class="modal-content" style="max-width:420px;">
      <div class="modal-header">
        <div class="modal-title">🎯 ${isNew ? t('NewGoal') : t('EditGoal')}</div>
        <button class="modal-close" data-close>&times;</button>
      </div>
      ${isNew ? `
        <div class="pp-pose-switch" id="goal-kind" style="margin-bottom:12px;">
          <button type="button" class="pp-pose-btn active" data-kind="lift">${t('GoalKindLift')}</button>
          <button type="button" class="pp-pose-btn" data-kind="measure">${t('GoalKindMeasure')}</button>
        </div>
        <div id="goal-lift-fields">
          <label class="form-label" for="goal-exercise">${t('GoalExercise')}</label>
          <select id="goal-exercise" class="form-input">
            ${opts.logged.length ? `<optgroup label="${escapeHtml(t('GoalYourExercises'))}">${optionHtml(opts.logged)}</optgroup>` : ''}
            ${opts.catalog.length ? `<optgroup label="${escapeHtml(t('GoalAllExercises'))}">${optionHtml(opts.catalog)}</optgroup>` : ''}
          </select>
        </div>
        <div id="goal-measure-fields" style="display:none;">
          <label class="form-label" for="goal-field">${t('GoalMeasure')}</label>
          <select id="goal-field" class="form-input">
            ${MEASURES.map(m => `<option value="${m.key}">${measureName(m)} (${m.unit})</option>`).join('')}
          </select>
        </div>` : `<div class="goals-edit-name">${escapeHtml(goalTitle(goal))}</div>`}
      <label class="form-label" for="goal-target" style="margin-top:10px;">${t('GoalTarget')} (<span id="goal-unit">${kind === 'lift' ? 'kg' : measureOf(goal?.field).unit}</span>)</label>
      <input type="number" inputmode="decimal" step="any" min="0" id="goal-target" class="form-input" value="${goal ? goal.target : ''}" placeholder="${kind === 'lift' ? '100' : ''}">
      <label class="form-label" for="goal-deadline" style="margin-top:10px;">${t('GoalDeadline')}</label>
      <input type="date" id="goal-deadline" class="form-input" min="${todayInput()}" value="${goal?.deadline ? String(goal.deadline).slice(0, 10) : ''}">
      <div class="goal-hint">${t('GoalHint')}</div>
      <div style="display:flex;gap:8px;margin-top:14px;">
        ${isNew ? `<button class="btn btn-outline" style="flex:1;" data-close>${t('Cancel')}</button>`
                : `<button class="btn btn-outline" style="flex:1;color:var(--danger);border-color:var(--danger);" id="goal-delete">${t('Delete')}</button>`}
        <button class="btn btn-primary" style="flex:1;" id="goal-save">${t('Save')}</button>
      </div>
    </div>`;
  document.body.appendChild(overlay);
  const close = () => overlay.remove();
  overlay.querySelectorAll('[data-close]').forEach(b => b.addEventListener('click', close));
  overlay.addEventListener('click', ev => { if (ev.target === overlay) close(); });

  const unitEl = overlay.querySelector('#goal-unit');
  const fieldSel = overlay.querySelector('#goal-field');
  const syncUnit = () => { unitEl.textContent = kind === 'lift' ? 'kg' : measureOf(fieldSel?.value).unit; };
  fieldSel?.addEventListener('change', syncUnit);
  overlay.querySelector('#goal-kind')?.addEventListener('click', ev => {
    const b = ev.target.closest('[data-kind]');
    if (!b) return;
    kind = b.dataset.kind;
    overlay.querySelectorAll('#goal-kind .pp-pose-btn').forEach(x => x.classList.toggle('active', x === b));
    overlay.querySelector('#goal-lift-fields').style.display = kind === 'lift' ? '' : 'none';
    overlay.querySelector('#goal-measure-fields').style.display = kind === 'measure' ? '' : 'none';
    syncUnit();
  });

  overlay.querySelector('#goal-delete')?.addEventListener('click', async () => {
    if (!(await showConfirm(t('DeleteGoalConfirm')))) return;
    try {
      await api.del(`/goals/${goal.id}`);
      close();
      await load();
    } catch (err) { showAlert(t('ErrorFmt', err.message)); }
  });

  overlay.querySelector('#goal-save').addEventListener('click', async (ev) => {
    document.activeElement?.blur?.(); // iOS: commit the last keystroke before reading
    const target = readDecimal(overlay.querySelector('#goal-target'));
    if (!(target > 0)) { showAlert(t('GoalTargetRequired')); return; }
    const deadline = overlay.querySelector('#goal-deadline').value || null;
    const btn = ev.currentTarget;
    btn.disabled = true;
    try {
      if (isNew) {
        const body = kind === 'lift'
          ? { kind, exerciseName: overlay.querySelector('#goal-exercise')?.value, target, deadline }
          : { kind, field: fieldSel.value, target, deadline };
        await api.post('/goals', body);
      } else {
        await api.put(`/goals/${goal.id}`, { target, deadline });
      }
      close();
      await load();
    } catch (err) {
      btn.disabled = false;
      showAlert(t('ErrorFmt', err.message));
    }
  });
}

export function mountGoals(el) {
  rootEl = el;
  expanded = false;
  optionsCache = null;
  load();
}

export function destroyGoals() {
  rootEl = null;
}
