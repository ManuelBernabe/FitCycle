// FitCycle Home Page — "Today" card (what to train now, one tap to start) + quick stats + shortcuts

import { t, dayName, muscleGroup, exerciseName as exTranslate } from '../l10n.js';
import { getResumableWorkout, discardResumableWorkout, resumeHash } from './workout.js';
import { showConfirm, escapeHtml, skeleton, brandMark } from '../utils.js';
import { icon as lineIcon } from '../icons.js';
import { api } from '../api.js';
import { auth } from '../auth.js';
import { calculateStreak, envTag, checkStreakMilestone } from '../utils.js';
import { APP_VERSION } from '../version.js';
import { mountGoals, destroyGoals } from './goals.js';
import { mountPlateaus } from './plateaus.js';
import { mountDeloadToggle } from '../deload.js';
import { mountWeekCard } from './week.js';

// Small line icons (stroke = currentColor) so they follow the theme, unlike emoji.
const ICONS = {
  routines: '<path d="M8 6h13M8 12h13M8 18h13"/><circle cx="3.5" cy="6" r="1"/><circle cx="3.5" cy="12" r="1"/><circle cx="3.5" cy="18" r="1"/>',
  stats: '<path d="M3 3v18h18"/><path d="M7 15l4-4 3 3 5-6"/>',
  calendar: '<rect x="3" y="4" width="18" height="17" rx="2"/><path d="M16 2v4M8 2v4M3 10h18"/>',
  guide: '<path d="M4 19.5A2.5 2.5 0 0 1 6.5 17H20V3H6.5A2.5 2.5 0 0 0 4 5.5z"/><path d="M4 19.5V21h16"/>',
};
const icon = (name) => `<svg class="home-quick-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${ICONS[name]}</svg>`;

export function render() {
  const username = auth.getUsername() || '?';
  const resume = getResumableWorkout();

  return `
    <div class="page no-tabs home-page">
      <div class="home-hero">
        <div class="home-logo">${brandMark()}</div>
        <div class="home-app-name">FitCycle${envTag()} <span class="home-version">v${APP_VERSION}</span></div>
        <div class="home-greeting">${t('Welcome', username)}</div>
      </div>
      <div class="page-content home-content">
        ${resume ? `
        <button id="home-resume-workout" class="btn btn-block btn-lg home-main-btn home-resume-btn">
          <span>&#9654; ${t('ResumeWorkout')}</span>
          <span class="home-resume-detail">${t('ResumeWorkoutDetail', resume.free ? t('FreeWorkout') : dayName(resume.dayNum), resume.exerciseIndex + 1, resume.set + 1)}</span>
        </button>
        <button id="home-discard-workout" class="btn btn-block home-discard-btn">${t('DiscardWorkout')}</button>` : ''}

        <div id="home-today" class="today-card">${skeleton('row')}</div>

        <div id="home-deload" class="deload-wrap"></div>

        <div id="home-week" class="week-card"></div>

        <div id="home-plateaus" class="plateau-card"></div>

        <div id="home-goals" class="goals-card"></div>

        <div id="home-stats" class="home-stats-grid">
          <div class="home-stat-card">
            <div class="home-stat-value" id="home-total-workouts">-</div>
            <div class="home-stat-label">${t('Workouts')}</div>
          </div>
          <div class="home-stat-card">
            <div class="home-stat-value" id="home-streak">-</div>
            <div class="home-stat-label">${t('Streak')}</div>
          </div>
          <div class="home-stat-card">
            <div class="home-stat-value" id="home-last-workout">-</div>
            <div class="home-stat-label">${t('LastWorkout')}</div>
          </div>
        </div>

        <div class="home-quick-grid">
          <button class="home-quick" data-go="#routines">${icon('routines')}<span>${t('QuickRoutines')}</span></button>
          <button class="home-quick" data-go="#stats">${icon('stats')}<span>${t('QuickStats')}</span></button>
          <button class="home-quick" data-go="#calendar">${icon('calendar')}<span>${t('CalendarTitle')}</span></button>
          <button class="home-quick" data-go="#tutorial">${icon('guide')}<span>${t('QuickGuide')}</span></button>
        </div>
      </div>
    </div>
  `;
}

