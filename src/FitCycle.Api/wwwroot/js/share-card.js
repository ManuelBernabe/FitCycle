// FitCycle — workout summary as a shareable image: 1080 wide, 1350 tall (4:5) growing to 1920 (9:16) for long workouts.
// Drawn on a canvas with the "Pulso" brand so it looks the same on every device.

const W = 1080;
const H_MIN = 1350; // 4:5 for chats and feed posts
const H_MAX = 1920; // 9:16 story, used when the exercise list needs it
const TITLE_PX = 68;
const TITLE_LH = 76;
const TILE_H = 156;
const TILE_GAP = 24;
const ROW_H = 60;
const PAD = 72;
const DISPLAY = '"Space Grotesk", -apple-system, "Segoe UI", Roboto, sans-serif';
const BODY = '-apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif';
const LIME = '#C8F169';
const TEAL = '#2DD4BF';

/**
 * card = {
 *   title, subtitle, dateLabel,
 *   stats: [{ value, label }]  (up to 4),
 *   prsTitle, prs: [string],
 *   exercises: [{ name, detail }], moreLabel
 * }
 * Resolves with a PNG Blob.
 */
export async function renderShareCard(card) {
  try {
    await Promise.all([
      document.fonts.load(`700 64px "Space Grotesk"`),
      document.fonts.load(`500 32px "Space Grotesk"`),
    ]);
  } catch (e) { /* falls back to the system font */ }

  const canvas = document.createElement('canvas');
  canvas.width = W;
  const ctx = canvas.getContext('2d');

  // Layout pass: where the exercise list starts decides how tall the image is.
  ctx.font = `700 ${TITLE_PX}px ${DISPLAY}`;
  const titleLines = wrap(ctx, card.title || '', W - PAD * 2, 2);
  const stats = (card.stats || []).slice(0, 4);
  const prs = card.prs || [];
  const prShown = prs.slice(0, 2);
  const prH = prs.length > 0 ? 76 + prShown.length * 46 : 0;
  const exs = card.exercises || [];
  const listTop = PAD + 88 + 64 + TITLE_PX + (titleLines.length - 1) * TITLE_LH
    + (card.subtitle ? 52 : 0) + 44
    + Math.ceil(stats.length / 2) * (TILE_H + TILE_GAP) - TILE_GAP
    + (prs.length > 0 ? 32 + prH : 0) + 44;
  const FOOTER = 24 + 40 + PAD;
  const H = Math.min(H_MAX, Math.max(H_MIN, listTop + exs.length * ROW_H + FOOTER));
  canvas.height = H; // resets the context state; nothing is drawn yet

  // Background: the same deep-teal gradient as the app's hero in dark mode.
  const bg = ctx.createLinearGradient(0, 0, W, H);
  bg.addColorStop(0, '#165E56');
  bg.addColorStop(0.55, '#0F3B36');
  bg.addColorStop(1, '#0B2421');
  ctx.fillStyle = bg;
  ctx.fillRect(0, 0, W, H);

  // Big faint ring in the corner, echoing the logo.
  ctx.save();
  ctx.strokeStyle = 'rgba(255,255,255,0.05)';
  ctx.lineWidth = 90;
  ctx.beginPath();
  ctx.arc(W - 60, 140, 300, 0, Math.PI * 2);
  ctx.stroke();
  ctx.restore();

  // Header: logo + name on the left, date on the right.
  let y = PAD;
  drawMark(ctx, PAD, y, 88);
  ctx.fillStyle = '#fff';
  ctx.font = `700 44px ${DISPLAY}`;
  ctx.textBaseline = 'middle';
  ctx.fillText('FitCycle', PAD + 108, y + 44);
  if (card.dateLabel) {
    ctx.font = `500 30px ${BODY}`;
    ctx.fillStyle = 'rgba(255,255,255,0.7)';
    ctx.textAlign = 'right';
    ctx.fillText(card.dateLabel, W - PAD, y + 44);
    ctx.textAlign = 'left';
  }

  // Title + subtitle.
  y += 88 + 64 + TITLE_PX;
  ctx.textBaseline = 'alphabetic';
  ctx.fillStyle = '#fff';
  ctx.font = `700 ${TITLE_PX}px ${DISPLAY}`;
  titleLines.forEach((line, i) => ctx.fillText(line, PAD, y + i * TITLE_LH));
  y += (titleLines.length - 1) * TITLE_LH;
  if (card.subtitle) {
    y += 52;
    ctx.fillStyle = LIME;
    ctx.font = `600 36px ${BODY}`;
    ctx.fillText(fit(ctx, card.subtitle, W - PAD * 2), PAD, y);
  }

  // Stats: 2×2 grid of tiles.
  y += 44;
  const tileW = (W - PAD * 2 - TILE_GAP) / 2;
  stats.forEach((s, i) => {
    const tx = PAD + (i % 2) * (tileW + TILE_GAP);
    const ty = y + Math.floor(i / 2) * (TILE_H + TILE_GAP);
    roundRect(ctx, tx, ty, tileW, TILE_H, 28);
    ctx.fillStyle = 'rgba(255,255,255,0.08)';
    ctx.fill();
    ctx.fillStyle = '#fff';
    ctx.font = `700 64px ${DISPLAY}`;
    ctx.fillText(fit(ctx, String(s.value), tileW - 56), tx + 30, ty + 84);
    ctx.fillStyle = 'rgba(255,255,255,0.68)';
    ctx.font = `500 28px ${BODY}`;
    ctx.fillText(fit(ctx, s.label, tileW - 56), tx + 30, ty + 128);
  });
  y += Math.ceil(stats.length / 2) * (TILE_H + TILE_GAP) - TILE_GAP;

  // Personal records: lime banner.
  if (prs.length > 0) {
    y += 32;
    roundRect(ctx, PAD, y, W - PAD * 2, prH, 28);
    ctx.fillStyle = LIME;
    ctx.fill();
    ctx.fillStyle = '#06201C';
    ctx.font = `700 34px ${DISPLAY}`;
    ctx.fillText(fit(ctx, `🏆 ${card.prsTitle || ''}`, W - PAD * 2 - 60), PAD + 30, y + 54);
    ctx.font = `500 32px ${BODY}`;
    prShown.forEach((p, i) => {
      const extra = i === prShown.length - 1 && prs.length > prShown.length ? `  +${prs.length - prShown.length}` : '';
      ctx.fillText(fit(ctx, p + extra, W - PAD * 2 - 60), PAD + 30, y + 100 + i * 46);
    });
    y += prH;
  }

  // Exercise list: everything if it fits (the image grew for it), else as many as fit + "+N more".
  const rowH = ROW_H;
  y += 44;
  const room = Math.max(0, Math.floor((H - FOOTER - y) / rowH));
  const rows = exs.length > room ? Math.max(0, room - 1) : exs.length;
  ctx.textBaseline = 'middle';
  for (let i = 0; i < rows; i++) {
    const ry = y + i * rowH + rowH / 2;
    const ex = exs[i];
    ctx.font = `600 30px ${BODY}`;
    const detailW = ex.detail ? Math.min(ctx.measureText(ex.detail).width, 380) : 0;
    ctx.fillStyle = TEAL;
    ctx.beginPath();
    ctx.arc(PAD + 8, ry, 7, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = '#fff';
    ctx.font = `500 32px ${BODY}`;
    ctx.fillText(fit(ctx, ex.name, W - PAD * 2 - 40 - detailW - 32), PAD + 34, ry);
    if (ex.detail) {
      ctx.font = `600 30px ${BODY}`;
      ctx.fillStyle = LIME;
      ctx.textAlign = 'right';
      ctx.fillText(fit(ctx, ex.detail, 380), W - PAD, ry);
      ctx.textAlign = 'left';
    }
    if (i < rows - 1) {
      ctx.fillStyle = 'rgba(255,255,255,0.08)';
      ctx.fillRect(PAD + 34, y + (i + 1) * rowH, W - PAD * 2 - 34, 2);
    }
  }
  if (rows < exs.length && card.moreLabel) {
    ctx.fillStyle = 'rgba(255,255,255,0.6)';
    ctx.font = `500 28px ${BODY}`;
    ctx.fillText(card.moreLabel.replace('{0}', exs.length - rows), PAD + 34, y + rows * rowH + rowH / 2);
  }

  // Footer: pulse line across the bottom.
  ctx.save();
  ctx.strokeStyle = 'rgba(200,241,105,0.55)';
  ctx.lineWidth = 5;
  ctx.lineCap = 'round';
  ctx.lineJoin = 'round';
  const fy = H - PAD + 4;
  ctx.beginPath();
  ctx.moveTo(PAD, fy);
  ctx.lineTo(W - PAD - 220, fy);
  ctx.lineTo(W - PAD - 196, fy - 30);
  ctx.lineTo(W - PAD - 172, fy + 36);
  ctx.lineTo(W - PAD - 152, fy - 12);
  ctx.lineTo(W - PAD - 140, fy);
  ctx.lineTo(W - PAD, fy);
  ctx.stroke();
  ctx.restore();

  return new Promise((resolve, reject) =>
    canvas.toBlob(b => (b ? resolve(b) : reject(new Error('toBlob failed'))), 'image/png'));
}

/** The logo (ring + pulse), same geometry as brandMark() in utils.js (64-unit viewBox). */
function drawMark(ctx, x, y, size) {
  const k = size / 64;
  ctx.save();
  ctx.translate(x, y);
  ctx.scale(k, k);
  // Rounded square behind it, like the app icon.
  roundRect(ctx, 0, 0, 64, 64, 16);
  ctx.fillStyle = '#0F766E';
  ctx.fill();
  // Ring with a gap (dasharray 118 20, rotated −60°).
  const r = 22;
  const circ = 2 * Math.PI * r;
  const start = (-60 * Math.PI) / 180;
  ctx.strokeStyle = '#fff';
  ctx.lineWidth = 6;
  ctx.lineCap = 'round';
  ctx.beginPath();
  ctx.arc(32, 32, r, start, start + (118 / circ) * Math.PI * 2);
  ctx.stroke();
  ctx.strokeStyle = LIME;
  ctx.lineWidth = 4.5;
  ctx.lineJoin = 'round';
  ctx.beginPath();
  [[17, 33], [24, 33], [28, 24], [34, 41], [38, 33], [47, 33]].forEach(([px, py], i) =>
    (i ? ctx.lineTo(px, py) : ctx.moveTo(px, py)));
  ctx.stroke();
  ctx.restore();
}

function roundRect(ctx, x, y, w, h, r) {
  ctx.beginPath();
  ctx.moveTo(x + r, y);
  ctx.arcTo(x + w, y, x + w, y + h, r);
  ctx.arcTo(x + w, y + h, x, y + h, r);
  ctx.arcTo(x, y + h, x, y, r);
  ctx.arcTo(x, y, x + w, y, r);
  ctx.closePath();
}

/** Truncates with an ellipsis so the text fits maxW. */
function fit(ctx, text, maxW) {
  if (ctx.measureText(text).width <= maxW) return text;
  let s = text;
  while (s.length > 1 && ctx.measureText(s + '…').width > maxW) s = s.slice(0, -1);
  return s.trimEnd() + '…';
}

/** Word-wraps into at most maxLines lines (the last one truncated). */
function wrap(ctx, text, maxW, maxLines) {
  const words = text.split(/\s+/);
  const lines = [];
  let cur = '';
  for (const w of words) {
    const next = cur ? `${cur} ${w}` : w;
    if (ctx.measureText(next).width <= maxW || !cur) cur = next;
    else { lines.push(cur); cur = w; }
  }
  if (cur) lines.push(cur);
  if (lines.length > maxLines) {
    const head = lines.slice(0, maxLines - 1);
    head.push(fit(ctx, lines.slice(maxLines - 1).join(' '), maxW));
    return head;
  }
  return lines;
}

/**
 * Opens the OS share sheet with the image (iOS/Android), or downloads it where
 * sharing files isn't supported (desktop). Must be called from a tap, with the
 * blob already built, so Safari keeps the user gesture.
 * Returns 'shared' | 'downloaded' | 'cancelled'.
 */
export async function shareImage(blob, filename, title) {
  const file = new File([blob], filename, { type: 'image/png' });
  if (navigator.canShare && navigator.canShare({ files: [file] })) {
    try {
      await navigator.share({ files: [file], title });
      return 'shared';
    } catch (e) {
      if (e && e.name === 'AbortError') return 'cancelled';
      // NotAllowedError etc.: fall through to download.
    }
  }
  const url = URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = filename;
  document.body.appendChild(a);
  a.click();
  a.remove();
  setTimeout(() => URL.revokeObjectURL(url), 10000);
  return 'downloaded';
}
