/* components/ui.js - small reusable pieces shared by every portal: stat card, badge, state messages, notices, dashboard loader.
   Everything is built with App.el(), so server text can never inject markup. */
(function () {
  'use strict';
  var A = window.App, el = A.el;
  var UI = window.UI = {};

  /** Same markup and classes as the existing dashboard cards (.stat). A null value shows an em dash and the reason in the note. */
  UI.stat = function (s) {
    return el('div', { class: 'stat ' + (s.tone || '') }, [
      el('div', { class: 'stat__label' }, s.label),
      el('div', { class: 'stat__value' }, s.value == null ? '\u2014' : Number(s.value).toLocaleString()),
      el('div', { class: 'stat__note' }, s.note || '')
    ]);
  };

  // Document status everywhere: Open is red (still to be fulfilled), Close / Closed is green (done).
  var GOOD = ['locked', 'uploaded', 'available', 'issued', 'generated', 'printed', 'dispatched', 'active', 'granted', 'valid', 'close', 'closed', 'approved', 'succeeded', 'connected'];
  var BAD = ['open', 'cancelled', 'voided', 'denied', 'invalid', 'inactive', 'rejected', 'failed'];
  UI.badge = function (text) {
    var k = String(text || '').toLowerCase();
    var cls = BAD.indexOf(k) >= 0 ? 'bad' : (GOOD.indexOf(k) >= 0 ? 'ok' : (k ? 'warn' : ''));
    return el('span', { class: 'badge ' + cls }, text || '-');
  };

  UI.empty = function (text) { return el('p', { class: 'empty' }, text); };
  UI.loading = function () { return el('p', { class: 'empty' }, 'Loading\u2026'); };
  UI.error = function (err, retry) {
    var msg = err && err.status === 403 ? 'You do not have access to this information.' : (err && err.message) || 'Something went wrong.';
    return el('div', { class: 'empty' }, [el('p', {}, msg), retry ? el('button', { class: 'btn btn-sm', type: 'button', onclick: retry }, 'Try again') : '']);
  };

  /** A clearly labelled placeholder for something whose backend is not built yet (never fake data). */
  UI.notice = function (title, text) {
    return el('section', { class: 'card notice' }, [el('h3', {}, title), el('p', { class: 'sub' }, text)]);
  };

  UI.flash = function (box, text, ok) { box.textContent = text || ''; box.className = ok ? 'form-ok' : 'form-error'; box.hidden = !text; };

  UI.d = function (v, t) { return A.fmtDate(v, t); };
  UI.n = function (v) { return v == null ? '-' : Number(v).toLocaleString(); };
  /** Amount with 2 decimals and its currency code ("USD 1,250.00"); '-' when there is no amount. */
  UI.money = function (v, cur) {
    if (v == null) return '-';
    var s = Number(v).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    return cur ? cur + ' ' + s : s;
  };

  UI.qrLink = function (row, text) { return el('a', { class: 'link', href: '/qr-detail.html?id=' + encodeURIComponent(row.id) }, text || row.qrCode); };

  /** Fills `box` with the dashboard tiles for the signed-in portal (GET /api/dashboard). */
  UI.loadDashboard = function (box) {
    function go() {
      box.replaceChildren(UI.loading());
      A.api('/api/dashboard').then(function (d) {
        box.replaceChildren.apply(box, d.stats.map(UI.stat));
      }).catch(function (e) { box.replaceChildren(UI.error(e, go)); });
    }
    go();
  };
})();
