// FitCycle Edit Day Page — configure muscle groups and exercises for a day
// Supports multi-set (per-set reps/weight configuration)

import { t, dayName, muscleGroup as mgTranslate, exerciseName as exTranslate } from '../l10n.js';
import { api } from '../api.js';
import { getSuggestions, clearCache } from '../exercises.js';
import { escapeHtml, showConfirm, showPrompt, showAlert, isTimedSet, fmtSecs } from '../utils.js';
import { icon } from '../icons.js';

let dayNum = 0;
let allMuscleGroups = [];
let allExercises = [];
let groups = [];
// Each exercise: { exerciseId, name, imageUrl, isSelected, sets, reps, weight, setDetails, supersetGroup, expanded }

// Cardio & Abs extras
let cardioType = '';
let cardioMinutes = 0;
let absExercise = '';
let absSets = 0;
let absReps = 0;

export function render(params) {
  dayNum = parseInt(params);
  return `
    <div class="page no-tabs">
      <div class="page-content">
        <div class="section-title" id="editday-title" style="margin-bottom:8px;">${t('EditDay')}</div>
        <div class="section-subtitle">${t('SelectGroupsExercises')}</div>
        <div id="editday-content">
          <div class="loading-page"><div class="spinner"></div><span>${t('Loading')}</span></div>
        </div>
        <div id="editday-status" class="status-text mt-8"></div>
      </div>
      <button id="editday-back" class="floating-back-btn">${t('Back')}</button>
    </div>
  `;
}

export async function mount(params) {
  dayNum = parseInt(params);
  document.getElementById('editday-back')?.addEventListener('click', () => {
    location.hash = '#routines';
  });
  await loadData();
}

export function destroy() {
  groups = [];
  allMuscleGroups = [];
  allExercises = [];
  cardioType = '';
  cardioMinutes = 0;
  absExercise = '';
  absSets = 0;
  absReps = 0;
}

// ── Helpers ──

function parseSetDetails(raw) {
  if (!raw) return null;
  try {
    const arr = typeof raw === 'string' ? JSON.parse(raw) : raw;
    if (Array.isArray(arr) && arr.length > 0) return normalizeSetDetails(arr);
  } catch (e) { /* ignore */ }
  return null;
}

function buildDefaultSets(count, reps, weight) {
  return Array.from({ length: count }, () => ({ reps, weight, tempoPos: 0, tempoNeg: 0, grip: '' }));
}

function normalizeSetDetails(arr) {
  return arr.map(s => ({
    reps: s.reps || 12,
    weight: s.weight || 0,
    tempoPos: s.tempoPos || 0,
    tempoNeg: s.tempoNeg || 0,
    grip: s.grip || '',
    ...(isTimedSet(s) ? { secs: Math.round(Number(s.secs)) } : {}),
  }));
}

// Hold times offered for timed sets (seconds).
const SECS_CHOICES = [10, 15, 20, 25, 30, 35, 40, 45, 50, 55, 60, 75, 90, 105, 120, 150, 180, 240, 300];

function buildSecsOptions(selected) {
  const vals = SECS_CHOICES.includes(selected) || !(selected > 0) ? SECS_CHOICES : [...SECS_CHOICES, selected].sort((a, b) => a - b);
  return vals.map(v => `<option value="${v}" ${v === selected ? 'selected' : ''}>${fmtSecs(v)}</option>`).join('');
}

// ── Data Loading ──

async function loadData() {
  const container = document.getElementById('editday-content');
  const titleEl = document.getElementById('editday-title');
  const statusEl = document.getElementById('editday-status');
  if (!container) return;

  try {
    if (titleEl) titleEl.textContent = `${t('EditDay')} — ${dayName(dayNum)}`;

    const [mgData, exData, weekRoutine] = await Promise.all([
      api.get('/musclegroups'),
      api.get('/exercises'),
      api.get('/routines'),
    ]);

    allMuscleGroups = mgData || [];
    allExercises = exData || [];

    const days = weekRoutine?.days || weekRoutine?.Days || (Array.isArray(weekRoutine) ? weekRoutine : []);
    const dayRoutine = days.find(d => (d.day ?? d.Day) === dayNum);

    // Load cardio/abs extras
    cardioType = dayRoutine?.cardioType || dayRoutine?.CardioType || '';
    cardioMinutes = dayRoutine?.cardioMinutes || dayRoutine?.CardioMinutes || 0;
    absExercise = dayRoutine?.absExercise || dayRoutine?.AbsExercise || '';
    absSets = dayRoutine?.absSets || dayRoutine?.AbsSets || 0;
    absReps = dayRoutine?.absReps || dayRoutine?.AbsReps || 0;

    const selectedMgIds = new Set(
      (dayRoutine?.muscleGroups || dayRoutine?.MuscleGroups || []).map(mg => mg.id || mg.Id)
    );
    const selectedExercises = dayRoutine?.exercises || dayRoutine?.Exercises || [];

    groups = allMuscleGroups.map(mg => {
      const mgId = mg.id || mg.Id;
      const mgName = mg.name || mg.Name;
      const isSelected = selectedMgIds.has(mgId);

      const exercises = allExercises
        .filter(e => (e.muscleGroupId || e.MuscleGroupId) === mgId)
        .map(e => {
          const eId = e.id || e.Id;
          // Match on the STORED id (baseExerciseId): on "B" weeks the served exerciseId
          // is the biweekly variant and matching on it would silently swap the pair.
          const existingIdx = selectedExercises.findIndex(se =>
            (se.baseExerciseId || se.BaseExerciseId || se.exerciseId || se.ExerciseId) === eId
          );
          const existing = existingIdx >= 0 ? selectedExercises[existingIdx] : null;
          const sets = existing ? (existing.sets || existing.Sets || 3) : 3;
          const reps = existing ? (existing.reps || existing.Reps || 12) : 12;
          const weight = existing ? (existing.weight || existing.Weight || 0) : 0;
          const rawDetails = existing ? (existing.setDetails || existing.SetDetails || '') : '';
          const setDetails = parseSetDetails(rawDetails) || buildDefaultSets(sets, reps, weight);

          const supersetGroup = existing ? (existing.supersetGroup || existing.SupersetGroup || 0) : 0;
          const notes = existing ? (existing.notes || existing.Notes || '') : '';
          const alternateExerciseId = existing ? (existing.alternateExerciseId ?? existing.AlternateExerciseId ?? null) : null;
          const restSeconds = existing ? (existing.restSeconds ?? existing.RestSeconds ?? null) : null;
          const repsMax = existing ? (existing.repsMax ?? existing.RepsMax ?? null) : null;
          return {
            exerciseId: eId,
            alternateExerciseId,
            restSeconds,
            repsMax,
            name: e.name || e.Name,
            imageUrl: e.imageUrl || e.ImageUrl || '',
            isSelected: !!existing,
            sets,
            reps,
            weight,
            setDetails,
            supersetGroup,
            notes,
            expanded: false,
            position: existingIdx >= 0 ? existingIdx : 9999,
          };
        });

      return { id: mgId, name: mgName, isSelected, exercises };
    });

    if (statusEl) statusEl.textContent = '';
    buildUI();
  } catch (err) {
    container.innerHTML = `<div class="empty-state"><div class="empty-state-text">${t('ErrorFmt', err.message)}</div></div>`;
  }
}

