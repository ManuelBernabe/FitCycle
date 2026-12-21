// FitCycle — progress photos (Measurements page section)
//
// Privacy: photos are served only by the owner-checked API (never from /uploads), loaded
// with the auth header into blob: URLs, and the service worker does not touch them.
// Before uploading, the browser re-encodes the picture as a resized JPEG, which also drops
// EXIF metadata such as the GPS location; a small thumbnail is generated for the gallery.

import { t } from '../l10n.js';
import { api } from '../api.js';
import { showAlert, showConfirm, escapeHtml } from '../utils.js';

const POSES = ['front', 'side', 'back'];
const POSE_LABEL = { front: 'PoseFront', side: 'PoseSide', back: 'PoseBack' };
const MAX_DIM = 1600;
const THUMB_DIM = 360;

let photos = [];
const blobUrls = new Map(); // `${id}:${thumb}` → object URL (revoked on destroy)
let rootEl = null;
let compareOpen = false;

// ── Helpers ──

/** "2026-12-01T00:00:00Z" → local Date for that calendar day (no timezone shift). */
function dayOf(iso) {
  const [y, m, d] = String(iso).slice(0, 10).split('-').map(Number);
  return new Date(y, m - 1, d);
}

function dayKey(iso) { return String(iso).slice(0, 10); }

function fmtDay(iso) {
  return dayOf(iso).toLocaleDateString(undefined, { day: 'numeric', month: 'short', year: 'numeric' });
}

function todayInput() {
  const d = new Date();
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
}

async function photoUrl(id, thumb) {
  const k = `${id}:${thumb}`;
  if (blobUrls.has(k)) return blobUrls.get(k);
  const blob = await api.getBlob(`/progress-photos/${id}/image${thumb ? '?thumb=true' : ''}`);
  const url = URL.createObjectURL(blob);
  blobUrls.set(k, url);
  return url;
}

/** Fills every <img data-photo-id> under `el` once its blob is loaded. */
function hydrateImages(el) {
  el.querySelectorAll('img[data-photo-id]').forEach(async img => {
    try {
      img.src = await photoUrl(img.dataset.photoId, img.dataset.thumb === '1');
      img.classList.add('loaded');
    } catch {
      img.alt = '⚠';
    }
  });
}

async function loadBitmap(file) {
  if (window.createImageBitmap) {
    try { return await createImageBitmap(file, { imageOrientation: 'from-image' }); } catch { /* fall back */ }
  }
  return await new Promise((resolve, reject) => {
    const url = URL.createObjectURL(file);
    const img = new Image();
    img.onload = () => { URL.revokeObjectURL(url); resolve(img); };
    img.onerror = () => { URL.revokeObjectURL(url); reject(new Error(t('PhotoUnreadable'))); };
    img.src = url;
  });
}

function toJpeg(source, maxDim, quality) {
  const w = source.width, h = source.height;
  const scale = Math.min(1, maxDim / Math.max(w, h));
  const canvas = document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(w * scale));
  canvas.height = Math.max(1, Math.round(h * scale));
  canvas.getContext('2d').drawImage(source, 0, 0, canvas.width, canvas.height);
  return new Promise((resolve, reject) =>
    canvas.toBlob(b => (b ? resolve(b) : reject(new Error(t('PhotoUnreadable')))), 'image/jpeg', quality));
}

// ── Rendering ──

function groupedByDay() {
  const groups = new Map();
  for (const p of photos) {
    const k = dayKey(p.takenAt);
    if (!groups.has(k)) groups.set(k, []);
    groups.get(k).push(p);
  }
  for (const list of groups.values()) list.sort((a, b) => POSES.indexOf(a.pose) - POSES.indexOf(b.pose));
  return [...groups.entries()]; // newest first (API order)
}

