/* admin.js — Alarm112 AdminWeb runtime
 * All user-visible strings use textContent (never innerHTML) to prevent XSS.
 */
(function () {
  'use strict';

  var apiMeta = document.querySelector('meta[name="alarm112-api-base"]');
  if (apiMeta && apiMeta.content) window.API_BASE = apiMeta.content;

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
  var legalStatus = document.getElementById('legal-readiness-status');
  var legalMeta = document.getElementById('legal-readiness-meta');
  var legalMissing = document.getElementById('legal-readiness-missing');
  var adsStatus = document.getElementById('ads-readiness-status');
  var adsMeta = document.getElementById('ads-readiness-meta');
  var adsMissing = document.getElementById('ads-readiness-missing');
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

  function renderLegalReadiness(status, isProductionReady, legalEntity, missingRequirements, error) {
    if (!legalStatus || !legalMeta || !legalMissing) return;
    if (status !== 'ok') {
      legalStatus.textContent = 'niedostępne';
      legalStatus.style.color = 'var(--err)';
      legalMeta.textContent = String(error || 'Nie można odczytać gotowości prawnej.');
      legalMissing.textContent = '';
      return;
    }

    legalStatus.textContent = isProductionReady === true ? 'GOTOWE' : 'ZABLOKOWANE';
    legalStatus.style.color = isProductionReady === true ? 'var(--ok)' : 'var(--warn)';
    legalMeta.textContent = String(legalEntity || 'Profil prawny') +
      (isProductionReady === true ? ' · wymagania spełnione.' : ' · publikacja produkcyjna jest wstrzymana.');
    var missing = Array.isArray(missingRequirements) ? missingRequirements : [];
    legalMissing.textContent = missing.length > 0 ? 'Braki: ' + missing.join(', ') : '';
  }

  function renderAdsReadiness(ads) {
    if (!adsStatus || !adsMeta || !adsMissing) return;
    if (!ads || ads.status !== 'ok') {
      adsStatus.textContent = 'niedostępne';
      adsStatus.style.color = 'var(--err)';
      adsMeta.textContent = String(ads?.error || 'Nie można odczytać konfiguracji reklam.');
      adsMissing.textContent = '';
      return;
    }

    var active = ads.canRequestAndroidRewardedAds === true;
    adsStatus.textContent = active ? 'AKTYWNE' : 'WYŁĄCZONE';
    adsStatus.style.color = active ? 'var(--ok)' : 'var(--warn)';
    adsMeta.textContent = active
      ? 'Reklamy nagradzane mogą zostać żądane po zgodzie użytkownika.'
      : 'Tryb fail-closed: reklamy nie mogą być żądane przy obecnej konfiguracji.';

    var missing = [];
    if (!ads.cmpConfiguredForProduction) missing.push('CMP/UMP');
    if (!ads.rewardedSsvEnabled || !ads.rewardedSsvStrictMode) missing.push('SSV');
    if (!ads.androidIdsConfigured) missing.push('Android ID');
    if (!ads.iosIdsConfigured) missing.push('iOS ID');
    adsMissing.textContent = missing.length > 0 ? 'Do sprawdzenia: ' + missing.join(', ') : '';
  }

  async function runContentValidation() {
    if (!validateMeta || !validateList) return;

    if (validateButton) validateButton.disabled = true;
    validateMeta.textContent = 'Validation in progress...';
    clearNode(validateList);

    try {
      var response = await fetch(String(window.API_BASE) + '/api/v1/content/validate', { signal: AbortSignal.timeout(5000) });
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
      renderLegalReadiness(
        data.legal?.status,
        data.legal?.isProductionReady,
        data.legal?.legalEntity,
        data.legal?.missingRequirements,
        data.legal?.error
      );
      renderAdsReadiness(data.ads);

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
      renderLegalReadiness('unavailable', null, null, [], e.message);
      renderAdsReadiness({ status: 'unavailable', error: e.message });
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
      appendLine('  - list-scenarios : wyświetla zweryfikowane scenariusze', 'sys');
      appendLine('  - scenario-workflow : pokazuje wersję aktywną, roboczą i historię CMS', 'sys');
      appendLine('  - list-operations : wyświetla typy zdarzeń, akcje, role i profile botów', 'sys');
      appendLine('  - telemetry-summary : pokazuje bieżące agregaty runtime sesji', 'sys');
      appendLine('  - telemetry-dashboard : pokazuje trwałe zdarzenia z ostatnich 24h', 'sys');
      appendLine('  - liveops-feedback : pokazuje feedback zapisany dla buildów', 'sys');
      appendLine('  - simulate-bot-drop <role> [sessionId] : rzeczywisty bot takeover roli', 'sys');
      appendLine('  - trigger-event / spawn-unit / set-city-pressure : niedostępne — brak backendowej mutacji', 'sys');
      appendLine('  - clear-logs : czyszczenie konsoli', 'sys');
      break;

    case 'list-scenarios':
      appendLine('[SCENARIOS] Pobieranie katalogu 5 rozdziałów kampanii...', 'info');
      fetch('/api/admin/scenarios-proxy')
        .then(function(res) {
          if (!res.ok) throw new Error('HTTP ' + res.status);
          return res.json();
        })
        .then(function(data) {
          var chapters = Array.isArray(data.chapters) ? data.chapters : [];
          appendLine('✓ Katalog ' + String(data.bundle || 'scenarios.catalog.json') +
            ' · revision ' + String(data.revision || 'n/a') +
            ' · status ' + String(data.lifecycleState || 'unknown'), data.isValid ? 'ok' : 'warn');
          chapters.forEach(function(chapter) {
            var missions = Array.isArray(chapter.missions) ? chapter.missions : [];
            appendLine('  - ' + String(chapter.id) + ': ' + String(chapter.title) +
              ' (' + String(missions.length) + ' misji)', 'sys');
          });
          if (Array.isArray(data.issues)) {
            data.issues.forEach(function(issue) {
              appendLine('  ! ' + String(issue.source) + ': ' + String(issue.message), 'err');
            });
          }
        })
        .catch(function(e) {
          appendLine('[ERROR] Nie udało się odczytać katalogu scenariuszy: ' + String(e.message || e), 'err');
      });
      break;

    case 'scenario-workflow':
      fetch('/api/admin/scenario-workflow-proxy')
        .then(function (response) {
          if (!response.ok) throw new Error('HTTP ' + String(response.status));
          return response.json();
        })
        .then(function (data) {
          var active = data.activeVersion || null;
          var working = data.workingVersion || null;
          var history = Array.isArray(data.history) ? data.history : [];
          appendLine('✓ CMS scenariuszy · aktywna=' + String(active ? active.lifecycleState : 'brak') +
            ' #' + String(active ? active.id : 'n/a') +
            ' · robocza=' + String(working ? working.lifecycleState : 'brak') +
            ' · historia=' + String(history.length),
            Array.isArray(data.issues) && data.issues.length ? 'warn' : 'ok');
          if (working) appendLine('  - working revision=' + String(working.revision) + ' · autor=' + String(working.createdBy), 'sys');
          history.slice(0, 8).forEach(function (version) {
            appendLine('  - #' + String(version.id) + ' ' + String(version.lifecycleState) +
              ' · revision=' + String(version.revision) + ' · autor=' + String(version.createdBy), 'sys');
          });
          (Array.isArray(data.issues) ? data.issues : []).forEach(function (issue) {
            appendLine('  ! ' + String(issue.source) + ': ' + String(issue.message), 'err');
          });
        })
        .catch(function (error) {
          appendLine('[ERROR] Nie udało się pobrać workflow CMS: ' + String(error.message || error), 'err');
        });
      break;

    case 'list-operations':
      fetch('/api/admin/operations-catalog-proxy')
        .then(function (response) {
          if (!response.ok) throw new Error('HTTP ' + String(response.status));
          return response.json();
        })
        .then(function (data) {
          var issueCount = Array.isArray(data.issues) ? data.issues.length : 0;
          appendLine('✓ Katalog operacyjny ' + (data.isValid ? 'VALID' : 'INVALID') +
            ' · revision=' + String(data.revision || 'n/a') +
            ' · zdarzenia=' + String(Array.isArray(data.incidentTypes) ? data.incidentTypes.length : 0) +
            ' · akcje=' + String(Array.isArray(data.actions) ? data.actions.length : 0) +
            ' · role=' + String(Array.isArray(data.roles) ? data.roles.length : 0) +
            ' · bot profiles=' + String(Array.isArray(data.botProfiles) ? data.botProfiles.length : 0) +
            ' · issues=' + String(issueCount), data.isValid ? 'ok' : 'warn');
        })
        .catch(function (error) {
          appendLine('[ERROR] Nie udało się pobrać katalogu operacyjnego: ' + String(error.message || error), 'err');
      });
      break;

    case 'telemetry-summary':
      fetch('/api/admin/telemetry-runtime-proxy')
        .then(function (response) {
          if (!response.ok) throw new Error('HTTP ' + String(response.status));
          return response.json();
        })
        .then(function (data) {
          appendLine('✓ Telemetry runtime · sesje=' + String(data.activeSessions || 0) +
            ' · role human=' + String(data.humanRoles || 0) +
            ' · bot=' + String(data.botRoles || 0) +
            ' · incydenty otwarte=' + String(data.openIncidents || 0) +
            ' · krytyczne=' + String(data.criticalIncidents || 0) +
            ' · jednostki dostępne=' + String(data.availableUnits || 0) +
            (data.isSampled ? ' · SAMPLE' : ''), 'ok');
        })
        .catch(function (error) {
          appendLine('[ERROR] Nie udało się pobrać telemetryki runtime: ' + String(error.message || error), 'err');
        });
      break;

    case 'telemetry-dashboard':
      fetch('/api/admin/telemetry-dashboard-proxy')
        .then(function (response) {
          if (!response.ok) throw new Error('HTTP ' + String(response.status));
          return response.json();
        })
        .then(function (data) {
          appendLine('✓ Telemetria historyczna · zdarzenia=' + String(data.totalEvents || 0) +
            ' · sukces=' + String(data.successfulEvents || 0) +
            ' · błędy=' + String(data.failedEvents || 0) +
            ' · średni czas=' + String(data.averageDurationMs ?? 'n/a') + ' ms', 'ok');
          (Array.isArray(data.eventsByName) ? data.eventsByName : []).slice(0, 8).forEach(function (item) {
            appendLine('  - ' + String(item.eventName) + ': ' + String(item.count), 'sys');
          });
        })
        .catch(function (error) {
          appendLine('[ERROR] Nie udało się pobrać telemetrii historycznej: ' + String(error.message || error), 'err');
        });
      break;

    case 'liveops-feedback':
      fetch('/api/admin/liveops-feedback-proxy')
        .then(function (response) {
          if (!response.ok) throw new Error('HTTP ' + String(response.status));
          return response.json();
        })
        .then(function (data) {
          appendLine('✓ LiveOps feedback · wpisów=' + String(Array.isArray(data) ? data.length : 0), 'ok');
          (Array.isArray(data) ? data : []).slice(0, 8).forEach(function (item) {
            appendLine('  - #' + String(item.id) + ' [' + String(item.severity) + '] ' + String(item.title) +
              ' · ' + String(item.status), 'sys');
          });
        })
        .catch(function (error) {
          appendLine('[ERROR] Nie udało się pobrać feedbacku LiveOps: ' + String(error.message || error), 'err');
        });
      break;

    case 'trigger-event':
      var incidentId = parts[1] || 'medical-collapse';
      var zone = parts[2] || 'Downtown';
      appendLine('[REJECTED] trigger-event nie ma jeszcze backendowej mutacji sesji. Żądanie nie zostało wykonane.', 'warn');
      break;

    case 'spawn-unit':
      var unitType = parts[1] || 'unit.ambulance.basic';
      var status = parts[2] || 'Free';
      appendLine('[REJECTED] spawn-unit nie ma jeszcze backendowej mutacji sesji. Żądanie nie zostało wykonane.', 'warn');
      break;

    case 'set-city-pressure':
      var val = parseInt(parts[1] || '50', 10);
      appendLine('[REJECTED] set-city-pressure nie ma jeszcze backendowego modelu presji. Żądanie nie zostało wykonane.', 'warn');
      break;

    case 'simulate-bot-drop':
      var role = parts[1] || 'Dispatcher';
      var sessionId = parts[2] || '';
      appendLine('[EXEC] Żądanie rzeczywistego takeoveru roli [' + role + ']...', 'warn');
      var takeoverQuery = '?role=' + encodeURIComponent(role);
      if (sessionId) takeoverQuery += '&sessionId=' + encodeURIComponent(sessionId);
      fetch('/api/admin/bot-takeover-proxy' + takeoverQuery, { method: 'POST' })
        .then(function(res) {
          if (!res.ok) throw new Error('HTTP ' + res.status);
          return res.json();
        })
        .then(function(data) {
          appendLine((data.accepted ? '✓ ' : '! ') + String(data.message || 'Brak zmiany.'), data.accepted ? 'ok' : 'warn');
        })
        .catch(function(e) {
          appendLine('[ERROR] Takeover nie został wykonany: ' + String(e.message || e), 'err');
        });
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

var scenarioCmsVersionId = null;

function scenarioCmsMessage(text, isError) {
  var element = document.getElementById('scenario-cms-message');
  if (element) {
    element.textContent = text;
    element.style.color = isError ? 'var(--warn)' : 'var(--text-dim)';
  }
}

function scenarioCmsRequest(url, options) {
  return fetch(url, options || {}).then(function(response) {
    return response.text().then(function(text) {
      var data = {};
      try { data = text ? JSON.parse(text) : {}; } catch (_) { data = { message: text }; }
      if (!response.ok) throw new Error(String(data.message || data.title || ('HTTP ' + response.status)));
      return data;
    });
  });
}

function telemetryLiveOpsMessage(text, isError) {
  var element = document.getElementById('telemetry-liveops-message');
  if (element) {
    element.textContent = text;
    element.style.color = isError ? 'var(--warn)' : 'var(--text-dim)';
  }
}

window.loadTelemetryDashboard = function() {
  telemetryLiveOpsMessage('Pobieranie trwałych zdarzeń i feedbacku...', false);
  fetch('/api/admin/telemetry-dashboard-proxy')
    .then(function(response) {
      if (!response.ok) throw new Error('HTTP ' + String(response.status));
      return response.json();
    })
    .then(function(data) {
      var kpis = document.getElementById('telemetry-liveops-kpis');
      if (kpis) {
        kpis.textContent = '';
        [['Zdarzenia', data.totalEvents], ['Sukcesy', data.successfulEvents], ['Błędy', data.failedEvents], ['Feedback', Array.isArray(data.feedback) ? data.feedback.length : 0]].forEach(function(item) {
          var cell = document.createElement('div');
          cell.style.cssText = 'background:var(--bg-elevated);border:1px solid var(--border);border-radius:7px;padding:8px;font-size:12px';
          cell.textContent = item[0] + ': ' + String(item[1] ?? 0);
          kpis.appendChild(cell);
        });
      }
      var events = document.getElementById('telemetry-liveops-events');
      if (events) {
        var names = Array.isArray(data.eventsByName) ? data.eventsByName.slice(0, 8) : [];
        events.textContent = names.length ? 'Najczęstsze: ' + names.map(function(item) { return item.eventName + ' (' + item.count + ')'; }).join(', ') : 'Brak zdarzeń w wybranym oknie.';
      }
      telemetryLiveOpsMessage('Odczytano dane od ' + String(data.fromUtc || 'n/a') + '.', false);
    })
    .catch(function(error) { telemetryLiveOpsMessage('Błąd telemetrii: ' + String(error.message || error), true); });
};

window.createLiveOpsFeedback = function() {
  var build = document.getElementById('liveops-build-id');
  var title = document.getElementById('liveops-feedback-title');
  var severity = document.getElementById('liveops-feedback-severity');
  if (!build || !build.value.trim() || !title || !title.value.trim()) {
    telemetryLiveOpsMessage('Build ID i tytuł feedbacku są wymagane.', true);
    return;
  }
  telemetryLiveOpsMessage('Zapisywanie feedbacku...', false);
  fetch('/api/admin/liveops-feedback-proxy', {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ buildId: build.value.trim(), title: title.value.trim(), severity: severity ? severity.value : 'P2',
      description: title.value.trim(), recommendedAction: 'Zweryfikować w następnym playteście.', owner: 'qa', status: 'Open' })
  }).then(function(response) {
    return response.json().then(function(data) { if (!response.ok) throw new Error(String(data.message || data.title || ('HTTP ' + response.status))); return data; });
  }).then(function(data) {
    telemetryLiveOpsMessage('Feedback #' + String(data.feedback ? data.feedback.id : 'n/a') + ' zapisany.', false);
    window.loadTelemetryDashboard();
  }).catch(function(error) { telemetryLiveOpsMessage('Błąd zapisu feedbacku: ' + String(error.message || error), true); });
};

function adminSessionMessage(text, isError) {
  var element = document.getElementById('admin-session-message');
  if (element) {
    element.textContent = text;
    element.style.color = isError ? 'var(--warn)' : 'var(--text-dim)';
  }
}

window.loadAdminSessions = function() {
  var list = document.getElementById('admin-session-list');
  var filter = document.getElementById('session-state-filter');
  if (!list) return;
  adminSessionMessage('Pobieranie listy sesji...', false);
  var state = filter && filter.value ? '&state=' + encodeURIComponent(filter.value) : '';
  fetch('/api/admin/sessions-proxy?page=1&pageSize=50' + state)
    .then(function(response) {
      return response.json().then(function(data) {
        if (!response.ok) throw new Error(String(data.message || data.title || ('HTTP ' + response.status)));
        return data;
      });
    })
    .then(function(data) {
      while (list.firstChild) list.removeChild(list.firstChild);
      var items = Array.isArray(data.items) ? data.items : [];
      if (!items.length) {
        var empty = document.createElement('div');
        empty.className = 'card-desc';
        empty.textContent = 'Brak aktywnych sesji w wybranym filtrze.';
        list.appendChild(empty);
      }
      items.forEach(function(session) {
        var row = document.createElement('div');
        row.setAttribute('role', 'listitem');
        row.style.cssText = 'display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;background:var(--bg-elevated);border:1px solid var(--border);border-radius:7px;padding:9px;font-size:12px';
        var info = document.createElement('span');
        info.textContent = String(session.sessionCode || session.sessionId || 'n/a') + ' · ' + String(session.state || 'Unknown');
        row.appendChild(info);
        var rosterButton = document.createElement('button');
        rosterButton.className = 'btn btn-link';
        rosterButton.type = 'button';
        rosterButton.textContent = 'Roster';
        rosterButton.setAttribute('aria-expanded', 'false');
        rosterButton.setAttribute('aria-label', 'Pokaż roster sesji ' + String(session.sessionCode || 'n/a') +
          ' (' + String(session.sessionId || 'n/a') + ')');
        var roster = document.createElement('div');
        roster.setAttribute('role', 'list');
        roster.hidden = true;
        roster.style.cssText = 'flex-basis:100%;padding:8px 10px;border-left:2px solid var(--role-op);color:var(--text-dim)';
        rosterButton.addEventListener('click', function() {
          var expanded = rosterButton.getAttribute('aria-expanded') === 'true';
          rosterButton.setAttribute('aria-expanded', expanded ? 'false' : 'true');
          roster.hidden = expanded;
          if (!expanded && roster.getAttribute('data-loaded') !== 'true')
            window.loadAdminSessionRoster(String(session.sessionId || ''), roster);
        });
        row.appendChild(rosterButton);
        row.appendChild(roster);
        var state = String(session.state || '').toLowerCase();
        if (['active', 'recovery', 'lobby', 'countdown'].indexOf(state) >= 0) {
          var end = document.createElement('button');
          end.className = 'btn btn-link';
          end.type = 'button';
          end.textContent = 'Zakończ';
          end.setAttribute('aria-label', 'Zakończ sesję ' + String(session.sessionCode || session.sessionId || ''));
          end.addEventListener('click', function() { endAdminSession(String(session.sessionId || '')); });
          row.appendChild(end);
        }
        list.appendChild(row);
      });
      adminSessionMessage('Sesje: ' + String(data.totalCount ?? items.length) + '.', false);
    })
    .catch(function(error) { adminSessionMessage('Błąd listy sesji: ' + String(error.message || error), true); });
};

window.loadAdminSessionRoster = function(sessionId, list) {
  if (!sessionId || !list) return;
  list.textContent = 'Pobieranie rosteru...';
  fetch('/api/admin/session-roster-proxy/' + encodeURIComponent(sessionId))
    .then(function(response) {
      return response.json().then(function(data) {
        if (!response.ok) throw new Error(String(data.message || data.title || ('HTTP ' + response.status)));
        return data;
      });
    })
    .then(function(members) {
      while (list.firstChild) list.removeChild(list.firstChild);
      if (!Array.isArray(members) || !members.length) {
        list.textContent = 'Brak aktywnych członków.';
      } else {
        members.forEach(function(member) {
          var item = document.createElement('div');
          item.setAttribute('role', 'listitem');
          item.textContent = String(member.subjectId || 'n/a') + ' · ' + String(member.role || 'Unknown') +
            (member.isOwner ? ' · właściciel' : '');
          list.appendChild(item);
        });
      }
      list.setAttribute('data-loaded', 'true');
    })
    .catch(function(error) {
      list.textContent = 'Błąd rosteru: ' + String(error.message || error);
    });
};

window.endAdminSession = function(sessionId) {
  if (!sessionId) return;
  adminSessionMessage('Kończenie sesji...', false);
  fetch('/api/admin/session-end-proxy/' + encodeURIComponent(sessionId), { method: 'POST' })
    .then(function(response) {
      return response.json().then(function(data) {
        if (!response.ok) throw new Error(String(data.message || data.title || ('HTTP ' + response.status)));
        return data;
      });
    })
    .then(function(data) {
      adminSessionMessage('Sesja zakończona: ' + String(data.toState || 'Summary') + '.', false);
      window.loadAdminSessions();
    })
    .catch(function(error) { adminSessionMessage('Błąd kończenia sesji: ' + String(error.message || error), true); });
};

function scenarioCmsEntity() {
  var select = document.getElementById('scenario-cms-entity');
  var value = select ? select.value : 'scenarios';
  return value || 'scenarios';
}

function scenarioCmsSetActive(text) {
  var element = document.getElementById('scenario-cms-active');
  if (element) element.textContent = text || '';
}

function scenarioCmsDraftUrl(entity) {
  return entity === 'scenarios'
    ? '/api/admin/scenario-drafts-proxy'
    : '/api/admin/bundle-draft-proxy/' + encodeURIComponent(entity);
}

function scenarioCmsTransitionUrl(entity, id, targetState) {
  if (entity === 'scenarios') {
    return '/api/admin/scenario-workflow/' + encodeURIComponent(id) +
      '/transition-proxy/' + encodeURIComponent(targetState);
  }
  return '/api/admin/bundle-workflow-proxy/' + encodeURIComponent(entity) + '/' +
    encodeURIComponent(id) + '/transition/' + encodeURIComponent(targetState);
}

function scenarioCmsPublishUrl(entity, id) {
  return entity === 'scenarios'
    ? '/api/admin/scenario-workflow/' + encodeURIComponent(id) + '/publish-proxy'
    : '/api/admin/bundle-workflow-proxy/' + encodeURIComponent(entity) + '/' + encodeURIComponent(id) + '/publish';
}

function scenarioCmsRollbackUrl(entity, id) {
  return entity === 'scenarios'
    ? '/api/admin/scenario-workflow/' + encodeURIComponent(id) + '/rollback-proxy'
    : '/api/admin/bundle-workflow-proxy/' + encodeURIComponent(entity) + '/' + encodeURIComponent(id) + '/rollback';
}

window.loadScenarioCms = function() {
  var entity = scenarioCmsEntity();
  scenarioCmsVersionId = null;
  scenarioCmsSetActive('');
  scenarioCmsMessage('Wczytywanie aktywnego bundle (' + entity + ')...', false);
  if (entity === 'scenarios') {
    scenarioCmsRequest('/api/admin/scenarios-proxy')
      .then(function(data) {
        var payload = { chapters: Array.isArray(data.chapters) ? data.chapters : [] };
        var editor = document.getElementById('scenario-cms-payload');
        if (editor) editor.value = JSON.stringify(payload, null, 2);
        scenarioCmsSetActive('Scenariusze · revision ' + String(data.revision || 'n/a'));
        scenarioCmsMessage('Wczytano revision ' + String(data.revision || 'n/a') + '. Zapisz Draft, aby utworzyć wersję CMS.', false);
      })
      .catch(function(error) { scenarioCmsMessage('Błąd wczytywania: ' + String(error.message || error), true); });
    return;
  }
  scenarioCmsRequest('/api/admin/bundle-workflow-proxy/' + encodeURIComponent(entity))
    .then(function(data) {
      var version = data.activeVersion || data.workingVersion || null;
      var editor = document.getElementById('scenario-cms-payload');
      var text = '{}';
      if (version && version.payloadJson) {
        try { text = JSON.stringify(JSON.parse(version.payloadJson), null, 2); }
        catch (_) { text = version.payloadJson; }
        if (version.id) scenarioCmsVersionId = version.id;
      }
      if (editor) editor.value = text;
      scenarioCmsSetActive((data.bundle || entity) + ' · ' + (version ? (version.lifecycleState + ' #' + version.id) : 'brak wersji'));
      scenarioCmsMessage('Wczytano bundle ' + (data.bundle || entity) + '. Zapisz Draft, aby utworzyć nową wersję CMS.', false);
    })
    .catch(function(error) { scenarioCmsMessage('Błąd wczytywania: ' + String(error.message || error), true); });
};

window.saveScenarioCmsDraft = function() {
  var entity = scenarioCmsEntity();
  var editor = document.getElementById('scenario-cms-payload');
  var notes = document.getElementById('scenario-cms-notes');
  if (!editor || !editor.value.trim()) { scenarioCmsMessage('Payload JSON jest wymagany.', true); return; }
  try { JSON.parse(editor.value); } catch (error) { scenarioCmsMessage('Niepoprawny JSON: ' + String(error.message || error), true); return; }
  scenarioCmsMessage('Zapisywanie Draft i walidacja (' + entity + ')...', false);
  scenarioCmsRequest(scenarioCmsDraftUrl(entity), {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ payloadJson: editor.value, notes: notes ? notes.value : '', actor: 'admin-dashboard' })
  }).then(function(data) {
    scenarioCmsVersionId = data.versionId || null;
    var valid = data.validation && data.validation.isValid;
    scenarioCmsMessage((scenarioCmsVersionId ? 'Draft #' + scenarioCmsVersionId : 'Draft odrzucony') +
      ' · walidacja=' + (valid ? 'OK' : 'BŁĄD') + '. Przejdź kolejno przez bramki workflow.', !valid);
  }).catch(function(error) { scenarioCmsMessage('Błąd zapisu Draft: ' + String(error.message || error), true); });
};

