// FitCycle Account Page — profile, language, logout, user management (Superuser)

import { t, availableLanguages, languageDisplayName, currentLanguage, setLanguage } from '../l10n.js';
import { api } from '../api.js';
import { auth } from '../auth.js';
import { showAlert, showConfirm, getTheme, setTheme, escapeHtml } from '../utils.js';
import { startImport } from './import-history.js';
import { pushSupport, isRestPushOn, enableRestPush, disableRestPush, sendTestPush, getReminder, saveReminder, getWeeklyPush, saveWeeklyPush } from '../push.js';

let allUsers = [];

function restPushHint() {
  const support = pushSupport();
  if (support === 'install') return t('RestPushInstall');
  if (support === 'unsupported') return t('RestPushUnsupported');
  if (Notification.permission === 'denied') return t('RestPushDenied');
  return '';
}

function mountRestPushSetting() {
  const box = document.getElementById('restpush-setting');
  const status = document.getElementById('restpush-status');
  const testBtn = document.getElementById('restpush-test');
  if (!box || !status) return;
  const showHint = (msg, ok = false) => {
    status.textContent = msg || '';
    status.classList.toggle('ok', ok);
    status.style.display = msg ? '' : 'none';
  };
  showHint(restPushHint());

  box.addEventListener('change', async () => {
    box.disabled = true;
    try {
      if (box.checked) {
        const r = await enableRestPush(); // inside the tap: iOS shows the permission prompt
        box.checked = r === 'on';
        showHint(r === 'on' ? t('RestPushOn') : r === 'denied' ? t('RestPushDenied') : restPushHint(), r === 'on');
      } else {
        await disableRestPush();
        showHint('');
      }
    } catch (err) {
      box.checked = false;
      localStorage.setItem('fc_rest_push', 'off');
      showHint(t('ErrorFmt', err.message));
    } finally {
      box.disabled = pushSupport() !== 'ok';
      if (testBtn) testBtn.style.display = box.checked ? '' : 'none';
    }
  });

  testBtn?.addEventListener('click', async () => {
    testBtn.disabled = true;
    try {
      await sendTestPush(`⏰ ${t('RestEnded')}`, t('RestPushTestBody'));
      showHint(t('RestPushTestSent'), true);
    } catch (err) {
      showHint(t('ErrorFmt', err.message));
    } finally {
      testBtn.disabled = false;
    }
  });
}

function mountReminderSetting() {
  const box = document.getElementById('reminder-setting');
  const timeInput = document.getElementById('reminder-time');
  const row = document.getElementById('reminder-time-row');
  const status = document.getElementById('reminder-status');
  if (!box || !timeInput || !status) return;
  const showHint = (msg, ok = false) => {
    status.textContent = msg || '';
    status.classList.toggle('ok', ok);
  };
  const sync = () => { row.style.display = box.checked ? '' : 'none'; };
  if (pushSupport() !== 'ok') showHint(restPushHint());

  getReminder().then(r => {
    box.checked = !!r?.enabled && pushSupport() === 'ok';
    if (r?.time) timeInput.value = r.time;
    sync();
    if (box.checked) showHint(t('ReminderOn', timeInput.value), true);
  }).catch(() => { /* offline: keep defaults */ });

  const save = async () => {
    box.disabled = true;
    timeInput.disabled = true;
    try {
      const time = timeInput.value || '18:00';
      const r = await saveReminder(box.checked, time, currentLanguage());
      box.checked = r === 'on';
      showHint(r === 'on' ? t('ReminderOn', time) : r === 'off' ? '' : r === 'denied' ? t('RestPushDenied') : restPushHint(), r === 'on');
    } catch (err) {
      showHint(t('ErrorFmt', err.message));
    } finally {
      box.disabled = pushSupport() !== 'ok';
      timeInput.disabled = false;
      sync();
    }
  };
  box.addEventListener('change', save); // inside the tap: iOS shows the permission prompt
  timeInput.addEventListener('change', () => { if (box.checked) save(); });
}

function mountWeeklySetting() {
  const box = document.getElementById('weekly-setting');
  const status = document.getElementById('weekly-status');
  if (!box || !status) return;
  const showHint = (msg, ok = false) => {
    status.textContent = msg || '';
    status.classList.toggle('ok', ok);
  };
  if (pushSupport() !== 'ok') showHint(restPushHint());
  getWeeklyPush().then(r => {
    box.checked = !!r?.enabled && pushSupport() === 'ok';
    if (box.checked) showHint(t('WeeklyPushOn'), true);
  }).catch(() => { /* offline */ });
  box.addEventListener('change', async () => { // inside the tap: iOS shows the permission prompt
    box.disabled = true;
    try {
      const r = await saveWeeklyPush(box.checked, currentLanguage());
      box.checked = r === 'on';
      showHint(r === 'on' ? t('WeeklyPushOn') : r === 'off' ? '' : r === 'denied' ? t('RestPushDenied') : restPushHint(), r === 'on');
    } catch (err) {
      showHint(t('ErrorFmt', err.message));
    } finally {
      box.disabled = pushSupport() !== 'ok';
    }
  });
}

