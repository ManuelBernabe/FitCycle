// FitCycle — animated exercise demos.
// Each known exercise has two frames (start / end position) that cross-fade in a loop,
// so the movement reads at a glance. The demo replaces any stored photo, even one the
// user uploaded (/uploads/…): that one stays reachable from the demo sheet ("Ver mi foto").
// Exercises without a demo keep their stored photo.

import { t } from './l10n.js';
import { escapeHtml } from './utils.js';
import { ANIM_NAMES, ANIM_INFO } from './exercise-anim-data.js';

const FILLERS = /\b(de|del|con|en|el|la|los|las|al|un|una|tipo|with|the|a|on|avec|le|les|du|des|au)\b/g;

export function normName(name) {
  return String(name || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9]+/g, ' ').replace(FILLERS, ' ').replace(/\s+/g, ' ').trim();
}

// Rules see the name with its little words kept («de pie», «en t»), only accents/punctuation folded.
function ruleKey(name) {
  return String(name || '').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9]+/g, ' ').replace(/\s+/g, ' ').trim();
}

/** Keyword rules for free-text names (trainer PDFs: «PRESS PLANO EN BANCO CON MANCUERNAS»). */
function ruleStem(key) {
  for (const [re, v] of RULES) {
    if (re.test(key)) return typeof v === 'function' ? v(key) : v;
  }
  return null;
}

// Longest-first keys for the "contains" fallback ("Press banca agarre cerrado" → Press banca).
let _sortedKeys = null;
function sortedKeys() {
  if (!_sortedKeys) _sortedKeys = Object.keys(ANIM_NAMES).filter(k => k.length >= 6).sort((a, b) => b.length - a.length);
  return _sortedKeys;
}