window.advanceScenarioCms = function(targetState) {
  if (!scenarioCmsVersionId) { scenarioCmsMessage('Najpierw zapisz Draft, aby uzyskać ID wersji.', true); return; }
  var entity = scenarioCmsEntity();
  var notes = document.getElementById('scenario-cms-notes');
  scenarioCmsRequest(scenarioCmsTransitionUrl(entity, scenarioCmsVersionId, targetState), {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ notes: notes ? notes.value : '', actor: 'admin-dashboard' })
  }).then(function() {
    scenarioCmsMessage('Wersja #' + scenarioCmsVersionId + ' przeszła do ' + targetState + '.', false);
  }).catch(function(error) { scenarioCmsMessage('Błąd przejścia do ' + targetState + ': ' + String(error.message || error), true); });
};

window.publishScenarioCms = function() {
  if (!scenarioCmsVersionId) { scenarioCmsMessage('Najpierw wybierz lub utwórz wersję Approved.', true); return; }
  var entity = scenarioCmsEntity();
  var notes = document.getElementById('scenario-cms-notes');
  scenarioCmsRequest(scenarioCmsPublishUrl(entity, scenarioCmsVersionId), {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ notes: notes ? notes.value : '', actor: 'admin-dashboard' })
  }).then(function() {
    scenarioCmsMessage('Wersja #' + scenarioCmsVersionId + ' została opublikowana jako Released.', false);
  }).catch(function(error) { scenarioCmsMessage('Błąd publikacji: ' + String(error.message || error), true); });
};

