/* pages/qr-runs.js - QR generation run log (Administrator, Auditor read-only). Shows every attempt, including runs that were blocked
   (waiting for an as-built lock or special approval) or failed, with Retry for those. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;

  document.addEventListener('app:ready', function (e) {
    var admin = e.detail.user.portal === 'Administrator';
    var t;
    var status = el('select', { 'aria-label': 'Status' }, [el('option', { value: '' }, 'All statuses')].concat(
      ['Completed', 'Blocked', 'Failed', 'Started'].map(function (s) { return el('option', { value: s }, s); })));
    status.addEventListener('change', function () { t.setParam('status', status.value); });

    function retry(r, btn) {
      if (!UI.confirm('Retry this run for FG ' + r.fgCode + '?')) return;
      btn.disabled = true;
      A.api('/api/qr-generation/runs/' + r.id + '/retry', { method: 'POST' })
        .then(function (res) { window.alert(res.generated + ' QR code(s) generated.'); t.reload(); })
        .catch(function (err) { window.alert(err.message || 'Retry failed.'); btn.disabled = false; });
    }

    var columns = [
      { label: 'Started', render: function (r) { return UI.d(r.startedAtUtc, true); } },
      { label: 'Trigger', key: 'trigger' },
      { label: 'Sales order', render: function (r) { return r.salesOrderNo != null ? String(r.salesOrderNo) : 'None'; } },
      { label: 'FG code', key: 'fgCode' },
      { label: 'Customer', key: 'customerName' },
      { label: 'Requested', num: true, render: function (r) { return UI.n(r.requestedPanels); } },
      { label: 'Created', num: true, render: function (r) { return UI.n(r.createdPanels); } },
      { label: 'Status', render: function (r) { return UI.badge(r.status); } },
      { label: 'Basis', key: 'basis' },
      { label: 'Note', render: function (r) { return r.error || r.reason || '-'; } },
      { label: 'By', key: 'startedBy' }
    ];
    if (admin) columns.push({ label: '', num: true, render: function (r) {
      if ((r.status !== 'Failed' && r.status !== 'Blocked') || r.salesOrderId == null) return '';
      var b = el('button', { class: 'btn-light btn-sm', type: 'button' }, 'Retry');
      b.addEventListener('click', function () { retry(r, b); });
      return b;
    } });

    t = UI.table({ url: '/api/qr-generation/runs', toolbar: [status], searchPlaceholder: 'Search FG code, customer, order, reason…',
      empty: 'No generation runs yet.', columns: columns });
    document.getElementById('page').appendChild(t.el);
  });
})();
