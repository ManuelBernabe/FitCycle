// FitCycle — animated exercise demos.
// Each known exercise has two frames (start / end position) that cross-fade in a loop,
// so the movement reads at a glance. Exercises without a demo keep their stored photo,
// and a photo the user uploaded (/uploads/…) always wins over the demo.

import { t } from './l10n.js';
import { escapeHtml } from './utils.js';
import { ANIM_NAMES, ANIM_INFO } from './exercise-anim-data.js';

const FILLERS = /\b(de|del|con|en|el|la|los|las|al|un|una|tipo|with|the|a|on|avec|le|les|du|des|au)\b/g;

export function normName(name) {
  return String(name || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9]+/g, ' ').replace(FILLERS, ' ').replace(/\s+/g, ' ').trim();
}

// Longest-first keys for the "contains" fallback ("Press banca agarre cerrado" → Press banca).
let _sortedKeys = null;
function sortedKeys() {
  if (!_sortedKeys) _sortedKeys = Object.keys(ANIM_NAMES).filter(k => k.length >= 6).sort((a, b) => b.length - a.length);
  return _sortedKeys;
}

const _cache = new Map();

/** Demo info for an exercise name, or null when there is none. */
export function animFor(name) {
  const key = normName(name);
  if (!key) return null;
  if (_cache.has(key)) return _cache.get(key);
  let idx = ANIM_NAMES[key];
  if (idx === undefined) {
    const padded = ` ${key} `;
    const hit = sortedKeys().find(k => padded.includes(` ${k} `));
    if (hit) idx = ANIM_NAMES[hit];
  }
  const info = idx === undefined ? null : ANIM_INFO[idx];
  const res = info ? {
    f0: `/img/ex/${info[0]}_0.jpg`,
    f1: `/img/ex/${info[0]}_1.jpg`,
    primary: info[1], secondary: info[2], equipment: info[3], level: info[4],
  } : null;
  _cache.set(key, res);
  return res;
}

function isCustomUpload(url) {
  return typeof url === 'string' && url.startsWith('/uploads/');
}

/** True when this exercise will show an animated demo (not a user's own photo). */
export function hasAnim(name, imageUrl) {
  return !isCustomUpload(imageUrl) && !!animFor(name);
}

/**
 * Media markup for an exercise: the animated demo, else the stored photo.
 * Fills its parent (100% × 100%). Returns '' when there is nothing to show,
 * so the caller's placeholder stays visible.
 * @param {string} name     Spanish (or translated) exercise name
 * @param {string} imageUrl stored image URL
 * @param {{alt?: string, lazy?: boolean, onErrorJs?: string}} opts
 */
export function exerciseMediaHtml(name, imageUrl, opts = {}) {
  const alt = escapeHtml(opts.alt || '');
  const lazy = opts.lazy === false ? '' : ' loading="lazy" decoding="async"';
  const onErr = opts.onErrorJs ? ` onerror="${opts.onErrorJs}"` : '';
  const anim = isCustomUpload(imageUrl) ? null : animFor(name);
  if (anim) {
    return `<div class="ex-anim" aria-label="${alt}">`
      + `<img class="ex-anim-f0" src="${anim.f0}" alt="${alt}"${lazy}${onErr}>`
      + `<img class="ex-anim-f1" src="${anim.f1}" alt=""${lazy} onerror="this.remove()">`
      + `</div>`;
  }
  if (!imageUrl) return '';
  return `<img src="${escapeHtml(imageUrl)}" alt="${alt}"${lazy}${onErr} style="width:100%;height:100%;object-fit:cover;">`;
}

/**
 * Full-screen "how to do it" sheet: large looping demo with the phase named,
 * a slow-motion toggle and the muscles it works.
 * @param {{name: string, title?: string, imageUrl?: string, onChangeImage?: () => void}} p
 */
export function showExerciseDemo({ name, title, imageUrl = '', onChangeImage = null }) {
  const anim = isCustomUpload(imageUrl) ? null : animFor(name);
  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.style.zIndex = '200';

  const chip = (m, main) => `<span class="ex-demo-mus${main ? ' main' : ''}">${escapeHtml(t('Mus_' + m.replace(/ /g, '_')))}</span>`;
  const muscles = anim
    ? anim.primary.map(m => chip(m, true)).join('') + anim.secondary.map(m => chip(m, false)).join('')
    : '';
  const meta = anim ? [
    anim.equipment ? t('Equip_' + anim.equipment.replace(/[^a-z]+/g, '_')) : '',
    anim.level ? t('Level_' + anim.level) : '',
  ].filter(Boolean).join(' · ') : '';

  const stage = anim
    ? `<div class="ex-demo-stage">
        <div class="ex-anim">
          <img class="ex-anim-f0" src="${anim.f0}" alt="${escapeHtml(title || name)}">
          <img class="ex-anim-f1" src="${anim.f1}" alt="">
        </div>
        <div class="ex-demo-phase"><span class="p0">1 · ${t('DemoStart')}</span><span class="p1">2 · ${t('DemoEnd')}</span></div>
      </div>`
    : `<div class="ex-demo-stage ex-demo-still">${imageUrl
        ? `<img src="${escapeHtml(imageUrl)}" alt="${escapeHtml(title || name)}">`
        : `<div class="ex-demo-none">${t('DemoNone')}</div>`}</div>`;

  overlay.innerHTML = `
    <div class="modal-content ex-demo">
      <div class="ex-demo-title">${escapeHtml(title || name)}</div>
      ${stage}
      ${anim ? `<div class="ex-demo-hint">${t('DemoHint')}</div>` : ''}
      ${muscles ? `<div class="ex-demo-label">${t('DemoMuscles')}</div><div class="ex-demo-muscles">${muscles}</div>` : ''}
      ${meta ? `<div class="ex-demo-meta">${escapeHtml(meta)}</div>` : ''}
      <div class="ex-demo-actions">
        ${anim ? `<button class="btn btn-outline" id="ex-demo-slow">${t('DemoSlow')}</button>` : ''}
        ${onChangeImage ? `<button class="btn btn-outline" id="ex-demo-photo">${t('ChangeImage')}</button>` : ''}
        <button class="btn btn-primary" id="ex-demo-close">${t('Close')}</button>
      </div>
    </div>`;

  document.body.appendChild(overlay);
  const close = () => overlay.remove();
  overlay.addEventListener('click', e => { if (e.target === overlay) close(); });
  overlay.querySelector('#ex-demo-close').addEventListener('click', close);
  overlay.querySelector('#ex-demo-photo')?.addEventListener('click', () => { close(); onChangeImage(); });
  const slowBtn = overlay.querySelector('#ex-demo-slow');
  slowBtn?.addEventListener('click', () => {
    const slow = overlay.querySelector('.ex-demo-stage').classList.toggle('slow');
    slowBtn.textContent = slow ? t('DemoNormal') : t('DemoSlow');
  });
}