// [regex sobre el nombre normalizado (minúsculas, sin acentos), animación]. Gana la primera.
// Lo específico va antes que lo genérico (p. ej. «press frances» antes que «press»).
const RULES = [
  [/\b(pajaro|pajaros|posterior(es)?|deltoides posterior|aperturas? invers|reverse fly|rear delt)/, (n) => /polea|cable/.test(n) ? 'cable_rear_delt_fly' : /maquina|hammer|hummer|contractor|peck/.test(n) ? 'reverse_machine_flyes' : 'seated_bent-over_rear_delt_raise'],
  [/\b(menton|upright)/, 'upright_barbell_row'],
  [/\b(encogimiento|trapecio|shrug)/, (n) => /mancuerna/.test(n) ? 'dumbbell_shrug' : 'barbell_shrug'],
  [/\bface ?pull/, 'face_pull'],
  [/\b(lumbar|hiperextension|back extension)/, 'hyperextensions_back_extensions'],
  [/\b(patada|kickback)\b.*\btriceps|\btriceps\b.*\b(patada|kickback)/, 'tricep_dumbbell_kickback'],
  [/\b(patada|kickback)/, (n) => /polea|cable/.test(n) ? 'one-legged_cable_kickback' : 'glute_kickback'],
  [/\bhip ?thrust/, 'barbell_hip_thrust'],
  [/\bpuente\b|glute bridge/, 'barbell_glute_bridge'],
  [/\babductor|abduccion/, 'thigh_abductor'],
  [/\baductor|aduccion/, 'thigh_adductor'],
  [/\b(femoral|isquio|leg curl|curl (de )?pierna)/, (n) => /sentado|seated/.test(n) ? 'seated_leg_curl' : /\bde pie\b|standing/.test(n) ? 'standing_leg_curl' : 'lying_leg_curls'],
  [/\b(gemelo|pantorrilla|calf|soleo)/, (n) => /sentado|seated/.test(n) ? 'seated_calf_raise' : /prensa|press/.test(n) ? 'calf_press_on_the_leg_press_machine' : 'standing_calf_raises'],
  [/\bextension(es)? (de )?(cuadriceps|pierna)|leg extension/, 'leg_extensions'],
  [/\bpeso muerto|deadlift/, (n) => /sumo/.test(n) ? 'sumo_deadlift' : /rumano|romanian|rigid/.test(n) ? 'romanian_deadlift' : 'barbell_deadlift'],
  [/\bprensa|leg press/, 'leg_press'],
  [/\bsentadilla|squat/, (n) => /bulgara|split/.test(n) ? 'split_squat_with_dumbbells' : /hack/.test(n) ? 'hack_squat' : /goblet|copa/.test(n) ? 'goblet_squat' : /sumo/.test(n) ? 'plie_dumbbell_squat' : /multipower|smith|maquina/.test(n) ? 'smith_machine_squat' : /frontal|front/.test(n) ? 'front_barbell_squat' : 'barbell_squat'],
  [/\bpisada tipo sumo|\bsumo\b/, 'plie_dumbbell_squat'],
  [/\b(zancada|estocada|lunge)/, 'dumbbell_lunges'],
  [/\bstep ?up|subida (al|a) (banco|cajon)/, 'dumbbell_step_ups'],
  [/\b(dominada|pull ?up|chin ?up)/, (n) => /supin|chin/.test(n) ? 'chin-up' : 'pullups'],
  [/\bjalon\b.*\bcuerda|\bcuerda\b.*\btriceps|\btriceps\b.*\bcuerda/, 'triceps_pushdown_-_rope_attachment'],
  [/\bjalon|pulldown/, (n) => /nuca/.test(n) ? 'wide-grip_pulldown_behind_the_neck' : /estrech|cerrad|neutr|supin|triangulo/.test(n) ? 'close-grip_front_lat_pulldown' : 'wide-grip_lat_pulldown'],
  [/\bpull ?over/, (n) => /polea|cable/.test(n) ? 'straight-arm_pulldown' : 'bent-arm_dumbbell_pullover'],
  [/\bremo\b|\brow\b/, (n) => /\ben t\b|t bar|\bt\b/.test(n) ? 't-bar_row_with_handle' : /polea alta/.test(n) ? 'close-grip_front_lat_pulldown' : /polea|cable|gironda/.test(n) ? 'seated_cable_rows' : /mancuerna|unilateral|dumbbell/.test(n) && !/maquina|hammer|hummer/.test(n) ? 'one-arm_dumbbell_row' : /maquina|hammer|hummer|nautil/.test(n) ? 'leverage_iso_row' : /barra/.test(n) ? 'bent_over_barbell_row' : 'seated_cable_rows'],
  [/\bfondos?\b|\bdips?\b/, (n) => /maquina/.test(n) ? 'dip_machine' : /banco|bench/.test(n) ? 'bench_dips' : /triceps/.test(n) ? 'dips_-_triceps_version' : 'dips_-_chest_version'],
  [/\bpress frances|rompecraneos|skull/, 'ez-bar_skullcrusher'],
  [/\bpress cerrado|close grip bench/, 'close-grip_barbell_bench_press'],
  [/\btriceps\b|\bextension (con|en|sobre|de) (polea|mancuerna|cabeza|cuerda)/, (n) => /sobre (la )?cabeza|nuca|overhead|tras/.test(n) ? (/polea|cuerda|cable/.test(n) ? 'cable_rope_overhead_triceps_extension' : 'standing_dumbbell_triceps_extension') : /maquina/.test(n) ? 'machine_triceps_extension' : /supin|invers/.test(n) ? 'reverse_grip_triceps_pushdown' : /mancuerna/.test(n) ? 'dumbbell_one-arm_triceps_extension' : 'triceps_pushdown'],
  [/\b(predicador|scott|preacher)/, (n) => /maquina|machine/.test(n) ? 'machine_preacher_curls' : 'preacher_curl'],
  [/\b(martillo|hammer curl)/, 'hammer_curls'],
  [/\bcurl\b|\bbiceps\b/, (n) => /concentrad/.test(n) ? 'concentration_curls' : /inclinad/.test(n) ? (/barra/.test(n) ? 'barbell_curls_lying_against_an_incline' : 'incline_dumbbell_curl') : /arana|spider/.test(n) ? 'spider_curl' : /polea|cable/.test(n) ? 'standing_biceps_cable_curl' : /\bz\b|\bez\b/.test(n) ? 'ez-bar_curl' : /invers|prono/.test(n) ? 'reverse_barbell_curl' : /maquina/.test(n) ? 'machine_bicep_curl' : /barra/.test(n) ? 'barbell_curl' : 'dumbbell_bicep_curl'],
  [/\b(aperturas?|cruces?|crossover|contractor|pec ?deck|peck|mariposa|fly|flyes)\b/, (n) => /polea|cable/.test(n) ? (/inclinad/.test(n) ? 'incline_cable_flye' : /baja/.test(n) ? 'low_cable_crossover' : 'cable_crossover') : /maquina|contractor|pec ?deck|peck|mariposa/.test(n) ? 'butterfly' : /inclinad/.test(n) ? 'incline_dumbbell_flyes' : 'dumbbell_flyes'],
  [/\blaterale?s?\b/, (n) => /polea|cable/.test(n) ? 'cable_seated_lateral_raise' : 'side_lateral_raise'],
  [/\bfrontale?s?\b/, (n) => /polea|cable/.test(n) ? 'front_cable_raise' : /disco/.test(n) ? 'front_plate_raise' : 'front_dumbbell_raise'],
  [/\barnold/, 'arnold_dumbbell_press'],
  [/\b(militar|hombro|shoulder press|overhead press|press de pie)/, (n) => /multipower|smith/.test(n) ? 'smith_machine_overhead_shoulder_press' : /maquina|hammer|hummer|nautil/.test(n) ? 'leverage_shoulder_press' : /mancuerna/.test(n) ? 'dumbbell_shoulder_press' : 'standing_military_press'],
  [/\bpress\b.*\bdeclinad|\bdeclinad.*\bpress/, (n) => /mancuerna/.test(n) ? 'decline_dumbbell_bench_press' : 'decline_barbell_bench_press'],
  [/\bpress\b.*\binclinad|\binclinad.*\bpress/, (n) => /mancuerna/.test(n) ? 'incline_dumbbell_press' : /multipower|smith/.test(n) ? 'smith_machine_incline_bench_press' : /maquina|hammer|hummer|nautil/.test(n) ? 'leverage_incline_chest_press' : 'barbell_incline_bench_press_-_medium_grip'],
  [/\bpress\b|\bbanca\b|bench press/, (n) => /mancuerna/.test(n) ? 'dumbbell_bench_press' : /multipower|smith/.test(n) ? 'smith_machine_bench_press' : /maquina|hammer|hummer|nautil/.test(n) ? 'leverage_chest_press' : 'barbell_bench_press_-_medium_grip'],
  [/\b(flexion(es)?|push ?ups?)\b/, (n) => /diamante|cerrad/.test(n) ? 'push-ups_-_close_triceps_position' : 'pushups'],
  [/\bplancha lateral|side plank/, 'side_bridge'],
  [/\bplancha|plank/, 'plank'],
  [/\belevacion(es)? (de )?piernas?/, (n) => /colgad|barra/.test(n) ? 'hanging_leg_raise' : 'flat_bench_lying_leg_raise'],
  [/\bcrunch|abdominal|encogimiento abdominal/, (n) => /polea|cable|rodillas/.test(n) ? 'cable_crunch' : /bici/.test(n) ? 'air_bike' : 'crunches'],
  [/\brueda|ab wheel|rollout/, 'ab_roller'],
  [/\b(russian|giro ruso|giros rusos)/, 'russian_twist'],
  [/\b(mountain|escalador)/, 'mountain_climbers'],
  [/\brotacion externa|external rotation/, 'external_rotation_with_cable'],
  [/\bleñador|lenador|woodchop|wood chop/, 'standing_cable_wood_chop'],
];

