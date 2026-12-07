/* pages/dashboard.js - dashboard tiles for every portal (Administrator, Primary, Secondary, Auditor). Figures come from GET /api/dashboard. */
(function () {
  'use strict';
  document.addEventListener('app:ready', function (e) {
    var u = e.detail.user;
    var box = document.getElementById('kpis');
    if (u.roles.indexOf('Administrator') < 0 && u.portal === 'Administrator') {   // internal staff without admin rights have no data tiles
      box.replaceChildren(window.UI.empty('Your account has no dashboard figures. Ask an administrator for access.'));
      return;
    }
    window.UI.loadDashboard(box);
    if (u.roles.indexOf('Administrator') >= 0) pendingRegistrations(box, '/api/registrations', '/admin/accounts.html');
    else if (u.portal === 'PrimaryCustomer')                       // its own customers' requests only (the API enforces that)
      pendingRegistrations(box, '/api/secondary-registrations', '/primary/secondary-customers.html#registration-requests');
  });

  /** Administrator and Primary Customer dashboards: the self-registrations waiting for approval, with a link to review them. */
  function pendingRegistrations(after, api, reviewHref) {
    var A = window.App, el = A.el;
    var list = el('div', {}, [window.UI.loading()]);
    var card = el('section', { class: 'card' }, [
      el('div', { class: 'toolbar' }, [el('h3', {}, 'Pending registration requests'), el('span', { class: 'spacer' }),
        el('a', { class: 'link', href: reviewHref }, 'Review all')]),
      list
    ]);
    after.parentNode.insertBefore(card, after.nextSibling);
    A.api(api + '?status=PendingApproval').then(function (rows) {
      if (!rows.length) { list.replaceChildren(el('p', { class: 'sub' }, 'No registration requests are waiting for approval.')); return; }
      list.replaceChildren(el('ul', { class: 'order-list' }, rows.slice(0, 5).map(function (r) {
        return el('li', {}, [el('strong', {}, r.companyName || r.name), ' — ' + (r.type === 'PrimaryCustomer' ? 'Primary Customer' : r.type === 'SecondaryCustomer' ? 'Secondary Customer' + (r.primaryCustomerName ? ' of ' + r.primaryCustomerName : '') : 'Auditor') +
          ', login ID ' + r.userName + ', registered ' + A.fmtDate(r.registeredAtUtc, true)]);
      })), rows.length > 5 ? el('p', { class: 'sub' }, (rows.length - 5) + ' more waiting.') : '');
    }).catch(function () { card.remove(); });
  }
})();
