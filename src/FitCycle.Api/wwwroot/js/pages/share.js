// FitCycle — share a routine by link.
// From Routines: pick the whole week or one day → the server stores a snapshot without
// weights → copy the link or open the share sheet; earlier links are listed and can be
// revoked. Opening #share/CODE (signed in) shows a preview and copies the chosen days into
// your own routine, each to the weekday you pick.

import { t, dayName, muscleGroup, exerciseName as exTranslate, currentLanguage } from '../l10n.js';
import { api } from '../api.js';
import { escapeHtml, showAlert, showConfirm, skeleton, isTimedSet, fmtSecs } from '../utils.js';
import { icon } from '../icons.js';

const WEEK = [1, 2, 3, 4, 5, 6, 0];
const PENDING_KEY = 'fc_pending_share';

function locale() {
  const l = currentLanguage();
  return l === 'en' ? 'en-GB' : l === 'fr' ? 'fr-FR' : 'es-ES';
}

/** Weekday inside a sentence: lowercase in Spanish and French ("el lunes"), as is in English. */
function dayInText(n) {
  return currentLanguage() === 'en' ? dayName(n) : dayName(n).toLowerCase();
}

function shareUrl(code) {
  return `${location.origin}/#share/${code}`;
}

function errorText(err) {
  const code = err?.data?.error || err?.message;
  if (code === 'not_found') return t('ShareNotFound');
  if (code === 'too_many') return t('ShareTooMany');
  if (code === 'empty') return t('ShareEmpty');
  return t('ErrorFmt', err?.message || String(err));
}

/** Remembers a #share link opened while signed out, so sign-in (or sign-up) can come back to it. */
export function rememberPendingShare(code) {
  if (!/^[A-Za-z0-9]{6,16}$/.test(code || '')) return;
  try { localStorage.setItem(PENDING_KEY, JSON.stringify({ code, at: Date.now() })); } catch { /* */ }
}

/** The pending #share hash (once), if it is less than a day old. */
export function takePendingShare() {
  try {
    const raw = localStorage.getItem(PENDING_KEY);
    localStorage.removeItem(PENDING_KEY);
    const p = raw ? JSON.parse(raw) : null;
    if (p?.code && Date.now() - p.at < 24 * 3600 * 1000) return `#share/${p.code}`;
  } catch { /* */ }
  return null;
}

function amountLabel(e) {
  let details = null;
  try { if (e.setDetails) details = JSON.parse(e.setDetails); } catch { /* */ }
  if (Array.isArray(details) && details.length > 0) {
    const first = details[0];
    const same = details.every(s => (isTimedSet(s) ? `t${s.secs}` : `r${s.reps}`) === (isTimedSet(first) ? `t${first.secs}` : `r${first.reps}`));
    if (isTimedSet(first) && same) return `${details.length} × ${fmtSecs(first.secs)}`;
    if (same) return `${details.length} × ${first.reps}${e.repsMax > first.reps ? '–' + e.repsMax : ''}`;
    return `${details.length} × ${details.map(s => isTimedSet(s) ? fmtSecs(s.secs) : s.reps).join('/')}`;
  }
  return `${e.sets} × ${e.reps}`;
}

function exerciseRows(day) {
  return day.exercises.map(e => {
    const ss = e.supersetGroup > 0 ? `<span class="superset-badge">SS ${e.supersetGroup}</span> ` : '';
    const alt = e.alternateName ? `<div class="share-ex-alt">${t('ShareAlternates', escapeHtml(exTranslate(e.alternateName)))}</div>` : '';
    const notes = e.notes ? `<div class="share-ex-notes">${icon('note', '12px')} ${escapeHtml(e.notes)}</div>` : '';
    return `<div class="share-ex">
      <div class="share-ex-main"><span class="share-ex-name">${ss}${escapeHtml(exTranslate(e.name))}</span><span class="share-ex-amount">${amountLabel(e)}</span></div>
      ${alt}${notes}
    </div>`;
  }).join('');
}