export async function mount() {
  document.getElementById('home-resume-workout')?.addEventListener('click', () => {
    const r = getResumableWorkout();
    location.hash = resumeHash(r);
  });
  document.getElementById('home-discard-workout')?.addEventListener('click', async () => {
    if (!(await showConfirm(t('DiscardWorkoutConfirm')))) return;
    discardResumableWorkout();
    window.dispatchEvent(new Event('app-rerender'));
  });
  document.querySelectorAll('.home-quick[data-go]').forEach(btn =>
    btn.addEventListener('click', () => { location.hash = btn.dataset.go; }));
  document.getElementById('home-today')?.addEventListener('click', (e) => {
    const btn = e.target.closest('[data-go]');
    if (btn) location.hash = btn.dataset.go;
  });

  const goalsEl = document.getElementById('home-goals');
  if (goalsEl) mountGoals(goalsEl);
  mountPlateaus(document.getElementById('home-plateaus'));
  mountWeekCard(document.getElementById('home-week'));

  // Each block loads on its own: a failing stats call must not hide today's workout.
  const routinesP = api.get('/routines').catch(() => null);
  const workoutsP = api.get('/workouts').catch(() => null);

  const [routines, workouts] = await Promise.all([routinesP, workoutsP]);
  renderToday(routines, workouts || []);
  // Deload toggle under Today, only once there's a routine to lighten.
  if (dayList(routines || []).some(d => exercisesOf(d).length > 0)) {
    mountDeloadToggle(document.getElementById('home-deload'), { compact: false });
  }
  renderQuickStats(workouts);

  try {
    const stats = await api.get('/workouts/stats');
    const totalEl = document.getElementById('home-total-workouts');
    if (totalEl && stats) totalEl.textContent = stats.totalWorkouts || 0;
  } catch { /* stats are optional */ }
}

export function destroy() {
  destroyGoals();
}

// ── Today card ──

function dayList(routines) {
  return routines?.days || routines?.Days || (Array.isArray(routines) ? routines : []);
}

function exercisesOf(day) {
  return day?.exercises || day?.Exercises || [];
}

function groupsOf(day) {
  return (day?.muscleGroups || day?.MuscleGroups || []).map(g => muscleGroup(g.name || g.Name));
}

function setCount(e) {
  try {
    const details = JSON.parse(e.setDetails || e.SetDetails || '');
    if (Array.isArray(details) && details.length) return details.length;
  } catch { /* plain sets */ }
  return e.sets || e.Sets || 0;
}

function sameLocalDay(a, b) {
  return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate();
}

