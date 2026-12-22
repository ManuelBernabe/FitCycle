// FitCycle — line icons (24×24, 2px stroke, round caps) that replace emojis in the UI.
// They take the text colour (currentColor) and scale with the font size (1.15em),
// so they follow the theme in light/dark mode and look the same on every OS.

const P = d => `<path d="${d}"/>`;
const FILL = d => `<path d="${d}" fill="currentColor"/>`;

const ICONS = {
  calendar: '<rect x="3" y="5" width="18" height="16" rx="2.5"/>' + P('M3 10h18M8 3v4M16 3v4'),
  trend: P('M3 3v18h18') + P('M7 15l4-4 3 3 6-6') + P('M16 8h4v4'),
  bars: P('M3 21h18') + P('M6 17v-5M11 17V6M16 17v-8M20 17v-3'),
  ruler: P('M3 16L16 3l5 5L8 21z') + P('M7.5 11.5l2 2M10.5 8.5l2 2M13.5 5.5l2 2'),
  sparkles: P('M11 3l1.9 5.1L18 10l-5.1 1.9L11 17l-1.9-5.1L4 10l5.1-1.9z') + P('M19 3v4M17 5h4M18 16v4M16 18h4'),
  book: P('M4 19.5A2.5 2.5 0 0 1 6.5 17H20V3H6.5A2.5 2.5 0 0 0 4 5.5z') + P('M4 19.5A2.5 2.5 0 0 0 6.5 22H20v-5'),
  refresh: P('M21 12a9 9 0 1 1-2.6-6.4L21 8') + P('M21 3v5h-5'),
  alert: P('M10.3 3.9L2.4 18a2 2 0 0 0 1.7 3h15.8a2 2 0 0 0 1.7-3L13.7 3.9a2 2 0 0 0-3.4 0z') + P('M12 9v4M12 17h.01'),
  flame: P('M12 22c3.9 0 7-2.7 7-6.6 0-3.4-2.1-5.4-3.6-7.9-.6 1.9-1.6 3-3 3.4.4-3.4-1.4-6.4-4.2-7.9.4 3.6-3.2 6.1-3.2 10.9C5 19.2 8.1 22 12 22z'),
  timer: '<circle cx="12" cy="14" r="8"/>' + P('M12 10v4l2.5 2.5M9.5 2h5M12 2v4'),
  bell: P('M6 8a6 6 0 0 1 12 0c0 7 3 9 3 9H3s3-2 3-9') + P('M10.3 21a1.9 1.9 0 0 0 3.4 0'),
  watch: '<rect x="6" y="6" width="12" height="12" rx="3"/>' + P('M9 6l.8-4h4.4L15 6M9 18l.8 4h4.4l.8-4M12 10v2.2l1.4 1.3'),
  download: P('M12 3v12M7 10l5 5 5-5') + P('M4 17v2a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-2'),
  upload: P('M12 15V3M7 8l5-5 5 5') + P('M4 17v2a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-2'),
  cloud: P('M7 19a5 5 0 1 1 .9-9.9A6 6 0 0 1 19.5 10.5 4.3 4.3 0 0 1 18 19z'),
  mail: '<rect x="3" y="5" width="18" height="14" rx="2.5"/>' + P('M3.5 7l8.5 6 8.5-6'),
  play: FILL('M7 4.5v15a.8.8 0 0 0 1.2.7l12-7.5a.8.8 0 0 0 0-1.4l-12-7.5A.8.8 0 0 0 7 4.5z'),
  skip: FILL('M5 5v14a.8.8 0 0 0 1.2.7l10-7a.8.8 0 0 0 0-1.4l-10-7A.8.8 0 0 0 5 5z') + P('M19 5v14'),
  pause: '<rect x="6" y="5" width="4" height="14" rx="1.2" fill="currentColor"/><rect x="14" y="5" width="4" height="14" rx="1.2" fill="currentColor"/>',
  stop: '<rect x="5" y="5" width="14" height="14" rx="2.5" fill="currentColor"/>',
  activity: P('M22 12h-4l-3 8-6-16-3 8H2'),
  abs: [3.5, 9.75, 16].map(y => `<rect x="5.5" y="${y}" width="5.5" height="4.5" rx="1.6"/><rect x="13" y="${y}" width="5.5" height="4.5" rx="1.6"/>`).join(""),
  dumbbell: P('M6.5 6.5v11M3.5 9v6M17.5 6.5v11M20.5 9v6M6.5 12h11'),
  camera: P('M4 7.5h3l1.8-2.5h6.4L17 7.5h3a1 1 0 0 1 1 1V19a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V8.5a1 1 0 0 1 1-1z') + '<circle cx="12" cy="13.5" r="3.5"/>',
  grip: P('M2 12h20') + '<rect x="6" y="8" width="4.5" height="8" rx="2"/><rect x="13.5" y="8" width="4.5" height="8" rx="2"/>',
  trophy: P('M8 21h8M12 16v5') + P('M7 4h10v5a5 5 0 0 1-10 0z') + P('M7 6H4.5a.5.5 0 0 0-.5.5A3.5 3.5 0 0 0 7 10M17 6h2.5a.5.5 0 0 1 .5.5 3.5 3.5 0 0 1-3 3.5'),
  target: '<circle cx="12" cy="12" r="9"/><circle cx="12" cy="12" r="5"/><circle cx="12" cy="12" r="1.3" fill="currentColor"/>',
  moon: P('M20 14.5A8.5 8.5 0 1 1 9.5 4 6.5 6.5 0 0 0 20 14.5z'),
  lock: '<rect x="5" y="11" width="14" height="10" rx="2.5"/>' + P('M8 11V7.5a4 4 0 0 1 8 0V11'),
  zap: P('M13 2L4.5 13.5H11L10 22l8.5-11.5H12z'),
  battery: '<rect x="2.5" y="7" width="17" height="10" rx="2.5"/>' + P('M22 11v2M6.5 10.5v3M10 10.5v3'),
  level1: P('M6 20v-4') + '<g opacity=".3">' + P('M12 20v-9M18 20V6') + '</g>',
  level2: P('M6 20v-4M12 20v-9') + '<g opacity=".3">' + P('M18 20V6') + '</g>',
  level3: P('M6 20v-4M12 20v-9M18 20V6'),
  file: P('M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z') + P('M14 3v5h5M9 13h6M9 17h6'),
  copy: '<rect x="8" y="8" width="13" height="13" rx="2.5"/>' + P('M16 8V5.5A2.5 2.5 0 0 0 13.5 3h-8A2.5 2.5 0 0 0 3 5.5v8A2.5 2.5 0 0 0 5.5 16H8'),
  note: P('M4 20h4L19.5 8.5a2.1 2.1 0 0 0-3-3L5 17z') + P('M14.5 7.5l3 3'),
  bulb: P('M9 18h6M10 21h4') + P('M12 3a6 6 0 0 0-3.8 10.6c.6.6.8 1.3.8 2.4h6c0-1.1.2-1.8.8-2.4A6 6 0 0 0 12 3z'),
  wind: P('M3 8h10a3 3 0 1 0-3-3M3 12h15a3 3 0 1 1-3 3M3 16h6'),
  checkCircle: '<circle cx="12" cy="12" r="9"/>' + P('M8 12.5l2.8 2.8L16 9.5'),
  chevronLeft: P('M15 5l-7 7 7 7'),
  chevronRight: P('M9 5l7 7-7 7'),
  user: '<circle cx="12" cy="8" r="4"/>' + P('M4 21a8 8 0 0 1 16 0'),
  users: '<circle cx="9" cy="8" r="3.5"/>' + P('M2.5 20a6.5 6.5 0 0 1 13 0') + P('M16 4.5a3.5 3.5 0 0 1 0 7M18 13.6a6.5 6.5 0 0 1 3.5 6.4'),
  home: P('M3 11l9-7 9 7') + P('M5 9.5V20h5v-6h4v6h5V9.5'),
  globe: '<circle cx="12" cy="12" r="9"/>' + P('M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18'),
  offline: P('M2 2l20 20') + P('M8.5 16.5a5 5 0 0 1 7 0M5 12.9a10 10 0 0 1 4.2-2.4M19 12.9a10 10 0 0 0-2-1.6M2 8.8a15 15 0 0 1 4.2-2.6M22 8.8A15 15 0 0 0 11 5M12 20h.01'),
  settings: '<circle cx="12" cy="12" r="3"/>' + P('M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 1 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 1 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 1 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 1 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z'),
  share: P('M4 12v7a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-7') + P('M16 6l-4-4-4 4M12 2v13'),
  trash: P('M3 6h18M8 6V4h8v2M6 6l1 14h10l1-14M10 11v5M14 11v5'),
  link: P('M10 13a5 5 0 0 0 7.5.5l3-3a5 5 0 0 0-7-7l-1.7 1.7') + P('M14 11a5 5 0 0 0-7.5-.5l-3 3a5 5 0 0 0 7 7l1.7-1.7'),
  party: P('M4 20l4.5-12 7.5 7.5z') + P('M14 4v2M19 9h2M17.5 5.5L16 7M20 14l-1.5-.5M9.5 3.5l.5 1.5'),
  scale: P('M12 3v18M7 21h10M5 7h14') + P('M5 7l-3 7a3 3 0 0 0 6 0zM19 7l-3 7a3 3 0 0 0 6 0z'),
  edit: P('M12 20h9') + P('M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z'),
  palette: P('M12 21a9 9 0 1 1 9-9c0 2.5-2 3.5-4 3.5h-2a2 2 0 0 0-1.5 3.3c.6.7.3 2.2-1.5 2.2z') + '<circle cx="7.5" cy="11" r="1.2" fill="currentColor"/><circle cx="10.5" cy="7" r="1.2" fill="currentColor"/><circle cx="15.5" cy="7.5" r="1.2" fill="currentColor"/>',
  logout: P('M15 3h4a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-4') + P('M10 17l-5-5 5-5M5 12h11'),
  phone: '<rect x="6" y="2" width="12" height="20" rx="3"/>' + P('M11 18h2'),
  hash: P('M5 9h14M5 15h14M10 4l-2 16M16 4l-2 16'),
  search: '<circle cx="11" cy="11" r="7"/>' + P('M20 20l-4-4'),
  wrench: P('M14.7 6.3a1 1 0 0 0 0 1.4l1.6 1.6a1 1 0 0 0 1.4 0l3.4-3.4a6 6 0 0 1-7.9 7.9l-6.9 6.9a2.1 2.1 0 0 1-3-3l6.9-6.9a6 6 0 0 1 7.9-7.9z'),
  box: P('M21 8l-9-5-9 5v8l9 5 9-5z') + P('M3 8l9 5 9-5M12 13v8'),
  database: '<ellipse cx="12" cy="5" rx="8" ry="3"/>' + P('M4 5v14c0 1.7 3.6 3 8 3s8-1.3 8-3V5M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3'),
  save: P('M5 3h11l5 5v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2z') + P('M7 3v5h8M7 21v-7h10v7'),
  mask: P('M3 6c3 1.5 6 1.5 9 0 3 1.5 6 1.5 9 0v5c0 5-4 9-9 9s-9-4-9-9z') + P('M8 11h1.5M14.5 11H16M9 15.5c1.8 1.3 4.2 1.3 6 0'),
  medal: P('M8 3l2.5 6M16 3l-2.5 6') + '<circle cx="12" cy="15" r="6"/>' + P('M11 13.5l1-1v5'),
  kettlebell: P('M8.5 9.5A4 4 0 1 1 15.5 9.5') + P('M6.5 20.5h11a1.5 1.5 0 0 0 1.4-2A7 7 0 1 0 5.1 18.5a1.5 1.5 0 0 0 1.4 2z'),
  list: P('M9 6h12M9 12h12M9 18h12') + '<circle cx="4.5" cy="6" r="1" fill="currentColor"/><circle cx="4.5" cy="12" r="1" fill="currentColor"/><circle cx="4.5" cy="18" r="1" fill="currentColor"/>',
};

