// FitCycle — import workout history from Strong or Hevy (CSV export), from Account.
// Flow: pick the file → server preview (dryRun) → modal with what will be added (and, for
// Strong, the kg/lb choice since its export has no unit) → import. Re-importing the same
// file adds nothing: the server skips sessions already in the account.

import { t, currentLanguage } from '../l10n.js';
import { api } from '../api.js';
import { showAlert, escapeHtml } from '../utils.js';

const MAX_BYTES = 15 * 1024 * 1024;

function locale() {
  const l = currentLanguage();
  return l === 'en' ? 'en-GB' : l === 'fr' ? 'fr-FR' : 'es-ES';
}

function zone() {
  try { return Intl.DateTimeFormat().resolvedOptions().timeZone || ''; } catch { return ''; }
}

function errorText(err) {
  const code = err?.data?.error || err?.message;
  if (code === 'unknown_format') return t('ImportUnknownFormat');
  if (code === 'too_large') return t('ImportTooLarge');
  if (code === 'empty') return t('ImportEmpty');
  return t('ErrorFmt', err?.message || String(err));
}

function preview(csv, unit, dryRun) {
  return api.post('/workouts/import', { csv, unit, timeZone: zone(), dryRun });
}

/** Opens the file picker and runs the whole import flow. */
export function startImport() {
  const input = document.createElement('input');
  input.type = 'file';
  input.accept = '.csv,text/csv,text/comma-separated-values,application/vnd.ms-excel';
  input.style.display = 'none';
  document.body.appendChild(input);
  input.addEventListener('change', async () => {
    const file = input.files?.[0];
    input.remove();
    if (!file) return;
    if (file.size > MAX_BYTES) { showAlert(t('ImportTooLarge')); return; }
    let csv;
    try { csv = await file.text(); } catch (err) { showAlert(t('ErrorFmt', err.message)); return; }
    await openPreview(csv);
  }, { once: true });
  input.click();
}

async function openPreview(csv) {
  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.style.zIndex = '150';
  overlay.innerHTML = `<div class="modal-content import-modal"><div class="loading-page"><div class="spinner"></div><span>${t('ImportReading')}</span></div></div>`;
  document.body.appendChild(overlay);
  const box = overlay.querySelector('.modal-content');
  const close = () => overlay.remove();

  let unit = 'kg';
  let result;
  try {
    result = await preview(csv, unit, true);
  } catch (err) {
    close();
    showAlert(errorText(err));
    return;
  }

  const fmtDate = (s) => s ? new Date(/[zZ]|[+-]\d\d:?\d\d$/.test(s) ? s : s + 'Z').toLocaleDateString(locale(), { day: 'numeric', month: 'short', year: 'numeric' }) : '';

  function draw() {
    const app = result.format === 'hevy' ? 'Hevy' : 'Strong';
    const nothing = result.sessions === 0;
    const unitPicker = result.format === 'strong' && result.sessions > 0 ? `
      <div class="import-unit">
        <span>${t('ImportUnitQuestion')}</span>
        <div class="import-unit-btns" role="group">
          <button type="button" data-unit="kg" class="${unit === 'kg' ? 'active' : ''}">kg</button>
          <button type="button" data-unit="lb" class="${unit === 'lb' ? 'active' : ''}">lb</button>
        </div>
      </div>` : '';
    const unmatched = (result.unmatched || []);
    const unmatchedBlock = unmatched.length ? `
      <details class="import-unmatched">
        <summary>${unmatched.length === 1 ? t('ImportUnmatchedOne') : t('ImportUnmatched', unmatched.length)}</summary>
        <div class="import-unmatched-list">${unmatched.map(n => `<span>${escapeHtml(n)}</span>`).join('')}</div>
      </details>` : '';
    box.innerHTML = `
      <div class="import-title">${t('ImportFrom', app)}</div>
      ${nothing ? `<div class="import-nothing">${t('ImportNothingNew')}</div>` : `
        <div class="import-stats">
          <div><strong>${result.sessions.toLocaleString(locale())}</strong><span>${t('ImportWorkouts')}</span></div>
          <div><strong>${result.sets.toLocaleString(locale())}</strong><span>${t('ImportSets')}</span></div>
          <div><strong>${result.exercises.toLocaleString(locale())}</strong><span>${t('ImportExercises')}</span></div>
        </div>
        <div class="import-range">${fmtDate(result.from)} – ${fmtDate(result.to)}</div>`}
      ${result.duplicates ? `<div class="import-note">${t('ImportDuplicates', result.duplicates)}</div>` : ''}
      ${result.warmupsSkipped && !nothing ? `<div class="import-note">${t('ImportWarmups', result.warmupsSkipped)}</div>` : ''}
      ${unitPicker}
      ${unmatchedBlock}
      <div class="import-actions">
        <button class="btn btn-outline btn-block" id="import-cancel">${nothing ? t('OK') : t('Cancel')}</button>
        ${nothing ? '' : `<button class="btn btn-primary btn-block" id="import-go">${t('ImportGo', result.sessions)}</button>`}
      </div>
    `;
  }
  draw();

  overlay.addEventListener('click', async (e) => {
    if (e.target === overlay || e.target.closest('#import-cancel')) { close(); return; }
    const u = e.target.closest('[data-unit]');
    if (u && u.dataset.unit !== unit) {
      unit = u.dataset.unit;
      try { result = await preview(csv, unit, true); draw(); } catch (err) { close(); showAlert(errorText(err)); }
      return;
    }
    const go = e.target.closest('#import-go');
    if (go) {
      go.disabled = true;
      go.textContent = t('ImportSaving');
      try {
        const done = await preview(csv, unit, false);
        close();
        await showAlert(t('ImportDone', done.sessions));
      } catch (err) {
        close();
        showAlert(errorText(err));
      }
    }
  });
}
