/* pages/audit.js - audit trail. Administrator and Auditor also get the QR scan and document download histories;
   a primary customer sees activity history for their own account; a secondary customer only their own actions. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  document.addEventListener('app:ready', function (e) {
    var u = e.detail.user;
    var box = document.getElementById('page');
    // Administrator / Auditor audit trail: When, User, Action, Entity, Details. Customer Activity History: When, User, Action only.
    var staff = u.portal === 'Administrator' || u.portal === 'Auditor';
    var auditColumns = [
      { label: 'When', render: function (r) { return UI.d(r.occurredAtUtc, true); } },
      { label: 'User', key: 'userName' },
      { label: 'Action', render: function (r) { return UI.badge(r.action); } }
    ];
    if (staff) {
      auditColumns.push({ label: 'Entity', render: function (r) { return r.entity + (r.entityId ? ' #' + r.entityId : ''); } },
        // the API's plain-English message (AuditMessages.cs); the stored JSON (r.details) is not shown
        { label: 'Details', render: function (r) { return r.message || '-'; } });
    }
    var views = [{ key: 'audit', label: 'Audit trail', make: function () { return UI.table({ url: '/api/audit',
      searchPlaceholder: staff ? 'Search user, entity\u2026' : 'Search user\u2026', empty: 'No activity recorded yet.', columns: auditColumns }); } }];
    if (u.portal === 'Administrator' || u.portal === 'Auditor') {
      views.push({ key: 'scans', label: 'QR scans', make: function () { return UI.table({ url: '/api/audit/scans', searchPlaceholder: 'Search\u2026', empty: 'No scans recorded yet.', columns: [
        { label: 'When', render: function (r) { return UI.d(r.scannedAtUtc, true); } }, { label: 'QR code', key: 'qrCode' },
        { label: 'Result', render: function (r) { return UI.badge(r.result); } }, { label: 'IP address', key: 'ip' }] }); } });
      views.push({ key: 'downloads', label: 'Document downloads', make: function () { return UI.table({ url: '/api/audit/downloads', searchPlaceholder: 'Search\u2026', empty: 'No document access recorded yet.', columns: [
        { label: 'When', render: function (r) { return UI.d(r.accessedAtUtc, true); }  }, { label: 'Document', key: 'document' }, { label: 'QR code', key: 'qrCode' },
        { label: 'Action', key: 'action' }, { label: 'Result', render: function (r) { return UI.badge(r.result); } }, { label: 'User', key: 'userName' }] }); } });
    }
    var tabs = el('div', { class: 'tabs', role: 'tablist' });
    var view = el('div');
    function show(v, btn) {
      Array.prototype.forEach.call(tabs.children, function (b) { b.setAttribute('aria-selected', b === btn ? 'true' : 'false'); });
      view.replaceChildren(v.make().el);
    }
    views.forEach(function (v, i) {
      var b = el('button', { class: 'tab', type: 'button', role: 'tab', 'aria-selected': 'false', onclick: function () { show(v, b); } }, v.label);
      tabs.appendChild(b);
    });
    box.appendChild(views.length > 1 ? tabs : document.createTextNode(''));
    box.appendChild(view);
    show(views[0], tabs.children[0]);
  });
})();