export function render() {
  const username = auth.getUsername() || '?';
  const email = auth.getEmail() || '';
  const role = auth.getRole() || '';
  const initial = username.charAt(0).toUpperCase();

  const langOptions = availableLanguages
    .map(l => `<option value="${l}" ${l === currentLanguage() ? 'selected' : ''}>${languageDisplayName(l)}</option>`)
    .join('');

  const currentTheme = getTheme();
  return `
    <div class="page no-tabs">
      <div class="page-content">
        <button id="account-back" class="floating-back-btn">${t('BackToRoutinesBtn')}</button>

        <!-- User info card -->
        <div class="account-header">
          <div class="avatar avatar-lg" style="margin:0 auto 8px">${initial}</div>
          <div class="section-title" id="account-username-display">${username}</div>
          <div class="status-text" id="account-email-display">${email}</div>
          <div class="tag mt-8">${role}</div>
        </div>

        <div class="divider"></div>

        <!-- Edit Profile -->
        <div class="account-section" id="account-profile">
          <div class="account-section-title">${t('EditProfile')}</div>
          <div class="card">
            <div class="form-group">
              <label class="form-label">${t('Username')}</label>
              <input id="profile-username" class="form-input" type="text" value="${username}">
            </div>
            <div class="form-group">
              <label class="form-label">${t('Email')}</label>
              <input id="profile-email" class="form-input" type="email" value="${email}">
            </div>
            <button id="profile-save" class="btn btn-primary btn-block">${t('Save')}</button>
          </div>
        </div>

        <div class="divider"></div>

        <!-- Change Password -->
        <div class="account-section" id="account-password">
          <div class="account-section-title">${t('ChangePassword')}</div>
          <div class="card">
            <div class="form-group">
              <label class="form-label">${t('CurrentPassword')}</label>
              <input id="current-password" class="form-input" type="password">
            </div>
            <div class="form-group">
              <label class="form-label">${t('NewPassword')}</label>
              <input id="new-password-self" class="form-input" type="password">
            </div>
            <button id="password-change-btn" class="btn btn-primary btn-block">${t('ChangePassword')}</button>
          </div>
        </div>

        <div class="divider"></div>

        <!-- Language selector -->
        <div class="account-section">
          <div class="flex items-center gap-8">
            <label style="font-size:15px;font-weight:bold;">${t('Language')}</label>
            <select id="account-lang-select" class="form-input" style="width:150px;font-size:14px;">
              ${langOptions}
            </select>
          </div>
        </div>

        <div class="divider"></div>

        <!-- Theme selector -->
        <div class="account-section">
          <label style="font-size:15px;font-weight:bold;display:block;margin-bottom:8px;">${t('Theme')}</label>
          <div class="theme-toggle" id="theme-toggle">
            <button class="theme-toggle-btn ${currentTheme === 'auto' ? 'active' : ''}" data-theme="auto">${t('ThemeAuto')}</button>
            <button class="theme-toggle-btn ${currentTheme === 'light' ? 'active' : ''}" data-theme="light">${t('ThemeLight')}</button>
            <button class="theme-toggle-btn ${currentTheme === 'dark' ? 'active' : ''}" data-theme="dark">${t('ThemeDark')}</button>
          </div>
        </div>

        <div class="divider"></div>

        <!-- Warm-up sets -->
        <div class="account-section">
          <label class="warmup-setting">
            <input type="checkbox" id="warmup-setting" ${localStorage.getItem('fc_warmups') !== 'off' ? 'checked' : ''}>
            <span>
              <span style="font-size:15px;font-weight:bold;display:block;">${t('WarmupSetting')}</span>
              <span style="font-size:13px;color:var(--text-light);">${t('WarmupSettingDesc')}</span>
            </span>
          </label>
        </div>

        <div class="divider"></div>

        <!-- Rest-over push notification (rings with the phone locked) -->
        <div class="account-section">
          <label class="warmup-setting">
            <input type="checkbox" id="restpush-setting" ${isRestPushOn() ? 'checked' : ''} ${pushSupport() !== 'ok' ? 'disabled' : ''}>
            <span>
              <span style="font-size:15px;font-weight:bold;display:block;">${t('RestPushSetting')}</span>
              <span style="font-size:13px;color:var(--text-light);">${t('RestPushSettingDesc')}</span>
            </span>
          </label>
          <div id="restpush-status" class="restpush-status"></div>
          <button class="btn btn-sm btn-outline" id="restpush-test" style="margin-top:8px;${isRestPushOn() ? '' : 'display:none;'}">${t('RestPushTest')}</button>
        </div>

        <div class="divider"></div>

        <!-- Daily workout reminder (push at a set time on training days) -->
        <div class="account-section">
          <label class="warmup-setting">
            <input type="checkbox" id="reminder-setting" ${pushSupport() !== 'ok' ? 'disabled' : ''}>
            <span>
              <span style="font-size:15px;font-weight:bold;display:block;">${t('ReminderSetting')}</span>
              <span style="font-size:13px;color:var(--text-light);">${t('ReminderSettingDesc')}</span>
            </span>
          </label>
          <div id="reminder-time-row" class="reminder-time-row" style="display:none;">
            <label for="reminder-time">${t('ReminderTime')}</label>
            <input type="time" id="reminder-time" value="18:00" step="300">
          </div>
          <div id="reminder-status" class="restpush-status"></div>
        </div>

        <div class="divider"></div>

        <!-- Weekly summary push (Sunday evening) -->
        <div class="account-section">
          <label class="warmup-setting">
            <input type="checkbox" id="weekly-setting" ${pushSupport() !== 'ok' ? 'disabled' : ''}>
            <span>
              <span style="font-size:15px;font-weight:bold;display:block;">${t('WeeklyPushSetting')}</span>
              <span style="font-size:13px;color:var(--text-light);">${t('WeeklyPushSettingDesc')}</span>
            </span>
          </label>
          <div id="weekly-status" class="restpush-status"></div>
        </div>

        <div class="divider"></div>

        <!-- 2FA -->
        <div class="account-section" id="account-2fa">
          <div class="account-section-title">${t('TwoFactorAuth')}</div>
          <div id="twofa-status" class="card" style="text-align:center;padding:16px;">
            <div class="spinner" style="margin:0 auto;"></div>
          </div>
        </div>

        <div class="divider"></div>

        <!-- Apple Watch (Shortcuts remote control) -->
        <div class="account-section" id="account-watch">
          <div class="account-section-title">⌚ ${t('WatchTitle')}</div>
          <div id="watch-status" class="card" style="padding:16px;">
            <div class="spinner" style="margin:0 auto;"></div>
          </div>
        </div>

        <div class="divider"></div>

        <!-- Export -->
        <div class="account-section">
          <button id="account-export-csv" class="btn btn-outline btn-block" style="color:var(--info);border-color:var(--info);">📥 ${t('ExportCsv')}</button>
          <button id="account-import-csv" class="btn btn-outline btn-block" style="margin-top:8px;">📤 ${t('ImportHistory')}</button>
          <div class="import-hint">${t('ImportHistoryHint')}</div>
        </div>

        <div class="divider"></div>

        <!-- Logout -->
        <div class="account-section">
          <button id="account-logout" class="btn btn-danger btn-block">${t('Logout')}</button>
          <button id="account-logout-all" class="btn btn-outline btn-block" style="margin-top:8px;color:var(--danger);border-color:var(--danger);">${t('LogoutAllDevices')}</button>
        </div>

        <!-- Admin tools (all Superusers) -->
        ${auth.isSuperuser() ? `
        <div class="divider"></div>
        <div class="account-section">
          <div class="account-section-title">${t('AdminPanel')}</div>
          <div style="display:flex;gap:6px;margin-bottom:8px;flex-wrap:wrap;">
            <button id="admin-panel-btn" class="btn btn-outline btn-sm" style="flex:1;min-width:0;font-size:12px;padding:6px 8px;color:var(--primary);border-color:var(--primary);">${t('AdminPanel')}</button>
            <button id="download-db-btn" class="btn btn-outline btn-sm" style="flex:1;min-width:0;font-size:12px;padding:6px 8px;color:var(--warning);border-color:var(--warning);">${t('DownloadDb')}</button>
          </div>
        </div>
        ` : ''}

        <!-- User Management (SuperUserMaster only) -->
        ${auth.isSuperUserMaster() ? `
        <div class="divider"></div>
        <div class="account-section" id="user-management">
          <div class="account-section-title">${t('UserManagement')}</div>
          <div style="margin-bottom:8px;">
            <button id="create-user-btn" class="btn btn-outline btn-sm" style="font-size:12px;padding:6px 12px;">${t('CreateUser')}</button>
          </div>
          <div id="users-list">
            <div class="loading-page"><div class="spinner"></div></div>
          </div>
        </div>
        ` : ''}

        <div id="account-status" class="status-text mt-8"></div>
      </div>
    </div>
  `;
}