function render() {
  if (!rootEl) return;
  const groups = groupedByDay();
  const canCompare = groups.length >= 2;
  rootEl.innerHTML = `
    <div class="card mb-8">
      <div class="pp-head">
        <div class="card-title">&#128247; ${t('ProgressPhotos')}</div>
        <div class="pp-actions">
          ${canCompare ? `<button class="btn btn-sm btn-outline" id="pp-compare-btn">${t('ComparePhotos')}</button>` : ''}
          <button class="btn btn-sm btn-primary" id="pp-add-btn">+ ${t('AddPhoto')}</button>
        </div>
      </div>
      <div class="pp-private">&#128274; ${t('PhotosPrivate')}</div>
      <input type="file" id="pp-file" accept="image/*" hidden>
      ${compareOpen && canCompare ? '<div id="pp-compare"></div>' : ''}
      ${groups.length === 0
        ? `<div class="pp-empty">${t('NoPhotosYet')}</div>`
        : groups.map(([day, list]) => `
          <div class="pp-day">
            <div class="pp-day-label">${escapeHtml(fmtDay(day))}</div>
            <div class="pp-grid">
              ${list.map(p => `
                <button class="pp-thumb" data-open="${p.id}">
                  <img data-photo-id="${p.id}" data-thumb="1" alt="${escapeHtml(t(POSE_LABEL[p.pose] || 'PoseFront'))}">
                  <span class="pp-pose">${t(POSE_LABEL[p.pose] || 'PoseFront')}</span>
                </button>`).join('')}
            </div>
          </div>`).join('')}
    </div>`;

  rootEl.querySelector('#pp-add-btn')?.addEventListener('click', () => rootEl.querySelector('#pp-file').click());
  rootEl.querySelector('#pp-file')?.addEventListener('change', onFilePicked);
  rootEl.querySelector('#pp-compare-btn')?.addEventListener('click', () => { compareOpen = !compareOpen; render(); });
  rootEl.querySelectorAll('[data-open]').forEach(b =>
    b.addEventListener('click', () => openViewer(Number(b.dataset.open))));
  if (compareOpen && canCompare) renderCompare(groups);
  hydrateImages(rootEl);
}

function renderCompare(groups) {
  const el = rootEl.querySelector('#pp-compare');
  if (!el) return;
  const days = groups.map(([d]) => d); // newest first
  const state = el._state || { before: days[days.length - 1], after: days[0], pose: 'front' };
  el._state = state;
  const posesAvail = POSES.filter(p => photos.some(x => x.pose === p));
  if (!posesAvail.includes(state.pose)) state.pose = posesAvail[0] || 'front';
  const pick = (day) => photos.find(p => dayKey(p.takenAt) === day && p.pose === state.pose);
  const opts = (sel) => days.map(d => `<option value="${d}" ${d === sel ? 'selected' : ''}>${escapeHtml(fmtDay(d))}</option>`).join('');
  const side = (label, key) => {
    const p = pick(state[key]);
    return `
      <div class="pp-cmp-col">
        <div class="pp-cmp-label">${label}</div>
        <select class="pp-cmp-select" data-cmp="${key}">${opts(state[key])}</select>
        <div class="pp-cmp-img">${p
          ? `<img data-photo-id="${p.id}" data-thumb="0" alt="${label}">`
          : `<span>${t('NoPhotoForPose')}</span>`}</div>
      </div>`;
  };
  el.innerHTML = `
    <div class="pp-compare">
      <div class="pp-pose-switch">
        ${posesAvail.map(p => `<button class="pp-pose-btn ${p === state.pose ? 'active' : ''}" data-pose="${p}">${t(POSE_LABEL[p])}</button>`).join('')}
      </div>
      <div class="pp-cmp-row">${side(t('Before'), 'before')}${side(t('After'), 'after')}</div>
    </div>`;
  el.querySelectorAll('[data-cmp]').forEach(s => s.addEventListener('change', () => {
    state[s.dataset.cmp] = s.value; renderCompare(groups);
  }));
  el.querySelectorAll('[data-pose]').forEach(b => b.addEventListener('click', () => {
    state.pose = b.dataset.pose; renderCompare(groups);
  }));
  hydrateImages(el);
}

// ── Add ──