function extras(day) {
  const out = [];
  if (day.cardioType && day.cardioMinutes > 0) out.push(`${escapeHtml(day.cardioType)} ${day.cardioMinutes} ${t('MinUnit')}`);
  if (day.absExercise && (day.absSets > 0 || day.absReps > 0)) out.push(`${escapeHtml(day.absExercise)} ${day.absSets}×${day.absReps}`);
  return out.length ? `<div class="share-extras">${out.map(x => `<span>${x}</span>`).join('')}</div>` : '';
}

// ── Make a link (from Routines) ─────────────────────────────────────────────

/** Opens the "share routine" sheet. `days` is the week as /routines returns it. */
export async function startShareRoutine(days) {
  const withExercises = WEEK
    .map(n => (days || []).find(d => (d.day ?? d.Day) === n))
    .filter(d => d && (d.exercises || d.Exercises || []).length > 0);
  if (withExercises.length === 0) { showAlert(t('ShareEmpty')); return; }

  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.style.zIndex = '150';
  document.body.appendChild(overlay);
  const close = () => overlay.remove();

  let choice = withExercises.length > 1 ? 'week' : String(withExercises[0].day ?? withExercises[0].Day);
  let link = null;   // { code, url } once created
  let mine = null;   // my links, loaded lazily

  const groupsOf = d => (d.muscleGroups || d.MuscleGroups || []).map(g => muscleGroup(g.name || g.Name)).join(', ');

  function draw() {
    const options = [
      ...(withExercises.length > 1 ? [{ v: 'week', title: t('ShareWholeWeek'), sub: t('ShareDaysCount', withExercises.length) }] : []),
      ...withExercises.map(d => {
        const n = d.day ?? d.Day;
        const count = (d.exercises || d.Exercises).length;
        return { v: String(n), title: dayName(n), sub: [groupsOf(d), (count === 1 ? t('ShareExerciseOne') : t('ShareExercisesCount', count))].filter(Boolean).join(' · ') };
      }),
    ];
    const linksBlock = mine && mine.length ? `
      <div class="share-links-title">${t('ShareMyLinks')}</div>
      <div class="share-links">${mine.map(l => `
        <div class="share-link-row">
          <div class="share-link-info">
            <div class="share-link-name">${l.day == null ? t('ShareWholeWeek') : dayName(l.day)} · ${(l.exercises === 1 ? t('ShareExerciseOne') : t('ShareExercisesCount', l.exercises))}</div>
            <div class="share-link-sub">${new Date(l.createdAt).toLocaleDateString(locale(), { day: 'numeric', month: 'short' })}${l.importCount > 0 ? ' · ' + (l.importCount === 1 ? t('ShareUsedOnce') : t('ShareUsedTimes', l.importCount)) : ''}</div>
          </div>
          <button class="btn btn-sm btn-outline" data-copy="${escapeHtml(l.code)}" aria-label="${t('ShareCopy')}">${icon('copy')}</button>
          <button class="btn btn-sm btn-outline-danger" data-revoke="${escapeHtml(l.code)}" aria-label="${t('ShareRevoke')}">${icon('trash')}</button>
        </div>`).join('')}
      </div>` : '';

    overlay.innerHTML = `<div class="modal-content share-modal">
      <div class="import-title">${t('ShareRoutineTitle')}</div>
      ${link ? `
        <div class="share-ready">${t('ShareReady')}</div>
        <input class="form-input share-url" id="share-url" readonly value="${escapeHtml(link.url)}">
        <div class="share-actions">
          <button class="btn btn-outline btn-block" id="share-copy">${icon('copy')} ${t('ShareCopy')}</button>
          ${navigator.share ? `<button class="btn btn-primary btn-block" id="share-native">${icon('share')} ${t('ShareSend')}</button>` : ''}
        </div>
      ` : `
        <div class="share-options" role="radiogroup">${options.map(o => `
          <label class="share-option${o.v === choice ? ' active' : ''}">
            <input type="radio" name="share-what" value="${o.v}" ${o.v === choice ? 'checked' : ''}>
            <span><strong>${escapeHtml(o.title)}</strong><small>${escapeHtml(o.sub)}</small></span>
          </label>`).join('')}
        </div>
        <div class="import-note">${t('ShareNoWeights')}</div>
        <div class="share-actions">
          <button class="btn btn-outline btn-block" id="share-cancel">${t('Cancel')}</button>
          <button class="btn btn-primary btn-block" id="share-create">${icon('link')} ${t('ShareCreate')}</button>
        </div>
      `}
      ${linksBlock}
      ${link ? `<button class="btn btn-outline btn-block share-done" id="share-cancel">${t('OK')}</button>` : ''}
    </div>`;
  }

  async function loadMine() {
    try { mine = await api.get('/routines/shares'); } catch { mine = []; }
    draw();
  }

  async function copy(text) {
    try {
      await navigator.clipboard.writeText(text);
    } catch {
      const input = document.getElementById('share-url');
      if (input && input.value === text) { input.select(); document.execCommand('copy'); }
      else { await showAlert(text); return; }
    }
    showToast(t('ShareCopied'));
  }

  function showToast(text) {
    const el = document.createElement('div');
    el.className = 'share-toast';
    el.textContent = text;
    overlay.appendChild(el);
    setTimeout(() => el.remove(), 1800);
  }

  overlay.addEventListener('change', e => {
    if (e.target.name === 'share-what') { choice = e.target.value; draw(); }
  });

  overlay.addEventListener('click', async e => {
    if (e.target === overlay || e.target.closest('#share-cancel')) { close(); return; }

    const create = e.target.closest('#share-create');
    if (create) {
      create.disabled = true;
      try {
        const r = await api.post('/routines/share', { day: choice === 'week' ? null : Number(choice) });
        link = { code: r.code, url: shareUrl(r.code) };
        await loadMine();
      } catch (err) {
        create.disabled = false;
        showAlert(errorText(err));
      }
      return;
    }

    if (e.target.closest('#share-copy') && link) { copy(link.url); return; }

    if (e.target.closest('#share-native') && link) {
      // Straight from the tap: iOS drops navigator.share() after an await.
      navigator.share({ title: t('ShareRoutineTitle'), text: t('ShareMessage'), url: link.url }).catch(() => {});
      return;
    }

    const cp = e.target.closest('[data-copy]');
    if (cp) { copy(shareUrl(cp.dataset.copy)); return; }

    const rv = e.target.closest('[data-revoke]');
    if (rv) {
      const code = rv.dataset.revoke;
      overlay.style.display = 'none';
      const ok = await showConfirm(t('ShareRevokeConfirm'));
      overlay.style.display = '';
      if (!ok) return;
      try {
        await api.del(`/routines/shares/${encodeURIComponent(code)}`);
        if (link?.code === code) link = null;
        await loadMine();
      } catch (err) {
        showAlert(errorText(err));
      }
    }
  });

  draw();
  loadMine();
}