export async function mount() {
  // Back button
  document.getElementById('account-back')?.addEventListener('click', () => {
    location.hash = '#home';
  });

  document.getElementById('account-import-csv')?.addEventListener('click', startImport);

  // Export CSV — direct file download via authenticated fetch
  document.getElementById('account-export-csv')?.addEventListener('click', async () => {
    try {
      const token = auth.getAccessToken?.() || localStorage.getItem('auth_access_token');
      const headers = token ? { Authorization: `Bearer ${token}` } : {};
      const res = await fetch('/export/workouts.csv', { headers });
      if (!res.ok) throw new Error(`HTTP ${res.status}`);
      const blob = await res.blob();
      const url = URL.createObjectURL(blob);
      const a = document.createElement('a');
      a.href = url;
      a.download = `fitcycle-workouts-${new Date().toISOString().slice(0, 10)}.csv`;
      document.body.appendChild(a); a.click(); a.remove();
      setTimeout(() => URL.revokeObjectURL(url), 1000);
    } catch (err) {
      showAlert(t('ErrorFmt', err.message || err));
    }
  });

  // Logout
  document.getElementById('account-logout')?.addEventListener('click', async () => {
    await api.logout();
    location.hash = '#login';
  });
  document.getElementById('account-logout-all')?.addEventListener('click', async () => {
    if (!(await showConfirm(t('LogoutAllConfirm')))) return;
    try {
      await api.post('/me/logout-all');
    } catch (err) {
      showAlert(t('ErrorFmt', err.message || err));
      return;
    }
    auth.clear();
    location.hash = '#login';
  });

  // Edit profile save
  document.getElementById('profile-save')?.addEventListener('click', handleProfileSave);

  // Change password
  document.getElementById('password-change-btn')?.addEventListener('click', handlePasswordChange);

  // Theme toggle
  document.getElementById('theme-toggle')?.addEventListener('click', (e) => {
    const btn = e.target.closest('[data-theme]');
    if (!btn) return;
    const mode = btn.dataset.theme;
    setTheme(mode);
    // Update active state
    document.querySelectorAll('.theme-toggle-btn').forEach(b => b.classList.remove('active'));
    btn.classList.add('active');
  });

  document.getElementById('warmup-setting')?.addEventListener('change', (e) => {
    localStorage.setItem('fc_warmups', e.target.checked ? 'on' : 'off');
  });

  mountRestPushSetting();
  mountReminderSetting();
  mountWeeklySetting();

  // Language change
  document.getElementById('account-lang-select')?.addEventListener('change', (e) => {
    const newLang = e.target.value;
    if (newLang === currentLanguage()) return;
    setLanguage(newLang);
    // Rerender the whole app to apply new language
    window.dispatchEvent(new Event('app-rerender'));
  });

  // Superuser: create user
  document.getElementById('create-user-btn')?.addEventListener('click', showCreateUserModal);

  // Superuser: admin panel
  document.getElementById('admin-panel-btn')?.addEventListener('click', () => {
    location.hash = '#admin';
  });

  // Superuser: download database
  document.getElementById('download-db-btn')?.addEventListener('click', async () => {
    const btn = document.getElementById('download-db-btn');
    if (btn) { btn.disabled = true; btn.textContent = t('Downloading'); }
    try {
      await api.downloadBlob('/admin/download-db', 'fitcycle.db');
    } catch (err) {
      await showAlert(t('ErrorFmt', err.message));
    } finally {
      if (btn) { btn.disabled = false; btn.textContent = t('DownloadDb'); }
    }
  });

  // Load current user info from API
  try {
    const me = await api.get('/auth/me');
    if (me) {
      const usernameDisplay = document.getElementById('account-username-display');
      const emailDisplay = document.getElementById('account-email-display');
      const profileUsername = document.getElementById('profile-username');
      const profileEmail = document.getElementById('profile-email');

      if (usernameDisplay) usernameDisplay.textContent = me.username || me.Username || '';
      if (emailDisplay) emailDisplay.textContent = me.email || me.Email || '';
      if (profileUsername) profileUsername.value = me.username || me.Username || '';
      if (profileEmail) profileEmail.value = me.email || me.Email || '';
    }
  } catch (e) {
    /* Use cached data from auth */
  }

  // Load 2FA status
  load2FAStatus();

  // Load Apple Watch connection status
  loadWatchStatus();

  // Load users if SuperUserMaster
  if (auth.isSuperUserMaster()) {
    await loadUsers();
  }
}