async function onFilePicked(e) {
  const file = e.target.files?.[0];
  e.target.value = '';
  if (!file) return;

  let bitmap;
  try { bitmap = await loadBitmap(file); } catch (err) { showAlert(err.message); return; }
  let previewUrl = '';
  try { previewUrl = URL.createObjectURL(await toJpeg(bitmap, THUMB_DIM * 2, 0.8)); } catch { /* no preview */ }

  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.innerHTML = `
    <div class="modal-content" style="max-width:420px;">
      <div class="modal-header">
        <div class="modal-title">&#128247; ${t('AddPhoto')}</div>
        <button class="modal-close" data-close>&times;</button>
      </div>
      ${previewUrl ? `<img class="pp-preview" src="${previewUrl}" alt="">` : ''}
      <label class="form-label" for="pp-date">${t('PhotoDate')}</label>
      <input type="date" id="pp-date" class="form-input" value="${todayInput()}" max="${todayInput()}">
      <div class="form-label" style="margin-top:10px;">${t('PhotoPose')}</div>
      <div class="pp-pose-switch" id="pp-pose">
        ${POSES.map((p, i) => `<button type="button" class="pp-pose-btn ${i === 0 ? 'active' : ''}" data-pose="${p}">${t(POSE_LABEL[p])}</button>`).join('')}
      </div>
      <div style="display:flex;gap:8px;margin-top:14px;">
        <button class="btn btn-outline" style="flex:1;" data-close>${t('Cancel')}</button>
        <button class="btn btn-primary" style="flex:1;" id="pp-save">${t('SavePhoto')}</button>
      </div>
    </div>`;
  document.body.appendChild(overlay);
  const close = () => { overlay.remove(); if (previewUrl) URL.revokeObjectURL(previewUrl); bitmap.close?.(); };
  overlay.querySelectorAll('[data-close]').forEach(b => b.addEventListener('click', close));
  overlay.addEventListener('click', ev => { if (ev.target === overlay) close(); });
  let pose = 'front';
  overlay.querySelector('#pp-pose').addEventListener('click', ev => {
    const b = ev.target.closest('[data-pose]');
    if (!b) return;
    pose = b.dataset.pose;
    overlay.querySelectorAll('#pp-pose .pp-pose-btn').forEach(x => x.classList.toggle('active', x === b));
  });

  overlay.querySelector('#pp-save').addEventListener('click', async (ev) => {
    const btn = ev.currentTarget;
    document.activeElement?.blur?.(); // iOS: commit the date picker value first
    const takenAt = overlay.querySelector('#pp-date').value || todayInput();
    btn.disabled = true;
    btn.textContent = t('Uploading');
    try {
      const [image, thumb] = await Promise.all([toJpeg(bitmap, MAX_DIM, 0.85), toJpeg(bitmap, THUMB_DIM, 0.75)]);
      const fd = new FormData();
      fd.append('image', image, 'photo.jpg');
      fd.append('thumb', thumb, 'thumb.jpg');
      fd.append('pose', pose);
      fd.append('takenAt', takenAt);
      await api.postForm('/progress-photos', fd);
      close();
      await reload();
    } catch (err) {
      btn.disabled = false;
      btn.textContent = t('SavePhoto');
      showAlert(t('ErrorFmt', err.message));
    }
  });
}

// ── Viewer ──

function openViewer(id) {
  const p = photos.find(x => x.id === id);
  if (!p) return;
  const overlay = document.createElement('div');
  overlay.className = 'pp-viewer';
  overlay.innerHTML = `
    <div class="pp-viewer-bar">
      <span>${escapeHtml(fmtDay(p.takenAt))} · ${t(POSE_LABEL[p.pose] || 'PoseFront')}</span>
      <span>
        <button class="pp-viewer-btn danger" data-del>${t('Delete')}</button>
        <button class="pp-viewer-btn" data-close aria-label="${t('Close')}">&times;</button>
      </span>
    </div>
    <img data-photo-id="${p.id}" data-thumb="0" alt="">`;
  document.body.appendChild(overlay);
  const close = () => overlay.remove();
  overlay.querySelector('[data-close]').addEventListener('click', close);
  overlay.addEventListener('click', ev => { if (ev.target === overlay || ev.target.tagName === 'IMG') close(); });
  overlay.querySelector('[data-del]').addEventListener('click', async () => {
    if (!(await showConfirm(t('DeletePhotoConfirm')))) return;
    try {
      await api.del(`/progress-photos/${id}`);
      close();
      await reload();
    } catch (err) { showAlert(t('ErrorFmt', err.message)); }
  });
  hydrateImages(overlay);
}

// ── Lifecycle ──

async function reload() {
  try {
    photos = (await api.get('/progress-photos')) || [];
  } catch {
    photos = [];
  }
  render();
}

export async function mountProgressPhotos(el) {
  rootEl = el;
  compareOpen = false;
  await reload();
}

export function destroyProgressPhotos() {
  for (const url of blobUrls.values()) URL.revokeObjectURL(url);
  blobUrls.clear();
  document.querySelectorAll('.pp-viewer').forEach(v => v.remove());
  rootEl = null;
}
