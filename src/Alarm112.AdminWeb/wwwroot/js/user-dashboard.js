/* user-dashboard.js — Alarm112 PlayerDashboard
 * All user-visible strings use textContent (never innerHTML) to prevent XSS.
 */
(function () {
  'use strict';

  var i18n = window.Alarm112I18n;

  function t(key) {
    return i18n ? i18n.t(key) : key;
  }

  function roleLabel(role) {
    var normalized = String(role || '');
    if (normalized === 'dispatcher') normalized = 'Dispatcher';
    if (normalized === 'operator') normalized = 'CallOperator';
    if (normalized === 'coordinator') normalized = 'OperationsCoordinator';
    if (normalized === 'crisis_officer') normalized = 'CrisisOfficer';
    return i18n ? i18n.translateRole(normalized) : normalized;
  }

  function contentLabel(key) {
    var value = t('content.' + String(key || ''));
    return value === 'content.' + String(key || '') ? String(key || '') : value;
  }

  // Mobile menu
  var menuBtn = document.getElementById('mobile-menu-btn');
  var nav = document.querySelector('.site-nav');
  if (menuBtn && nav) {
    menuBtn.addEventListener('click', function () { nav.classList.toggle('open'); });
    document.addEventListener('click', function (e) {
      if (!menuBtn.contains(e.target) && !nav.contains(e.target)) nav.classList.remove('open');
    });
  }

  function setText(id, value) {
    var el = document.getElementById(id);
    if (el) el.textContent = String(value ?? '–');
  }

  function makeEl(tag, className, text) {
    var el = document.createElement(tag);
    if (className) el.className = className;
    if (text !== undefined) el.textContent = String(text);
    return el;
  }

  function applyApiStatus(api) {
    var dot = document.getElementById('api-status-dot');
    var label = document.getElementById('api-status-label');
    if (!dot || !label) return;

    if (api?.status === 'online') {
      dot.className = 'status-bar-dot ok';
      label.textContent = 'API online · ' + (api.service ?? 'Alarm112.Api') + ' · ' + (api.version ?? 'v26');
      var storeItem = document.getElementById('store-status-item');
      var storeLabel = document.getElementById('store-label');
      if (api.store && storeItem && storeLabel) {
        storeItem.style.display = '';
        storeLabel.textContent = api.store;
      }
      setText('m-api', 'OK');
      setText('m-api-sub', api.service ?? 'Alarm112.Api');
      return;
    }

    dot.className = 'status-bar-dot err';
    label.textContent = 'API offline · ' + (api?.error ?? t('common.error'));
    setText('m-api', 'ERR');
    setText('m-api-sub', api?.error ?? t('common.offline'));
  }

  function applyHome(home) {
    var badge = document.getElementById('home-badge');
    var summary = document.getElementById('home-summary');
    var list = document.getElementById('home-cards');
    if (!list) return;

    if (home?.status !== 'ok') {
      if (summary) summary.textContent = home?.error ?? t('common.error');
      if (badge) badge.textContent = t('common.error');
      setText('m-cards', '–');
      setText('m-cards-sub', home?.error ?? t('common.offline'));
      return;
    }

    var cards = home.cards ?? [];
    if (badge) badge.textContent = cards.length + ' cards';
    if (summary) {
      summary.textContent = (home.defaultScreen ? t('app.content.screen') + ': ' + home.defaultScreen : '') +
        (home.continueSummary ? ' · ' + home.continueSummary : '') || t('app.content.homeLoaded');
    }
    setText('m-cards', cards.length);
    setText('m-cards-sub', cards.length + ' ' + t('app.content.cards'));

    list.innerHTML = '';
    (cards.length === 0 ? [null] : cards.slice(0, 6)).forEach(function (card) {
      var li = makeEl('li', 'card-list-item');
      li.appendChild(makeEl('span', 'card-list-dot', null));
      li.appendChild(makeEl('span', 'card-list-title', card ? (card.title ?? contentLabel(card.labelKey) ?? card.id ?? '–') : t('app.content.noHomeCards')));
      if (card && (card.subtitle || card.type)) li.appendChild(makeEl('span', 'card-list-meta', card.subtitle ?? card.type ?? ''));
      list.appendChild(li);
    });
  }

  function applyChapters(chapters) {
    var badge = document.getElementById('campaign-badge');
    var content = document.getElementById('campaign-content');
    if (!content) return;

    if (chapters?.status !== 'ok') {
      if (badge) badge.textContent = t('common.error');
      content.innerHTML = '';
      content.appendChild(makeEl('p', 'quickplay-loading', chapters?.error ?? t('common.error')));
      setText('m-chapters', '–');
      setText('m-chapters-sub', t('common.offline'));
      return;
    }

    var items = chapters.items ?? [];
    if (badge) badge.textContent = (chapters.chapterCount ?? 0) + ' ' + t('app.content.chapters');
    setText('m-chapters', chapters.chapterCount ?? 0);
    setText('m-chapters-sub', (chapters.missionNodeCount ?? 0) + ' ' + t('app.content.missions'));

    content.innerHTML = '';
    content.appendChild(makeEl('p', 'campaign-summary',
      (chapters.chapterCount ?? 0) + ' ' + t('app.content.chapters') + ' · ' + (chapters.missionNodeCount ?? 0) + ' ' + t('app.content.missions')));

    items.slice(0, 5).forEach(function (chapter, index) {
      var row = makeEl('div', 'chapter-item');
      row.appendChild(makeEl('span', 'chapter-num', (index + 1) + '.'));
      row.appendChild(makeEl('span', 'chapter-name', contentLabel(chapter.titleKey) ?? chapter.chapterId ?? (t('app.content.chapter') + ' ' + (index + 1))));
      row.appendChild(makeEl('span', 'chapter-nodes', (chapter.nodes?.length ?? 0) + ' ' + t('app.content.missions')));
      content.appendChild(row);
    });

    if (items.length > 5) {
      content.appendChild(makeEl('p', 'quickplay-loading', '+ ' + (items.length - 5) + ' ' + t('app.content.moreChapters')));
    }
  }

  function diffClass(difficulty) {
    if (!difficulty) return '';
    var lowered = String(difficulty).toLowerCase();
    if (lowered.includes('easy') || lowered.includes('niski') || lowered.includes('łatwy')) return 'easy';
    if (lowered.includes('hard') || lowered.includes('wysoki') || lowered.includes('trudny')) return 'hard';
    return 'medium';
  }

  function applyMissionEntry(entry) {
    var content = document.getElementById('mission-entry-content');
    if (!content) return;

    content.innerHTML = '';
    if (entry?.status !== 'ok') {
      content.appendChild(makeEl('p', 'quickplay-loading', entry?.error ?? t('common.error')));
      return;
    }

    content.appendChild(makeEl('span', 'me-difficulty ' + diffClass(entry.difficulty), entry.difficulty ?? 'unknown'));
    content.appendChild(makeEl('p', 'me-title', contentLabel(entry.title) ?? entry.missionId ?? 'Demo mission'));
    content.appendChild(makeEl('p', 'me-meta', entry.recommendedRole ? t('app.content.role') + ': ' + roleLabel(entry.recommendedRole) : t('app.content.showcaseMission')));

    var tags = entry.riskTags ?? [];
    if (tags.length > 0) {
      var tagsEl = makeEl('div', 'me-tags');
      tags.slice(0, 4).forEach(function (tag) { tagsEl.appendChild(makeEl('span', 'me-tag', tag)); });
      content.appendChild(tagsEl);
    }
  }

  function applyBriefing(briefing) {
    var badge = document.getElementById('briefing-badge');
    if (briefing?.status !== 'ok') {
      if (badge) badge.textContent = t('common.error');
      setText('briefing-title', briefing?.error ?? t('common.error'));
      return;
    }

    if (badge) badge.textContent = briefing.difficulty ?? 'showcase';
    setText('briefing-title', contentLabel(briefing.title) ?? t('app.content.showcaseMission'));

    var metaRow = document.getElementById('briefing-meta-row');
    if (metaRow) {
      metaRow.style.display = '';
      setText('briefing-difficulty', briefing.difficulty ?? '–');
      setText('briefing-time', briefing.estimatedMinutes ? briefing.estimatedMinutes + ' min' : '–');
    }

    var objectives = briefing.primaryObjectives ?? [];
    var objSection = document.getElementById('briefing-objectives-section');
    var objList = document.getElementById('briefing-objectives');
    if (objSection && objList && objectives.length > 0) {
      objSection.style.display = '';
      objList.innerHTML = '';
      objectives.slice(0, 5).forEach(function (objective) { objList.appendChild(makeEl('li', null, contentLabel(objective))); });
    }

    var roles = briefing.recommendedRoles ?? [];
    var roleSection = document.getElementById('briefing-roles-section');
    var rolesDiv = document.getElementById('briefing-roles');
    if (roleSection && rolesDiv && roles.length > 0) {
      roleSection.style.display = '';
      rolesDiv.innerHTML = '';
      roles.forEach(function (role) { rolesDiv.appendChild(makeEl('span', 'role-chip', roleLabel(role))); });
    }
  }

  function applyQuickPlay(qp) {
    var content = document.getElementById('quickplay-content');
    setText('m-role', qp?.preferredRole ? roleLabel(qp.preferredRole) : '–');
    setText('m-role-sub', qp?.difficulty ?? t('common.loading'));
    if (!content) return;

    content.innerHTML = '';
    if (qp?.status !== 'ok') {
      content.appendChild(makeEl('p', 'quickplay-loading', qp?.error ?? t('common.error')));
      return;
    }

    var box = makeEl('div', 'qp-scenario');
    box.appendChild(makeEl('span', 'qp-label', t('app.content.scenario')));
    box.appendChild(makeEl('span', 'qp-value', qp.scenarioId ?? 'showcase-demo'));
    if (qp.difficulty) {
      box.appendChild(makeEl('span', 'qp-label', t('app.content.difficulty')));
      box.appendChild(makeEl('span', 'qp-meta', qp.difficulty));
    }
    if (qp.incidentCount != null) {
      box.appendChild(makeEl('span', 'qp-label', t('app.content.incidents')));
      box.appendChild(makeEl('span', 'qp-meta', qp.incidentCount + ' ' + t('app.content.active')));
    }

    var roles = qp.recommendedRoles ?? [];
    if (roles.length > 0) {
      box.appendChild(makeEl('span', 'qp-label', t('app.content.roles')));
      var chips = makeEl('div', 'qp-roles');
      roles.forEach(function (role) { chips.appendChild(makeEl('span', 'qp-role-chip', roleLabel(role))); });
      box.appendChild(chips);
    }

    content.appendChild(box);
    setText('m-role', qp.preferredRole ? roleLabel(qp.preferredRole) : roleLabel(roles[0] ?? '–'));
    setText('m-role-sub', qp.difficulty ?? '–');
  }

  function applyShowcase(showcase) {
    var badge = document.getElementById('showcase-badge');
    if (showcase?.status !== 'ok') {
      if (badge) badge.textContent = t('common.error');
      setText('showcase-title', showcase?.error ?? t('common.error'));
      return;
    }

    if (badge) badge.textContent = showcase.recommendedRole ? roleLabel(showcase.recommendedRole) : 'showcase';
    var localizedShowcaseTitle = showcase.missionId ? contentLabel(showcase.missionId + '.title') : null;
    setText('showcase-title', localizedShowcaseTitle ?? (showcase.title ? (showcase.missionId ? showcase.title + ' · ' + showcase.missionId : showcase.title) : (showcase.missionId ?? t('app.content.showcaseMission'))));

    var steps = showcase.steps ?? [];
    var stepsSection = document.getElementById('showcase-steps-section');
    var stepsList = document.getElementById('showcase-steps');
    if (stepsSection && stepsList && steps.length > 0) {
      stepsSection.style.display = '';
      stepsList.innerHTML = '';
      steps.slice(0, 8).forEach(function (step) {
        var li = makeEl('li', 'showcase-step', step.title ?? step.description ?? step.type ?? JSON.stringify(step));
        stepsList.appendChild(li);
      });
    }
  }

  async function loadDashboard() {
    var dot = document.getElementById('api-status-dot');
    var label = document.getElementById('api-status-label');
    if (dot) dot.className = 'status-bar-dot loading';

    try {
      var response = await fetch('/api/user/dashboard', { signal: AbortSignal.timeout(8000) });
      if (!response.ok) {
        if (dot) dot.className = 'status-bar-dot err';
        if (label) label.textContent = 'Dashboard returned HTTP ' + response.status;
        return;
      }

      var data = await response.json();
      applyApiStatus(data.api);
      applyHome(data.home);
      applyChapters(data.chapters);
      applyMissionEntry(data.missionEntry);
      applyBriefing(data.briefing);
      applyQuickPlay(data.quickPlay);
      applyShowcase(data.showcase);
    } catch (error) {
      if (dot) dot.className = 'status-bar-dot err';
      if (label) label.textContent = 'Connection failed: ' + error.message;
      setText('m-api', 'ERR');
      setText('m-api-sub', error.message);
    }
  }

  loadDashboard();
})();