export function destroy() {}

// ── Apple Watch ──
// The watch drives the workout through iOS Shortcuts calling /watch/cmd/{action}?k=TOKEN.
// The token is shown only once (server stores its hash) — regenerating revokes the old one.

async function loadWatchStatus() {
  const container = document.getElementById('watch-status');
  if (!container) return;
  let status = null;
  try { status = await api.get('/me/watch'); } catch { /* offline */ }
  const intro = `<p style="font-size:13px;color:var(--text-light);line-height:1.5;margin:0 0 12px;">${t('WatchIntro')}</p>`;
  if (status?.enabled) {
    const last = status.lastUsedAt
      ? t('WatchLastUsed', new Date(status.lastUsedAt).toLocaleString(currentLanguage()))
      : t('WatchNeverUsed');
    container.innerHTML = `
      ${intro}
      <div style="color:var(--success);font-weight:bold;">${t('WatchConnected')}</div>
      <div style="font-size:12px;color:var(--text-muted);margin:2px 0 12px;">${escapeHtml(last)}</div>
      <div style="display:flex;gap:8px;">
        <button id="watch-regen-btn" class="btn btn-outline" style="flex:1;min-width:0;">${t('WatchRegenerate')}</button>
        <button id="watch-off-btn" class="btn btn-outline" style="flex:1;min-width:0;color:var(--danger);border-color:var(--danger);">${t('WatchDisconnect')}</button>
      </div>
    `;
    container.querySelector('#watch-regen-btn')?.addEventListener('click', async () => {
      if (!(await showConfirm(t('WatchRegenerateConfirm')))) return;
      createWatchToken();
    });
    container.querySelector('#watch-off-btn')?.addEventListener('click', async () => {
      if (!(await showConfirm(t('WatchDisconnectConfirm')))) return;
      try { await api.del('/me/watch/token'); } catch (err) { await showAlert(t('ErrorFmt', err.message)); }
      loadWatchStatus();
    });
  } else {
    container.innerHTML = `
      ${intro}
      <button id="watch-connect-btn" class="btn btn-primary btn-block">⌚ ${t('WatchConnect')}</button>
    `;
    container.querySelector('#watch-connect-btn')?.addEventListener('click', createWatchToken);
  }
}

async function createWatchToken() {
  try {
    const res = await api.post('/me/watch/token');
    if (res?.token) showWatchLinksModal(res.token);
  } catch (err) {
    await showAlert(t('ErrorFmt', err.message));
  }
  loadWatchStatus();
}

