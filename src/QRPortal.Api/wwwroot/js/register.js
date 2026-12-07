/* register.js - public self-registration (/register.html?portal=primary | secondary | auditor).
   Only Primary Customer, Secondary Customer and Auditor accounts can be requested; any other portal shows an explanation instead of a form.
   The checks here mirror the server's, for quick feedback; the server validates everything again and decides.
   A new account is "Pending Approval" and cannot sign in until it is approved: by an administrator, or for a secondary customer
   also by the primary customer it named. */
(function () {
  'use strict';

  var KINDS = {
    primary: { api: '/api/registrations/primary-customer', title: 'Register as a Primary Customer', chip: 'Primary Customer portal',
      icon: 'M3 21V8l9-5 9 5v13 M9 21v-6h6v6', nameLabel: 'Contact Person Name', nameField: 'contactName', company: true },
    auditor: { api: '/api/registrations/auditor', title: 'Register as an Auditor', chip: 'Auditor portal',
      icon: 'M6 2h9l5 5v15H6z M14 2v6h6 M9 13l2 2 4-4', nameLabel: 'Full Name', nameField: 'fullName', company: false },
    secondary: { api: '/api/registrations/secondary-customer', title: 'Register as a Secondary Customer', chip: 'Secondary Customer portal',
      icon: 'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2 M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8 M22 21v-2a4 4 0 0 0-3-3.9 M16 3.1a4 4 0 0 1 0 7.8',
      nameLabel: 'Contact Person Name', nameField: 'contactName', company: true, primary: true,
      lead: 'Your account will be active once your supplier (primary customer) or an administrator approves it.' }
  };
  var MIN_PASSWORD = 10;   // matches Auth:MinPasswordLength; the server enforces the configured value
  var LOGIN_ID = /^[A-Za-z0-9][A-Za-z0-9._@-]{2,99}$/;
  var EMAIL = /^[^@\s]+@[^@\s]+\.[^@\s]+$/;
  var MOBILE = /^\+?[0-9]{10,15}$/;

  var slug = (new URLSearchParams(window.location.search).get('portal') || '').toLowerCase();
  var kind = KINDS[slug];
  var $ = function (id) { return document.getElementById(id); };
  var form = $('reg-form'), okEl = $('reg-ok'), errEl = $('reg-error'), submit = $('reg-submit');

  if (!kind) {
    $('reg-title').textContent = 'Registration not available';
    $('reg-lead').hidden = true;
    $('not-allowed').hidden = false;
    return;
  }

  // ---- set the form up for this kind of account ----
  document.title = kind.title + ' | TriSquare QR Traceability Portal';
  $('reg-title').textContent = kind.title;
  $('signin-link').href = '/?portal=' + slug;
  var chip = $('reg-chip');
  var ns = 'http://www.w3.org/2000/svg', svg = document.createElementNS(ns, 'svg'), path = document.createElementNS(ns, 'path');
  svg.setAttribute('viewBox', '0 0 24 24'); svg.setAttribute('aria-hidden', 'true'); path.setAttribute('d', kind.icon);
  svg.appendChild(path); chip.append(svg, kind.chip); chip.hidden = false;
  $('name-label').firstChild.textContent = kind.nameLabel + ' ';
  if (kind.lead) $('reg-lead').textContent = kind.lead;
  Array.prototype.forEach.call(document.querySelectorAll('[data-only]'), function (n) {   // data-only: the kinds that show the field
    var on = n.getAttribute('data-only').split(' ').indexOf(slug) >= 0;
    n.hidden = !on;
    Array.prototype.forEach.call(n.querySelectorAll('input, select'), function (i) { i.disabled = !on; });
  });
  form.hidden = false;

  // ---- field errors ----
  // server keys (model validation uses PascalCase property names; field errors use camelCase) -> input id
  var FIELD_OF = { companyname: 'companyName', contactname: 'name', fullname: 'name', name: 'name', email: 'email', mobile: 'mobile',
    username: 'userName', password: 'password', confirmpassword: 'confirmPassword', primarycustomerid: 'primaryCustomerId' };
  var FIELDS = ['primaryCustomerId', 'companyName', 'name', 'email', 'mobile', 'userName', 'password', 'confirmPassword'];

  function setFieldError(id, msg) {
    var input = $(id), box = $('err-' + id);
    if (!input || !box) return false;
    box.textContent = msg || ''; box.hidden = !msg;
    if (msg) { input.setAttribute('aria-invalid', 'true'); input.setAttribute('aria-describedby', 'err-' + id); }
    else {
      input.removeAttribute('aria-invalid');
      if ($('help-' + id)) input.setAttribute('aria-describedby', 'help-' + id); else input.removeAttribute('aria-describedby');
    }
    return true;
  }
  function clearErrors() { FIELDS.forEach(function (f) { setFieldError(f, ''); }); show(errEl, ''); }
  function show(node, msg) { node.textContent = msg || ''; node.hidden = !msg; }
  function focusFirstInvalid() { var f = form.querySelector('[aria-invalid="true"]'); if (f) f.focus(); }

  // ---- client-side checks (same rules as the server) ----
  function normalizeMobile(v) { return v.replace(/[\s\-().]/g, ''); }
  function passwordProblem(p, user) {
    if (!p) return 'Password is required.';
    if (p.length < MIN_PASSWORD) return 'Password must be at least ' + MIN_PASSWORD + ' characters.';
    var classes = (/[a-z]/.test(p) ? 1 : 0) + (/[A-Z]/.test(p) ? 1 : 0) + (/[0-9]/.test(p) ? 1 : 0) + (/[^A-Za-z0-9]/.test(p) ? 1 : 0);
    if (classes < 3) return 'Password must contain at least three of: lowercase, uppercase, digit, symbol.';
    if (user.length >= 3 && p.toLowerCase().indexOf(user.toLowerCase()) >= 0) return 'Password must not contain your login ID.';
    return null;
  }
  function values() {
    return {
      primaryCustomerId: $('primaryCustomerId').value, companyName: $('companyName').value.trim(), name: $('name').value.trim(), email: $('email').value.trim(),
      mobile: $('mobile').value.trim(), userName: $('userName').value.trim(),
      password: $('password').value, confirmPassword: $('confirmPassword').value
    };
  }
  function validate(v) {
    var e = {};
    if (kind.primary && !v.primaryCustomerId) e.primaryCustomerId = 'Search for and choose your supplier (primary customer).';
    if (kind.company && !v.companyName) e.companyName = 'Customer / company name is required.';
    if (!v.name) e.name = kind.nameLabel + ' is required.';
    if (!v.email) e.email = 'Email address is required.'; else if (!EMAIL.test(v.email)) e.email = 'Enter a valid email address.';
    if (!v.mobile) e.mobile = 'Mobile number is required.';
    else if (!MOBILE.test(normalizeMobile(v.mobile))) e.mobile = 'Enter a valid mobile number: 10 to 15 digits, optionally starting with +.';
    if (!v.userName) e.userName = 'Login ID is required.';
    else if (!LOGIN_ID.test(v.userName)) e.userName = 'Login ID must be 3-100 characters: letters, digits and . _ - @, starting with a letter or digit.';
    var pw = passwordProblem(v.password, v.userName); if (pw) e.password = pw;
    if (!v.confirmPassword) e.confirmPassword = 'Please confirm the password.';
    else if (v.password !== v.confirmPassword) e.confirmPassword = 'The two passwords do not match.';
    return e;
  }

  // re-check a field when the user leaves it, once they have typed something
  FIELDS.forEach(function (f) {
    var input = $(f);
    input.addEventListener('blur', function () {
      if (!input.value || input.disabled) return;
      var e = validate(values());
      setFieldError(f, e[f] || '');
    });
    input.addEventListener('input', function () { if (input.getAttribute('aria-invalid')) setFieldError(f, ''); });
  });

  // ---- supplier lookup (secondary only): names of portal-enabled primary customers matching 3+ typed letters ----
  if (kind.primary) {
    var search = $('primarySearch'), pick = $('primaryCustomerId'), timer = null, seq = 0;
    var setOptions = function (rows, note) {
      var first = document.createElement('option'); first.value = ''; first.textContent = note;
      pick.replaceChildren(first);
      rows.forEach(function (r) { var o = document.createElement('option'); o.value = String(r.id); o.textContent = r.name; pick.appendChild(o); });
      if (rows.length === 1) { pick.value = String(rows[0].id); setFieldError('primaryCustomerId', ''); }
    };
    search.addEventListener('input', function () {
      clearTimeout(timer);
      var q = search.value.trim();
      if (q.length < 3) { setOptions([], 'Search above, then choose your supplier'); return; }
      timer = setTimeout(function () {
        var mine = ++seq;
        fetch('/api/registrations/primary-customers?q=' + encodeURIComponent(q), { credentials: 'same-origin', headers: { Accept: 'application/json' } })
          .then(function (r) { if (r.status === 429) throw new Error('Too many searches. Wait a minute and try again.'); if (!r.ok) throw new Error('Search failed.'); return r.json(); })
          .then(function (rows) { if (mine === seq) setOptions(rows, rows.length ? 'Choose your supplier (' + rows.length + ' found)' : 'No primary customer matches "' + q + '"'); })
          .catch(function (e) { if (mine === seq) setOptions([], e.message); });
      }, 300);
    });
    pick.addEventListener('change', function () { if (pick.value) setFieldError('primaryCustomerId', ''); });
  }

  $('toggle-pw').addEventListener('click', function () {
    var show = $('password').type === 'password';
    $('password').type = $('confirmPassword').type = show ? 'text' : 'password';
    this.setAttribute('aria-pressed', show ? 'true' : 'false');
    this.setAttribute('aria-label', show ? 'Hide passwords' : 'Show passwords');
  });

  // ---- submit ----
  form.addEventListener('submit', function (ev) {
    ev.preventDefault();
    if (submit.disabled) return;
    clearErrors();
    var v = values(), errors = validate(v);
    Object.keys(errors).forEach(function (f) { setFieldError(f, errors[f]); });
    if (Object.keys(errors).length) { show(errEl, 'Please correct the highlighted fields.'); focusFirstInvalid(); return; }

    var body = { email: v.email, mobile: v.mobile, userName: v.userName, password: v.password, confirmPassword: v.confirmPassword };
    body[kind.nameField] = v.name;
    if (kind.company) body.companyName = v.companyName;
    if (kind.primary) body.primaryCustomerId = parseInt(v.primaryCustomerId, 10);

    submit.disabled = true;
    submit.classList.add('is-loading');
    fetch(kind.api, {
      method: 'POST', credentials: 'same-origin',
      headers: { 'Content-Type': 'application/json', Accept: 'application/json' },
      body: JSON.stringify(body)
    }).then(function (r) {
      return r.text().then(function (t) {
        var d = null; try { d = t ? JSON.parse(t) : null; } catch (e) { d = null; }
        if (r.ok) return success(d);
        if (r.status === 429) { show(errEl, 'Too many registration attempts from this network. Please try again later.'); return; }
        var shown = false;
        if (d && d.errors) Object.keys(d.errors).forEach(function (k) {
          var id = FIELD_OF[String(k).toLowerCase()];
          if (id && setFieldError(id, d.errors[k][0])) shown = true;
        });
        show(errEl, shown ? 'Please correct the highlighted fields.' : ((d && (d.detail || d.title)) || 'Registration failed. Please try again.'));
        focusFirstInvalid();
      });
    }).catch(function () {
      show(errEl, 'Cannot reach the server. Check your connection and try again.');
    }).then(function () {
      submit.classList.remove('is-loading');
      if (okEl.hidden) submit.disabled = false;
    });
  });

  function success(d) {
    $('password').value = ''; $('confirmPassword').value = '';
    Array.prototype.forEach.call(form.querySelectorAll('input'), function (i) { i.disabled = true; });
    show(okEl, ((d && d.message) || 'Your registration has been submitted.') + ' Taking you to the sign-in page…');
    okEl.scrollIntoView({ block: 'nearest' });
    setTimeout(function () { window.location.assign('/?portal=' + slug + '&registered=1'); }, 3500);
  }
})();
