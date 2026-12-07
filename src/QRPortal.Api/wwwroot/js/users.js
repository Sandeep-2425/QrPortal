(function () {
  'use strict';
  var A = window.App, el = A.el;
  var ADMIN_ROLES = ['Administrator'];   // this page adds administrator accounts only

  var listBox = document.getElementById('list');
  var listMsg = document.getElementById('list-msg');
  var countEl = document.getElementById('count');
  var dlg = document.getElementById('dlg');
  var form = document.getElementById('form');
  var formErr = document.getElementById('form-error');
  var save = document.getElementById('save');
  var me = null;

  function flash(text, ok) { listMsg.textContent = text || ''; listMsg.className = ok ? 'form-ok' : 'form-error'; listMsg.hidden = !text; }

  /** This page lists administrator accounts only; customer and other staff accounts are managed elsewhere (Accounts & Registrations). */
  function isAdmin(u) { return (u.roles || []).indexOf('Administrator') >= 0; }

  function render(users) {
    users = users.filter(isAdmin);
    countEl.textContent = users.length + (users.length === 1 ? ' administrator' : ' administrators');
    if (!users.length) { listBox.replaceChildren(el('p', { class: 'empty' }, 'No administrator accounts.')); return; }
    var head = el('thead', {}, [el('tr', {}, ['User name', 'Name', 'Type', 'Roles', 'Status', 'Last sign-in', ''].map(function (h) { return el('th', {}, h); }))]);
    var body = el('tbody', {}, users.map(function (u) {
      var self = u.id === me.id;
      var toggle = el('button', { class: 'btn btn-sm' + (u.isActive ? ' btn-danger' : ''), type: 'button', disabled: self,
        title: self ? 'You cannot deactivate your own account' : false,
        onclick: function () { setActive(u, !u.isActive); } }, u.isActive ? 'Deactivate' : 'Activate');
      return el('tr', {}, [
        el('td', {}, [el('strong', {}, u.userName), self ? el('span', { class: 'muted' }, ' (you)') : '']),
        el('td', {}, [u.displayName, el('div', { class: 'muted' }, u.email)]),
        el('td', {}, A.splitType(u.userType)),
        el('td', {}, u.roles.map(A.splitType).join(', ') || '-'),
        el('td', {}, u.registrationStatus && u.registrationStatus !== 'Approved'
          ? [el('span', { class: 'badge ' + (u.registrationStatus === 'Rejected' ? 'bad' : 'warn') }, u.registrationStatus === 'Rejected' ? 'Rejected' : 'Pending Approval')]
          : [el('span', { class: 'badge ' + (u.isActive ? 'ok' : 'bad') }, u.isActive ? 'Active' : 'Inactive')]),
        el('td', { class: 'nowrap' }, A.fmtDate(u.lastLoginUtc, true)),
        el('td', { class: 'num' }, [toggle])
      ]);
    }));
    listBox.replaceChildren(el('table', {}, [head, body]));
  }

  function load() {
    return A.api('/api/users').then(render).catch(function (e) {
      listBox.replaceChildren(el('p', { class: 'empty' }, e.status === 403 ? 'Only administrators can manage users.' : e.message));
    });
  }

  function setActive(u, active) {
    if (!active && !window.confirm('Deactivate ' + u.userName + '? They will be signed out immediately.')) return;
    flash('');
    A.api('/api/users/' + u.id + '/active', { method: 'PUT', body: { isActive: active } })
      .then(function () { flash(u.userName + (active ? ' activated.' : ' deactivated.'), true); return load(); })
      .catch(function (e) { flash(e.message); });
  }

  function openDialog() {
    form.reset();
    formErr.hidden = true;
    dlg.showModal();
    document.getElementById('f-user').focus();
  }

  form.addEventListener('submit', function (ev) {
    ev.preventDefault();
    var roles = ADMIN_ROLES.slice();
    var body = {
      userName: document.getElementById('f-user').value.trim(),
      displayName: document.getElementById('f-name').value.trim(),
      email: document.getElementById('f-email').value.trim(),
      password: document.getElementById('f-pass').value,
      userType: 'Internal',
      roles: roles
    };
    if (!body.userName || !body.displayName || !body.email || !body.password) { formErr.textContent = 'Fill in all fields.'; formErr.hidden = false; return; }
    formErr.hidden = true;
    save.disabled = true;
    A.api('/api/users', { method: 'POST', body: body })
      .then(function (created) { dlg.close(); flash('Administrator ' + created.userName + ' created.', true); return load(); })
      .catch(function (e) { formErr.textContent = e.message; formErr.hidden = false; })
      .then(function () { save.disabled = false; });
  });

  document.getElementById('add').addEventListener('click', openDialog);
  document.getElementById('cancel').addEventListener('click', function () { dlg.close(); });

  document.addEventListener('app:ready', function (e) {
    me = e.detail.user;
    if (me.roles.indexOf('Administrator') < 0) {   // display only; the API enforces this too
      document.getElementById('content').replaceChildren(el('p', { class: 'empty' }, 'Only administrators can manage users.'));
      return;
    }
    load();
  });
})();