function showWatchLinksModal(token) {
  const lang = currentLanguage();
  const base = `${location.origin}/watch/cmd`;
  // Timer actions answer JSON so the shortcut can read "rest" and start the watch's own
  // timer; quick actions answer plain text (just "Show Result").
  const actions = [
    { key: 'next', label: t('WatchActNext'), timer: true },
    { key: 'rest', label: t('WatchActRest'), timer: true },
    { key: 'status', label: t('WatchActStatus'), timer: true },
    { key: 'skip', label: t('WatchActSkip') },
    { key: 'prev', label: t('WatchActPrev') },
    { key: 'plus', label: t('WatchActPlus') },
    { key: 'minus', label: t('WatchActMinus') },
  ].map(a => ({ ...a, url: `${base}/${a.key}?k=${encodeURIComponent(token)}&lang=${encodeURIComponent(lang)}${a.timer ? '&format=json' : ''}` }));

  const row = (a, i) => `
    <div style="margin-bottom:10px;">
      <div style="font-size:13px;font-weight:600;margin-bottom:4px;">${escapeHtml(a.label)}</div>
      <div style="display:flex;gap:6px;align-items:stretch;">
        <input class="form-input" readonly value="${escapeHtml(a.url)}" data-watch-url="${i}"
          style="flex:1;min-width:0;font-family:monospace;font-size:11px;padding:6px 8px;">
        <button class="btn btn-outline btn-sm" data-watch-copy="${i}" style="flex:0 0 auto;font-size:12px;padding:6px 10px;">${t('WatchCopy')}</button>
      </div>
    </div>`;
  const timerRows = actions.map((a, i) => a.timer ? row(a, i) : '').join('');
  const quickRows = actions.map((a, i) => a.timer ? '' : row(a, i)).join('');
  const groupTitle = txt => `<div style="font-size:14px;font-weight:700;margin:4px 0 8px;">${txt}</div>`;
  const howTo = steps => `
      <div style="font-size:13px;font-weight:600;margin:4px 0 4px;">${t('WatchHowTo')}</div>
      <ol style="font-size:13px;line-height:1.5;padding-left:20px;margin:0 0 10px;color:var(--text);">
        ${steps.map(s => `<li>${s}</li>`).join('')}
      </ol>`;

  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.innerHTML = `
    <div class="modal-content" style="max-width:420px;max-height:85vh;overflow-y:auto;">
      <div class="modal-header">
        <div class="modal-title">⌚ ${t('WatchLinksTitle')}</div>
        <button class="modal-close" id="modal-close">&times;</button>
      </div>
      <p style="font-size:13px;color:var(--danger);line-height:1.5;margin:0 0 12px;font-weight:500;">${t('WatchLinksOnce')}</p>
      ${groupTitle(t('WatchTimerGroup'))}
      <p style="font-size:12px;color:var(--text-light);line-height:1.5;margin:0 0 10px;">${t('WatchTimerIntro')}</p>
      ${timerRows}
      ${howTo([t('WatchStep1'), t('WatchTimerStep2'), t('WatchTimerStep3'), t('WatchTimerStep4'), t('WatchStep3')])}
      <div class="divider" style="margin:14px 0;"></div>
      ${groupTitle(t('WatchQuickGroup'))}
      ${quickRows}
      ${howTo([t('WatchStep1'), t('WatchStep2'), t('WatchStep3')])}
      <div class="divider" style="margin:14px 0;"></div>
      <p style="font-size:12px;color:var(--text-light);line-height:1.5;margin:0 0 8px;">${t('WatchStep4')}</p>
      <p style="font-size:12px;color:var(--text-light);line-height:1.5;margin:0 0 12px;">${t('WatchStepNote')}</p>
      <button id="watch-links-done" class="btn btn-primary btn-block">${t('OK')}</button>
    </div>
  `;
  document.body.appendChild(overlay);
  bindModalClose(overlay);
  overlay.querySelector('#watch-links-done')?.addEventListener('click', () => overlay.remove());

  overlay.querySelectorAll('[data-watch-copy]').forEach(btn => {
    btn.addEventListener('click', async () => {
      const i = Number(btn.dataset.watchCopy);
      const input = overlay.querySelector(`[data-watch-url="${i}"]`);
      try {
        await navigator.clipboard.writeText(actions[i].url);
      } catch {
        // Older iOS / no clipboard permission: select so the user can copy by hand.
        input?.focus(); input?.select(); input?.setSelectionRange?.(0, 99999);
        try { document.execCommand('copy'); } catch { /* manual copy */ }
      }
      btn.textContent = t('WatchCopied');
      setTimeout(() => { btn.textContent = t('WatchCopy'); }, 1500);
    });
  });
}

// ── 2FA ──

async function load2FAStatus() {
  const container = document.getElementById('twofa-status');
  if (!container) return;

  try {
    const status = await api.get('/me/2fa/status');
    if (status.enabled) {
      container.innerHTML = `
        <div style="color:var(--success);font-weight:bold;margin-bottom:8px;">${t('TwoFAEnabled')}</div>
        <button id="disable-2fa-btn" class="btn btn-outline btn-block" style="color:var(--danger,#dc3545);border-color:var(--danger,#dc3545);">${t('Disable2FA')}</button>
      `;
      container.querySelector('#disable-2fa-btn')?.addEventListener('click', showDisable2FAModal);
    } else {
      container.innerHTML = `
        <div style="color:var(--text-muted);margin-bottom:8px;">${t('TwoFADisabled')}</div>
        <button id="enable-2fa-btn" class="btn btn-primary btn-block">${t('Enable2FA')}</button>
      `;
      container.querySelector('#enable-2fa-btn')?.addEventListener('click', startSetup2FA);
    }
  } catch {
    container.innerHTML = `<div style="color:var(--text-muted);">${t('TwoFADisabled')}</div>`;
  }
}

async function startSetup2FA() {
  const btn = document.getElementById('enable-2fa-btn');
  if (btn) { btn.disabled = true; btn.textContent = t('Loading'); }

  try {
    const setup = await api.post('/me/2fa/setup');
    show2FASetupModal(setup);
  } catch (err) {
    await showAlert(t('ErrorFmt', err.message));
  } finally {
    if (btn) { btn.disabled = false; btn.textContent = t('Enable2FA'); }
  }
}

function show2FASetupModal(setup) {
  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.innerHTML = `
    <div class="modal-content" style="max-width:380px;">
      <div class="modal-header">
        <div class="modal-title">${t('Enable2FA')}</div>
        <button class="modal-close" id="modal-close">&times;</button>
      </div>
      <p style="font-size:13px;color:var(--text-light);line-height:1.5;margin:0 0 12px;">${t('ScanQRCode')}</p>
      <div id="qrcode-container" style="display:flex;justify-content:center;margin:12px 0;"></div>
      <p style="font-size:12px;color:var(--text-muted);margin:8px 0 4px;">${t('ManualEntry')}</p>
      <div style="background:var(--surface-2);padding:8px 12px;border-radius:6px;font-family:monospace;font-size:14px;word-break:break-all;text-align:center;user-select:all;cursor:pointer;" id="manual-secret" title="Click to copy">${setup.secret}</div>
      <div class="divider" style="margin:16px 0;"></div>
      <p style="font-size:13px;color:var(--text-light);margin:0 0 8px;">${t('EnterCodeFromApp')}</p>
      <input id="setup-2fa-code" class="form-input" type="text" inputmode="numeric" pattern="[0-9]*" maxlength="6" placeholder="000000" style="text-align:center;font-size:20px;letter-spacing:4px;">
      <div id="setup-2fa-error" style="color:var(--danger,#dc3545);font-size:13px;margin-top:4px;display:none;"></div>
      <button id="setup-2fa-confirm" class="btn btn-primary btn-block" style="margin-top:12px;">${t('Verify')}</button>
    </div>
  `;

  document.body.appendChild(overlay);
  bindModalClose(overlay);

  // Generate QR code
  const qrContainer = overlay.querySelector('#qrcode-container');
  if (qrContainer && typeof QRCode !== 'undefined') {
    new QRCode(qrContainer, {
      text: setup.otpAuthUri,
      width: 200,
      height: 200,
      correctLevel: QRCode.CorrectLevel.M
    });
  }

  // Copy secret on click
  overlay.querySelector('#manual-secret')?.addEventListener('click', () => {
    navigator.clipboard?.writeText(setup.secret);
    const el = overlay.querySelector('#manual-secret');
    if (el) { const orig = el.textContent; el.textContent = t('CopiedToClipboard'); setTimeout(() => el.textContent = orig, 1500); }
  });

  const codeInput = overlay.querySelector('#setup-2fa-code');
  codeInput?.focus();
  codeInput?.addEventListener('keydown', e => { if (e.key === 'Enter') confirmSetup2FA(overlay); });
  overlay.querySelector('#setup-2fa-confirm')?.addEventListener('click', () => confirmSetup2FA(overlay));
}

