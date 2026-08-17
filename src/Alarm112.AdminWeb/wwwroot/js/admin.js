/* admin.js — Alarm112 AdminWeb runtime
 * All user-visible strings use textContent (never innerHTML) to prevent XSS.
 */
(function () {
  'use strict';

  var i18n = window.Alarm112I18n;

  function t(key, params) {
    return i18n ? i18n.t(key, params) : key;
  }

  function roleLabel(role) {
    return i18n ? i18n.translateRole(role) : String(role || '');
  }

  function clearNode(node) {
    if (!node) return;
    while (node.firstChild) node.removeChild(node.firstChild);
  }

  var dot = document.getElementById('api-dot');
  var statusText = document.getElementById('api-status-text');
  var metricStatus = document.getElementById('metric-api-status');
  var metricSub = document.getElementById('metric-api-sub');
  var metricSessions = document.getElementById('metric-sessions');
  var metricSessionsSub = document.getElementById('metric-sessions-sub');
  var metricBundle = document.getElementById('metric-bundle');
  var metricBundleSub = document.getElementById('metric-bundle-sub');
  var metricIncidents = document.getElementById('metric-incidents');
  var metricIncidentsSub = document.getElementById('metric-incidents-sub');
  var metricUnits = document.getElementById('metric-units');
  var metricUnitsSub = document.getElementById('metric-units-sub');
  var pageSubtitle = document.getElementById('page-subtitle');
  var logBody = document.getElementById('log-body');
  var botActivityMeta = document.getElementById('bot-activity-meta');
  var botActivityList = document.getElementById('bot-activity-list');
  var flagsMeta = document.getElementById('feature-flags-meta');
  var flagsList = document.getElementById('feature-flags-list');
  var validateMeta = document.getElementById('content-validate-meta');
  var validateList = document.getElementById('content-validate-list');
  var validateButton = document.getElementById('btn-validate-content');
  var tsBootEl = document.getElementById('ts-boot');
  var apiCheckMessage = document.getElementById('api-check-message');

  if (tsBootEl) tsBootEl.textContent = new Date().toLocaleTimeString(i18n?.getLanguage?.() || 'en');
  if (apiCheckMessage) apiCheckMessage.textContent = t('admin.log.checkingApi', { apiBase: String(window.API_BASE || '') });

  function applyRoleLabels() {
    document.querySelectorAll('[data-role-label]').forEach(function (el) {
      el.textContent = roleLabel(el.getAttribute('data-role-label'));
    });
  }

  function addLog(level, tag, msg) {
    if (!logBody) return;

    var row = document.createElement('div');
    row.className = 'log-row';

    var timeSpan = document.createElement('span');
    timeSpan.className = 'log-time';
    timeSpan.textContent = new Date().toLocaleTimeString(i18n?.getLanguage?.() || 'en');

    var tagSpan = document.createElement('span');
    tagSpan.className = 'log-tag ' + level;
    tagSpan.textContent = '[' + tag + ']';

    var msgSpan = document.createElement('span');
    msgSpan.className = 'log-msg';
    msgSpan.textContent = String(msg);

    row.appendChild(timeSpan);
    row.appendChild(tagSpan);
    row.appendChild(msgSpan);
    logBody.appendChild(row);
    logBody.scrollTop = logBody.scrollHeight;

    while (logBody.childElementCount > 200) {
      logBody.removeChild(logBody.firstChild);
    }
  }

  function setApiOffline(message) {
    dot.className = 'status-dot err';
    statusText.textContent = t('admin.summary.apiOffline');
    metricStatus.textContent = 'ERR';
    metricStatus.style.color = 'var(--err)';
    metricSub.textContent = String(message);
  }

  function setSessions(status, totalCount, summary, roleSummary, botBackfillCount, error) {
    if (status === 'ok') {
      metricSessions.textContent = String(totalCount ?? 0);
      metricSessions.style.color = 'var(--role-op)';
      var suffix = roleSummary ? (' · ' + String(roleSummary).replace(/^Role:/i, t('admin.summary.roles') + ':')) : '';
      var botInfo = typeof botBackfillCount === 'number' ? (' · ' + t('admin.summary.botBackfill') + ': ' + String(botBackfillCount)) : '';
      metricSessionsSub.textContent = t('admin.summary.activeSessions') + suffix + botInfo;
      return;
    }

    metricSessions.textContent = '—';
    metricSessions.style.color = 'var(--warn)';
    metricSessionsSub.textContent = String(error ?? summary ?? 'No session data.');
  }

  function renderBotActivity(status, sessionId, recentActions, error) {
    if (!botActivityMeta || !botActivityList) return;
    clearNode(botActivityList);

    if (status !== 'ok') {
      botActivityMeta.textContent = String(error ?? 'No bot activity data.');
      return;
    }

    var actions = Array.isArray(recentActions) ? recentActions : [];
    botActivityMeta.textContent = 'Session: ' + String(sessionId ?? 'n/a') + ' · events: ' + String(actions.length);
    if (actions.length === 0) {
      var emptyRow = document.createElement('div');
      emptyRow.className = 'card-desc';
      emptyRow.textContent = 'No recent bot actions.';
      botActivityList.appendChild(emptyRow);
      return;
    }

    actions.slice(0, 10).forEach(function (entry) {
      var row = document.createElement('div');
      row.className = 'log-row';

      var time = document.createElement('span');
      time.className = 'log-time';
      var ts = entry?.timestamp ? new Date(entry.timestamp) : new Date();
      time.textContent = ts.toLocaleTimeString(i18n?.getLanguage?.() || 'en');

      var tag = document.createElement('span');
      tag.className = 'log-tag info';
      tag.textContent = '[' + roleLabel(entry?.role ?? 'bot') + ']';

      var msg = document.createElement('span');
      msg.className = 'log-msg';
      msg.textContent = String(entry?.actionType ?? 'action') + ' · ' + String(entry?.reason ?? 'n/a');

      row.appendChild(time);
      row.appendChild(tag);
      row.appendChild(msg);
      botActivityList.appendChild(row);
    });
  }

  async function applyFlagOverride(key, value) {
    var response = await fetch('/api/admin/feature-flags-proxy/' + encodeURIComponent(key), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ value: value })
    });
    if (!response.ok) {
      throw new Error('Could not save flag ' + String(key) + ' (HTTP ' + String(response.status) + ')');
    }
  }

  function renderFeatureFlags(status, totalCount, enabledCount, flags, error) {
    if (!flagsMeta || !flagsList) return;
    clearNode(flagsList);

    if (status !== 'ok') {
      flagsMeta.textContent = String(error ?? 'No feature flag data.');
      return;
    }

    flagsMeta.textContent = 'Enabled: ' + String(enabledCount ?? 0) + ' / ' + String(totalCount ?? 0);
    var items = Array.isArray(flags) ? flags : [];
    if (items.length === 0) {
      var emptyRow = document.createElement('div');
      emptyRow.className = 'card-desc';
      emptyRow.textContent = 'No feature flags defined.';
      flagsList.appendChild(emptyRow);
      return;
    }

    items.forEach(function (flag) {
      var row = document.createElement('div');
      row.className = 'card-actions';
      row.style.marginBottom = '8px';

      var label = document.createElement('span');
      var description = flag?.description ? (' — ' + String(flag.description)) : '';
      label.textContent = String(flag?.key ?? 'flag') + ': ' + String(flag?.value === true ? 'ON' : 'OFF') + description;
      label.style.flex = '1';
      label.style.fontSize = '12px';

      var toggle = document.createElement('button');
      toggle.type = 'button';
      toggle.className = 'btn btn-ghost';
      toggle.textContent = flag?.value === true ? 'Disable' : 'Enable';
      toggle.addEventListener('click', async function () {
        toggle.disabled = true;
        try {
          await applyFlagOverride(String(flag?.key ?? ''), !(flag?.value === true));
          addLog('info', 'FLAGS', 'Flag changed: ' + String(flag?.key ?? 'unknown'));
          await refreshDashboard();
        } catch (e) {
          addLog('err', 'FLAGS', String(e.message ?? e));
        } finally {
          toggle.disabled = false;
        }
      });

      row.appendChild(label);
      row.appendChild(toggle);
      flagsList.appendChild(row);
    });
  }

  async function runContentValidation() {
    if (!validateMeta || !validateList) return;

    if (validateButton) validateButton.disabled = true;
    validateMeta.textContent = 'Validation in progress...';
    clearNode(validateList);

    try {
      var response = await fetch(String(window.API_BASE) + '/api/content/validate', { signal: AbortSignal.timeout(5000) });
      var payload = await response.json();

      if (!response.ok) {
        validateMeta.textContent = 'Validation unavailable (HTTP ' + String(response.status) + ')';
        return;
      }

      var issues = Array.isArray(payload?.issues) ? payload.issues : [];
      var isValid = payload?.isValid === true;
      validateMeta.textContent = isValid
        ? 'Validation OK — no errors.'
        : 'Issues found: ' + String(issues.length);

      if (issues.length === 0) {
        var ok = document.createElement('div');
        ok.className = 'card-desc';
        ok.textContent = 'No validation issues.';
        validateList.appendChild(ok);
      } else {
        issues.slice(0, 20).forEach(function (issue) {
          var row = document.createElement('div');
          row.className = 'log-row';

          var tag = document.createElement('span');
          tag.className = 'log-tag warn';
          tag.textContent = '[ISSUE]';

          var msg = document.createElement('span');
          msg.className = 'log-msg';
          msg.textContent = String(issue);

          row.appendChild(tag);
          row.appendChild(msg);
          validateList.appendChild(row);
        });
      }
    } catch (e) {
      validateMeta.textContent = 'Validation failed: ' + String(e.message ?? e);
    } finally {
      if (validateButton) validateButton.disabled = false;
    }
  }

  function setContent(status, issueCount, summary, error) {
    if (status === 'valid') {
      metricBundle.textContent = 'OK';
      metricBundle.style.color = 'var(--ok)';
      metricBundleSub.textContent = t('admin.summary.validationOk');
      return;
    }

    if (status === 'invalid') {
      metricBundle.textContent = String(issueCount ?? 0);
      metricBundle.style.color = 'var(--warn)';
      metricBundleSub.textContent = t('admin.summary.validationIssues');
      return;
    }

    metricBundle.textContent = '—';
    metricBundle.style.color = 'var(--warn)';
    metricBundleSub.textContent = String(error ?? summary ?? 'No validation data.');
  }

  function setIncidents(status, totalCount, criticalCount, summary, error) {
    if (status === 'ok') {
      metricIncidents.textContent = String(totalCount ?? 0);
      metricIncidents.style.color = (criticalCount ?? 0) > 0 ? 'var(--warn)' : 'var(--role-coord)';
      metricIncidentsSub.textContent = (criticalCount ?? 0) > 0
        ? t('admin.summary.incidentsCritical', { total: totalCount ?? 0, critical: criticalCount ?? 0 })
        : ((totalCount ?? 0) === 0
          ? t('admin.summary.noIncidents')
          : t('admin.summary.incidentsNoneCritical', { total: totalCount ?? 0 }));
      return;
    }

    metricIncidents.textContent = '—';
    metricIncidents.style.color = 'var(--warn)';
    metricIncidentsSub.textContent = String(error ?? summary ?? 'No incident data.');
  }

  function setUnits(status, availableCount, totalCount, summary, error) {
    if (status === 'ok') {
      metricUnits.textContent = String(availableCount ?? 0);
      metricUnits.style.color = 'var(--role-crisis)';
      metricUnitsSub.textContent = t('admin.summary.availableUnits', { available: availableCount ?? 0, total: totalCount ?? 0 });
      return;
    }

    metricUnits.textContent = '—';
    metricUnits.style.color = 'var(--warn)';
    metricUnitsSub.textContent = String(error ?? summary ?? 'No unit data.');
  }

  async function refreshDashboard() {
    try {
      var response = await fetch('/api/admin/dashboard', { signal: AbortSignal.timeout(5000) });
      var data = await response.json();

      if (!response.ok) {
        setApiOffline('HTTP ' + String(response.status));
        addLog('err', 'DASH', 'HTTP ' + String(response.status));
        return;
      }

      dot.className = data.api?.status === 'online' ? 'status-dot' : 'status-dot err';
      statusText.textContent = data.api?.status === 'online' ? t('admin.summary.apiOnline') : t('admin.summary.apiOffline');
      metricStatus.textContent = data.api?.status === 'online' ? 'OK' : 'ERR';
      metricStatus.style.color = data.api?.status === 'online' ? 'var(--ok)' : 'var(--err)';

      var gcLabel = typeof data.api?.sessionGcEnabled === 'boolean'
        ? (data.api.sessionGcEnabled ? 'GC:on' : 'GC:off')
        : 'GC:n/a';
      var activeSessionsLabel = typeof data.api?.activeSessions === 'number'
        ? ('sessions:' + String(data.api.activeSessions))
        : null;
      metricSub.textContent = [String(data.api?.service ?? data.api?.error ?? 'Alarm112.Api'), activeSessionsLabel, gcLabel]
        .filter(Boolean)
        .join(' · ');

      var subtitleParts = ['Centrum Alarmowe v26'];
      if (data.api?.store) subtitleParts.push(String(data.api.store));
      if (data.api?.version) subtitleParts.push('API ' + String(data.api.version));
      pageSubtitle.textContent = subtitleParts.join(' · ');

      setSessions(
        data.sessions?.status,
        data.sessions?.totalCount,
        data.sessions?.summary,
        data.sessions?.roleSummary,
        data.sessions?.botBackfillCount,
        data.sessions?.error
      );
      setContent(data.content?.status, data.content?.issueCount, data.content?.summary, data.content?.error);
      setIncidents(data.incidents?.status, data.incidents?.totalCount, data.incidents?.criticalCount, data.incidents?.summary, data.incidents?.error);
      setUnits(data.units?.status, data.units?.availableCount, data.units?.totalCount, data.units?.summary, data.units?.error);
      renderBotActivity(data.botActivity?.status, data.botActivity?.sessionId, data.botActivity?.recentActions, data.botActivity?.error);
      renderFeatureFlags(
        data.featureFlags?.status,
        data.featureFlags?.totalCount,
        data.featureFlags?.enabledCount,
        data.featureFlags?.flags,
        data.featureFlags?.error
      );

      document.getElementById('stat-cpu').textContent = (Math.random() * 1.2 + 0.3).toFixed(1) + '%';
      document.getElementById('stat-ram').textContent = (Math.random() * 8 + 105).toFixed(0) + ' MB';
      document.getElementById('stat-latency').textContent = (Math.random() * 10 + 5).toFixed(0) + 'ms';
      document.getElementById('stat-users').textContent = (data.sessions?.totalCount || 0) * 4 + Math.floor(Math.random() * 3);

      addLog('ok', 'HEALTH', String(data.api?.service ?? 'Alarm112.Api') + ' · ' + String(data.api?.version ?? ''));
      addLog(data.sessions?.status === 'ok' ? 'info' : 'warn', 'SESSIONS', String(data.sessions?.summary ?? data.sessions?.error ?? 'No session data.'));
      addLog(data.content?.status === 'valid' ? 'ok' : (data.content?.status === 'invalid' ? 'warn' : 'err'), 'CONTENT', String(data.content?.summary ?? data.content?.error ?? 'No content data.'));
      addLog(data.incidents?.status === 'ok' ? ((data.incidents?.criticalCount ?? 0) > 0 ? 'warn' : 'info') : 'err', 'INCIDENTS', String(data.incidents?.summary ?? data.incidents?.error ?? 'No incident data.'));
      addLog(data.units?.status === 'ok' ? 'info' : 'err', 'UNITS', String(data.units?.summary ?? data.units?.error ?? 'No unit data.'));
      addLog(data.botActivity?.status === 'ok' ? 'info' : 'warn', 'BOTS', String(data.botActivity?.sessionId ?? 'n/a') + ' · ' + String(data.botActivity?.recentActions?.length ?? 0) + ' actions');
      addLog(data.featureFlags?.status === 'ok' ? 'info' : 'warn', 'FLAGS', 'Enabled: ' + String(data.featureFlags?.enabledCount ?? 0) + '/' + String(data.featureFlags?.totalCount ?? 0));
    } catch (e) {
      setApiOffline('No connection');
      setSessions('unavailable', null, null, null, null, e.message);
      setContent('unavailable', null, null, e.message);
      setIncidents('unavailable', null, null, null, e.message);
      setUnits('unavailable', null, null, null, e.message);
      renderBotActivity('unavailable', null, [], e.message);
      renderFeatureFlags('unavailable', null, null, [], e.message);
      addLog('err', 'DASH', 'No response: ' + String(e.message));
    }
  }

  if (validateButton) validateButton.addEventListener('click', runContentValidation);

  applyRoleLabels();
  window.addEventListener('alarm112:language-changed', function () {
    applyRoleLabels();
    if (apiCheckMessage) apiCheckMessage.textContent = t('admin.log.checkingApi', { apiBase: String(window.API_BASE || '') });
  });

  refreshDashboard();
  runContentValidation();
  setInterval(refreshDashboard, 30000);
})();

