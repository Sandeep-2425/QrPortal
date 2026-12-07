/* pages/order-detail.js - one sales order with its lines. The API answers 404 for an order outside the caller's scope. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  document.addEventListener('app:ready', function () {
    var box = document.getElementById('page');
    var id = parseInt(new URLSearchParams(window.location.search).get('id'), 10);
    if (!id) { box.replaceChildren(UI.empty('No order selected.')); return; }
    function load() {
      box.replaceChildren(UI.loading());
      A.api('/api/sales-orders/' + id).then(function (o) {
        var kv = el('dl', { class: 'kv' });
        [['Order no.', o.docNum], ['Order date', UI.d(o.docDate)], ['Due date', UI.d(o.docDueDate)], ['Customer', o.customer], ['Project', o.project],
         ['Customer PO', o.customerPo], ['Status', o.status], ['Remarks', o.comments]]
          .forEach(function (r) { kv.appendChild(el('dt', {}, r[0])); kv.appendChild(el('dd', {}, r[1] == null || r[1] === '' ? '-' : String(r[1]))); });
        box.replaceChildren(
          el('section', { class: 'card' }, [el('h3', {}, 'Order ' + o.docNum), el('p', { class: 'sub' }, 'Synchronised from SAP Business One (read-only).'), kv]),
          el('section', { class: 'card' }, [el('h3', {}, 'Items'), UI.simpleTable([
            { label: 'Line', key: 'lineNum' }, { label: 'FG code', key: 'itemCode' }, { label: 'Description', key: 'description' },
            { label: 'Quantity', num: true, render: function (l) { return UI.n(l.quantity); } },
            { label: 'QR generated', num: true, render: function (l) { return UI.n(l.qrGenerated); } }
          ], o.lines, 'This order has no items.')]));
      }).catch(function (e) { box.replaceChildren(e.status === 404 ? UI.empty('Order not found.') : UI.error(e, load)); });
    }
    load();
  });
})();
