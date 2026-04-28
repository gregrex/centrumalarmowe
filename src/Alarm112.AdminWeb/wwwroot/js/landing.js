(function () {
  'use strict';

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
  if (!form || !statusEl) return;

  form.addEventListener('submit', async function (event) {
    event.preventDefault();
    statusEl.textContent = 'Wysyłanie...';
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
        statusEl.textContent = data.message || 'Dziękujemy. Odpiszemy wkrótce.';
        statusEl.className = 'form-status ok';
        form.reset();
      } else {
        var msg = data.errors?.general?.[0] || data.title || 'Nie udało się wysłać zapytania.';
        statusEl.textContent = msg;
        statusEl.className = 'form-status err';
      }
    } catch (error) {
      statusEl.textContent = 'Nie udało się połączyć. Spróbuj ponownie.';
      statusEl.className = 'form-status err';
    }
  });
})();
