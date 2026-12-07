/* pages/products.js - products / panels: one row per order line with ordered, dispatched and QR figures. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  document.addEventListener('app:ready', function () {
    var t = UI.table({
      url: '/api/products', searchPlaceholder: 'Search FG code, product, order no.\u2026', empty: 'No products yet.',
      columns: [
        { label: 'FG code', key: 'itemCode' },
        { label: 'Product', key: 'productName' },
        { label: 'Sales order', render: function (r) { return el('a', { class: 'link', href: '/order-detail.html?id=' + r.salesOrderId }, String(r.salesOrderNo)); } },
        { label: 'Customer', key: 'customerName' },
        { label: 'Ordered', num: true, render: function (r) { return UI.n(r.orderedQty); } },
        { label: 'Dispatched', num: true, render: function (r) { return UI.n(r.dispatchedQty); } },
        { label: 'QR generated', num: true, render: function (r) { return UI.n(r.qrGenerated); } },
        { label: 'QR pending', num: true, render: function (r) { return UI.n(r.qrPending); } }
      ]
    });
    document.getElementById('page').appendChild(t.el);
  });
})();
