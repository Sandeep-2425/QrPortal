/* pages/document-status.js - documents uploaded vs remaining per folder for every QR code in the caller's scope,
   with the Excel-compatible report download (not offered to secondary customers). */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  var FOLDERS = ['As-built Drawings', 'ITRs', 'MOMs', 'Warranty Certificate'];
  document.addEventListener('app:ready', function (e) {
    var u = e.detail.user;
    var tools = u.portal === 'SecondaryCustomer' ? [] : [el('a', { class: 'btn-link', href: '/api/reports/document-status.csv', download: '' }, 'Download report (Excel/CSV)')];
    var cols = [
      { label: 'QR code', render: function (r) { return UI.qrLink({ id: r.qrId, qrCode: r.qrCode }); } },
      { label: 'FG code', key: 'fgCode' },
      { label: 'Customer', key: 'customerName' },
      { label: 'Sales order', key: 'salesOrderNo' }
    ].concat(FOLDERS.map(function (f) { return { label: f, render: function (r) { return UI.badge(r.folders[f] || 'Pending'); } }; }),
      [{ label: 'Remaining', num: true, key: 'remaining' }]);
    var t = UI.table({ url: '/api/documents/status', columns: cols, toolbar: tools, searchPlaceholder: 'Search QR, FG code, customer, order\u2026',
      empty: 'No QR codes yet, so there are no document folders to show.' });
    document.getElementById('page').appendChild(t.el);
  });
})();