/** Inline SVG icon. size defaults to 1.15em so it matches the surrounding text. */
export function icon(name, size = '1.15em', cls = '') {
  const body = ICONS[name];
  if (!body) return '';
  return `<svg class="ic${cls ? ' ' + cls : ''}" width="${size}" height="${size}" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false">${body}</svg>`;
}

export const ICON_NAMES = Object.keys(ICONS);

// ── Emoji → icon, app-wide ──────────────────────────────────────────────────
// Pages, modals and translations still write emojis in their text; a
// MutationObserver swaps each known one for its line icon as soon as it lands in
// the DOM (before paint, so there's no flash). Only text nodes are touched:
// attributes (title/alt), form fields, <option>s and anything inside
// [data-noicon] keep the raw character. Text glyphs such as ✓ ✕ ▲ ▼ ○ ● stay as text.
const EMOJI = {
  '📅': 'calendar', '📈': 'trend', '📊': 'bars', '📏': 'ruler', '📐': 'ruler',
  '🤖': 'sparkles', '📚': 'book', '📖': 'book', '🚀': 'refresh', '🔄': 'refresh',
  '⚠': 'alert', '🔥': 'flame', '⏰': 'bell', '🔔': 'bell', '⌚': 'watch',
  '📥': 'download', '⬇': 'download', '⬆': 'upload', '📤': 'upload', '☁': 'cloud', '📧': 'mail', '✉': 'mail',
  '▶': 'play', '⏭': 'skip', '■': 'stop', '⏸': 'pause',
  '🏃': 'activity', '💪': 'dumbbell', '🏋': 'dumbbell', '📷': 'camera', '✊': 'grip',
  '🏆': 'trophy', '🎯': 'target', '💯': 'target', '😴': 'moon', '🔐': 'lock', '🔒': 'lock',
  '⚡': 'zap', '🌱': 'level1', '🌿': 'level2', '🌳': 'level3',
  '📄': 'file', '📋': 'copy', '⏱': 'timer', '📝': 'note', '✎': 'edit', '✏': 'edit',
  '💡': 'bulb', '🫁': 'wind', '✅': 'checkCircle',
  '🏠': 'home', '🌐': 'globe', '📴': 'offline', '⚙': 'settings', '🔗': 'link', '🎉': 'party',
  '⚖': 'scale', '👤': 'user', '👥': 'users', '🎨': 'palette', '🚪': 'logout', '📱': 'phone',
  '🔢': 'hash', '🔍': 'search', '🛠': 'wrench', '📦': 'box', '🗄': 'database', '💾': 'save', '🎭': 'mask',
  '🥇': 'medal', '🦾': 'kettlebell', '📆': 'calendar', '🗓': 'calendar',
};
const EMOJI_RE = new RegExp(`(${Object.keys(EMOJI).join('|')})\\uFE0F?`, 'gu');
const SKIP = new Set(['TEXTAREA', 'SCRIPT', 'STYLE', 'OPTION', 'TITLE', 'CODE', 'PRE']);

