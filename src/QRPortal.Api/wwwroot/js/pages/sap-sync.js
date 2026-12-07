/* pages/sap-sync.js - Administrator, System Settings: the Sales Order data source.
   Shows whether the source database is reachable, what is in the portal's SAP mirror, the latest import per object type,
   and starts an import. The source is read-only; imports only write to QRPortal's own sap.* tables. API: /api/sap-sync. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  var LABELS = { Customer: 'Customers', ItemGroup: 'Item groups', Item: 'Items', SalesOrder: 'Sales orders', DeliveryNote: 'Deliveries' };

  document.addEventListener('app:ready', function () {
    var page = document.getElementById('page');
    var msg = el('p', { role: 'status', hidden: true });
    var head = el('div', {}, [UI.loading()]);
    var stats = el('div', { class: 'stats' });
    var runs = el('div', {});
    var failures = el('div', {});
    var btnInc = el('button', { class: 'btn', type: 'button', onclick: function () { start(false); } }, 'Import changes now');
    var btnFull = el('button', { class: 'btn btn-outline', type: 'button', onclick: function () {
      if (window.confirm('Re-read every customer, item, sales order and delivery from the source? This takes a few minutes. Unchanged records are skipped.')) start(true);
    } }, 'Full re-import');
    var btnRefresh = el('button', { class: 'btn btn-outline', type: 'button', onclick: function () { load(); } }, 'Refresh');
    var timer = null;

    page.prepend(el('section', { class: 'card' }, [
      el('h3', {}, 'Sales Order data source'),
      el('p', { class: 'sub' }, 'Customers, items, sales orders and deliveries are imported from SAP Business One into the portal. ' +
        'The source is read-only: the portal never writes to it. A SAP customer appears in the portals once you add it as a Primary Customer under Accounts & Registrations.'),
      msg, head, stats,
      el('div', { class: 'toolbar' }, [btnInc, btnFull, el('span', { class: 'spacer' }), btnRefresh]),
      el('h3', {}, 'Latest import'), runs, failures
    ]));

    function duration(r) {
      if (!r.completedAtUtc) return 'running…';
      var s = Math.max(0, Math.round((new Date(r.completedAtUtc) - new Date(r.startedAtUtc)) / 1000));
      return s < 60 ? s + ' s' : Math.floor(s / 60) + ' min ' + (s % 60) + ' s';
    }
    function statusText(s) { return s === 'PartiallyFailed' ? 'Partially failed' : s; }

    function showFailures(r) {
      failures.replaceChildren(UI.loading());
      A.api('/api/sap-sync/runs/' + r.id + '/items?outcome=Failed').then(function (rows) {
        failures.replaceChildren(
          el('h3', {}, (LABELS[r.objectType] || r.objectType) + ': records not imported'),
          UI.simpleTable([
            { label: 'SAP key', render: function (x) { return x.sapKey; } },
            { label: 'Reason', render: function (x) { return x.message || '-'; } }
          ], rows, 'No failed records.'));
      }).catch(function (e) { failures.replaceChildren(UI.error(e)); });
    }

    function render(s) {
      var tone = !s.configured ? 'Not configured' : (s.reachable ? 'Connected' : 'Not reachable');
      head.replaceChildren(el('dl', { class: 'kv' }, [
        el('dt', {}, 'Source'), el('dd', {}, s.description),
        el('dt', {}, 'Connection'), el('dd', {}, [el('span', { class: 'badge ' + (s.reachable ? 'ok' : 'bad') }, tone), ' ', el('span', { class: 'cell-sub' }, s.message)]),
        el('dt', {}, 'Schedule'), el('dd', {}, s.scheduleMinutes > 0 ? 'Changes are imported every ' + s.scheduleMinutes + ' minutes' : 'Manual (use the buttons below)'),
        el('dt', {}, 'Scope'), el('dd', {}, (s.itemScope === 'All' ? 'All items' : 'Items used on sales orders and deliveries') +
          (s.documentsFrom ? '; documents from ' + UI.d(s.documentsFrom) : '; all documents'))
      ]));
      var m = s.mirror;
      stats.replaceChildren(
        UI.stat({ label: 'SAP customers', value: m.customers, note: m.portalCustomers + ' added as primary customers' }),
        UI.stat({ label: 'Sales orders', value: m.salesOrders, note: m.openSalesOrders.toLocaleString() + ' open' }),
        UI.stat({ label: 'Deliveries', value: m.deliveries, note: 'Delivery notes from SAP', tone: 'grey' }),
        UI.stat({ label: 'Items', value: m.items, note: 'Products on orders and deliveries', tone: 'grey' }));
      runs.replaceChildren(UI.simpleTable([
        { label: 'Data', render: function (r) { return LABELS[r.objectType] || r.objectType; } },
        { label: 'Status', render: function (r) { return el('div', {}, [UI.badge(statusText(r.status)), r.errorSummary ? el('div', { class: 'cell-sub' }, r.errorSummary) : '']); } },
        { label: 'Started', render: function (r) { return el('div', {}, [UI.d(r.startedAtUtc, true), el('div', { class: 'cell-sub' }, r.mode + ' · ' + duration(r) + (r.triggeredBy ? ' · by ' + r.triggeredBy : ''))]); } },
        { label: 'Read', num: true, render: function (r) { return UI.n(r.fetched); } },
        { label: 'New', num: true, render: function (r) { return UI.n(r.inserted); } },
        { label: 'Changed', num: true, render: function (r) { return UI.n(r.updated); } },
        { label: 'Unchanged', num: true, render: function (r) { return UI.n(r.unchanged); } },
        { label: 'Failed', num: true, render: function (r) {
          return r.failed > 0 ? el('button', { class: 'btn btn-sm btn-outline', type: 'button', onclick: function () { showFailures(r); } }, UI.n(r.failed) + ' – view') : '0';
        } }
      ], s.latest, 'Nothing has been imported yet.'));
      btnInc.disabled = btnFull.disabled = !s.configured || !s.reachable || s.running;
      btnInc.textContent = s.running ? 'Import running…' : 'Import changes now';
      clearTimeout(timer);
      if (s.running) timer = setTimeout(load, 3000);              // follow a running import
    }

    function load() {
      return A.api('/api/sap-sync/status').then(render).catch(function (e) { head.replaceChildren(UI.error(e, load)); });
    }

    function start(full) {
      btnInc.disabled = btnFull.disabled = true;
      A.api('/api/sap-sync/run', { method: 'POST', body: { full: full } }).then(function () {
        UI.flash(msg, (full ? 'Full re-import' : 'Import') + ' started. This page updates as it runs.', true);
        failures.replaceChildren();
        setTimeout(load, 800);
      }).catch(function (e) { UI.flash(msg, e.message); load(); });
    }

    load();
  });
})();
