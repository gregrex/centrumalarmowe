(function () {
  'use strict';

  var i18n = window.Alarm112I18n;
  var t = i18n ? i18n.t : function (key) { return key; };

  function applyRoleLabels() {
    document.querySelectorAll('[data-role-label]').forEach(function (el) {
      if (i18n) el.textContent = i18n.translateRole(el.getAttribute('data-role-label'));
    });
  }

  // Mobile menu toggle
  var menuBtn = document.getElementById('mobile-menu-btn');
  var nav = document.querySelector('.site-nav');
  if (menuBtn && nav) {
    menuBtn.addEventListener('click', function () {
      nav.classList.toggle('open');
    });
    document.addEventListener('click', function (e) {
      if (!menuBtn.contains(e.target) && !nav.contains(e.target)) {
        nav.classList.remove('open');
      }
    });
  }

  // Contact form
  var form = document.getElementById('contact-form');
  var statusEl = document.getElementById('contact-status');
  applyRoleLabels();
  window.addEventListener('alarm112:language-changed', applyRoleLabels);
  if (!form || !statusEl) return;

  form.addEventListener('submit', async function (event) {
    event.preventDefault();
    statusEl.textContent = t('landing.form.sending');
    statusEl.className = 'form-status';

    var payload = {
      name:    (document.getElementById('lead-name')?.value || '').trim(),
      email:   (document.getElementById('lead-email')?.value || '').trim(),
      company: (document.getElementById('lead-company')?.value || '').trim(),
      message: (document.getElementById('lead-message')?.value || '').trim()
    };

    try {
      var response = await fetch('/api/public/contact', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(payload),
        signal: AbortSignal.timeout(8000)
      });

      var data = await response.json();
      if (response.ok) {
        statusEl.textContent = t('landing.form.success');
        statusEl.className = 'form-status ok';
        form.reset();
      } else {
        var msg = data.errors?.general?.[0] || data.title || t('landing.form.failed');
        statusEl.textContent = msg;
        statusEl.className = 'form-status err';
      }
    } catch (error) {
      statusEl.textContent = t('landing.form.connectionFailed');
      statusEl.className = 'form-status err';
    }
  });
})();
