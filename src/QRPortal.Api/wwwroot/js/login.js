/* login.js - behaviour of the sign-in page.
   Four login panels, one per portal (FRD section 1). The chosen portal is sent with POST /api/auth/login and the
   server refuses an account that belongs to another portal (with the same generic message as a wrong password).
   Each panel has its own link: /?portal=admin | primary | secondary | auditor. A 429 means too many attempts. */
(function () {
  'use strict';

  // `register`: the self-registration link under the form. Primary Customer, Secondary Customer and Auditor accounts can be
  // requested; Administrator accounts are created by an administrator. `approver`: who approves a new registration.
  var PORTALS = {
    Administrator: { slug: 'admin', home: '/dashboard.html', label: 'Administrator',
      desc: 'Full administration of customers, QR codes, documents, reports and settings.' },
    PrimaryCustomer: { slug: 'primary', home: '/primary/dashboard.html', label: 'Primary Customer',
      desc: 'Your sales orders, dispatches, QR codes and documents, and logins for your own customers.',
      register: 'New Customer?' },
    SecondaryCustomer: { slug: 'secondary', home: '/secondary/dashboard.html', label: 'Secondary Customer',
      desc: 'The orders, QR codes and documents your supplier has shared with you.',
      register: 'New Secondary Customer?', approver: 'your primary customer or an administrator' },
    Auditor: { slug: 'auditor', home: '/auditor/dashboard.html', label: 'Auditor',
      desc: 'Read-only access to all QR codes, document status, reports and history.',
      register: 'New Auditor?' }
  };
  var STORE = 'qrportal.login.portal';

  var form = document.getElementById('login-form');
  var userEl = document.getElementById('username');
  var passEl = document.getElementById('password');
  var toggle = document.getElementById('toggle-pw');
  var errEl = document.getElementById('error');
  var capsEl = document.getElementById('caps');
  var submit = document.getElementById('submit');
  var submitLabel = document.getElementById('submit-label');
  var descEl = document.getElementById('portal-desc');
  var infoEl = document.getElementById('info');
  var regEl = document.getElementById('register');
  var regText = document.getElementById('register-text');
  var regLink = document.getElementById('register-link');
  var tabs = Array.prototype.slice.call(document.querySelectorAll('.tab'));
  var portal = null;

  function showError(msg) { errEl.textContent = msg || ''; errEl.hidden = !msg; }
  function showInfo(msg) { infoEl.textContent = msg || ''; infoEl.hidden = !msg; }
  function updateSubmit() { submit.disabled = !(userEl.value.trim() && passEl.value); }
  function homeOf(name) { return (PORTALS[name] || PORTALS.Administrator).home; }

  function store(v) { try { window.localStorage.setItem(STORE, v); } catch (e) { /* private mode: ignore */ } }
  function stored() { try { return window.localStorage.getItem(STORE); } catch (e) { return null; } }

  function fromSlug(slug) {
    var hit = Object.keys(PORTALS).filter(function (k) { return PORTALS[k].slug === slug || k === slug; })[0];
    return hit || null;
  }

  function select(name, focusTab) {
    portal = name;
    var p = PORTALS[name];
    tabs.forEach(function (t) {
      var on = t.getAttribute('data-portal') === name;
      t.setAttribute('aria-selected', on ? 'true' : 'false');
      t.tabIndex = on ? 0 : -1;
      if (on && focusTab) t.focus();
    });
    form.setAttribute('aria-labelledby', 'tab-' + name);
    descEl.textContent = p.desc;
    submitLabel.textContent = 'Sign in to ' + p.label + ' portal';
    document.title = p.label + ' sign in | TriSquare QR Traceability Portal';
    regEl.hidden = !p.register;
    if (p.register) { regText.textContent = p.register; regLink.href = '/register.html?portal=' + p.slug; }
    showError('');
    store(name);
    var url = new URL(window.location.href);
    url.searchParams.set('portal', p.slug);
    url.searchParams.delete('registered');
    window.history.replaceState(null, '', url.pathname + url.search);
  }

  tabs.forEach(function (t, i) {
    t.addEventListener('click', function () { select(t.getAttribute('data-portal')); userEl.focus(); });
    t.addEventListener('keydown', function (e) {           // arrow keys move between tabs (ARIA tabs pattern)
      var d = e.key === 'ArrowRight' ? 1 : e.key === 'ArrowLeft' ? -1 : 0;
      if (!d) return;
      e.preventDefault();
      select(tabs[(i + d + tabs.length) % tabs.length].getAttribute('data-portal'), true);
    });
  });

  // read before select(), which tidies the query string
  var justRegistered = new URLSearchParams(window.location.search).get('registered') === '1';
  select(fromSlug(new URLSearchParams(window.location.search).get('portal')) || fromSlug(stored()) || 'Administrator');
  if (justRegistered) showInfo('Registration submitted. You can sign in once ' + (PORTALS[portal].approver || 'an administrator') + ' approves your account.');
  tabs.forEach(function (t) { t.addEventListener('click', function () { showInfo(''); }); });

  // Already signed in? Go straight to that user's own dashboard.
  fetch('/api/auth/me', { credentials: 'same-origin', headers: { Accept: 'application/json' } })
    .then(function (r) { return r.ok ? r.json().then(function (u) { window.location.replace(homeOf(u.portal)); }) : null; })
    .catch(function () { /* not signed in, or server unreachable: stay on the form */ });

  toggle.addEventListener('click', function () {
    var show = passEl.type === 'password';
    passEl.type = show ? 'text' : 'password';
    toggle.setAttribute('aria-pressed', show ? 'true' : 'false');
    toggle.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
    passEl.focus();
  });

  function caps(e) { if (e.getModifierState) capsEl.hidden = !e.getModifierState('CapsLock'); }
  passEl.addEventListener('keydown', caps);
  passEl.addEventListener('keyup', caps);
  passEl.addEventListener('blur', function () { capsEl.hidden = true; });
  userEl.addEventListener('input', updateSubmit);
  passEl.addEventListener('input', updateSubmit);

  form.addEventListener('submit', function (e) {
    e.preventDefault();
    if (submit.disabled) return;
    showError('');
    submit.disabled = true;
    submit.classList.add('is-loading');

    fetch('/api/auth/login', {
      method: 'POST',
      credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
      body: JSON.stringify({ userName: userEl.value.trim(), password: passEl.value, portal: portal })
    })
      .then(function (r) {
        if (r.ok) { return r.json().then(function (u) { window.location.assign(homeOf(u.portal)); }); }
        passEl.value = '';
        showInfo('');
        if (r.status === 403) {
          // correct password, but the account is pending approval or was rejected: show the server's explanation
          return r.json().catch(function () { return null; }).then(function (d) {
            showError((d && d.detail) || 'Your account cannot sign in yet. Please contact the administrator.');
            passEl.focus();
          });
        }
        if (r.status === 429) showError('Too many attempts. Please wait a minute and try again.');
        else if (r.status === 401) showError('Invalid login ID or password for the ' + PORTALS[portal].label +
          ' portal. Check that you chose the right portal. After several failed attempts the account is locked for a while.');
        else showError('Sign in failed. Please try again.');
        passEl.focus();
      })
      .catch(function () { showError('Cannot reach the server. Check your connection and try again.'); })
      .then(function () { submit.classList.remove('is-loading'); updateSubmit(); });
  });
})();