function renderToday(routines, workouts) {
  const el = document.getElementById('home-today');
  if (!el) return;
  if (!routines) {
    // Offline with nothing cached, or the call failed: fall back to the routines page.
    el.innerHTML = `
      <div class="today-label">${t('Today')} · ${dayName(new Date().getDay())}</div>
      <button class="btn btn-primary btn-block btn-lg home-main-btn" data-go="#routines">${t('GoToRoutines')}</button>`;
    return;
  }

  const now = new Date();
  const todayNum = now.getDay();
  const days = dayList(routines);
  const byNum = (n) => days.find(d => (d.day ?? d.Day) === n);
  const today = byNum(todayNum);
  const exercises = exercisesOf(today);
  const resume = getResumableWorkout();

  if (!days.some(d => exercisesOf(d).length > 0)) {
    el.innerHTML = `
      <div class="today-label">${t('Today')} · ${dayName(todayNum)}</div>
      <div class="today-title">${t('TodayNoRoutine')}</div>
      <button class="btn btn-primary btn-block btn-lg home-main-btn" data-go="#routines">${t('TodayCreateRoutine')}</button>
      <button class="btn btn-outline btn-block today-secondary" data-go="#workout/free">+ ${t('FreeWorkoutBtn')}</button>`;
    return;
  }

  if (exercises.length === 0) {
    // Rest day: point at the next training day.
    let next = null;
    for (let i = 1; i <= 7 && !next; i++) {
      const n = (todayNum + i) % 7;
      if (exercisesOf(byNum(n)).length > 0) next = n;
    }
    const nextGroups = next !== null ? groupsOf(byNum(next)) : [];
    el.innerHTML = `
      <div class="today-label">${t('Today')} · ${dayName(todayNum)}</div>
      <div class="today-title">&#128564; ${t('TodayRestDay')}</div>
      ${next !== null ? `<div class="today-meta">${t('TodayNext', `<strong>${dayName(next)}</strong>${nextGroups.length ? ' — ' + escapeHtml(nextGroups.join(' · ')) : ''}`)}</div>` : ''}
      <button class="btn btn-primary btn-block btn-lg home-main-btn" data-go="#workout/free">+ ${t('FreeWorkoutBtn')}</button>
      <button class="btn btn-outline btn-block today-secondary" data-go="#routines">${t('ViewRoutine')}</button>`;
    return;
  }

  const groups = groupsOf(today);
  const totalSets = exercises.reduce((sum, e) => sum + setCount(e), 0);
  const doneToday = workouts.some(w => {
    const at = new Date(w.completedAt || w.CompletedAt);
    return !isNaN(at) && sameLocalDay(at, now) && (w.day ?? w.Day) === todayNum;
  });
  const shown = exercises.slice(0, 4).map(e =>
    `<li><span>${escapeHtml(exTranslate(e.exerciseName || e.ExerciseName || e.name || ''))}</span><span class="today-sets">${setCount(e)}&times;</span></li>`).join('');
  const more = exercises.length > 4 ? `<li class="today-more">${t('TodayMore', exercises.length - 4)}</li>` : '';

  const cardio = today.cardioType || today.CardioType || '';
  const cardioMin = today.cardioMinutes || today.CardioMinutes || 0;
  const abs = today.absExercise || today.AbsExercise || '';
  const extras = [
    cardio && cardioMin > 0 ? `&#127939; ${escapeHtml(cardio)} ${cardioMin}${t('MinUnit')}` : '',
    abs ? `${lineIcon('abs')} ${escapeHtml(abs)}` : '',
  ].filter(Boolean).map(x => `<span class="today-chip">${x}</span>`).join('');

  // An unfinished workout for today is already offered by the Resume button above.
  const resumingToday = resume && !resume.free && resume.dayNum === todayNum;
  const action = resumingToday ? ''
    : doneToday
      ? `<button class="btn btn-outline btn-block today-secondary" data-go="#workout/${todayNum}">${t('TodayAgain')}</button>`
      : `<button class="btn btn-primary btn-block btn-lg home-main-btn today-start" data-go="#workout/${todayNum}">&#9654; ${t('TodayStart')}</button>`;

  el.innerHTML = `
    <div class="today-head">
      <div class="today-label">${t('Today')} · ${dayName(todayNum)}</div>
      ${doneToday ? `<span class="today-done">&#10003; ${t('TodayDone')}</span>` : ''}
    </div>
    <div class="today-title">${escapeHtml(groups.join(' · ')) || dayName(todayNum)}</div>
    <div class="today-meta">${t('TodayMeta', exercises.length, totalSets)}</div>
    <ul class="today-list">${shown}${more}</ul>
    ${extras ? `<div class="today-chips">${extras}</div>` : ''}
    ${action}
    <button type="button" class="today-free-link" data-go="#workout/free">${t('FreeWorkoutLink')}</button>`;
}

function renderQuickStats(workouts) {
  const streakEl = document.getElementById('home-streak');
  const lastEl = document.getElementById('home-last-workout');
  if (!workouts || workouts.length === 0) {
    if (streakEl) streakEl.textContent = workouts ? '0' : '-';
    if (lastEl) lastEl.textContent = '-';
    return;
  }
  if (streakEl) {
    const streak = calculateStreak(workouts);
    streakEl.textContent = streak;
    checkStreakMilestone(streak); // celebration modal once per milestone crossed
  }
  if (lastEl) {
    const lastDate = new Date(workouts[0].completedAt || workouts[0].CompletedAt);
    const diffDays = Math.floor((new Date() - lastDate) / 86400000);
    lastEl.textContent = diffDays === 0 ? t('Today') : diffDays === 1 ? t('Yesterday') : `${diffDays}d`;
  }
}
