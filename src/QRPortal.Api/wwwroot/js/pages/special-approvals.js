/* pages/special-approvals.js - management approval to go ahead without a locked as-built, per sales order and FG code.
   Recording one generates the QR codes for that FG at once; the result says how many were created or why none were. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;

  document.addEventListener('app:ready', function (e) {
    var admin = e.detail.user.portal === 'Administrator';
    var t;

    function record() {
      UI.form({
        title: 'Record special approval',
        intro: 'Approval to generate QR codes for one FG code of a sales order before its as-built is locked.',
        submit: 'Approve',
        fields: [
          { name: 'order', label: 'Sales order no.', type: 'number', required: true },
          { name: 'fgCode', label: 'FG code', required: true, max: 50, help: 'Must be on that sales order.' },
          { name: 'approvedBy', label: 'Approved by', required: true, max: 150, help: 'The manager who gave the approval.' },
          { name: 'reason', label: 'Reason', required: true, max: 500 }
        ],
        onSubmit: function (v) {
          // the list API searches by order number; take the exact match
          return A.api('/api/sales-orders?pageSize=20&q=' + encodeURIComponent(v.order)).then(function (page) {
            var o = page.items.filter(function (x) { return String(x.docNum) === String(parseInt(v.order, 10)); })[0];
            if (!o) throw new Error('Sales order ' + v.order + ' was not found.');
            return A.api('/api/special-approvals', { method: 'POST', body: { salesOrderId: o.id, fgCode: v.fgCode, reason: v.reason, approvedBy: v.approvedBy } });
          }).then(function (r) {
            var g = r.generation;
            window.alert('Approval recorded. ' + (g.generated > 0 ? g.generated + ' QR code(s) generated.' : 'No QR codes generated.') + (g.message ? '\n' + g.message : ''));
            t.reload();
          });
        }
      });
    }

    function revoke(r, btn) {
      if (!UI.confirm('Revoke this approval? QR codes already generated are kept, but no more will be generated under it.')) return;
      btn.disabled = true;
      A.api('/api/special-approvals/' + r.id + '/revoke', { method: 'POST' }).then(function () { t.reload(); })
        .catch(function (err) { window.alert(err.message || 'Could not revoke.'); btn.disabled = false; });
    }

    var status = el('select', { 'aria-label': 'Status' }, [el('option', { value: '' }, 'All statuses')].concat(
      ['Active', 'ClosedByLock', 'Revoked'].map(function (s) { return el('option', { value: s }, s); })));
    status.addEventListener('change', function () { t.setParam('status', status.value); });
    var tools = [status];
    if (admin) tools.push(el('button', { class: 'btn btn-sm', type: 'button', onclick: record }, 'Record approval'));

    var columns = [
      { label: 'Approved', render: function (r) { return UI.d(r.approvedAtUtc, true); } },
      { label: 'Sales order', key: 'salesOrderNo' },
      { label: 'FG code', key: 'fgCode' },
      { label: 'Customer', key: 'customerName' },
      { label: 'Approved by', key: 'approvedBy' },
      { label: 'Reason', key: 'reason' },
      { label: 'Status', render: function (r) { return UI.badge(r.status); } }
    ];
    if (admin) columns.push({ label: '', num: true, render: function (r) {
      if (r.status !== 'Active') return '';
      var b = el('button', { class: 'btn-light btn-sm', type: 'button' }, 'Revoke');
      b.addEventListener('click', function () { revoke(r, b); });
      return b;
    } });

    t = UI.table({ url: '/api/special-approvals', toolbar: tools, searchPlaceholder: 'Search order, FG code, customer, reason…',
      empty: 'No special approvals recorded.', columns: columns });
    document.getElementById('page').appendChild(t.el);
  });
})();
