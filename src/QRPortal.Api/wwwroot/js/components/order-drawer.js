/* components/order-drawer.js - one sales order in a right-side drawer over the order list (GET /api/sales-orders/{id}).
   The list underneath is not touched, so closing the drawer returns to it exactly as it was (page, search, filter, scroll).
   OrderDrawer.open(orderId, opener) - opener (the clicked button) gets the focus back when the drawer closes.
   Close: the X button, Escape, or a click on the dimmed list.
   Generate QR (administrators; the API decides via qr.canGenerate) uses the portal's QR generation
   (POST /api/sales-orders/{id}/qr-codes), which only creates QR codes for panels that do not have one yet. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  var open = null;   // { panel, backdrop, opener, onKey }

  function close() {
    if (!open) return;
    var o = open; open = null;
    document.removeEventListener('keydown', o.onKey);
    o.panel.remove(); o.backdrop.remove();
    document.body.classList.remove('so-drawer-open');
    if (o.opener && document.body.contains(o.opener)) o.opener.focus();
  }

  function figure(label, value) { return el('div', { class: 'so-figure' }, [el('span', {}, label), el('strong', {}, value)]); }
  function sum(lines, key) { return lines.reduce(function (s, l) { return s + (Number(l[key]) || 0); }, 0); }
  function pending(l) { return Math.max(0, (l.panels || 0) - (l.qrGenerated || 0)); }

  function show(id, opener) {
    close();
    var title = el('h3', { id: 'so-drawer-title' }, 'Sales order');
    var closeBtn = el('button', { class: 'so-drawer__close', type: 'button', 'aria-label': 'Close sales order details', title: 'Close' }, '×');
    var actions = el('div', { class: 'so-drawer__actions' });
    var body = el('div', { class: 'so-drawer__body' }, [UI.loading()]);
    var panel = el('aside', { class: 'so-drawer', role: 'dialog', 'aria-modal': 'true', 'aria-labelledby': 'so-drawer-title', tabindex: '-1' },
      [el('header', { class: 'so-drawer__head' }, [closeBtn, title, actions]), body]);
    var backdrop = el('div', { class: 'so-backdrop' });
    var state = { message: null };   // QR generation outcome, kept across the reload that follows it

    function onKey(e) {
      if (e.key === 'Escape' && !document.querySelector('dialog[open]')) { e.preventDefault(); close(); }
    }
    open = { panel: panel, backdrop: backdrop, opener: opener, onKey: onKey };
    closeBtn.addEventListener('click', close);
    backdrop.addEventListener('click', close);
    document.addEventListener('keydown', onKey);
    document.body.classList.add('so-drawer-open');
    document.body.appendChild(backdrop);
    document.body.appendChild(panel);
    panel.focus();

    function load() {
      return A.api('/api/sales-orders/' + id).then(function (o) {
        if (!open || open.panel !== panel) return;   // closed meanwhile
        render(o);
      }).catch(function (e) {
        if (!open || open.panel !== panel) return;
        actions.replaceChildren();
        body.replaceChildren(e.status === 404 ? UI.empty('Sales order not found.') : UI.error(e, function () { body.replaceChildren(UI.loading()); load(); }));
      });
    }

    function render(o) {
      var cur = o.currency, prices = o.pricesVisible, lines = o.lines || [], qr = o.qr || {};
      title.textContent = 'Sales order #' + o.docNum;

      var meta = el('div', { class: 'so-meta' }, [UI.badge(o.status), el('span', {}, UI.d(o.docDate)),
        el('span', {}, [o.customerCode ? o.customerCode + ' — ' : '', o.customer]),
        el('span', { class: 'muted' }, o.salesPerson ? 'Salesperson: ' + o.salesPerson : 'No salesperson in SAP')]);
      var figures = el('div', { class: 'so-figures' }, prices
        ? [figure('Line value', UI.money(o.totals && o.totals.linesTotal, cur)), figure('Quantity', UI.n(sum(lines, 'quantity'))),
           figure('Document total', UI.money(o.totals && o.totals.total, cur))]
        : [figure('Quantity', UI.n(sum(lines, 'quantity'))), figure('Lines', UI.n(lines.length))]);

      var cols = [
        { label: 'Line no.', render: function (l) { return String(l.lineNum); } },
        { label: 'Item code', render: function (l) { return el('span', { class: 'nowrap' }, l.itemCode); } },
        { label: 'Item description', key: 'description' },
        { label: 'Quantity', num: true, render: function (l) { return UI.n(l.quantity); } }
      ];
      if (prices) {
        cols.push({ label: 'Unit price', num: true, render: function (l) { return UI.money(l.unitPrice, l.priceCurrency || cur); } },
          { label: 'Line total', num: true, render: function (l) { return UI.money(l.lineTotal, cur); } });
      }
      cols.push(
        { label: 'WHSE', render: function (l) { return l.warehouseCode ? el('span', { class: 'nowrap', title: l.warehouseName || false }, l.warehouseCode) : '-'; } },
        { label: 'UOM', key: 'uom' },
        { label: 'Delivery date', render: function (l) { return el('span', { class: 'nowrap' }, UI.d(l.deliveryDate)); } },
        { label: 'HSN', render: function (l) { return l.hsn ? el('span', { class: 'nowrap' }, l.hsn) : '-'; } });
      if (prices) {
        cols.push({ label: 'VAT sum', num: true, render: function (l) {
          return l.taxCode ? el('div', {}, [UI.money(l.vatSum, cur), el('div', { class: 'cell-sub' }, l.taxCode + (l.vatPercent ? ' · ' + Number(l.vatPercent) + '%' : ''))]) : UI.money(l.vatSum, cur);
        } });
      }

      body.replaceChildren(meta, figures,
        el('h4', {}, 'Lines (' + lines.length + ')'), UI.simpleTable(cols, lines, 'This order has no lines.'),
        qrSection(o, lines, qr));
    }

    /* QR codes per line, with line selection and the Generate QR button for administrators */
    function qrSection(o, lines, qr) {
      var status = el('p', { role: 'status', hidden: true });
      if (state.message) UI.flash(status, state.message.text, state.message.ok);
      var can = !!qr.canGenerate, boxes = [];
      var counter = el('span', { class: 'muted' });
      var genBtn = can ? el('button', { class: 'btn', type: 'button' }, 'Generate QR') : null;

      function selected() { return boxes.filter(function (b) { return b.box.checked; }); }
      function update() {
        if (!can) return;
        var n = selected().reduce(function (s, b) { return s + pending(b.line); }, 0);
        var over = n > qr.maxPerRequest;
        counter.textContent = n ? n.toLocaleString() + ' QR code' + (n === 1 ? '' : 's') + ' to generate' +
          (over ? ' — more than ' + qr.maxPerRequest.toLocaleString() + ' at a time; untick some lines' : '') : 'Nothing selected to generate';
        counter.className = over ? 'so-over' : 'muted';
        genBtn.disabled = !n || over;
      }

      var cols = [];
      if (can) {
        cols.push({ label: '', render: function (l) {
          var p = pending(l);
          var box = el('input', { type: 'checkbox', checked: p > 0, disabled: p === 0, 'aria-label': 'Generate QR codes for line ' + l.lineNum });
          box.addEventListener('change', update);
          boxes.push({ box: box, line: l });
          return box;
        } });
      }
      cols.push({ label: 'Line no.', render: function (l) { return String(l.lineNum); } },
        { label: 'Item code', render: function (l) { return el('span', { class: 'nowrap' }, l.itemCode); } },
        { label: 'Ordered', num: true, render: function (l) { return UI.n(l.quantity); } },
        { label: 'Delivered', num: true, render: function (l) { return UI.n(l.delivered); } },
        { label: 'Open', num: true, render: function (l) { return UI.n(l.open); } },
        { label: 'Delivery no.', render: function (l) { return l.deliveryNos && l.deliveryNos.length ? l.deliveryNos.join(', ') : '-'; } },
        { label: 'Eligible panels', num: true, render: function (l) { return UI.n(l.panels); } },
        { label: 'QR generated', num: true, render: function (l) { return UI.n(l.qrGenerated); } },
        { label: 'Pending', num: true, render: function (l) { var p = pending(l); return p ? el('strong', {}, p.toLocaleString()) : UI.n(0); } },
        { label: 'Status', render: function (l) {
          return el('div', {}, [UI.badge(l.qrStatus), l.qrInvalidated ? el('div', { class: 'cell-sub' }, l.qrInvalidated + ' invalidated') : '']);
        } });

      var summary = el('p', { class: 'muted' }, qr.panels
        ? (qr.generated || 0).toLocaleString() + ' of ' + qr.panels.toLocaleString() + ' delivered panels have a QR code. QR codes are generated only for delivered quantity, one per panel; undelivered quantity gets none.'
        : 'Nothing has been delivered on this order yet, so there is nothing to generate QR codes for. They are created automatically when a delivery is made in SAP.');
      var blocked = !can && qr.blockedReason && A.user && (A.user.portal === 'Administrator' || A.user.portal === 'PrimaryCustomer') ? el('p', { class: 'form-error' }, qr.blockedReason) : '';
      var table = UI.simpleTable(cols, lines, 'This order has no lines.');

      if (can) {
        update();
        genBtn.addEventListener('click', function () { generate(o, selected(), genBtn, status); });
        actions.replaceChildren(genBtn);
      } else actions.replaceChildren();

      return el('section', { class: 'so-qr' }, [el('h4', {}, 'QR codes'), summary, blocked, status, table,
        can ? el('div', { class: 'so-qr__foot' }, [counter]) : '']);
    }

    function generate(o, picked, btn, status) {
      var n = picked.reduce(function (s, b) { return s + pending(b.line); }, 0);
      if (!n) return;
      UI.form({
        title: 'Generate QR codes',
        intro: 'Generate ' + n.toLocaleString() + ' QR code' + (n === 1 ? '' : 's') + ' for ' + picked.length + ' line' + (picked.length === 1 ? '' : 's') +
          ' of sales order #' + o.docNum + '? Each panel gets one unique QR code. QR codes are permanent: they cannot be deleted afterwards.',
        fields: [], submit: 'Generate QR',
        onSubmit: function () {
          btn.disabled = true;
          UI.flash(status, 'Generating QR codes…', true);
          return A.api('/api/sales-orders/' + o.id + '/qr-codes', { method: 'POST', body: { lineIds: picked.map(function (b) { return b.line.id; }) } })
            .then(function (r) {
              var parts = r.lines.map(function (l) { return 'line ' + l.lineNum + ': ' + l.generated + ' (' + l.firstQrCode + (l.generated > 1 ? ' – ' + l.lastQrCode : '') + ')'; });
              state.message = { ok: true, text: 'Generated ' + r.generated.toLocaleString() + ' QR code' + (r.generated === 1 ? '' : 's') + ': ' + parts.join('; ') + '.' };
              return load();
            }, function (e) {
              state.message = { ok: false, text: e.message || 'QR generation failed.' };
              UI.flash(status, state.message.text, false);
              btn.disabled = false;
              if (e.status === 409) load();   // someone else generated meanwhile: show the current counts
              throw e;
            });
        }
      });
    }

    load();
  }

  window.OrderDrawer = { open: show, close: close };
})();