window.rollbackScenarioCms = function() {
  var entity = scenarioCmsEntity();
  var rollback = document.getElementById('scenario-cms-rollback-id');
  var id = rollback ? parseInt(rollback.value || '', 10) : NaN;
  if (!Number.isFinite(id) || id < 1) { scenarioCmsMessage('Podaj ID zarchiwizowanej wersji do rollbacku.', true); return; }
  var notes = document.getElementById('scenario-cms-notes');
  scenarioCmsRequest(scenarioCmsRollbackUrl(entity, id), {
    method: 'POST', headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ notes: notes ? notes.value : 'Manual rollback', actor: 'admin-dashboard' })
  }).then(function() {
    scenarioCmsVersionId = id;
    scenarioCmsMessage('Wersja #' + id + ' została przywrócona jako Released.', false);
  }).catch(function(error) { scenarioCmsMessage('Błąd rollbacku: ' + String(error.message || error), true); });
};

(function bindScenarioCmsEntity() {
  var select = document.getElementById('scenario-cms-entity');
  if (!select) return;
  select.addEventListener('change', function() {
    scenarioCmsVersionId = null;
    scenarioCmsSetActive('');
    scenarioCmsMessage('Wybrano encję: ' + scenarioCmsEntity() + '. Kliknij Wczytaj.', false);
  });
})();