// ── Open a link (#share/CODE) ────────────────────────────────────────────────

let shared = null;
let myDays = [];

export function render() {
  return `<div class="page"><div class="page-content" id="share-page">${skeleton('list')}</div></div>`;
}

export async function mount(code) {
  const root = document.getElementById('share-page');
  if (!root) return;
  shared = null;
  try {
    const [s, week] = await Promise.all([
      api.get(`/share/${encodeURIComponent(code || '')}`),
      api.get('/routines').catch(() => null),
    ]);
    shared = s;
    myDays = week?.days || week?.Days || [];
  } catch (err) {
    root.innerHTML = `<div class="empty-state">
      <div class="empty-state-icon">${icon('link', '40px')}</div>
      <div class="empty-state-text">${errorText(err)}</div>
      <a class="btn btn-primary" href="#home" style="margin-top:12px;">${t('ShareGoHome')}</a>
    </div>`;
    return;
  }
  paint(root);
}

export function destroy() {
  shared = null;
  myDays = [];
}

function myDayHasExercises(n) {
  const d = myDays.find(x => (x.day ?? x.Day) === n);
  return !!d && (d.exercises || d.Exercises || []).length > 0;
}

function paint(root) {
  const days = shared.days || [];
  const dayOptions = sel => WEEK.map(n => `<option value="${n}" ${n === sel ? 'selected' : ''}>${dayName(n)}</option>`).join('');
  root.innerHTML = `
    <div class="section-title">${t('SharedRoutineTitle')}</div>
    <div class="section-subtitle">${shared.isMine ? t('ShareIsMine') : t('ShareFrom', `<strong>${escapeHtml(shared.owner)}</strong>`)}</div>
    <div class="share-hint">${t('ShareImportHint')}</div>
    ${days.map(d => `
      <div class="card share-day" data-from="${d.day}">
        <label class="share-day-head">
          <input type="checkbox" class="share-pick" checked>
          <span class="share-day-name">${dayName(d.day)}</span>
          <span class="share-day-groups">${d.muscleGroups.map(g => muscleGroup(g.name)).join(', ')}</span>
        </label>
        <div class="share-day-body">${exerciseRows(d)}${extras(d)}</div>
        <div class="share-day-target">
          <span>${t('ShareAddTo')}</span>
          <select class="form-input share-to">${dayOptions(d.day)}</select>
        </div>
        <div class="share-day-warn"></div>
      </div>`).join('')}
    <div class="share-error" id="share-error"></div>
    <button class="btn btn-primary btn-block share-import-btn" id="share-import">${t('ShareImportBtn')}</button>
  `;

  const refresh = () => {
    const cards = [...root.querySelectorAll('.share-day')];
    const targets = cards.filter(c => c.querySelector('.share-pick').checked).map(c => Number(c.querySelector('.share-to').value));
    for (const c of cards) {
      const on = c.querySelector('.share-pick').checked;
      const to = Number(c.querySelector('.share-to').value);
      c.classList.toggle('off', !on);
      c.querySelector('.share-to').disabled = !on;
      const warn = c.querySelector('.share-day-warn');
      warn.textContent = on && targets.filter(x => x === to).length > 1 ? t('ShareSameDayTwice')
        : on && myDayHasExercises(to) ? t('ShareReplaces', dayInText(to)) : '';
      warn.classList.toggle('bad', on && targets.filter(x => x === to).length > 1);
    }
    const dup = new Set(targets).size !== targets.length;
    const btn = document.getElementById('share-import');
    btn.disabled = targets.length === 0 || dup;
  };
  root.addEventListener('change', refresh);
  refresh();

  document.getElementById('share-import').addEventListener('click', async e => {
    const btn = e.currentTarget;
    const picks = [...root.querySelectorAll('.share-day')]
      .filter(c => c.querySelector('.share-pick').checked)
      .map(c => ({ from: Number(c.dataset.from), to: Number(c.querySelector('.share-to').value) }));
    if (picks.length === 0) return;
    const replacing = picks.filter(p => myDayHasExercises(p.to)).map(p => dayInText(p.to));
    if (replacing.length && !await showConfirm(t('ShareReplaceConfirm', replacing.join(', ')))) return;
    btn.disabled = true;
    try {
      const r = await api.post(`/share/${encodeURIComponent(shared.code)}/import`, { days: picks });
      await showAlert((r.exercises === 1 ? t('ShareImportedOne') : t('ShareImported', r.exercises)));
      location.hash = '#routines';
    } catch (err) {
      btn.disabled = false;
      document.getElementById('share-error').textContent = errorText(err);
    }
  });
}
