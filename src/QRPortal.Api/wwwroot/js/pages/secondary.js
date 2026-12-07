/* pages/secondary.js - secondary customer accounts: create, edit, activate/deactivate login, reset password, map orders,
   and link SAP ship-tos (every order of the primary shipped to a linked name belongs to the secondary customer).
   Administrator sees every tenant; a primary customer only their own (the API pins the tenant from the signed-in user). */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  document.addEventListener('app:ready', function (e) {
    var isAdmin = e.detail.user.portal === 'Administrator';
    var box = document.getElementById('page');
    var msg = el('p', { role: 'status', hidden: true });
    var holder = el('div');
    box.append(msg, holder);
    function done(text) { return function () { UI.flash(msg, text, true); load(); }; }
    function fail(e) { UI.flash(msg, e.message); }

    function fields(r, create) {
      var f = [{ name: 'name', label: 'Customer name', required: true, value: r && r.name }, { name: 'contactName', label: 'Contact person', value: r && r.contactName },
        { name: 'email', label: 'Email', type: 'email', value: r && r.email }, { name: 'phone', label: 'Phone', value: r && r.phone },
        { name: 'canDownloadQr', label: 'May download QR codes', type: 'checkbox', value: r ? r.canDownloadQr : false }];
      if (create) f.push({ name: 'userName', label: 'Login user name', required: true },
        { name: 'password', label: 'Initial password', type: 'password', required: true, max: 128, help: 'At least 10 characters, three of: lowercase, uppercase, digit, symbol.' });
      return f;
    }

    function create() {
      var go = function (primaryOptions) {
        var f = fields(null, true);
        if (primaryOptions) f.unshift({ name: 'primaryCustomerId', label: 'Primary customer', type: 'select', options: primaryOptions });
        UI.form({ title: 'Add secondary customer', submit: 'Create account', fields: f, onSubmit: function (v) {
          var body = { name: v.name, contactName: v.contactName, email: v.email, phone: v.phone, canDownloadQr: v.canDownloadQr, userName: v.userName, password: v.password };
          if (v.primaryCustomerId) body.primaryCustomerId = parseInt(v.primaryCustomerId, 10);
          return A.api('/api/secondary-customers', { method: 'POST', body: body }).then(done('Secondary customer created.'));
        } });
      };
      if (!isAdmin) return go(null);
      A.api('/api/customers').then(function (c) { go(c.map(function (x) { return { value: x.id, label: x.name }; })); }).catch(fail);
    }

    function edit(r) {
      UI.form({ title: 'Edit ' + r.name, fields: fields(r, false), onSubmit: function (v) {
        return A.api('/api/secondary-customers/' + r.id, { method: 'PUT', body: { name: v.name, contactName: v.contactName, email: v.email, phone: v.phone, canDownloadQr: v.canDownloadQr } }).then(done('Saved.'));
      } });
    }

    function reset(r) {
      UI.form({ title: 'Reset password for ' + r.name, submit: 'Reset password', fields: [
        { name: 'p', label: 'New password', type: 'password', required: true, max: 128, help: 'Share it with the customer securely.' }], onSubmit: function (v) {
        return A.api('/api/secondary-customers/' + r.id + '/reset-password', { method: 'POST', body: { newPassword: v.p } }).then(done('Password reset.'));
      } });
    }

    function mapOrders(r) {
      A.api('/api/secondary-customers/' + r.id + '/orders').then(function (orders) {
        var list = el('div', { class: 'order-list checks' }, orders.map(function (o) {
          return el('label', {}, [el('input', { type: 'checkbox', value: o.id, checked: o.mapped }), 'SO ' + o.docNum + (o.project ? ' \u2013 ' + o.project : '')]);
        }));
        var err = el('p', { class: 'form-error', role: 'alert', hidden: true });
        var save = el('button', { class: 'btn', type: 'submit' }, 'Save access');
        var cancel = el('button', { class: 'btn-light', type: 'button' }, 'Cancel');
        var form = el('form', { method: 'dialog' }, [el('h3', {}, 'Order access for ' + r.name),
          el('p', { class: 'help muted' }, 'Only the orders ticked here are visible to this customer (with their dispatches, products and QR codes).'), err,
          orders.length ? list : UI.empty('This customer\u2019s organisation has no orders yet.'), el('div', { class: 'actions' }, [cancel, save])]);
        var dlg = el('dialog', {}, [form]); document.body.appendChild(dlg);
        cancel.addEventListener('click', function () { dlg.close(); dlg.remove(); });
        form.addEventListener('submit', function (ev) {
          ev.preventDefault(); save.disabled = true;
          var ids = Array.prototype.map.call(list.querySelectorAll('input:checked'), function (c) { return parseInt(c.value, 10); });
          A.api('/api/secondary-customers/' + r.id + '/orders', { method: 'PUT', body: { salesOrderIds: ids } })
            .then(function () { dlg.close(); dlg.remove(); done('Order access saved.')(); }).catch(function (e) { UI.flash(err, e.message); save.disabled = false; });
        });
        dlg.showModal();
      }).catch(fail);
    }

    function setActive(r) {
      if (r.isActive && !UI.confirm('Deactivate ' + r.name + '? Their login stops working immediately. QR codes are not affected.')) return;
      A.api('/api/secondary-customers/' + r.id + '/active', { method: 'PUT', body: { isActive: !r.isActive } }).then(done(r.name + (r.isActive ? ' deactivated.' : ' activated.'))).catch(fail);
    }

    function load() {
      holder.replaceChildren(UI.loading());
      A.api('/api/secondary-customers').then(function (rows) {
        var cols = [{ label: 'Customer', render: function (r) { return el('div', {}, [el('strong', {}, r.name), el('div', { class: 'cell-sub' }, r.contactName || '')]); } }];
        if (isAdmin) cols.push({ label: 'Primary customer', key: 'primaryName' });
        cols.push({ label: 'Login', key: 'loginUserName' }, { label: 'Email', key: 'email' }, { label: 'Orders mapped', num: true, key: 'mappedOrders' },
          { label: 'SAP ship-tos', num: true, key: 'shipTos' },
          { label: 'QR download', render: function (r) { return UI.badge(r.canDownloadQr ? 'Allowed' : 'No'); } },
          { label: 'Last sign-in', render: function (r) { return UI.d(r.lastLoginUtc, true); } },
          { label: 'Status', render: function (r) { return UI.badge(r.isActive ? 'Active' : 'Inactive'); } },
          { label: '', render: function (r) {
            return el('div', { class: 'row-actions' }, [
              el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { mapOrders(r); } }, 'Orders'),
              el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { window.SecondaryReview.editShipTos(r, function (t) { done(t)(); }).catch(fail); } }, 'Ship-tos'),
              el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { edit(r); } }, 'Edit'),
              el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { reset(r); } }, 'Reset password'),
              el('button', { class: 'btn btn-sm' + (r.isActive ? ' btn-danger' : ''), type: 'button', onclick: function () { setActive(r); } }, r.isActive ? 'Deactivate' : 'Activate')]); } });
        holder.replaceChildren(el('section', { class: 'card' }, [
          el('div', { class: 'toolbar' }, [el('button', { class: 'btn', type: 'button', onclick: create }, 'Add secondary customer'), el('span', { class: 'muted' }, rows.length + ' customers')]),
          UI.simpleTable(cols, rows, 'No secondary customers yet.')]));
      }).catch(function (e) { holder.replaceChildren(UI.error(e, load)); });
    }
    document.addEventListener('secondary:changed', load);      // a registration was approved on this page
    load();
  });
})();