async function confirmSetup2FA(overlay) {
  const code = overlay.querySelector('#setup-2fa-code')?.value?.trim();
  const errEl = overlay.querySelector('#setup-2fa-error');
  const btn = overlay.querySelector('#setup-2fa-confirm');
  if (!code) return;

  if (btn) { btn.disabled = true; btn.textContent = t('Loading'); }

  try {
    const result = await api.post('/me/2fa/confirm', { code });
    overlay.remove();
    showRecoveryCodesModal(result.recoveryCodes);
    load2FAStatus();
  } catch (err) {
    if (errEl) { errEl.textContent = err.message || t('InvalidCode'); errEl.style.display = 'block'; }
    if (btn) { btn.disabled = false; btn.textContent = t('Verify'); }
  }
}

function showRecoveryCodesModal(codes) {
  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.innerHTML = `
    <div class="modal-content" style="max-width:380px;">
      <div class="modal-header">
        <div class="modal-title">${t('RecoveryCodes')}</div>
      </div>
      <p style="font-size:13px;color:var(--danger);line-height:1.5;margin:0 0 12px;font-weight:500;">${t('RecoveryCodesWarning')}</p>
      <div style="background:var(--surface-2);padding:12px;border-radius:8px;font-family:monospace;font-size:15px;line-height:2;text-align:center;user-select:all;">
        ${codes.join('<br>')}
      </div>
      <button id="copy-recovery-codes" class="btn btn-outline btn-block" style="margin-top:12px;">${t('Copy')}</button>
      <button id="recovery-codes-done" class="btn btn-primary btn-block" style="margin-top:8px;">${t('OK')}</button>
    </div>
  `;

  document.body.appendChild(overlay);

  overlay.querySelector('#copy-recovery-codes')?.addEventListener('click', () => {
    navigator.clipboard?.writeText(codes.join('\n'));
    const btn = overlay.querySelector('#copy-recovery-codes');
    if (btn) { btn.textContent = t('CopiedToClipboard'); setTimeout(() => btn.textContent = t('Copy'), 1500); }
  });

  overlay.querySelector('#recovery-codes-done')?.addEventListener('click', () => overlay.remove());
}

function showDisable2FAModal() {
  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.innerHTML = `
    <div class="modal-content" style="max-width:340px;text-align:center;">
      <div class="modal-header">
        <div class="modal-title">${t('Disable2FA')}</div>
        <button class="modal-close" id="modal-close">&times;</button>
      </div>
      <p style="font-size:13px;color:var(--text-light);margin:0 0 12px;">${t('EnterPasswordToDisable')}</p>
      <input id="disable-2fa-password" class="form-input" type="password" placeholder="${t('Password')}">
      <div id="disable-2fa-error" style="color:var(--danger,#dc3545);font-size:13px;margin-top:4px;display:none;"></div>
      <button id="disable-2fa-confirm" class="btn btn-danger btn-block" style="margin-top:12px;">${t('Disable2FA')}</button>
    </div>
  `;

  document.body.appendChild(overlay);
  bindModalClose(overlay);

  const pwInput = overlay.querySelector('#disable-2fa-password');
  pwInput?.focus();
  pwInput?.addEventListener('keydown', e => {
    if (e.key === 'Enter') disableConfirm(overlay);
  });
  overlay.querySelector('#disable-2fa-confirm')?.addEventListener('click', () => disableConfirm(overlay));
}

async function disableConfirm(overlay) {
  const password = overlay.querySelector('#disable-2fa-password')?.value;
  const errEl = overlay.querySelector('#disable-2fa-error');
  const btn = overlay.querySelector('#disable-2fa-confirm');
  if (!password) return;

  if (btn) { btn.disabled = true; btn.textContent = t('Loading'); }

  try {
    await api.post('/me/2fa/disable', { password });
    overlay.remove();
    load2FAStatus();
  } catch (err) {
    if (errEl) { errEl.textContent = err.message || t('UnknownError'); errEl.style.display = 'block'; }
    if (btn) { btn.disabled = false; btn.textContent = t('Disable2FA'); }
  }
}

// ── Edit Profile ──

