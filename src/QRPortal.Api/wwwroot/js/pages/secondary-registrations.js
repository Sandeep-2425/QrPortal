/* pages/secondary-registrations.js - Primary Customer portal (Secondary Customers page): registration requests from customers who
   named this primary customer when they registered. Approve (creates the secondary customer), reject, or view the history.
   API: /api/secondary-registrations (the server limits a primary customer to its own requests). */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI, SR = window.SecondaryReview;
  var API = '/api/secondary-registrations';
  var STATUSES = [
    { key: 'PendingApproval', label: 'Pending approval' }, { key: 'Approved', label: 'Approved' },
    { key: 'Rejected', label: 'Rejected' }, { key: 'all', label: 'All' }
  ];

  document.addEventListener('app:ready', function (e) {
    if (e.detail.user.portal !== 'PrimaryCustomer') return;            // administrators review under Accounts & Registrations
    var page = document.getElementById('page');
    var msg = el('p', { role: 'status', hidden: true });
    var tabs = el('div', { class: 'tabs', role: 'tablist', 'aria-label': 'Registration status' });
    var list = el('div', {}, [UI.loading()]);
    var state = { status: 'PendingApproval', counts: null };
    page.prepend(el('section', { class: 'card', id: 'registration-requests' }, [
      el('h3', {}, 'Registration requests'),
      el('p', { class: 'sub' }, 'Your customers who registered themselves and named you as their supplier. They cannot sign in until you or an administrator approve them.'),
      msg, tabs, list
    ]));

    function done(text) { UI.flash(msg, text, true); load(); document.dispatchEvent(new CustomEvent('secondary:changed')); }
    function fail(err) { UI.flash(msg, err.message); }

    function renderTabs() {
      var c = state.counts || {}, n = { PendingApproval: c.pending, Approved: c.approved, Rejected: c.rejected };
      tabs.replaceChildren.apply(tabs, STATUSES.map(function (s) {
        return el('button', { class: 'tab', type: 'button', role: 'tab', 'aria-selected': state.status === s.key ? 'true' : 'false',
          onclick: function () { state.status = s.key; renderTabs(); loadList(); } }, s.label + (n[s.key] != null ? ' (' + n[s.key] + ')' : ''));
      }));
    }

    function review(r) {
      if (!r.reviewedAtUtc) return el('span', { class: 'muted' }, 'Not reviewed yet');
      return el('div', {}, [UI.d(r.reviewedAtUtc, true), el('div', { class: 'cell-sub' }, 'by ' + (r.reviewedBy || '-') + (r.reviewedByRole ? ' (' + r.reviewedByRole + ')' : '')),
        r.reviewNote ? el('div', { class: 'cell-sub' }, (r.status === 'Rejected' ? 'Reason: ' : 'Note: ') + r.reviewNote) : '']);
    }
    function actions(r) {
      var b = [el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { SR.history(r, API).catch(fail); } }, 'History')];
      if (r.status === 'PendingApproval') b.unshift(
        el('button', { class: 'btn btn-sm', type: 'button', onclick: function () { SR.approve(r, API, done).catch(fail); } }, 'Approve'),
        el('button', { class: 'btn btn-sm btn-danger', type: 'button', onclick: function () { SR.reject(r, API, done); } }, 'Reject'));
      return el('div', { class: 'row-actions' }, b);
    }

    function loadList() {
      list.replaceChildren(UI.loading());
      return A.api(API + '?status=' + encodeURIComponent(state.status)).then(function (rows) {
        list.replaceChildren(UI.simpleTable([
          { label: 'Registered', render: function (r) { return UI.d(r.registeredAtUtc, true); } },
          { label: 'Customer', render: function (r) { return el('div', {}, [el('strong', {}, r.companyName || r.name),
            el('div', { class: 'cell-sub' }, 'Contact ' + r.name + ' · login ID ' + r.userName)]); } },
          { label: 'Email / mobile', render: function (r) { return el('div', {}, [r.email, el('div', { class: 'cell-sub' }, r.mobile || '-')]); } },
          { label: 'Status', render: function (r) { return UI.badge(r.status === 'PendingApproval' ? 'Pending Approval' : r.status); } },
          { label: 'Review', render: review },
          { label: '', num: true, render: actions }
        ], rows, state.status === 'PendingApproval' ? 'No registration requests are waiting for your approval.' : 'No registrations here.'));
      }).catch(function (err) { list.replaceChildren(UI.error(err, loadList)); });
    }
    function load() {
      A.api(API + '/counts').then(function (c) { state.counts = c; renderTabs(); }).catch(function () { renderTabs(); });
      loadList();
    }
    renderTabs();
    load();
  });
})();