// ── UI Building ──

/** Returns all selected exercises across all groups, in their day-order (sorted by position). */
function getOrderedSelectedExercises() {
  const items = [];
  groups.forEach((g, gi) => {
    g.exercises.forEach((ex, ei) => {
      if (ex.isSelected) items.push({ gi, ei, ex, mg: g.name });
    });
  });
  items.sort((a, b) => (a.ex.position ?? 9999) - (b.ex.position ?? 9999));
  // Re-number to keep positions tight (0..n-1)
  items.forEach((it, i) => { it.ex.position = i; });
  return items;
}

function buildDayOrderSection() {
  const ordered = getOrderedSelectedExercises();
  if (ordered.length < 2) return ''; // nothing to reorder

  const rows = ordered.map((it, idx) => {
    const isFirst = idx === 0;
    const isLast = idx === ordered.length - 1;
    return `
      <div class="day-order-row" data-pos="${idx}">
        <div class="day-order-arrows">
          <button class="btn-day-order ${isFirst ? 'disabled' : ''}" data-pos="${idx}" data-dir="up" ${isFirst ? 'disabled' : ''}>&#9650;</button>
          <button class="btn-day-order ${isLast ? 'disabled' : ''}" data-pos="${idx}" data-dir="down" ${isLast ? 'disabled' : ''}>&#9660;</button>
        </div>
        <div class="day-order-index">${idx + 1}</div>
        <div class="day-order-name">
          <div class="ex-name">${escapeHtml(exTranslate(it.ex.name))}</div>
          <div class="ex-mg">${mgTranslate(it.mg)}</div>
        </div>
      </div>
    `;
  }).join('');

  return `
    <div class="card day-order-card" style="margin-bottom:12px;">
      <div style="display:flex;align-items:center;gap:8px;margin-bottom:6px;">
        <span style="font-weight:700;font-size:15px;">&#8645; ${t('DayOrder')}</span>
        <span style="font-size:11px;color:var(--text-light);">${t('DayOrderHint')}</span>
      </div>
      <div class="day-order-list">${rows}</div>
    </div>
  `;
}

function buildUI() {
  const container = document.getElementById('editday-content');
  if (!container) return;

  // Sort exercises: selected first, then unselected (stable sort preserves order within each group)
  groups.forEach(group => {
    group.exercises.sort((a, b) => (b.isSelected ? 1 : 0) - (a.isSelected ? 1 : 0));
  });

  let html = buildDayOrderSection();
  groups.forEach((group, gi) => {
    const displayName = mgTranslate(group.name);
    const checkedAttr = group.isSelected ? 'checked' : '';

    html += `
      <div class="card" style="margin-bottom:10px;">
        <label class="checkbox" style="cursor:pointer;">
          <input type="checkbox" class="mg-check" data-gi="${gi}" ${checkedAttr}>
          <span class="checkmark"></span>
          <span class="checkbox-label muscle-group-name" style="font-weight:bold;font-size:17px;">${displayName}</span>
        </label>
        <div class="exercise-container" id="ex-container-${gi}" style="margin-left:20px;margin-top:6px;${group.isSelected ? '' : 'display:none;'}">
          ${buildExerciseRows(group, gi)}
          <button class="btn btn-sm btn-ghost btn-add-exercise mt-8" data-gi="${gi}" style="color:var(--primary);">
            ${t('AddExercise')}
          </button>
        </div>
      </div>
    `;
  });

  // Cardio & Abs section
  html += `
    <div class="card" style="margin-bottom:10px;margin-top:16px;">
      <div style="font-weight:bold;font-size:15px;margin-bottom:8px;">&#127939; ${t('Cardio')}</div>
      <div style="display:flex;gap:8px;align-items:center;flex-wrap:wrap;">
        <select id="cardio-type" class="form-input" style="flex:1;min-width:120px;font-size:13px;">
          <option value="">— ${t('CardioType')} —</option>
          <option value="Cinta" ${cardioType === 'Cinta' ? 'selected' : ''}>${t('Treadmill')}</option>
          <option value="Bicicleta" ${cardioType === 'Bicicleta' ? 'selected' : ''}>${t('Bike')}</option>
          <option value="Elíptica" ${cardioType === 'Elíptica' ? 'selected' : ''}>${t('Elliptical')}</option>
          <option value="Remo" ${cardioType === 'Remo' ? 'selected' : ''}>${t('Rowing')}</option>
          <option value="Escaladora" ${cardioType === 'Escaladora' ? 'selected' : ''}>${t('Stairmaster')}</option>
          <option value="Otro" ${cardioType === 'Otro' ? 'selected' : ''}>${t('Other')}</option>
        </select>
        <div style="display:flex;align-items:center;gap:4px;">
          <input id="cardio-minutes" type="number" class="form-input" style="width:60px;font-size:13px;text-align:center;" min="0" max="120" value="${cardioMinutes || ''}">
          <span style="font-size:12px;color:var(--text-light);">${t('MinUnit')}</span>
        </div>
      </div>
    </div>

    <div class="card" style="margin-bottom:10px;">
      <div style="font-weight:bold;font-size:15px;margin-bottom:8px;">${icon('abs')} ${t('Abs')}</div>
      <div style="display:flex;gap:8px;align-items:center;flex-wrap:wrap;">
        <select id="abs-exercise" class="form-input" style="flex:1;min-width:120px;font-size:13px;">
          <option value="">— ${t('AbsExercise')} —</option>
          <option value="Crunch" ${absExercise === 'Crunch' ? 'selected' : ''}>${t('Crunch')}</option>
          <option value="Plancha" ${absExercise === 'Plancha' ? 'selected' : ''}>${t('Plank')}</option>
          <option value="Elevación piernas" ${absExercise === 'Elevación piernas' ? 'selected' : ''}>${t('LegRaise')}</option>
          <option value="Russian twist" ${absExercise === 'Russian twist' ? 'selected' : ''}>${t('RussianTwist')}</option>
          <option value="Ab Wheel" ${absExercise === 'Ab Wheel' ? 'selected' : ''}>${t('AbWheel')}</option>
          <option value="Otro" ${absExercise === 'Otro' ? 'selected' : ''}>${t('Other')}</option>
        </select>
        <div style="display:flex;align-items:center;gap:4px;">
          <input id="abs-sets" type="number" class="form-input" style="width:50px;font-size:13px;text-align:center;" min="0" max="20" value="${absSets || ''}" placeholder="3">
          <span style="font-size:12px;color:var(--text-light);">ser ×</span>
          <input id="abs-reps" type="number" class="form-input" style="width:50px;font-size:13px;text-align:center;" min="0" max="100" value="${absReps || ''}" placeholder="15">
          <span style="font-size:12px;color:var(--text-light);">rep</span>
        </div>
      </div>
    </div>
  `;

  html += `
    <button id="editday-restore-weights" class="btn btn-outline btn-block mt-16" style="border-color:var(--accent);color:var(--accent);">${t('RestoreFromLastWorkout')}</button>
    <button id="editday-save" class="btn btn-primary btn-block btn-lg mt-16">${t('Save')}</button>
  `;

  container.innerHTML = html;
  attachEvents(container);
}