async function handleProfileSave() {
  const btn = document.getElementById('profile-save');
  const statusEl = document.getElementById('account-status');
  const username = document.getElementById('profile-username')?.value?.trim();
  const email = document.getElementById('profile-email')?.value?.trim();

  if (!username) return;

  if (btn) { btn.disabled = true; btn.textContent = t('Updating'); }

  try {
    const result = await api.put('/me/profile', { username, email });

    // Update local storage
    localStorage.setItem('auth_username', username);
    localStorage.setItem('auth_email', email || '');

    // Update display
    const usernameDisplay = document.getElementById('account-username-display');
    if (usernameDisplay) usernameDisplay.textContent = username;
    const emailDisplay = document.getElementById('account-email-display');
    if (emailDisplay) emailDisplay.textContent = email || '';

    if (statusEl) statusEl.textContent = t('ProfileUpdated');
    if (btn) { btn.textContent = t('ProfileUpdated'); }
    setTimeout(() => {
      if (btn) { btn.textContent = t('Save'); btn.disabled = false; }
      if (statusEl) statusEl.textContent = '';
    }, 2000);
  } catch (err) {
    if (statusEl) statusEl.textContent = t('ErrorFmt', err.message);
    if (btn) { btn.textContent = t('Save'); btn.disabled = false; }
  }
}

// ── Change Password ──

async function handlePasswordChange() {
  const btn = document.getElementById('password-change-btn');
  const statusEl = document.getElementById('account-status');
  const currentPassword = document.getElementById('current-password')?.value;
  const newPassword = document.getElementById('new-password-self')?.value;

  if (!currentPassword || !newPassword) return;

  if (btn) { btn.disabled = true; btn.textContent = t('Updating'); }

  try {
    const result = await api.put('/me/password', { currentPassword, newPassword });
    // Changing the password closes every session; the server hands this device a new one.
    if (result?.accessToken) auth.store(result);

    // Clear inputs
    const curPwEl = document.getElementById('current-password');
    const newPwEl = document.getElementById('new-password-self');
    if (curPwEl) curPwEl.value = '';
    if (newPwEl) newPwEl.value = '';

    if (statusEl) statusEl.textContent = t('PasswordChanged');
    if (btn) { btn.textContent = t('PasswordChanged'); }
    setTimeout(() => {
      if (btn) { btn.textContent = t('ChangePassword'); btn.disabled = false; }
      if (statusEl) statusEl.textContent = '';
    }, 2000);
  } catch (err) {
    if (statusEl) statusEl.textContent = t('ErrorFmt', err.message);
    if (btn) { btn.textContent = t('ChangePassword'); btn.disabled = false; }
  }
}

// ── User Management ──

async function loadUsers() {
  const container = document.getElementById('users-list');
  if (!container) return;

  try {
    allUsers = await api.get('/users');
    renderUsers(container);
  } catch (err) {
    container.innerHTML = `<div class="status-text">${t('ErrorFmt', err.message)}</div>`;
  }
}

function renderUsers(container) {
  if (!allUsers || allUsers.length === 0) {
    container.innerHTML = '';
    return;
  }

  container.innerHTML = allUsers.map(u => {
    const uName = u.username || u.Username || '?';
    const uEmail = u.email || u.Email || '';
    const uRole = u.role || u.Role || '';
    const uId = u.id || u.Id;
    const initial = uName.charAt(0).toUpperCase();

    const uActive = u.isActive ?? u.IsActive ?? true;
    const statusDot = `<span style="display:inline-block;width:8px;height:8px;border-radius:50%;background:${uActive ? '#28a745' : '#ff8c00'};margin-right:4px;vertical-align:middle;" title="${uActive ? t('Active') : t('Inactive')}"></span>`;

    return `
      <div class="user-row">
        <div class="avatar avatar-sm">${initial}</div>
        <div class="user-row-info">
          <div class="user-row-name">${statusDot}${uName} <span class="tag tag-sm">${uRole}</span></div>
          <div class="user-row-email">${uEmail}</div>
        </div>
        <div class="user-row-actions" style="flex-wrap:wrap;gap:2px;">
          <button class="btn btn-sm btn-ghost" style="color:var(--primary);font-size:11px;padding:4px 6px;" data-login-as="${uId}" data-username="${uName}">${t('LoginAs')}</button>
          <button class="btn btn-sm btn-ghost" style="font-size:11px;padding:4px 6px;" data-edit-user="${uId}">${t('Edit')}</button>
          <button class="btn btn-sm btn-ghost" style="color:var(--danger,#dc3545);font-size:11px;padding:4px 6px;" data-delete-user="${uId}" data-username="${uName}">${t('DeleteUserBtn')}</button>
        </div>
      </div>
    `;
  }).join('');

  // Edit user
  container.querySelectorAll('[data-edit-user]').forEach(btn => {
    btn.addEventListener('click', (e) => {
      const userId = parseInt(e.currentTarget.dataset.editUser);
      const user = allUsers.find(u => (u.id || u.Id) === userId);
      if (user) showEditUserModal(user);
    });
  });

  // Delete user
  container.querySelectorAll('[data-delete-user]').forEach(btn => {
    btn.addEventListener('click', async (e) => {
      const userId = parseInt(e.currentTarget.dataset.deleteUser);
      const username = e.currentTarget.dataset.username;
      if (!await showConfirm(t('ConfirmDeleteUser', username))) return;

      const statusEl = document.getElementById('account-status');
      try {
        if (statusEl) statusEl.textContent = t('DeletingUser');
        await api.del(`/users/${userId}`);
        if (statusEl) statusEl.textContent = t('UserDeleted');
        await loadUsers();
      } catch (err) {
        if (statusEl) statusEl.textContent = t('ErrorFmt', err.message);
      }
    });
  });

  // Login as user (impersonate)
  container.querySelectorAll('[data-login-as]').forEach(btn => {
    btn.addEventListener('click', async (e) => {
      const userId = parseInt(e.currentTarget.dataset.loginAs);
      const username = e.currentTarget.dataset.username;
      if (!await showConfirm(t('ConfirmLoginAs', username))) return;

      try {
        const result = await api.post(`/auth/impersonate/${userId}`);
        auth.store(result);
        location.hash = '#home';
        location.reload();
      } catch (err) {
        await showAlert(t('ErrorFmt', err.message));
      }
    });
  });
}

// ── Create User Modal ──

