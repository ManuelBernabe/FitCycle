// FitCycle — exercise picker used during a workout: swap the current exercise (machine
// taken, something hurts), add one on the fly, or build a free workout. Search, muscle-group
// chips, the exercises you trained lately first (with what you did last time), and "create"
// when the name isn't in the catalog. Adding also asks for sets × reps, prefilled from
// your last time.

import { t, currentLanguage, exerciseName as exTranslate, muscleGroup } from '../l10n.js';
import { api } from '../api.js';
import { escapeHtml, isTimedSet, fmtSecs } from '../utils.js';
import { exerciseMediaHtml } from '../exercise-anim.js';

let cache = null; // { at, promise }

function locale() {
  const l = currentLanguage();
  return l === 'en' ? 'en-GB' : l === 'fr' ? 'fr-FR' : 'es-ES';
}

const norm = (s) => String(s || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').trim().toLowerCase();

/** Catalog, muscle groups and recent exercises, fetched at most every 5 minutes. */
function loadData() {
  if (!cache || Date.now() - cache.at > 5 * 60_000) {
    cache = {
      at: Date.now(),
      promise: Promise.all([
        api.get('/exercises'),
        api.get('/musclegroups'),
        api.get('/workouts/recent-exercises').catch(() => []),
      ]).then(([exercises, groups, recent]) => ({ exercises: exercises || [], groups: groups || [], recent: recent || [] })),
    };
    cache.promise.catch(() => { cache = null; });
  }
  return cache.promise;
}

/** Forget cached data (after creating an exercise or finishing a workout). */
export function invalidatePickerCache() { cache = null; }

/** Sets of the last time as an array, or null. */
export function lastSetsOf(recent) {
  if (!recent) return null;
  try {
    const arr = recent.setDetails ? JSON.parse(recent.setDetails) : null;
    if (Array.isArray(arr) && arr.length) return arr;
  } catch { /* */ }
  return recent.weight > 0 || recent.reps > 0
    ? Array.from({ length: Math.max(1, recent.sets || 1) }, () => ({ reps: recent.reps, weight: Number(recent.weight) || 0 }))
    : null;
}

function lastLabel(recent) {
  const sets = lastSetsOf(recent);
  if (!sets) return '';
  const first = sets[0];
  const amount = isTimedSet(first) ? fmtSecs(first.secs) : first.reps;
  const w = Math.max(...sets.map(s => Number(s.weight) || 0));
  const when = new Date(recent.lastDate).toLocaleDateString(locale(), { day: 'numeric', month: 'short' });
  return `${when} · ${sets.length}×${amount}${w > 0 ? ` · ${w.toLocaleString(locale())} kg` : ''}`;
}

/**
 * Opens the picker. Resolves to { exercise, groupName, recent, sets, reps } or null.
 * opts: { title, actionLabel, group (Spanish group name to preselect), exclude (names),
 *         suggestIds (catalog ids to show first), askSets (bool), defaultSets, defaultReps }
 */
export function pickExercise(opts = {}) {
  return new Promise(resolve => {
    const overlay = document.createElement('div');
    overlay.className = 'modal-overlay picker-overlay';
    overlay.style.zIndex = '160';
    overlay.innerHTML = `<div class="modal-content picker-modal"><div class="loading-page"><div class="spinner"></div></div></div>`;
    document.body.appendChild(overlay);
    const box = overlay.querySelector('.picker-modal');
    let done = false;
    const finish = (value) => {
      if (done) return;
      done = true;
      overlay.remove();
      resolve(value);
    };

    loadData().then(data => {
      const groupById = new Map(data.groups.map(g => [g.id ?? g.Id, g.name ?? g.Name]));
      const groupIdByName = new Map(data.groups.map(g => [norm(g.name ?? g.Name), g.id ?? g.Id]));
      const exclude = new Set((opts.exclude || []).map(norm));
      const recentByName = new Map();
      for (const r of data.recent) if (!recentByName.has(norm(r.name))) recentByName.set(norm(r.name), r);
      const catalog = data.exercises.map(e => ({
        id: e.id ?? e.Id,
        name: e.name ?? e.Name,
        muscleGroupId: e.muscleGroupId ?? e.MuscleGroupId,
        imageUrl: e.imageUrl ?? e.ImageUrl ?? '',
        videoUrl: e.videoUrl ?? e.VideoUrl ?? '',
      })).map(e => ({ ...e, groupName: groupById.get(e.muscleGroupId) || '', recent: recentByName.get(norm(e.name)) || null }));

      let group = opts.group ? groupIdByName.get(norm(opts.group)) ?? 0 : 0;
      let query = '';
      let chosen = null;

      function rows(list) {
        return list.map(e => `
          <button type="button" class="picker-row" data-id="${e.id}">
            <span class="ex-thumb picker-thumb">${exerciseMediaHtml(e.name, e.imageUrl, { onErrorJs: "this.onerror=null;this.closest('.ex-thumb').innerHTML='&#127947;&#65039;'" }) || '&#127947;'}</span>
            <span class="picker-row-text">
              <span class="picker-row-name">${escapeHtml(exTranslate(e.name))}</span>
              <span class="picker-row-sub">${escapeHtml(muscleGroup(e.groupName))}${e.recent ? ` · ${escapeHtml(lastLabel(e.recent))}` : ''}</span>
            </span>
          </button>`).join('');
      }

      function drawList() {
        const q = norm(query);
        const matches = catalog.filter(e => !exclude.has(norm(e.name))
          && (!group || e.muscleGroupId === group)
          && (!q || norm(e.name).includes(q) || norm(exTranslate(e.name)).includes(q)));
        const suggestIds = new Set(opts.suggestIds || []);
        const suggested = matches
          .filter(e => suggestIds.has(e.id) || e.recent)
          .sort((a, b) => (suggestIds.has(b.id) - suggestIds.has(a.id))
            || (new Date(b.recent?.lastDate || 0) - new Date(a.recent?.lastDate || 0)))
          .slice(0, 8);
        const shown = new Set(suggested.map(e => e.id));
        const rest = matches.filter(e => !shown.has(e.id))
          .sort((a, b) => exTranslate(a.name).localeCompare(exTranslate(b.name), locale()));
        const exact = catalog.some(e => norm(e.name) === q || norm(exTranslate(e.name)) === q);
        const canCreate = q.length >= 3 && !exact;
        const list = box.querySelector('.picker-list');
        list.innerHTML = `
          ${suggested.length ? `<div class="picker-section">${t('PickerSuggested')}</div>${rows(suggested)}` : ''}
          ${rest.length ? `<div class="picker-section">${suggested.length ? t('PickerOthers') : t('PickerAll')}</div>${rows(rest)}` : ''}
          ${!suggested.length && !rest.length ? `<div class="picker-empty">${t('PickerNoResults')}</div>` : ''}
          ${canCreate ? (group
            ? `<button type="button" class="picker-row picker-create" data-create="1">+ ${t('PickerCreate', escapeHtml(query.trim()))}<span class="picker-row-sub">${escapeHtml(muscleGroup(groupById.get(group) || ''))}</span></button>`
            : `<div class="picker-empty">${t('PickerCreateNeedsGroup')}</div>`) : ''}
        `;
      }

      function drawPicker() {
        box.innerHTML = `
          <div class="picker-head">
            <div class="picker-title">${escapeHtml(opts.title || t('PickerAddTitle'))}</div>
            <button type="button" class="picker-close" aria-label="${t('Close')}">×</button>
          </div>
          <input type="search" class="form-input picker-search" placeholder="${t('PickerSearch')}" value="${escapeHtml(query)}" autocomplete="off" enterkeyhint="search">
          <div class="picker-groups" role="group">
            <button type="button" class="picker-chip${group ? '' : ' active'}" data-group="0">${t('PickerAllGroups')}</button>
            ${data.groups.map(g => `<button type="button" class="picker-chip${(g.id ?? g.Id) === group ? ' active' : ''}" data-group="${g.id ?? g.Id}">${escapeHtml(muscleGroup(g.name ?? g.Name))}</button>`).join('')}
          </div>
          <div class="picker-list"></div>`;
        drawList();
        box.querySelector('.picker-search').addEventListener('input', e => { query = e.target.value; drawList(); });
      }

      function drawSets() {
        const last = lastSetsOf(chosen.recent);
        const firstLast = last?.[0];
        let sets = last ? Math.min(10, last.length) : (opts.defaultSets || 3);
        let reps = firstLast && !isTimedSet(firstLast) ? (Number(firstLast.reps) || 10) : (opts.defaultReps || 10);
        const opt = (n, sel) => `<option value="${n}" ${n === sel ? 'selected' : ''}>${n}</option>`;
        box.innerHTML = `
          <div class="picker-head">
            <div class="picker-title">${escapeHtml(exTranslate(chosen.name))}</div>
            <button type="button" class="picker-close" aria-label="${t('Close')}">×</button>
          </div>
          <div class="picker-sub">${escapeHtml(muscleGroup(chosen.groupName))}${chosen.recent ? ` · ${t('PickerLastTime', escapeHtml(lastLabel(chosen.recent)))}` : ''}</div>
          <div class="picker-sets">
            <label><span>${t('PickerSets')}</span><select class="form-input" id="picker-sets">${Array.from({ length: 10 }, (_, i) => opt(i + 1, sets)).join('')}</select></label>
            <span class="picker-x">×</span>
            <label><span>${t('PickerReps')}</span><select class="form-input" id="picker-reps">${Array.from({ length: 30 }, (_, i) => opt(i + 1, reps)).join('')}</select></label>
          </div>
          <div class="picker-actions">
            <button type="button" class="btn btn-outline btn-block" id="picker-back">${t('Back')}</button>
            <button type="button" class="btn btn-primary btn-block" id="picker-ok">${escapeHtml(opts.actionLabel || t('PickerAddBtn'))}</button>
          </div>`;
      }

      function choose(e) {
        chosen = e;
        if (opts.askSets) { drawSets(); return; }
        finish({ exercise: e, groupName: e.groupName, recent: e.recent });
      }

      overlay.addEventListener('click', async ev => {
        if (ev.target === overlay || ev.target.closest('.picker-close')) { finish(null); return; }
        const chip = ev.target.closest('[data-group]');
        if (chip) {
          group = Number(chip.dataset.group);
          box.querySelectorAll('.picker-chip').forEach(c => c.classList.toggle('active', c === chip));
          drawList();
          return;
        }
        const row = ev.target.closest('[data-id]');
        if (row) { choose(catalog.find(e => e.id === Number(row.dataset.id))); return; }
        if (ev.target.closest('[data-create]')) {
          const btn = ev.target.closest('[data-create]');
          btn.disabled = true;
          try {
            const created = await api.post('/exercises', { name: query.trim(), muscleGroupId: group });
            invalidatePickerCache();
            const e = {
              id: created.id ?? created.Id, name: created.name ?? created.Name, muscleGroupId: group,
              imageUrl: created.imageUrl ?? '', videoUrl: '', groupName: groupById.get(group) || '', recent: null,
            };
            catalog.push(e);
            choose(e);
          } catch (err) {
            btn.disabled = false;
            box.querySelector('.picker-list')?.insertAdjacentHTML('afterbegin', `<div class="picker-empty bad">${escapeHtml(t('ErrorFmt', err.message))}</div>`);
          }
          return;
        }
        if (ev.target.closest('#picker-back')) { chosen = null; drawPicker(); return; }
        if (ev.target.closest('#picker-ok')) {
          const sets = Number(box.querySelector('#picker-sets').value) || 3;
          const reps = Number(box.querySelector('#picker-reps').value) || 10;
          finish({ exercise: chosen, groupName: chosen.groupName, recent: chosen.recent, sets, reps });
        }
      });

      drawPicker();
    }).catch(err => {
      box.innerHTML = `<div class="picker-empty bad">${escapeHtml(t('ErrorFmt', err.message))}</div>
        <button type="button" class="btn btn-outline btn-block picker-close">${t('Close')}</button>`;
      overlay.addEventListener('click', ev => { if (ev.target === overlay || ev.target.closest('.picker-close')) finish(null); });
    });
  });
}

/**
 * "Only today" or "Also in my routine"? Resolves to 'today' | 'routine' | null (cancelled).
 */
export function askSwapScope(newName, dayLabel) {
  if (currentLanguage() !== 'en') dayLabel = String(dayLabel || '').toLowerCase(); // "cada lunes"
  return new Promise(resolve => {
    const overlay = document.createElement('div');
    overlay.className = 'modal-overlay modal-centered';
    overlay.style.zIndex = '170';
    overlay.innerHTML = `<div class="modal-content swap-scope">
      <div class="import-title">${t('SwapScopeTitle', escapeHtml(exTranslate(newName)))}</div>
      <button type="button" class="swap-scope-opt" data-scope="today"><strong>${t('SwapToday')}</strong><small>${t('SwapTodayDesc')}</small></button>
      <button type="button" class="swap-scope-opt" data-scope="routine"><strong>${t('SwapRoutine')}</strong><small>${t('SwapRoutineDesc', escapeHtml(dayLabel))}</small></button>
      <button type="button" class="btn btn-outline btn-block" data-scope="">${t('Cancel')}</button>
    </div>`;
    document.body.appendChild(overlay);
    overlay.addEventListener('click', ev => {
      const b = ev.target.closest('[data-scope]');
      if (ev.target !== overlay && !b) return;
      overlay.remove();
      resolve(b?.dataset.scope || null);
    });
  });
}
