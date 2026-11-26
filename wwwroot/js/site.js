
(function () {
    const root = document.documentElement;
    const btn = document.getElementById('themeToggle');
    const icon = btn ? btn.querySelector('i') : null;

    function apply(theme) {
        root.setAttribute('data-bs-theme', theme);
        if (icon) icon.className = theme === 'dark' ? 'bi bi-sun-fill' : 'bi bi-moon-stars-fill';
        if (btn) btn.setAttribute('aria-label', theme === 'dark' ? 'Switch to light mode' : 'Switch to dark mode');
    }
    apply(root.getAttribute('data-bs-theme') || 'light');

    if (btn) btn.addEventListener('click', () => {
        const next = root.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        try { localStorage.setItem('st-theme', next); } catch (e) { }
        apply(next);
    });
})();


document.addEventListener('submit', function (e) {
    const form = e.target;
    if (form.hasAttribute('data-no-spinner')) return;
    if (window.jQuery && jQuery(form).valid && !jQuery(form).valid()) return;

    form.querySelectorAll('button[type=submit]:not([data-no-spinner])').forEach(btn => {
        if (btn.dataset.busy) return;
        btn.dataset.busy = '1';
        btn.dataset.original = btn.innerHTML;
        setTimeout(() => {
            btn.disabled = true;
            btn.innerHTML = '<span class="spinner-border spinner-border-sm me-2" role="status" aria-hidden="true"></span>Processing...';
        }, 0);
    });
});

window.addEventListener('pageshow', function (e) {
    if (!e.persisted) return;
    document.querySelectorAll('button[data-busy]').forEach(btn => {
        btn.disabled = false; btn.innerHTML = btn.dataset.original; delete btn.dataset.busy;
    });
});

document.addEventListener('DOMContentLoaded', function () {
    document.querySelectorAll('.toast-area .toast').forEach(el => new bootstrap.Toast(el, { delay: 5000 }).show());
});

window.stFormatINR = n => new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', maximumFractionDigits: 0 }).format(n);
window.stAntiForgeryToken = () => document.querySelector('#af-token input[name=__RequestVerificationToken]')?.value;
document.addEventListener('error', function (e) {
  const img = e.target;
  if (img && img.tagName === 'IMG' && img.dataset.fallback && !img.dataset.failed) {
    img.dataset.failed = '1';
    img.src = img.dataset.fallback;
  }
}, true);

(function () {
  // Client-side validation for the admin modal forms: errors appear under the fields
  document.addEventListener('submit', function (e) {
    var form = e.target;
    if (!form.matches || !form.matches('form[data-admin-form]')) return;
    if (!form.checkValidity()) {
      e.preventDefault();
      e.stopImmediatePropagation();   // also stops the spinner script, so the button stays usable
      form.classList.add('was-validated');
      var bad = form.querySelector(':invalid');
      if (bad) bad.focus();
    }
  }, true);

  // Add / edit modals: reset the form, then fill it from the row on the clicked button
  document.querySelectorAll('.modal[data-admin-modal]').forEach(function (modal) {
    modal.addEventListener('show.bs.modal', function (ev) {
      var form = modal.querySelector('form');
      form.reset();
      form.classList.remove('was-validated');
      var title = modal.querySelector('.js-title');
      var raw = ev.relatedTarget && ev.relatedTarget.getAttribute('data-row');

      if (!raw) { if (title) title.textContent = modal.dataset.titleAdd; return; }

      var row = {};
      try { row = JSON.parse(raw); } catch (e) { }
      Object.keys(row).forEach(function (key) {
        var value = row[key];
        if (Array.isArray(value)) {
          form.querySelectorAll('input[type=checkbox][name="' + key + '"]').forEach(function (cb) {
            cb.checked = value.indexOf(parseInt(cb.value, 10)) >= 0;
          });
          return;
        }
        var el = form.querySelector('[name="' + key + '"]');
        if (el && el.type !== 'checkbox') el.value = value == null ? '' : value;
      });
      if (title) title.textContent = modal.dataset.titleEdit;
    });
  });

  // Delete and cancel dialogs: show the name and send the id
  document.querySelectorAll('.modal[data-delete-modal]').forEach(function (modal) {
    modal.addEventListener('show.bs.modal', function (ev) {
      var b = ev.relatedTarget; if (!b) return;
      modal.querySelector('[name=id]').value = b.dataset.id;
      modal.querySelector('.js-name').textContent = b.dataset.name;
    });
  });
})();