function showCreateUserModal() {
  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.innerHTML = `
    <div class="modal-content">
      <div class="modal-header">
        <div class="modal-title">${t('CreateUserTitle')}</div>
        <button class="modal-close" id="modal-close">&times;</button>
      </div>
      <div class="form-group">
        <label class="form-label">${t('Username')}</label>
        <input id="new-username" class="form-input" type="text">
      </div>
      <div class="form-group">
        <label class="form-label">${t('Email')}</label>
        <input id="new-email" class="form-input" type="email">
      </div>
      <div class="form-group">
        <label class="form-label">${t('Password')}</label>
        <input id="new-password" class="form-input" type="password">
      </div>
      <div class="form-group">
        <label class="form-label">${t('SelectRole')}</label>
        <select id="new-role" class="form-input">
          <option value="Standard">Standard</option>
          <option value="Admin">Admin</option>
          <option value="Superuser">Superuser</option>
          <option value="SuperUserMaster">SuperUserMaster</option>
        </select>
      </div>
      <button id="create-user-submit" class="btn btn-primary btn-block">${t('Create')}</button>
    </div>
  `;

  document.body.appendChild(overlay);
  bindModalClose(overlay);

  overlay.querySelector('#create-user-submit')?.addEventListener('click', async () => {
    const username = overlay.querySelector('#new-username')?.value?.trim();
    const email = overlay.querySelector('#new-email')?.value?.trim();
    const password = overlay.querySelector('#new-password')?.value;
    const role = overlay.querySelector('#new-role')?.value;
    const statusEl = document.getElementById('account-status');

    if (!username || !password) return;

    try {
      if (statusEl) statusEl.textContent = t('CreatingUser');
      await api.post('/users', { username, email, password, role });
      overlay.remove();
      if (statusEl) statusEl.textContent = t('UserCreated');
      await loadUsers();
    } catch (err) {
      if (statusEl) statusEl.textContent = t('ErrorFmt', err.message);
    }
  });
}

// ── Edit User Modal ──

function showEditUserModal(user) {
  const uName = user.username || user.Username || '';
  const uEmail = user.email || user.Email || '';
  const uRole = user.role || user.Role || '';
  const uId = user.id || user.Id;
  const uActive = user.isActive ?? user.IsActive ?? true;

  const overlay = document.createElement('div');
  overlay.className = 'modal-overlay modal-centered';
  overlay.innerHTML = `
    <div class="modal-content">
      <div class="modal-header">
        <div class="modal-title">${t('EditUserTitle')}</div>
        <button class="modal-close" id="modal-close">&times;</button>
      </div>
      <div class="form-group">
        <label class="form-label">${t('Username')}</label>
        <input id="edit-username" class="form-input" type="text" value="${uName}">
      </div>
      <div class="form-group">
        <label class="form-label">${t('Email')}</label>
        <input id="edit-email" class="form-input" type="email" value="${uEmail}">
      </div>
      <div class="form-group">
        <label class="form-label">${t('SelectRole')}</label>
        <select id="edit-role" class="form-input">
          <option value="Standard" ${uRole === 'Standard' ? 'selected' : ''}>Standard</option>
          <option value="Admin" ${uRole === 'Admin' ? 'selected' : ''}>Admin</option>
          <option value="Superuser" ${uRole === 'Superuser' ? 'selected' : ''}>Superuser</option>
          <option value="SuperUserMaster" ${uRole === 'SuperUserMaster' ? 'selected' : ''}>SuperUserMaster</option>
        </select>
      </div>
      <div class="form-group" style="margin-top:12px;">
        <label style="display:flex;align-items:center;gap:8px;cursor:pointer;">
          <input id="edit-active" type="checkbox" ${uActive ? 'checked' : ''}>
          <span class="form-label" style="margin:0;">${t('Active')}</span>
        </label>
      </div>
      <div class="divider" style="margin:12px 0;"></div>
      <div class="form-group">
        <label class="form-label">${t('ChangePassword')}</label>
        <input id="edit-password" class="form-input" type="password" placeholder="${t('PasswordMinLength')}">
        <div class="form-hint" style="font-size:11px;margin-top:4px;">${t('LeaveEmptyNoChange')}</div>
      </div>
      <button id="edit-user-submit" class="btn btn-primary btn-block">${t('Save')}</button>
    </div>
  `;

  document.body.appendChild(overlay);
  bindModalClose(overlay);

  overlay.querySelector('#edit-user-submit')?.addEventListener('click', async () => {
    const username = overlay.querySelector('#edit-username')?.value?.trim();
    const email = overlay.querySelector('#edit-email')?.value?.trim();
    const role = overlay.querySelector('#edit-role')?.value;
    const isActive = overlay.querySelector('#edit-active')?.checked;
    const newPw = overlay.querySelector('#edit-password')?.value;
    const statusEl = document.getElementById('account-status');

    if (!username) return;

    try {
      if (statusEl) statusEl.textContent = t('UpdatingUser');
      await api.put(`/users/${uId}`, {
        username: username !== uName ? username : undefined,
        email: email !== uEmail ? email : undefined,
        role: role !== uRole ? role : undefined,
        isActive: isActive !== uActive ? isActive : undefined,
      });

      // Change password if provided
      if (newPw && newPw.length > 0) {
        await api.put(`/users/${uId}/password`, { newPassword: newPw });
      }

      overlay.remove();
      if (statusEl) statusEl.textContent = t('UserUpdated');
      await loadUsers();
    } catch (err) {
      if (statusEl) statusEl.textContent = t('ErrorFmt', err.message);
    }
  });
}

// ── Modal Helper ──

function bindModalClose(overlay) {
  overlay.querySelector('#modal-close')?.addEventListener('click', () => overlay.remove());
  overlay.addEventListener('click', (e) => {
    if (e.target === overlay) overlay.remove();
  });
}
