/* pages/deliveries.js - SAP delivery documents in the caller's scope. */
(function () {
  'use strict';
  var UI = window.UI;
  document.addEventListener('app:ready', function () {
    var t = UI.table({
      url: '/api/deliveries', searchPlaceholder: 'Search delivery no., customer, project\u2026', empty: 'No deliveries yet.',
      columns: [
        { label: 'Delivery no.', key: 'docNum' },
        { label: 'Date', render: function (r) { return UI.d(r.docDate); } },
        { label: 'Customer', key: 'customerName' },
        { label: 'Project', key: 'project' },
        { label: 'Quantity', num: true, render: function (r) { return UI.n(r.quantity); } },
        { label: 'Status', render: function (r) { return UI.badge(r.status); } }
      ]
    });
    document.getElementById('page').appendChild(t.el);
  });
})();