function iconizeText(node) {
  const text = node.nodeValue;
  if (!text) return;
  EMOJI_RE.lastIndex = 0;
  if (!EMOJI_RE.test(text)) return;
  const parent = node.parentNode;
  if (!parent || parent.nodeType !== 1 || SKIP.has(parent.nodeName) || parent.namespaceURI !== 'http://www.w3.org/1999/xhtml') return;
  if (parent.isContentEditable || parent.closest('[data-noicon]')) return;
  const frag = document.createDocumentFragment();
  let last = 0;
  EMOJI_RE.lastIndex = 0;
  for (const m of text.matchAll(EMOJI_RE)) {
    if (m.index > last) frag.append(text.slice(last, m.index));
    const tpl = document.createElement('template');
    tpl.innerHTML = icon(EMOJI[m[1]]);
    frag.append(tpl.content);
    last = m.index + m[0].length;
  }
  if (last < text.length) frag.append(text.slice(last));
  parent.replaceChild(frag, node);
}

function iconizeTree(root) {
  if (root.nodeType === 3) { iconizeText(root); return; }
  if (root.nodeType !== 1 || SKIP.has(root.nodeName)) return;
  const walker = document.createTreeWalker(root, NodeFilter.SHOW_TEXT);
  const hits = [];
  for (let n = walker.nextNode(); n; n = walker.nextNode()) {
    EMOJI_RE.lastIndex = 0;
    if (EMOJI_RE.test(n.nodeValue)) hits.push(n);
  }
  hits.forEach(iconizeText);
}

/** Starts converting emojis to icons across the whole document. Call once at boot. */
export function startIconizer() {
  if (window.__fcIconizer) return;
  window.__fcIconizer = new MutationObserver(muts => {
    for (const m of muts) {
      if (m.type === 'characterData') iconizeText(m.target);
      else m.addedNodes.forEach(iconizeTree);
    }
  });
  window.__fcIconizer.observe(document.body, { childList: true, subtree: true, characterData: true });
  iconizeTree(document.body);
}