const _cache = new Map();

/** Demo info for an exercise name, or null when there is none. */
export function animFor(name) {
  const key = normName(name);
  if (!key) return null;
  if (_cache.has(key)) return _cache.get(key);
  // 1. exact catalog name / alias / translation  2. movement keywords  3. contains a catalog name
  let stem = ANIM_NAMES[key] || ruleStem(ruleKey(name));
  if (!stem) {
    const padded = ` ${key} `;
    const hit = sortedKeys().find(k => padded.includes(` ${k} `));
    if (hit) stem = ANIM_NAMES[hit];
  }
  const info = stem ? ANIM_INFO[stem] : null;
  const res = info ? {
    f0: `/img/ex/${stem}_0.jpg`,
    f1: `/img/ex/${stem}_1.jpg`,
    primary: info[0], secondary: info[1], equipment: info[2], level: info[3],
  } : null;
  _cache.set(key, res);
  return res;
}

function isCustomUpload(url) {
  return typeof url === 'string' && url.startsWith('/uploads/');
}

/** True when this exercise shows an animated demo. */
export function hasAnim(name) {
  return !!animFor(name);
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
  const anim = animFor(name);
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
  const anim = animFor(name);
  // The user's own photo, shadowed by the demo, can still be shown on request.
  const ownPhoto = anim && isCustomUpload(imageUrl);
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
      ${ownPhoto ? `<button type="button" class="ex-demo-own" id="ex-demo-own">${t('DemoOwnPhoto')}</button>` : ''}
      ${anim ? `<div class="ex-demo-hint">${t('DemoHint')}</div>` : ''}
      ${muscles ? `<div class="ex-demo-label">${t('DemoMuscles')}</div><div class="ex-demo-muscles">${muscles}</div>` : ''}
      ${meta ? `<div class="ex-demo-meta">${escapeHtml(meta)}</div>` : ''}
      <div class="ex-demo-actions">
        ${anim ? `<button class="btn btn-outline" id="ex-demo-slow">${t('DemoSlow')}</button>` : ''}
        ${onChangeImage && !anim ? `<button class="btn btn-outline" id="ex-demo-photo">${t('ChangeImage')}</button>` : ''}
        <button class="btn btn-primary" id="ex-demo-close">${t('Close')}</button>
      </div>
    </div>`;

  document.body.appendChild(overlay);
  const close = () => overlay.remove();
  overlay.addEventListener('click', e => { if (e.target === overlay) close(); });
  overlay.querySelector('#ex-demo-close').addEventListener('click', close);
  overlay.querySelector('#ex-demo-photo')?.addEventListener('click', () => { close(); onChangeImage(); });
  const ownBtn = overlay.querySelector('#ex-demo-own');
  ownBtn?.addEventListener('click', () => {
    const stageEl = overlay.querySelector('.ex-demo-stage');
    const showing = stageEl.classList.toggle('own');
    let img = stageEl.querySelector('.ex-demo-ownimg');
    if (!img) {
      img = document.createElement('img');
      img.className = 'ex-demo-ownimg';
      img.alt = '';
      img.src = imageUrl;
      stageEl.appendChild(img);
    }
    ownBtn.textContent = showing ? t('DemoShowAnim') : t('DemoOwnPhoto');
  });
  const slowBtn = overlay.querySelector('#ex-demo-slow');
  slowBtn?.addEventListener('click', () => {
    const slow = overlay.querySelector('.ex-demo-stage').classList.toggle('slow');
    slowBtn.textContent = slow ? t('DemoNormal') : t('DemoSlow');
  });
}
