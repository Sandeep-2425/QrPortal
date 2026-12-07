(function () {
  'use strict';
  var A = window.App;

  document.addEventListener('app:ready', function (e) {
    var u = e.detail.user;
    var dl = document.getElementById('profile');
    [['Name', u.displayName], ['User name', u.userName], ['Email', u.email], ['Type', A.splitType(u.userType)],
     ['Roles', u.roles.map(A.splitType).join(', ') || '-'], ['Last sign-in', A.fmtDate(u.lastLoginUtc, true)]]
      .forEach(function (row) { dl.appendChild(A.el('dt', {}, row[0])); dl.appendChild(A.el('dd', {}, row[1])); });

    var form = document.getElementById('pw-form');
    var msg = document.getElementById('pw-msg');
    var save = document.getElementById('pw-save');
    function show(text, ok) { msg.textContent = text || ''; msg.className = ok ? 'form-ok' : 'form-error'; msg.hidden = !text; }

    form.addEventListener('submit', function (ev) {
      ev.preventDefault();
      var cur = document.getElementById('cur').value, n1 = document.getElementById('new1').value, n2 = document.getElementById('new2').value;
      if (!cur || !n1) return show('Fill in all fields.');
      if (n1 !== n2) return show('The new passwords do not match.');
      show('');
      save.disabled = true;
      A.api('/api/auth/change-password', { method: 'POST', body: { currentPassword: cur, newPassword: n1 } })
        .then(function () { form.reset(); show('Password changed.', true); })
        .catch(function (err) { show(err.message); })
        .then(function () { save.disabled = false; });
    });
  });
})();
