/* pages/qr-list.js - QR registry / "My QR Codes". Search by customer, sales order, dispatch advice, FG code or panel ID.
   Administrators can filter by origin and create sales-order-less QR codes (to share documents only; a reason is mandatory and kept in the history). */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;

  function newRequestId() {
    if (window.crypto && crypto.randomUUID) return crypto.randomUUID().replace(/-/g, '');
    return String(Date.now()) + Math.random().toString(16).slice(2);
  }

  /** Form for a sales-order-less batch. One request id per opened form, so a double click or a retry never creates a second batch. */
  function soLessForm(onDone) {
    A.api('/api/customers').then(function (list) {
      var customers = list.filter(function (c) { return c.portalEnabled; });
      if (!customers.length) { window.alert('There are no portal-enabled customers yet.'); return; }
      var requestId = newRequestId();
      UI.form({
        title: 'Generate QR codes without a sales order',
        intro: 'Only to share documents. The reason is recorded in the generation history of every panel.',
        submit: 'Generate',
        fields: [
          { name: 'customer', label: 'Customer', type: 'select', required: true, options: customers.map(function (c) { return { value: c.id, label: c.name }; }) },
          { name: 'fgCode', label: 'FG code', required: true, max: 50, help: 'Must be an item that exists in SAP.' },
          { name: 'quantity', label: 'Number of panels', type: 'number', required: true, value: 1, help: 'One QR code is created per panel.' },
          { name: 'reason', label: 'Reason', required: true, max: 500, help: 'For example: warranty certificate for a replacement panel.' }
        ],
        onSubmit: function (v) {
          var qty = parseInt(v.quantity, 10);
          if (!(qty >= 1)) return Promise.reject(new Error('Enter a number of panels of 1 or more.'));
          return A.api('/api/qr-codes/sales-order-less', { method: 'POST', body: {
            primaryCustomerId: parseInt(v.customer, 10), fgCode: v.fgCode, quantity: qty, reason: v.reason, clientRequestId: requestId } })
            .then(function (r) {
              window.alert((r.replayed ? 'This request was already processed. ' : '') + r.generated + ' QR code(s): ' + r.firstPanelCode +
                (r.generated > 1 ? ' to ' + r.lastPanelCode : '') + '.');
              onDone();
            });
        }
      });
    }).catch(function (e) { window.alert(e.message || 'Could not load customers.'); });
  }

  document.addEventListener('app:ready', function (e) {
    var admin = e.detail.user.portal === 'Administrator';
    var t;
    var tools = [];
    if (admin) {
      var origin = el('select', { 'aria-label': 'Origin' }, [el('option', { value: '' }, 'All origins'), el('option', { value: 'SalesOrder' }, 'From sales orders'),
        el('option', { value: 'SalesOrderLess' }, 'Without sales order')]);
      origin.addEventListener('change', function () { t.setParam('origin', origin.value); });
      tools.push(origin, el('button', { class: 'btn btn-sm', type: 'button', onclick: function () { soLessForm(function () { t.reload(); }); } }, 'Generate without sales order'));
    }
    t = UI.table({
      url: '/api/qr-codes', searchPlaceholder: 'Search any QR, panel, FG code, order…', toolbar: tools,
      empty: 'No QR codes yet. They are generated automatically for each panel for the quantity delivered in SAP.',
      filters: [{ name: 'customer', label: 'Customer' }, { name: 'salesOrder', label: 'Sales order' }, { name: 'dispatch', label: 'Dispatch advice' },
                { name: 'fg', label: 'FG code' }, { name: 'panel', label: 'Panel ID' }],
      columns: [
        { label: 'QR code', render: function (r) { return UI.qrLink(r); } },
        { label: 'Panel ID', key: 'panelCode' },
        { label: 'FG code', key: 'fgCode' },
        { label: 'Product', key: 'productName' },
        { label: 'Customer', key: 'customerName' },
        { label: 'Sales order', render: function (r) { return r.salesOrderNo != null ? String(r.salesOrderNo) : (r.origin === 'SalesOrderLess' ? 'None (document sharing)' : '-'); } },
        { label: 'Dispatch advice', key: 'dispatchAdviceNo' },
        { label: 'Status', render: function (r) { return UI.badge(r.status); } }
      ]
    });
    document.getElementById('page').appendChild(t.el);
  });
})();
