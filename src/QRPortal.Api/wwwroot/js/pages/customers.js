/* pages/customers.js - Administrator: primary customer accounts (a SAP customer promoted to a portal customer, with its login). */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  document.addEventListener('app:ready', function () {
    var box = document.getElementById('page');
    var msg = el('p', { role: 'status', hidden: true });
    var holder = el('div');
    box.append(msg, holder);

    function addDialog() {
      A.api('/api/customers/available').then(function (list) {
        if (!list.length) { UI.flash(msg, 'No synchronised SAP customers are waiting to be added.'); return; }
        UI.form({ title: 'Add primary customer', submit: 'Create account', fields: [
          { name: 'sapCustomerId', label: 'SAP customer', type: 'select', options: list.map(function (c) { return { value: c.id, label: c.cardName + ' (' + c.cardCode + ')' }; }) },
          { name: 'displayName', label: 'Contact name', required: true }, { name: 'userName', label: 'Login user name', required: true },
          { name: 'email', label: 'Email', type: 'email', required: true },
          { name: 'password', label: 'Initial password', type: 'password', required: true, max: 128, help: 'At least 10 characters, three of: lowercase, uppercase, digit, symbol.' }
        ], onSubmit: function (v) {
          return A.api('/api/customers', { method: 'POST', body: { sapCustomerId: parseInt(v.sapCustomerId, 10), displayName: v.displayName, userName: v.userName, email: v.email, password: v.password } })
            .then(function () { UI.flash(msg, 'Primary customer created.', true); load(); });
        } });
      }).catch(function (e) { UI.flash(msg, e.message); });
    }

    function load() {
      holder.replaceChildren(UI.loading());
      A.api('/api/customers').then(function (rows) {
        var add = el('button', { class: 'btn', type: 'button', onclick: addDialog }, 'Add primary customer');
        holder.replaceChildren(el('section', { class: 'card' }, [el('div', { class: 'toolbar' }, [add, el('span', { class: 'muted' }, rows.length + ' customers')]),
          UI.simpleTable([
            { label: 'Customer', key: 'name' }, { label: 'Secondary customers', num: true, key: 'secondary' },
            { label: 'Sales orders', num: true, key: 'salesOrders' }, { label: 'QR codes', num: true, key: 'qrCodes' },
            { label: 'Portal', render: function (r) { return UI.badge(r.portalEnabled ? 'Active' : 'Inactive'); } },
            { label: '', num: true, render: function (r) {
              return el('button', { class: 'btn btn-sm' + (r.portalEnabled ? ' btn-danger' : ''), type: 'button', onclick: function () {
                if (r.portalEnabled && !UI.confirm('Disable portal access for ' + r.name + '? Their users are blocked at the next sign-in.')) return;
                A.api('/api/customers/' + r.id + '/portal-enabled', { method: 'PUT', body: { enabled: !r.portalEnabled } }).then(load).catch(function (e) { UI.flash(msg, e.message); });
              } }, r.portalEnabled ? 'Disable' : 'Enable'); } }
          ], rows, 'No primary customers yet.')]));
      }).catch(function (e) { holder.replaceChildren(UI.error(e, load)); });
    }
    load();
  });
})();