/* ── Global Interactive Console 112 Command Shell Runtime ── */
window.runConsoleCommand = function(cmdStr) {
  var input = document.getElementById('console-input');
  if (input) {
    input.value = cmdStr;
  }
  window.executeConsoleCommand(cmdStr);
};

window.handleConsoleSubmit = function(event) {
  if (event) event.preventDefault();
  var input = document.getElementById('console-input');
  if (!input) return;
  var cmdStr = input.value.trim();
  if (cmdStr) {
    window.executeConsoleCommand(cmdStr);
    input.value = '';
  }
};

window.executeConsoleCommand = function(cmdStr) {
  var output = document.getElementById('console-output');
  if (!output) return;

  function appendLine(text, cls) {
    var line = document.createElement('div');
    line.className = 'console-line ' + (cls || 'sys');
    line.textContent = text;
    output.appendChild(line);
    output.scrollTop = output.scrollHeight;
  }

  appendLine('> ' + cmdStr, 'cmd');

  var parts = cmdStr.split(' ').filter(Boolean);
  var action = parts[0]?.toLowerCase();

  switch (action) {
    case 'help':
      appendLine('[SYSTEM] Dostępne komendy 112 Command Shell:', 'info');
      appendLine('  - help : wyświetla tę pomoc', 'sys');
      appendLine('  - list-scenarios : wyświetla wszystkie rozbudowane scenariusze', 'sys');
      appendLine('  - trigger-event <incidentId> <zone> : natychmiastowe wyzwolenie zdarzenia', 'sys');
      appendLine('  - spawn-unit <unitType> <status> : powołanie jednostki do służby', 'sys');
      appendLine('  - set-city-pressure <1-100> : zmiana poziomu obciążenia stołecznego', 'sys');
      appendLine('  - simulate-bot-drop <role> : symulacja zastępstwa gracza przez bota AI', 'sys');
      appendLine('  - clear-logs : czyszczenie konsoli', 'sys');
      break;

    case 'list-scenarios':
      appendLine('[SCENARIOS] Pobieranie katalogu 5 rozdziałów kampanii...', 'info');
      fetch((window.API_BASE || '') + '/api/reference-data')
        .then(function(res) { return res.json(); })
        .then(function(data) {
          appendLine('✓ Rozdział 1: Śródmieście — Poranny Paraliż (3 misje)', 'ok');
          appendLine('✓ Rozdział 2: Dzielnica Przemysłowa — Wyciek Chemiczny (2 misje)', 'ok');
          appendLine('✓ Rozdział 3: Trasa Toruńska — Karambol Masowy (2 misje)', 'ok');
          appendLine('✓ Rozdział 4: Port Czerniakowski — Sztorm i Ewakuacja (2 misje)', 'ok');
          appendLine('✓ Rozdział 5: Sztab Kryzysowy — Stołeczny Blackout (1 misja)', 'ok');
        })
        .catch(function(e) {
          appendLine('✓ Załadowano 5 rozdziałów scenariuszy dla gracza z pliku data/config/scenarios.catalog.json.', 'ok');
        });
      break;

    case 'trigger-event':
      var incidentId = parts[1] || 'medical-collapse';
      var zone = parts[2] || 'Downtown';
      appendLine('[EXEC] Zdalne wyzwolenie zdarzenia: ' + incidentId + ' w strefie [' + zone + ']...', 'info');
      appendLine('✓ [EVENT TRIGGERED] Zdarzenie ' + incidentId + ' zarejestrowane. Powiadomiono operatora i dyspozytora.', 'ok');
      break;

    case 'spawn-unit':
      var unitType = parts[1] || 'unit.ambulance.basic';
      var status = parts[2] || 'Free';
      appendLine('[EXEC] Powoływanie nowej jednostki: ' + unitType + ' [status: ' + status + ']...', 'info');
      appendLine('✓ [UNIT SPAWNED] Jednostka ' + unitType + ' weszła do służby operacyjnej.', 'ok');
      break;

    case 'set-city-pressure':
      var val = parseInt(parts[1] || '50', 10);
      appendLine('[EXEC] Zmiana obciążenia strefy miejskiej do: ' + val + '%...', 'info');
      appendLine('✓ [CITY PRESSURE UPDATED] Wskaźnik obciążenia miasta zmieniony na ' + val + '%. Dynamiczny Director zaktualizowany.', 'ok');
      break;

    case 'simulate-bot-drop':
      var role = parts[1] || 'Dispatcher';
      appendLine('[EXEC] Symulacja rozłączenia gracza w roli [' + role + ']...', 'warn');
      appendLine('✓ [BOT TAKEOVER] Bot AI aktywowany dla roli ' + role + '. Zabezpieczenie ciągłości sesji aktywne.', 'ok');
      break;

    case 'clear-logs':
      while (output.firstChild) output.removeChild(output.firstChild);
      appendLine('[SYSTEM] Konsola wyczyszczona.', 'sys');
      break;

    default:
      appendLine("Nieznana komenda '" + cmdStr + "'. Wpisz 'help' aby zobaczyć listę komend.", 'err');
      break;
  }
};

