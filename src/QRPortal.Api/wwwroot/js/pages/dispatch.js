/* pages/dispatch.js - dispatch advices (customers only see issued advices; the API applies that). */
(function () {
  'use strict';
  var UI = window.UI;
  document.addEventListener('app:ready', function () {
    var t = UI.table({
      url: '/api/dispatch-advices', searchPlaceholder: 'Search advice no., order no., customer\u2026', empty: 'No dispatch advices yet.',
      columns: [
        { label: 'Advice no.', key: 'adviceNo' },
        { label: 'Date', render: function (r) { return UI.d(r.dispatchDate); } },
        { label: 'Sales order', render: function (r) { return window.App.el('a', { class: 'link', href: '/order-detail.html?id=' + r.salesOrderId }, String(r.salesOrderNo)); } },
        { label: 'Customer', key: 'customerName' },
        { label: 'Delivery no.', key: 'deliveryNo' },
        { label: 'Vehicle', key: 'vehicleNo' },
        { label: 'Quantity', num: true, render: function (r) { return UI.n(r.quantity); } },
        { label: 'Status', render: function (r) { return UI.badge(r.status); } }
      ]
    });
    document.getElementById('page').appendChild(t.el);
  });
})();