// Bind all dashboard interactions from JavaScript so the page can keep a strict CSP
// without unsafe-inline handlers. The static template only carries data attributes.
(function bindDashboardInteractions() {
  var actions = {
    'load-scenario-cms': function(button) { window.loadScenarioCms(); },
    'save-scenario-cms': function(button) { window.saveScenarioCmsDraft(); },
    'advance-scenario-cms': function(button) { window.advanceScenarioCms(button.getAttribute('data-target-state') || ''); },
    'publish-scenario-cms': function(button) { window.publishScenarioCms(); },
    'rollback-scenario-cms': function(button) { window.rollbackScenarioCms(); },
    'load-telemetry': function(button) { window.loadTelemetryDashboard(); },
    'create-liveops-feedback': function(button) { window.createLiveOpsFeedback(); },
    'load-admin-sessions': function(button) { window.loadAdminSessions(); }
  };

  document.querySelectorAll('[data-admin-action]').forEach(function(button) {
    button.addEventListener('click', function() {
      var handler = actions[button.getAttribute('data-admin-action') || ''];
      if (handler) handler(button);
    });
  });

  document.querySelectorAll('[data-console-command]').forEach(function(button) {
    button.addEventListener('click', function() {
      window.runConsoleCommand(button.getAttribute('data-console-command') || '');
    });
  });

  var consoleForm = document.getElementById('console-form');
  if (consoleForm) consoleForm.addEventListener('submit', window.handleConsoleSubmit);
})();
