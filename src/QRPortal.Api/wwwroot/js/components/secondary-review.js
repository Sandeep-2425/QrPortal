/* components/secondary-review.js - shared by the Administrator and the Primary Customer portals:
   review a Secondary Customer self-registration (approve / reject / history) and edit a secondary customer's SAP ship-to links.
   A ship-to is the party a primary customer's SAP order is shipped to; linking it gives the secondary customer every order of the
   primary with that ship-to. The server decides who may do what; this file only draws the dialogs. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;

  function dialog(title, body, submitLabel, onSubmit, danger) {
    var err = el('p', { class: 'form-error', role: 'alert', hidden: true });
    var save = el('button', { class: 'btn' + (danger ? ' btn-danger' : ''), type: 'submit' }, submitLabel);
    var cancel = el('button', { class: 'btn-light', type: 'button' }, onSubmit ? 'Cancel' : 'Close');
    var actions = onSubmit ? [cancel, save] : [cancel];
    var form = el('form', { method: 'dialog' }, [el('h3', {}, title), err].concat(body, [el('div', { class: 'actions' }, actions)]));
    var dlg = el('dialog', {}, [form]);
    document.body.appendChild(dlg);
    function close() { dlg.close(); dlg.remove(); }
    cancel.addEventListener('click', close);
    form.addEventListener('submit', function (ev) {
      ev.preventDefault();
      if (!onSubmit) return close();
      save.disabled = true;
      Promise.resolve(onSubmit()).then(close).catch(function (e) { UI.flash(err, e.message); save.disabled = false; });
    });
    dlg.showModal();
  }

  /** Checkbox list of ship-tos with a filter box. Ship-tos linked to another secondary customer are shown but cannot be ticked. */
  function shipToPicker(options, selected, ownSecondaryId) {
    var filter = el('input', { type: 'search', placeholder: 'Filter ship-tos…', 'aria-label': 'Filter ship-tos' });
    var rows = options.map(function (o) {
      var other = o.secondaryCustomerId && o.secondaryCustomerId !== ownSecondaryId;
      var box = el('input', { type: 'checkbox', value: o.shipToCode, checked: selected.indexOf(o.shipToCode) >= 0, disabled: !!other });
      var label = el('label', { title: o.shipToCode }, [box, o.shipToCode,
        el('span', { class: 'cell-sub' }, ' · ' + o.orders.toLocaleString() + ' orders' + (other ? ' · linked to ' + o.secondaryCustomerName : ''))]);
      return { o: o, label: label, box: box };
    });
    var list = el('div', { class: 'order-list checks' }, rows.map(function (r) { return r.label; }));
    filter.addEventListener('input', function () {
      var f = filter.value.trim().toLowerCase();
      rows.forEach(function (r) { r.label.hidden = !!f && r.o.shipToCode.toLowerCase().indexOf(f) < 0; });
    });
    return {
      el: options.length ? el('div', {}, [filter, list]) : UI.empty('No ship-to names on this primary customer’s SAP orders yet.'),
      values: function () { return rows.filter(function (r) { return r.box.checked; }).map(function (r) { return r.o.shipToCode; }); }
    };
  }

  /** Approve a secondary registration. apiBase: '/api/secondary-registrations' (primary) or '/api/registrations' (administrator). */
  function approve(r, apiBase, done) {
    return A.api('/api/secondary-registrations/' + r.id + '/ship-tos').then(function (options) {
      var guess = (r.companyName || '').toLowerCase();
      var picker = shipToPicker(options, options.filter(function (o) { return !o.secondaryCustomerId && guess && o.shipToCode.toLowerCase().indexOf(guess) >= 0; })
        .map(function (o) { return o.shipToCode; }), null);
      var qr = el('input', { type: 'checkbox', id: 'sr-qr' });
      var note = el('input', { type: 'text', id: 'sr-note', maxlength: 500 });
      dialog('Approve ' + (r.companyName || r.name), [
        el('p', { class: 'help muted' }, 'Creates the secondary customer "' + (r.companyName || r.name) + '" under ' + (r.primaryCustomerName || 'its primary customer') +
          ', contact ' + r.name + ', login ID ' + r.userName + '. It can sign in at once and sees only its own orders.'),
        el('h4', {}, 'SAP ship-tos for this customer (optional)'),
        el('p', { class: 'help muted' }, 'Orders shipped to a ticked name become this customer’s orders, including future ones. ' +
          'You can also map single orders later under Secondary Customers.'),
        picker.el,
        el('p', {}, [el('label', { class: 'check' }, [qr, ' May download QR codes'])]),
        el('label', { for: 'sr-note' }, 'Note (optional)'), note
      ], 'Approve', function () {
        return A.api(apiBase + '/' + r.id + '/approve', { method: 'POST', body: { note: note.value || null, shipToCodes: picker.values(), canDownloadQr: qr.checked } })
          .then(function () { done(r.userName + ' approved. They can sign in now.'); });
      });
    });
  }

  function reject(r, apiBase, done) {
    var reason = el('input', { type: 'text', id: 'sr-reason', maxlength: 500, required: true });
    dialog('Reject registration from ' + (r.companyName || r.name), [
      el('label', { for: 'sr-reason' }, 'Reason'), reason,
      el('p', { class: 'help muted' }, 'Kept with the registration and in the audit trail. ' + r.userName + ' will not be able to sign in.')
    ], 'Reject', function () {
      if (!reason.value.trim()) return Promise.reject(new Error('Give a reason for the rejection.'));
      return A.api(apiBase + '/' + r.id + '/reject', { method: 'POST', body: { reason: reason.value } })
        .then(function () { done('Registration from ' + r.userName + ' rejected.'); });
    }, true);
  }

  function history(r, apiBase) {
    return A.api(apiBase + '/' + r.id + '/history').then(function (events) {
      dialog('History: ' + (r.companyName || r.name), [UI.simpleTable([
        { label: 'When', render: function (e) { return UI.d(e.atUtc, true); } },
        { label: 'What', render: function (e) { return UI.badge(e.action); } },
        { label: 'By', render: function (e) { return el('div', {}, [e.by || '-', e.byRole ? el('div', { class: 'cell-sub' }, e.byRole) : '']); } },
        { label: 'Details', render: function (e) { return e.detail || ''; } }
      ], events, 'No history.')], null, null);
    });
  }

  /** Edit the ship-to links of an existing secondary customer (row from /api/secondary-customers). */
  function editShipTos(s, done) {
    var q = s.primaryCustomerId ? '?primaryCustomerId=' + s.primaryCustomerId : '';
    return Promise.all([A.api('/api/secondary-customers/ship-tos' + q), A.api('/api/secondary-customers/' + s.id + '/ship-tos')]).then(function (res) {
      var picker = shipToPicker(res[0], res[1], s.id);
      dialog('SAP ship-tos for ' + s.name, [
        el('p', { class: 'help muted' }, 'Every order of ' + (s.primaryName || 'the primary customer') + ' shipped to a ticked name belongs to ' + s.name +
          ', including future orders. Orders mapped one by one (Orders button) still apply as well.'),
        picker.el
      ], 'Save ship-tos', function () {
        return A.api('/api/secondary-customers/' + s.id + '/ship-tos', { method: 'PUT', body: { shipToCodes: picker.values() } })
          .then(function () { done('Ship-tos saved for ' + s.name + '.'); });
      });
    });
  }

  function typeLabel(t) { return t === 'PrimaryCustomer' ? 'Primary Customer' : t === 'SecondaryCustomer' ? 'Secondary Customer' : 'Auditor'; }

  window.SecondaryReview = { approve: approve, reject: reject, history: history, editShipTos: editShipTos, typeLabel: typeLabel };
})();
