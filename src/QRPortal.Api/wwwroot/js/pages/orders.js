/* pages/orders.js - sales orders list (Administrator, Primary, Secondary "Purchase Orders", Auditor read-only).
   Open (or the order number) shows the order in the right-side drawer, components/order-drawer.js.
   Primary customer "Sales Orders" lists all of the customer's orders, including those shipped to its secondary customers
   (the Ship-to column tells them apart). The API scopes every list to the caller.

   Line-level fields (one value per SAP line, RDR1) are summarised per order by the API, never taken from one line:
     Delivery date - the date when all lines share it, else the earliest - latest date and how many dates there are
     Line total    - sum of the line totals (before tax, freight and rounding), in the document currency
     VAT sum       - sum of the line tax, in the document currency (equals the SAP header VatSum)
     HSN           - the distinct codes on the lines; "+N more" with all codes in the tooltip; notes when only some lines have one
                     (not shown to Administrator or Primary customer logins; every line's HSN is in the drawer)
   The list is laid out to fit the page without a horizontal scrollbar (.so-list in app.css), so Open stays in view.
   Amounts are not sent to secondary customer logins, so those two columns are left out for them. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;

  function sub(text) { return el('div', { class: 'cell-sub' }, text); }

  function delivery(r) {
    if (!r.deliveryFrom) return '-';
    if (r.deliveryDates <= 1 || r.deliveryFrom === r.deliveryTo) return UI.d(r.deliveryFrom);
    return el('div', { title: 'The lines of this order are due on ' + r.deliveryDates + ' different dates; open the order for each line.' },
      [el('span', { class: 'nowrap' }, UI.d(r.deliveryFrom) + ' – ' + UI.d(r.deliveryTo)), sub(r.deliveryDates + ' dates')]);
  }

  function lineTotal(r) {
    if (r.lineTotal == null) return '-';
    return el('div', {}, [UI.money(r.lineTotal, r.currency), r.lineCount > 1 ? sub('Sum of ' + r.lineCount + ' lines') : '']);
  }

  function hsn(r) {
    var codes = r.hsn || [];
    if (!codes.length) return '-';
    var text = codes.length === 1 ? codes[0] : codes[0] + ' +' + (codes.length - 1) + ' more';
    var partial = r.hsnLines < r.lineCount ? 'on ' + r.hsnLines + ' of ' + r.lineCount + ' lines' : '';
    return el('div', { title: codes.length > 1 ? 'HSN codes on this order: ' + codes.join(', ') : false },
      [el('span', { class: 'nowrap' }, text), partial ? sub(partial) : '']);
  }

  document.addEventListener('app:ready', function (e) {
    var user = e.detail.user;
    var prices = user.portal !== 'SecondaryCustomer';   // the API returns no amounts to secondary customers
    var showHsn = user.portal !== 'Administrator' && user.portal !== 'PrimaryCustomer';
    // Open / order no. show the order in the right-side drawer on this page (the list stays as it is underneath).
    // A modified click (Ctrl / Cmd / Shift / middle button) on the order number still opens the full order page, as links do.
    function openOrder(r, ev) {
      if (ev && (ev.ctrlKey || ev.metaKey || ev.shiftKey || ev.button === 1)) return;
      if (ev) ev.preventDefault();
      window.OrderDrawer.open(r.id, ev && ev.currentTarget);
    }
    var columns = [
      { label: 'Order no.', render: function (r) {
        return el('a', { class: 'link', href: '/order-detail.html?id=' + r.id, onclick: function (ev) { openOrder(r, ev); } }, String(r.docNum));
      } },
      { label: 'Date', render: function (r) { return el('span', { class: 'nowrap' }, UI.d(r.docDate)); } },
      { label: 'Delivery date', render: delivery },
      { label: 'Customer', key: 'customerName' },
      { label: 'Ship-to', key: 'shipTo' },
      { label: 'Customer PO', key: 'customerPo' }
    ];
    if (showHsn) columns.push({ label: 'HSN', render: hsn });
    columns.push({ label: 'Ordered qty', num: true, render: function (r) { return UI.n(r.orderedQty); } });
    if (prices) {
      columns.push({ label: 'Line total', num: true, render: lineTotal },
        { label: 'VAT sum', num: true, render: function (r) { return UI.money(r.vatSum, r.currency); } });
    }
    columns.push({ label: 'Status', render: function (r) { return UI.badge(r.status); } },
      { label: '', num: true, render: function (r) {
        return el('button', { class: 'btn-light btn-sm', type: 'button', 'aria-label': 'Open sales order ' + r.docNum,
          onclick: function (ev) { openOrder(r, ev); } }, 'Open');
      } });

    var t = UI.table({
      url: '/api/sales-orders', searchPlaceholder: 'Search order no., customer, ship-to, PO…',
      empty: 'No sales orders yet. Orders appear after the SAP synchronisation.',
      columns: columns
    });
    t.el.classList.add('so-list');
    document.getElementById('page').appendChild(t.el);
  });
})();