function buildExerciseRows(group, gi) {
  return group.exercises.map((ex, ei) => {
    const checkedAttr = ex.isSelected ? 'checked' : '';
    // Image thumbnail acts as an upload button. Click → file picker → POST /exercises/{id}/image.
    const imgInner = ex.imageUrl
      ? `<img src="${ex.imageUrl}" alt="" loading="lazy" decoding="async" style="width:100%;height:100%;object-fit:cover;border-radius:4px;" onerror="this.onerror=null;this.style.display='none';this.parentElement.querySelector('.ex-img-placeholder').style.display='flex';">`
      : '';
    const imgHtml = `
      <div class="ex-img-thumb btn-upload-image" data-gi="${gi}" data-ei="${ei}" title="${t('ChangeImage')}"
           style="position:relative;width:36px;height:36px;border-radius:4px;background:var(--primary-faint);flex-shrink:0;cursor:pointer;overflow:hidden;">
        ${imgInner}
        <span class="ex-img-placeholder" style="display:${ex.imageUrl ? 'none' : 'flex'};position:absolute;inset:0;align-items:center;justify-content:center;font-size:16px;color:var(--primary);">&#128247;</span>
      </div>
    `;

    const timed = ex.setDetails.some(isTimedSet);
    const summaryParts = ex.setDetails.map((s, i) => `S${i + 1}:${isTimedSet(s) ? fmtSecs(s.secs) : s.reps + 'r'}/${s.weight > 0 ? s.weight + 'kg' : '-'}`);
    const summaryText = summaryParts.join(' · ');

    // Tempo/grip badges for summary
    const hasTempo = ex.setDetails.some(s => s.tempoPos > 0 || s.tempoNeg > 0);
    const hasGrip = ex.setDetails.some(s => s.grip);
    let badgesHtml = '';
    if (hasTempo || hasGrip) {
      const badges = [];
      if (hasTempo) {
        const tp = ex.setDetails[0].tempoPos || 0;
        const tn = ex.setDetails[0].tempoNeg || 0;
        badges.push(`<span style="font-size:10px;color:var(--primary);background:var(--primary-faint);padding:1px 6px;border-radius:4px;">↑${tp}s ${t('TempoAsc')} ↓${tn}s ${t('TempoDesc')}</span>`);
      }
      if (hasGrip) {
        const gripVal = ex.setDetails[0].grip || '';
        const gripKey = 'Grip' + gripVal.charAt(0).toUpperCase() + gripVal.slice(1).toLowerCase();
        badges.push(`<span style="font-size:10px;color:var(--accent);background:var(--warning-faint);padding:1px 6px;border-radius:4px;">✊ ${t(gripKey)}</span>`);
      }
      badgesHtml = `<div style="display:flex;gap:4px;flex-wrap:wrap;margin-top:2px;">${badges.join('')}</div>`;
    }

    const setRows = ex.setDetails.map((s, si) => `
      <div style="display:flex;align-items:center;gap:4px;margin:2px 0;flex-wrap:wrap;">
        <span style="font-size:11px;color:var(--primary);font-weight:600;min-width:24px;">S${si + 1}</span>
        ${timed ? `<select class="picker-select set-secs-picker" data-gi="${gi}" data-ei="${ei}" data-si="${si}" style="width:62px;font-size:12px;padding:2px;">
          ${buildSecsOptions(Number(s.secs) || 30)}
        </select><span style="font-size:10px;color:gray;">×</span>` : `<select class="picker-select set-reps-picker" data-gi="${gi}" data-ei="${ei}" data-si="${si}" style="width:48px;font-size:12px;padding:2px;">
          ${buildPickerOptions(1, 30, s.reps)}
        </select><span style="font-size:10px;color:gray;">r ×</span>`}
        <select class="picker-select set-weight-picker" data-gi="${gi}" data-ei="${ei}" data-si="${si}" style="width:56px;font-size:12px;padding:2px;">
          ${buildWeightOptions(s.weight)}
        </select><span style="font-size:10px;color:gray;">kg</span>
        <span style="font-size:9px;color:var(--primary);" title="${t('TempoAscFull')}">↑${t('TempoAsc')}</span><select class="picker-select set-tempo-pos" data-gi="${gi}" data-ei="${ei}" data-si="${si}" style="width:40px;font-size:11px;padding:1px;">
          ${buildTempoOptions(s.tempoPos)}
        </select>
        <span style="font-size:9px;color:var(--primary);" title="${t('TempoDescFull')}">↓${t('TempoDesc')}</span><select class="picker-select set-tempo-neg" data-gi="${gi}" data-ei="${ei}" data-si="${si}" style="width:40px;font-size:11px;padding:1px;">
          ${buildTempoOptions(s.tempoNeg)}
        </select>
        <select class="picker-select set-grip-picker" data-gi="${gi}" data-ei="${ei}" data-si="${si}" style="width:62px;font-size:11px;padding:1px;" title="${t('Grip')}">
          ${buildGripOptions(s.grip)}
        </select>
        ${ex.setDetails.length > 1 ? `<button class="btn-remove-set" data-gi="${gi}" data-ei="${ei}" data-si="${si}"
          style="background:none;border:none;color:var(--danger);font-size:13px;cursor:pointer;padding:0 4px;">&#10005;</button>` : ''}
      </div>
    `).join('');

    // Superset
    const isInSuperset = ex.supersetGroup > 0;
    let partnerName = '';
    if (isInSuperset) {
      for (const g of groups) for (const e of g.exercises) {
        if (e.supersetGroup === ex.supersetGroup && e.exerciseId !== ex.exerciseId) { partnerName = e.name; break; }
      }
    }

    let supersetBtn = '';
    if (ex.isSelected) {
      supersetBtn = isInSuperset
        ? `<button class="btn-unlink-superset" data-gi="${gi}" data-ei="${ei}" style="background:none;border:1px solid var(--accent);color:var(--accent);border-radius:6px;padding:1px 5px;font-size:10px;cursor:pointer;">&#8644;</button>`
        : `<button class="btn-link-superset" data-gi="${gi}" data-ei="${ei}" style="background:none;border:1px solid var(--border);color:var(--text-muted);border-radius:6px;padding:1px 5px;font-size:10px;cursor:pointer;">&#8644;</button>`;
    }

    return `
      <div style="margin-bottom:8px;border:1px solid ${isInSuperset ? 'var(--accent)' : 'var(--border-light)'};border-radius:8px;padding:6px;">
        <div style="display:flex;align-items:center;gap:4px;">
          <input type="checkbox" class="ex-check" data-gi="${gi}" data-ei="${ei}" ${checkedAttr}>
          ${imgHtml}
          <span style="font-size:13px;font-weight:600;flex:1;min-width:0;word-break:break-word;">${escapeHtml(exTranslate(ex.name))}</span>
          <div style="display:flex;flex-direction:column;gap:2px;flex-shrink:0;">
            <button class="btn-move-ex" data-gi="${gi}" data-ei="${ei}" data-dir="up" style="background:var(--primary-faint);border:none;color:var(--primary);font-size:16px;cursor:pointer;padding:2px 6px;line-height:1;border-radius:4px;${ei === 0 ? 'visibility:hidden;' : ''}" title="${t('MoveUp')}">&#9650;</button>
            <button class="btn-move-ex" data-gi="${gi}" data-ei="${ei}" data-dir="down" style="background:var(--primary-faint);border:none;color:var(--primary);font-size:16px;cursor:pointer;padding:2px 6px;line-height:1;border-radius:4px;${ei === group.exercises.length - 1 ? 'visibility:hidden;' : ''}" title="${t('MoveDown')}">&#9660;</button>
          </div>
          ${supersetBtn}
          <button class="btn-delete-ex" data-gi="${gi}" data-ei="${ei}" style="background:#dc3545;color:#fff;border:none;border-radius:6px;padding:2px 6px;font-size:12px;cursor:pointer;flex-shrink:0;">&#10005;</button>
        </div>
        ${isInSuperset ? `<div style="font-size:10px;color:var(--accent);font-weight:600;margin:2px 0 0 24px;">&#8644; ${partnerName ? escapeHtml(exTranslate(partnerName)) : t('Superset')}</div>` : ''}
        ${ex.alternateExerciseId ? `<div style="font-size:10px;color:var(--primary);font-weight:600;margin:2px 0 0 24px;">&#8646; ${t('BiweeklyShort')}: ${escapeHtml(exTranslate(findExerciseNameById(ex.alternateExerciseId)))}</div>` : ''}
        ${ex.restSeconds ? `<div style="font-size:10px;color:var(--primary);font-weight:600;margin:2px 0 0 24px;">⏱ ${t('RestShort')}: ${fmtRest(ex.restSeconds)}</div>` : ''}
        ${repRangeOf(ex) ? `<div class="range-badge">↕ ${t('RepRangeShort')}: ${repRangeOf(ex).min}–${repRangeOf(ex).max} reps</div>` : ''}
        <div style="margin:4px 0 0 24px;">
          <div style="font-size:10px;color:var(--text-light);word-break:break-word;">${summaryText}</div>
          ${badgesHtml}
          <div style="display:flex;gap:4px;margin-top:3px;align-items:center;">
            <button class="btn-toggle-sets" data-gi="${gi}" data-ei="${ei}"
              style="background:${ex.expanded ? 'var(--primary)' : 'var(--surface-2)'};color:${ex.expanded ? '#fff' : 'var(--text)'};border:none;border-radius:6px;padding:2px 8px;font-size:11px;cursor:pointer;">
              ${ex.expanded ? t('HideSets') : t('ShowSets')}
            </button>
            <button class="btn-toggle-notes" data-gi="${gi}" data-ei="${ei}"
              style="background:${ex.notes ? 'var(--accent)' : 'var(--surface-2)'};color:${ex.notes ? '#fff' : 'var(--text)'};border:none;border-radius:6px;padding:2px 8px;font-size:11px;cursor:pointer;">
              ${t('ExerciseNotes')}
            </button>
          </div>
        </div>
        ${ex.showNotes ? `
          <div style="margin:4px 0 0 24px;">
            <textarea class="exercise-notes" data-gi="${gi}" data-ei="${ei}"
              style="width:100%;font-size:12px;border:1px solid var(--border);border-radius:6px;padding:4px;resize:vertical;max-height:80px;min-height:36px;"
              maxlength="500" placeholder="${t('ExerciseNotes')}...">${ex.notes || ''}</textarea>
          </div>
        ` : ''}
        ${ex.expanded ? `
          <div style="margin:6px 0 0 4px;padding:4px;background:var(--surface-2);border-radius:6px;">
            ${setRows}
            <button class="btn-add-set" data-gi="${gi}" data-ei="${ei}"
              style="background:none;border:1px dashed var(--primary);color:var(--primary);border-radius:6px;padding:3px 10px;font-size:11px;cursor:pointer;margin-top:4px;width:100%;">
              + ${t('AddSet')}
            </button>
            <div style="display:flex;align-items:center;gap:6px;margin-top:6px;flex-wrap:wrap;">
              <span style="font-size:11px;color:var(--primary);font-weight:600;" title="${t('BiweeklyTooltip')}">&#8646; ${t('BiweeklyLabel')}</span>
              <select class="picker-select alt-exercise-picker" data-gi="${gi}" data-ei="${ei}" style="flex:1;min-width:140px;font-size:11px;padding:2px;">
                ${buildAlternateOptions(ex)}
              </select>
            </div>
            <label class="timed-toggle-row">
              <input type="checkbox" class="timed-toggle" data-gi="${gi}" data-ei="${ei}" ${timed ? 'checked' : ''}>
              <span><strong>${t('TimedSets')}</strong> <span class="timed-toggle-desc">${t('TimedSetsDesc')}</span></span>
            </label>
            <div style="display:flex;align-items:center;gap:6px;margin-top:6px;flex-wrap:wrap;">
              <span style="font-size:11px;color:var(--primary);font-weight:600;">⏱ ${t('RestBetweenSets')}</span>
              <select class="picker-select rest-picker" data-gi="${gi}" data-ei="${ei}" style="flex:1;min-width:140px;font-size:11px;padding:2px;">
                ${buildRestOptions(ex)}
              </select>
            </div>
            ${timed ? '' : `<div style="display:flex;align-items:center;gap:6px;margin-top:6px;flex-wrap:wrap;">
              <span style="font-size:11px;color:var(--primary);font-weight:600;">↕ ${t('RepRange')}</span>
              <select class="picker-select reps-max-picker" data-gi="${gi}" data-ei="${ei}" style="flex:1;min-width:140px;font-size:11px;padding:2px;">
                ${buildRepsMaxOptions(ex)}
              </select>
            </div>
            <div class="range-help">${t('RepRangeHelp')}</div>`}
          </div>
        ` : ''}
      </div>
    `;
  }).join('');
}

/** Rep range of an exercise ({min, max}) or null: min = the first set's reps, max = repsMax. */
function repRangeOf(ex) {
  const first = ex.setDetails?.[0];
  if (!first || ex.setDetails.some(isTimedSet)) return null;
  const min = Number(first.reps) || 0;
  const max = Number(ex.repsMax) || 0;
  return min > 0 && max > min ? { min, max } : null;
}

/** Options for the rep-range top: empty = fixed reps; else min+1 … min+15 (capped at 50). */
function buildRepsMaxOptions(ex) {
  const min = Number(ex.setDetails?.[0]?.reps) || 0;
  const cur = repRangeOf(ex)?.max || null;
  let html = `<option value="">${t('RepRangeFixed', min)}</option>`;
  for (let v = min + 1; v <= Math.min(min + 15, 50); v++) {
    html += `<option value="${v}" ${v === cur ? 'selected' : ''}>${min}–${v}</option>`;
  }
  return html;
}

const REST_CHOICES = [30, 45, 60, 75, 90, 105, 120, 150, 180, 210, 240, 300];

function fmtRest(s) {
  return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`;
}

/** Options for the per-exercise rest picker; empty = the workout's general rest. */
function buildRestOptions(ex) {
  const cur = ex.restSeconds || null;
  const choices = cur && !REST_CHOICES.includes(cur) ? [...REST_CHOICES, cur].sort((a, b) => a - b) : REST_CHOICES;
  return `<option value="">${t('RestGeneral')}</option>` +
    choices.map(s => `<option value="${s}" ${s === cur ? 'selected' : ''}>${fmtRest(s)}</option>`).join('');
}

/** Options for the biweekly-variant picker: whole catalog grouped by muscle, minus self. */
function buildAlternateOptions(ex) {
  let html = `<option value="">${t('BiweeklyNone')}</option>`;
  for (const g of groups) {
    const opts = g.exercises
      .filter(e => e.exerciseId !== ex.exerciseId)
      .map(e => `<option value="${e.exerciseId}" ${ex.alternateExerciseId === e.exerciseId ? 'selected' : ''}>${escapeHtml(exTranslate(e.name))}</option>`)
      .join('');
    if (opts) html += `<optgroup label="${escapeHtml(mgTranslate(g.name))}">${opts}</optgroup>`;
  }
  return html;
}

function findExerciseNameById(id) {
  for (const g of groups) {
    const hit = g.exercises.find(e => e.exerciseId === id);
    if (hit) return hit.name;
  }
  return '';
}

function showSupersetModal(sourceGi, sourceEi) {
  const sourceEx = groups[sourceGi].exercises[sourceEi];

  // Collect all selected exercises except the source and already in a superset
  const candidates = [];
  groups.forEach((g, gi) => {
    const mgName = mgTranslate(g.name);
    g.exercises.forEach((ex, ei) => {
      if (gi === sourceGi && ei === sourceEi) return;
      if (!ex.isSelected) return;
      if (ex.supersetGroup > 0) return;
      candidates.push({ gi, ei, name: ex.name, imageUrl: ex.imageUrl, mgName });
    });
  });

  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';

  const items = candidates.length > 0
    ? candidates.map((c, i) => `
        <div class="exercise-row" style="cursor:pointer;padding:10px;border-bottom:1px solid var(--border-light);" data-idx="${i}">
          <div style="display:flex;align-items:center;gap:8px;">
            ${c.imageUrl ? `<img src="${c.imageUrl}" alt="" loading="lazy" decoding="async" style="width:36px;height:36px;object-fit:cover;border-radius:4px;" onerror="this.onerror=null;this.parentElement.innerHTML='&#127947;&#65039;'">` : '<span style="font-size:18px;">&#127947;</span>'}
            <div style="flex:1;">
              <div style="font-size:14px;font-weight:600;">${escapeHtml(exTranslate(c.name))}</div>
              <div style="font-size:11px;color:var(--text-muted);">${c.mgName}</div>
            </div>
          </div>
        </div>
      `).join('')
    : `<div style="padding:16px;text-align:center;color:var(--text-muted);">${t('NoExercisesAvailable')}</div>`;

  overlay.innerHTML = `
    <div class="modal-content" style="max-height:70vh;overflow-y:auto;">
      <div class="modal-header">
        <div class="modal-title">&#8644; ${t('Superset')}: ${escapeHtml(exTranslate(sourceEx.name))}</div>
        <button class="modal-close" id="ss-modal-close">&times;</button>
      </div>
      <div style="padding:0 4px;font-size:12px;color:var(--text-light);margin-bottom:8px;">${t('SelectPair')}</div>
      <div id="ss-candidates">${items}</div>
    </div>
  `;

  document.body.appendChild(overlay);

  // Select candidate
  overlay.querySelectorAll('[data-idx]').forEach(item => {
    item.addEventListener('click', () => {
      const idx = parseInt(item.dataset.idx);
      const c = candidates[idx];
      const targetEx = groups[c.gi].exercises[c.ei];

      let maxGroup = 0;
      groups.forEach(g => g.exercises.forEach(e => { if (e.supersetGroup > maxGroup) maxGroup = e.supersetGroup; }));
      const newGroup = maxGroup + 1;
      sourceEx.supersetGroup = newGroup;
      targetEx.supersetGroup = newGroup;

      overlay.remove();
      buildUI();
    });
  });

  overlay.querySelector('#ss-modal-close')?.addEventListener('click', () => overlay.remove());
  overlay.addEventListener('click', (e) => { if (e.target === overlay) overlay.remove(); });
}

function buildPickerOptions(min, max, selected) {
  let html = '';
  for (let i = min; i <= max; i++) {
    html += `<option value="${i}" ${i === selected ? 'selected' : ''}>${i}</option>`;
  }
  return html;
}

function buildWeightOptions(selected) {
  const vals = [0];
  for (let i = 1; i <= 30; i++) vals.push(i);           // 1-30 kg (1 en 1)
  for (let i = 32.5; i <= 60; i += 2.5) vals.push(i);   // 32.5-60 kg (2.5 en 2.5)
  for (let i = 65; i <= 100; i += 5) vals.push(i);       // 65-100 kg (5 en 5)
  for (let i = 110; i <= 200; i += 10) vals.push(i);     // 110-200 kg (10 en 10)
  if (selected > 0 && !vals.includes(selected)) { vals.push(selected); vals.sort((a, b) => a - b); }
  return vals.map(v => `<option value="${v}" ${v === selected ? 'selected' : ''}>${v}</option>`).join('');
}

function buildTempoOptions(selected) {
  let html = '<option value="0"' + (selected === 0 ? ' selected' : '') + '>-</option>';
  for (let i = 1; i <= 10; i++) {
    html += `<option value="${i}" ${i === selected ? 'selected' : ''}>${i}s</option>`;
  }
  return html;
}

function buildGripOptions(selected) {
  const options = [
    { value: '', label: '-' },
    { value: 'prono', label: t('GripProne') },
    { value: 'supino', label: t('GripSupine') },
    { value: 'neutro', label: t('GripNeutral') },
  ];
  return options.map(o => `<option value="${o.value}" ${o.value === (selected || '') ? 'selected' : ''}>${o.label}</option>`).join('');
}

// ── Event Handling ──

function attachEvents(container) {
  // Muscle group checkboxes
  container.querySelectorAll('.mg-check').forEach(cb => {
    cb.addEventListener('change', () => {
      const gi = parseInt(cb.dataset.gi);
      groups[gi].isSelected = cb.checked;
      const exContainer = document.getElementById(`ex-container-${gi}`);
      if (exContainer) exContainer.style.display = cb.checked ? '' : 'none';
    });
  });

  // Exercise checkboxes
  container.querySelectorAll('.ex-check').forEach(cb => {
    cb.addEventListener('change', () => {
      const gi = parseInt(cb.dataset.gi);
      const ei = parseInt(cb.dataset.ei);
      const ex = groups[gi].exercises[ei];
      ex.isSelected = cb.checked;
      if (cb.checked) {
        // Assign position at the end of the day order
        const maxPos = Math.max(-1, ...groups.flatMap(g => g.exercises.filter(e => e.isSelected && e !== ex).map(e => e.position ?? -1)));
        ex.position = maxPos + 1;
      } else {
        ex.position = 9999;
      }
      buildUI();
    });
  });

  // Toggle multi-set view
  container.querySelectorAll('.btn-toggle-sets').forEach(btn => {
    btn.addEventListener('click', () => {
      const gi = parseInt(btn.dataset.gi);
      const ei = parseInt(btn.dataset.ei);
      groups[gi].exercises[ei].expanded = !groups[gi].exercises[ei].expanded;
      buildUI();
    });
  });

  // Per-set reps pickers
  container.querySelectorAll('.set-reps-picker').forEach(sel => {
    sel.addEventListener('change', () => {
      const { gi, ei, si } = parseIndices(sel);
      groups[gi].exercises[ei].setDetails[si].reps = parseInt(sel.value);
      syncSummaryFromDetails(gi, ei);
      // A range keeps its top only while it's above the first set's reps.
      if (si === 0 && groups[gi].exercises[ei].repsMax) buildUI();
    });
  });

  // Per-set weight pickers. Normalize comma decimal separators to dot before parsing
  // so users in Spanish/EU locales don't have "12,5" silently truncated to 12.
  container.querySelectorAll('.set-weight-picker').forEach(sel => {
    sel.addEventListener('change', () => {
      const { gi, ei, si } = parseIndices(sel);
      const raw = (sel.value ?? '').toString().trim().replace(',', '.');
      groups[gi].exercises[ei].setDetails[si].weight = parseFloat(raw) || 0;
      syncSummaryFromDetails(gi, ei);
    });
  });

  // Per-set tempo positive
  container.querySelectorAll('.set-tempo-pos').forEach(sel => {
    sel.addEventListener('change', () => {
      const { gi, ei, si } = parseIndices(sel);
      groups[gi].exercises[ei].setDetails[si].tempoPos = parseInt(sel.value) || 0;
    });
  });

  // Per-set tempo negative
  container.querySelectorAll('.set-tempo-neg').forEach(sel => {
    sel.addEventListener('change', () => {
      const { gi, ei, si } = parseIndices(sel);
      groups[gi].exercises[ei].setDetails[si].tempoNeg = parseInt(sel.value) || 0;
    });
  });

  // Per-set grip
  container.querySelectorAll('.set-grip-picker').forEach(sel => {
    sel.addEventListener('change', () => {
      const { gi, ei, si } = parseIndices(sel);
      groups[gi].exercises[ei].setDetails[si].grip = sel.value;
    });
  });

  // Per-set hold time (timed exercises)
  container.querySelectorAll('.set-secs-picker').forEach(sel => {
    sel.addEventListener('change', () => {
      const { gi, ei, si } = parseIndices(sel);
      groups[gi].exercises[ei].setDetails[si].secs = parseInt(sel.value) || 30;
      buildUI();
    });
  });

  // Reps ⇄ time: a timed exercise stores `secs` on every set (30 s to start with).
  container.querySelectorAll('.timed-toggle').forEach(chk => {
    chk.addEventListener('change', () => {
      const ex = groups[parseInt(chk.dataset.gi)].exercises[parseInt(chk.dataset.ei)];
      ex.setDetails.forEach(s => { if (chk.checked) s.secs = Number(s.secs) > 0 ? s.secs : 30; else delete s.secs; });
      buildUI();
    });
  });

  // Rep range top (double progression)
  container.querySelectorAll('.reps-max-picker').forEach(sel => {
    sel.addEventListener('change', () => {
      const ex = groups[parseInt(sel.dataset.gi)].exercises[parseInt(sel.dataset.ei)];
      ex.repsMax = sel.value ? parseInt(sel.value) : null;
      buildUI(); // refresh the range badge
    });
  });

  // Per-exercise rest between sets
  container.querySelectorAll('.rest-picker').forEach(sel => {
    sel.addEventListener('change', () => {
      const gi = parseInt(sel.dataset.gi);
      const ei = parseInt(sel.dataset.ei);
      groups[gi].exercises[ei].restSeconds = sel.value ? parseInt(sel.value) : null;
      buildUI(); // refresh the rest badge
    });
  });

  // Biweekly variant picker ("2 semanas X y 2 semanas Y")
  container.querySelectorAll('.alt-exercise-picker').forEach(sel => {
    sel.addEventListener('change', () => {
      const gi = parseInt(sel.dataset.gi);
      const ei = parseInt(sel.dataset.ei);
      groups[gi].exercises[ei].alternateExerciseId = sel.value ? parseInt(sel.value) : null;
      buildUI(); // refresh the "alterna con" badge
    });
  });

  // Toggle notes
  container.querySelectorAll('.btn-toggle-notes').forEach(btn => {
    btn.addEventListener('click', () => {
      const gi = parseInt(btn.dataset.gi);
      const ei = parseInt(btn.dataset.ei);
      groups[gi].exercises[ei].showNotes = !groups[gi].exercises[ei].showNotes;
      buildUI();
    });
  });

  // Notes textarea
  container.querySelectorAll('.exercise-notes').forEach(ta => {
    ta.addEventListener('input', () => {
      const gi = parseInt(ta.dataset.gi);
      const ei = parseInt(ta.dataset.ei);
      groups[gi].exercises[ei].notes = ta.value;
    });
  });

  // Add set button
  container.querySelectorAll('.btn-add-set').forEach(btn => {
    btn.addEventListener('click', () => {
      const gi = parseInt(btn.dataset.gi);
      const ei = parseInt(btn.dataset.ei);
      const ex = groups[gi].exercises[ei];
      const lastSet = ex.setDetails[ex.setDetails.length - 1] || { reps: 12, weight: 0, tempoPos: 0, tempoNeg: 0, grip: '' };
      ex.setDetails.push({ reps: lastSet.reps, weight: lastSet.weight, tempoPos: lastSet.tempoPos || 0, tempoNeg: lastSet.tempoNeg || 0, grip: lastSet.grip || '', ...(isTimedSet(lastSet) ? { secs: lastSet.secs } : {}) });
      syncSummaryFromDetails(gi, ei);
      buildUI();
    });
  });

  // Remove set button
  container.querySelectorAll('.btn-remove-set').forEach(btn => {
    btn.addEventListener('click', () => {
      const { gi, ei, si } = parseIndices(btn);
      const ex = groups[gi].exercises[ei];
      if (ex.setDetails.length > 1) {
        ex.setDetails.splice(si, 1);
        syncSummaryFromDetails(gi, ei);
        buildUI();
      }
    });
  });

  // Superset link: open modal with exercise list
  container.querySelectorAll('.btn-link-superset').forEach(btn => {
    btn.addEventListener('click', () => {
      const gi = parseInt(btn.dataset.gi);
      const ei = parseInt(btn.dataset.ei);
      showSupersetModal(gi, ei);
    });
  });

  // Superset unlink
  container.querySelectorAll('.btn-unlink-superset').forEach(btn => {
    btn.addEventListener('click', () => {
      const gi = parseInt(btn.dataset.gi);
      const ei = parseInt(btn.dataset.ei);
      const ex = groups[gi].exercises[ei];
      const oldGroup = ex.supersetGroup;
      ex.supersetGroup = 0;
      // If the pair is now alone, unlink it too
      groups.forEach(g => g.exercises.forEach(e => {
        if (e.supersetGroup === oldGroup) {
          const count = groups.reduce((acc, g2) => acc + g2.exercises.filter(e2 => e2.supersetGroup === oldGroup).length, 0);
          if (count <= 1) e.supersetGroup = 0;
        }
      }));
      buildUI();
    });
  });

  // Move exercise up/down within muscle group
  container.querySelectorAll('.btn-move-ex').forEach(btn => {
    btn.addEventListener('click', () => {
      const gi = parseInt(btn.dataset.gi);
      const ei = parseInt(btn.dataset.ei);
      const dir = btn.dataset.dir;
      const exercises = groups[gi].exercises;
      if (dir === 'up' && ei > 0) {
        [exercises[ei - 1], exercises[ei]] = [exercises[ei], exercises[ei - 1]];
        buildUI();
      } else if (dir === 'down' && ei < exercises.length - 1) {
        [exercises[ei], exercises[ei + 1]] = [exercises[ei + 1], exercises[ei]];
        buildUI();
      }
    });
  });

  // Day Order: reorder across muscle groups via the flat list
  container.querySelectorAll('.btn-day-order').forEach(btn => {
    btn.addEventListener('click', () => {
      const pos = parseInt(btn.dataset.pos);
      const dir = btn.dataset.dir;
      const ordered = getOrderedSelectedExercises();
      if (dir === 'up' && pos > 0) {
        // Swap positions with previous item
        [ordered[pos].ex.position, ordered[pos - 1].ex.position] = [ordered[pos - 1].ex.position, ordered[pos].ex.position];
        buildUI();
      } else if (dir === 'down' && pos < ordered.length - 1) {
        [ordered[pos].ex.position, ordered[pos + 1].ex.position] = [ordered[pos + 1].ex.position, ordered[pos].ex.position];
        buildUI();
      }
    });
  });

  // Upload exercise image
  container.querySelectorAll('.btn-upload-image').forEach(btn => {
    btn.addEventListener('click', () => {
      const gi = parseInt(btn.dataset.gi);
      const ei = parseInt(btn.dataset.ei);
      pickAndUploadImage(gi, ei);
    });
  });

  // Delete exercise buttons
  container.querySelectorAll('.btn-delete-ex').forEach(btn => {
    btn.addEventListener('click', async () => {
      const gi = parseInt(btn.dataset.gi);
      const ei = parseInt(btn.dataset.ei);
      const ex = groups[gi].exercises[ei];
      if (!await showConfirm(t('ConfirmDeleteExercise', exTranslate(ex.name)))) return;
      groups[gi].exercises.splice(ei, 1);
      buildUI();
    });
  });

  // Add exercise buttons
  container.querySelectorAll('.btn-add-exercise').forEach(btn => {
    btn.addEventListener('click', () => {
      const gi = parseInt(btn.dataset.gi);
      onAddExercise(groups[gi]);
    });
  });

  // Cardio & Abs fields
  document.getElementById('cardio-type')?.addEventListener('change', (e) => { cardioType = e.target.value; });
  document.getElementById('cardio-minutes')?.addEventListener('input', (e) => { cardioMinutes = parseInt(e.target.value) || 0; });
  document.getElementById('abs-exercise')?.addEventListener('change', (e) => { absExercise = e.target.value; });
  document.getElementById('abs-sets')?.addEventListener('input', (e) => { absSets = parseInt(e.target.value) || 0; });
  document.getElementById('abs-reps')?.addEventListener('input', (e) => { absReps = parseInt(e.target.value) || 0; });

  // Global save button
  document.getElementById('editday-save')?.addEventListener('click', () => doSave());

  document.getElementById('editday-restore-weights')?.addEventListener('click', () => restoreWeightsFromLastWorkout());
}

function parseIndices(el) {
  return {
    gi: parseInt(el.dataset.gi),
    ei: parseInt(el.dataset.ei),
    si: parseInt(el.dataset.si),
  };
}

function syncSummaryFromDetails(gi, ei) {
  const ex = groups[gi].exercises[ei];
  ex.sets = ex.setDetails.length;
  // Use first set's reps as the "main" reps, max weight as the "main" weight
  if (ex.setDetails.length > 0) {
    ex.reps = ex.setDetails[0].reps;
    ex.weight = Math.max(...ex.setDetails.map(s => s.weight));
  }
}

// ── Save Routine ──

async function doSave() {
  const statusEl = document.getElementById('editday-status');
  try {
    if (statusEl) statusEl.textContent = t('Saving');

    const selectedMgIds = groups.filter(g => g.isSelected).map(g => g.id);
    // Send exercises in day order (by position) so the backend persists the order.
    const ordered = getOrderedSelectedExercises();
    const selectedExercises = ordered.map(it => ({
      exerciseId: it.ex.exerciseId,
      sets: it.ex.setDetails.length,
      reps: it.ex.setDetails.length > 0 ? it.ex.setDetails[0].reps : it.ex.reps,
      weight: Math.max(...it.ex.setDetails.map(s => s.weight), 0),
      setDetails: JSON.stringify(it.ex.setDetails),
      supersetGroup: it.ex.supersetGroup || 0,
      notes: it.ex.notes || '',
      alternateExerciseId: it.ex.alternateExerciseId || null,
      restSeconds: it.ex.restSeconds || null,
      repsMax: repRangeOf(it.ex)?.max || null,
    }));

    await api.put(`/routines/${dayNum}`, {
      muscleGroupIds: selectedMgIds,
      exercises: selectedExercises,
      cardioType: cardioType || '',
      cardioMinutes: cardioMinutes || 0,
      absExercise: absExercise || '',
      absSets: absSets || 0,
      absReps: absReps || 0,
    });

    location.hash = '#routines';
  } catch (err) {
    if (statusEl) statusEl.textContent = t('ErrorFmt', err.message);
  }
}

// ── Add Exercise ──

function onAddExercise(group) {
  const existingNames = new Set(group.exercises.map(e => e.name.toLowerCase()));
  const allSuggestions = getSuggestions(group.name);
  const suggestions = allSuggestions.filter(s => !existingNames.has(s.name.toLowerCase()));
  const displayName = mgTranslate(group.name);

  if (suggestions.length > 0) {
    showSuggestionModal(group, displayName, suggestions);
  } else {
    showCustomNamePrompt(group, displayName);
  }
}

function showSuggestionModal(group, displayName, suggestions) {
  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';

  const suggestionItems = suggestions.map((s, i) => `
    <div class="exercise-row" style="cursor:pointer;padding:8px;" data-idx="${i}">
      <div class="exercise-img">
        ${s.imageUrl ? `<img src="${s.imageUrl}" alt="" loading="lazy" decoding="async" style="width:40px;height:40px;object-fit:cover;border-radius:4px;" onerror="this.onerror=null;this.parentElement.innerHTML='&#127947;&#65039;'">` : '&#127947;'}
      </div>
      <div class="exercise-info">
        <div class="exercise-name">${escapeHtml(exTranslate(s.name))}</div>
      </div>
    </div>
  `).join('');

  overlay.innerHTML = `
    <div class="modal-content" style="max-height:80vh;overflow-y:auto;">
      <div class="modal-header">
        <div class="modal-title">${t('AddExerciseTo', displayName)}</div>
        <button class="modal-close" id="modal-close">&times;</button>
      </div>
      <div id="modal-suggestions">${suggestionItems}</div>
      <div class="divider"></div>
      <div class="form-group">
        <input id="modal-custom-name" class="form-input" type="text" placeholder="${t('CustomName')}">
      </div>
      <button id="modal-custom-add" class="btn btn-outline btn-block">${t('Add')}</button>
    </div>
  `;

  document.body.appendChild(overlay);

  overlay.querySelectorAll('[data-idx]').forEach(item => {
    item.addEventListener('click', async () => {
      const idx = parseInt(item.dataset.idx);
      const suggestion = suggestions[idx];
      overlay.remove();
      await createAndAddExercise(group, suggestion.name, suggestion.imageUrl);
    });
  });

  overlay.querySelector('#modal-custom-add')?.addEventListener('click', async () => {
    const name = overlay.querySelector('#modal-custom-name')?.value?.trim();
    if (!name) return;
    overlay.remove();
    await createAndAddExercise(group, name, null);
  });

  overlay.querySelector('#modal-custom-name')?.addEventListener('keydown', async (e) => {
    if (e.key === 'Enter') {
      const name = e.target.value?.trim();
      if (!name) return;
      overlay.remove();
      await createAndAddExercise(group, name, null);
    }
  });

  overlay.querySelector('#modal-close')?.addEventListener('click', () => overlay.remove());
  overlay.addEventListener('click', (e) => {
    if (e.target === overlay) overlay.remove();
  });
}

async function showCustomNamePrompt(group, displayName) {
  const name = await showPrompt(t('ExerciseNameFor', displayName));
  if (!name || !name.trim()) return;
  createAndAddExercise(group, name.trim(), null);
}

async function createAndAddExercise(group, name, imageUrl) {
  const statusEl = document.getElementById('editday-status');
  try {
    const newEx = await api.post('/exercises', {
      name: name,
      muscleGroupId: group.id,
      imageUrl: imageUrl || '',
    });

    clearCache();

    const maxPos = Math.max(-1, ...groups.flatMap(g => g.exercises.filter(e => e.isSelected).map(e => e.position ?? -1)));
    group.exercises.push({
      exerciseId: newEx.id || newEx.Id,
      name: newEx.name || newEx.Name || name,
      imageUrl: imageUrl || newEx.imageUrl || newEx.ImageUrl || '',
      isSelected: true,
      sets: 3,
      reps: 12,
      weight: 0,
      setDetails: buildDefaultSets(3, 12, 0),
      supersetGroup: 0,
      notes: '',
      expanded: false,
      position: maxPos + 1,
    });

    buildUI();
  } catch (err) {
    if (statusEl) statusEl.textContent = t('ErrorFmt', err.message);
  }
}

function pickAndUploadImage(gi, ei) {
  const ex = groups[gi]?.exercises[ei];
  if (!ex || !ex.exerciseId) return;

  const input = document.createElement('input');
  input.type = 'file';
  input.accept = 'image/jpeg,image/png,image/webp,image/gif';
  input.style.display = 'none';
  document.body.appendChild(input);

  input.addEventListener('change', async () => {
    const file = input.files?.[0];
    document.body.removeChild(input);
    if (!file) return;

    if (file.size > 5 * 1024 * 1024) {
      showAlert(t('ImageTooLarge'));
      return;
    }

    const statusEl = document.getElementById('editday-status');
    if (statusEl) statusEl.textContent = t('UploadingImage');

    try {
      const formData = new FormData();
      formData.append('image', file);
      const updated = await api.postForm(`/exercises/${ex.exerciseId}/image`, formData);
      const newUrl = updated.imageUrl || updated.ImageUrl || '';
      // Update every reference to this exercise across all muscle groups
      groups.forEach(g => g.exercises.forEach(e => {
        if (e.exerciseId === ex.exerciseId) e.imageUrl = newUrl;
      }));
      // Drop any SW-cached GET response that embeds the old imageUrl so the next
      // visit (or another device) fetches the updated record from the API.
      await api.invalidateCache('/routines');
      await api.invalidateCache('/exercises');
      clearCache();
      if (statusEl) statusEl.textContent = '';
      buildUI();
    } catch (err) {
      if (statusEl) statusEl.textContent = t('ErrorFmt', err.message || err);
    }
  });

  input.click();
}

/**
 * Pulls weights from the most recent completed workout for this day and writes them
 * into the in-memory routine model so the user can save them back.
 * Useful when the routine template is empty (or got reset) but workout history exists.
 */
async function restoreWeightsFromLastWorkout() {
  const statusEl = document.getElementById('editday-status');
  if (statusEl) statusEl.textContent = t('Loading');

  try {
    const last = await api.get(`/workouts/last-weights/${dayNum}`);
    if (!last?.exercises?.length) {
      if (statusEl) statusEl.textContent = '';
      await showAlert(t('PrefilledNone'));
      return;
    }

    let restored = 0;
    for (const lastEx of last.exercises) {
      for (const g of groups) {
        const match = g.exercises.find(e => e.exerciseId === lastEx.exerciseId);
        if (!match) continue;

        let lastSetDetails = null;
        try { lastSetDetails = lastEx.setDetails ? JSON.parse(lastEx.setDetails) : null; } catch { }

        if (Array.isArray(lastSetDetails) && lastSetDetails.length > 0) {
          // Ensure match.setDetails has enough entries
          while (match.setDetails.length < lastSetDetails.length) {
            const last = match.setDetails[match.setDetails.length - 1] || { reps: 12, weight: 0, tempoPos: 0, tempoNeg: 0, grip: '' };
            match.setDetails.push({ ...last });
          }
          for (let i = 0; i < lastSetDetails.length; i++) {
            const src = lastSetDetails[i];
            if (src.weight > 0) { match.setDetails[i].weight = src.weight; restored++; }
            if (src.reps > 0) match.setDetails[i].reps = src.reps;
          }
        } else if (lastEx.weight > 0) {
          for (const sd of match.setDetails) { sd.weight = lastEx.weight; restored++; }
        }
      }
    }

    if (statusEl) statusEl.textContent = '';
    buildUI();
    await showAlert(t('RestoredFromLast', new Date(last.date).toLocaleDateString(), restored));
  } catch (err) {
    if (statusEl) statusEl.textContent = t('ErrorFmt', err.message || err);
  }
}
