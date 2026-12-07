/* pages/accounts.js - Administrator: create Primary Customer / Secondary Customer / Auditor accounts (active at once),
   and review self-registrations (Primary Customer, Auditor and Secondary Customer) waiting for approval. A secondary customer's
   registration can also be reviewed by the primary customer it named; the first decision counts.
   Creation reuses the existing endpoints: POST /api/customers, /api/secondary-customers and /api/users.
   Review uses /api/registrations. Every endpoint is Administrator-only on the server. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  var PW_HELP = 'At least 10 characters, three of: lowercase, uppercase, digit, symbol.';
  var STATUSES = [
    { key: 'PendingApproval', label: 'Pending approval' },
    { key: 'Approved', label: 'Approved' },
    { key: 'Rejected', label: 'Rejected' },
    { key: 'all', label: 'All' }
  ];

  document.addEventListener('app:ready', function () {
    var box = document.getElementById('page');
    var msg = el('p', { role: 'status', hidden: true });
    var state = { status: 'PendingApproval', counts: null };

    // ---------- create accounts ----------
    function done(text) { return function () { UI.flash(msg, text, true); loadAll(); }; }
    function fail(e) { UI.flash(msg, e.message); }

    function createPrimary() {
      A.api('/api/customers/available').then(function (list) {
        if (!list.length) { UI.flash(msg, 'No synchronised SAP customers are waiting to be added. Every SAP customer already has a portal account.'); return; }
        UI.form({ title: 'New Primary Customer account', submit: 'Create account', fields: [
          { name: 'sapCustomerId', label: 'SAP customer', type: 'select', options: list.map(function (c) { return { value: c.id, label: c.cardName + ' (' + c.cardCode + ')' }; }) },
          { name: 'displayName', label: 'Contact person name', required: true },
          { name: 'email', label: 'Email address', type: 'email', required: true, max: 256 },
          { name: 'mobile', label: 'Mobile number', type: 'tel', max: 20, help: 'Optional. 10 to 15 digits, optionally starting with +.' },
          { name: 'userName', label: 'Login ID', required: true, max: 100 },
          { name: 'password', label: 'Initial password', type: 'password', required: true, max: 128, help: PW_HELP }
        ], onSubmit: function (v) {
          return A.api('/api/customers', { method: 'POST', body: { sapCustomerId: parseInt(v.sapCustomerId, 10), displayName: v.displayName,
            email: v.email, mobile: v.mobile || null, userName: v.userName, password: v.password } }).then(done('Primary customer account created. It can sign in now.'));
        } });
      }).catch(fail);
    }

    function createSecondary() {
      A.api('/api/customers').then(function (list) {
        var primaries = list.filter(function (c) { return c.portalEnabled; });
        if (!primaries.length) { UI.flash(msg, 'Create a primary customer first: every secondary customer belongs to one.'); return; }
        UI.form({ title: 'New Secondary Customer account', submit: 'Create account', fields: [
          { name: 'primaryCustomerId', label: 'Primary customer', type: 'select', options: primaries.map(function (c) { return { value: c.id, label: c.name }; }) },
          { name: 'name', label: 'Customer name', required: true },
          { name: 'contactName', label: 'Contact person name', required: true },
          { name: 'email', label: 'Email address', type: 'email', required: true, max: 256 },
          { name: 'phone', label: 'Phone', type: 'tel', max: 40 },
          { name: 'canDownloadQr', label: 'May download QR codes', type: 'checkbox', value: false },
          { name: 'userName', label: 'Login ID', required: true, max: 100 },
          { name: 'password', label: 'Initial password', type: 'password', required: true, max: 128,
            help: PW_HELP + ' Map the orders this customer may see under Secondary Customers.' }
        ], onSubmit: function (v) {
          return A.api('/api/secondary-customers', { method: 'POST', body: { primaryCustomerId: parseInt(v.primaryCustomerId, 10), name: v.name,
            contactName: v.contactName, email: v.email, phone: v.phone, canDownloadQr: v.canDownloadQr, userName: v.userName, password: v.password } })
            .then(done('Secondary customer account created. It can sign in now; it sees only the orders you map to it.'));
        } });
      }).catch(fail);
    }

    function createAuditor() {
      UI.form({ title: 'New Auditor account', submit: 'Create account', fields: [
        { name: 'displayName', label: 'Full name', required: true },
        { name: 'email', label: 'Email address', type: 'email', required: true, max: 256 },
        { name: 'mobile', label: 'Mobile number', type: 'tel', max: 20, help: 'Optional. 10 to 15 digits, optionally starting with +.' },
        { name: 'userName', label: 'Login ID', required: true, max: 100 },
        { name: 'password', label: 'Initial password', type: 'password', required: true, max: 128, help: PW_HELP + ' Auditors have read-only access.' }
      ], onSubmit: function (v) {
        return A.api('/api/users', { method: 'POST', body: { userName: v.userName, email: v.email, displayName: v.displayName, password: v.password,
          mobile: v.mobile || null, userType: 'Internal', primaryCustomerId: null, secondaryCustomerId: null, roles: ['Auditor'] } })
          .then(done('Auditor account created. It can sign in now.'));
      } });
    }

    var createCard = el('section', { class: 'card' }, [
      el('h3', {}, 'Create an account'),
      el('p', { class: 'sub' }, 'Accounts you create here are approved and active at once. Administrator accounts are created under Users.'),
      el('div', { class: 'toolbar' }, [
        el('button', { class: 'btn', type: 'button', onclick: createPrimary }, 'New Primary Customer'),
        el('button', { class: 'btn', type: 'button', onclick: createSecondary }, 'New Secondary Customer'),
        el('button', { class: 'btn', type: 'button', onclick: createAuditor }, 'New Auditor')
      ])
    ]);

    // ---------- registration review ----------
    var tabs = el('div', { class: 'tabs', role: 'tablist', 'aria-label': 'Registration status' });
    var list = el('div', {}, [UI.loading()]);
    var regCard = el('section', { class: 'card' }, [
      el('h3', {}, 'Self-registrations'),
      el('p', { class: 'sub' }, 'Primary Customers, Auditors and Secondary Customers who registered themselves. They cannot sign in until they are approved. Secondary Customer requests can also be approved or rejected by their primary customer.'),
      tabs, list
    ]);
    box.append(msg, createCard, regCard);

    function renderTabs() {
      var c = state.counts || {};
      var n = { PendingApproval: c.pending, Approved: c.approved, Rejected: c.rejected };
      tabs.replaceChildren.apply(tabs, STATUSES.map(function (s) {
        var label = s.label + (n[s.key] != null ? ' (' + n[s.key] + ')' : '');
        return el('button', { class: 'tab', type: 'button', role: 'tab', 'aria-selected': state.status === s.key ? 'true' : 'false',
          onclick: function () { state.status = s.key; renderTabs(); loadList(); } }, label);
      }));
    }

    function status(r) { return UI.badge(r.status === 'PendingApproval' ? 'Pending Approval' : r.status); }
    function who(r) {
      return [el('strong', {}, r.name), r.companyName ? el('div', { class: 'cell-sub' }, r.companyName) : '',
        el('div', { class: 'cell-sub' }, window.SecondaryReview.typeLabel(r.type) + ' · login ID ' + r.userName),
        r.type === 'SecondaryCustomer' && r.primaryCustomerName ? el('div', { class: 'cell-sub' }, 'Customer of ' + r.primaryCustomerName) : ''];
    }
    function contact(r) { return [r.email, el('div', { class: 'cell-sub' }, r.mobile || '-')]; }
    function review(r) {
      if (!r.reviewedAtUtc) return el('span', { class: 'muted' }, 'Not reviewed yet');
      return [UI.d(r.reviewedAtUtc, true), el('div', { class: 'cell-sub' }, 'by ' + (r.reviewedBy || '-') + (r.reviewedByRole ? ' (' + r.reviewedByRole + ')' : '')),
        r.primaryCustomerName && r.type === 'PrimaryCustomer' ? el('div', { class: 'cell-sub' }, 'Linked to ' + r.primaryCustomerName) : '',
        r.reviewNote ? el('div', { class: 'cell-sub' }, (r.status === 'Rejected' ? 'Reason: ' : 'Note: ') + r.reviewNote) : ''];
    }
    function actions(r) {
      var hist = el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { window.SecondaryReview.history(r, '/api/registrations').catch(fail); } }, 'History');
      if (r.status === 'Approved') return el('div', { class: 'row-actions' }, [el('span', { class: 'muted' }, 'Manage under Users'), hist]);
      if (r.status === 'Rejected' && r.type === 'SecondaryCustomer')   // first decision counts: a rejected secondary request is final
        return el('div', { class: 'row-actions' }, [el('span', { class: 'muted' }, 'Rejected'), hist]);
      var btns = [el('button', { class: 'btn btn-sm', type: 'button', onclick: function () { approve(r); } }, 'Approve')];
      if (r.status === 'PendingApproval') btns.push(el('button', { class: 'btn btn-sm btn-danger', type: 'button', onclick: function () { reject(r); } }, 'Reject'));
      btns.push(hist);
      return el('div', { class: 'row-actions' }, btns);
    }

    function loadList() {
      list.replaceChildren(UI.loading());
      return A.api('/api/registrations?status=' + encodeURIComponent(state.status)).then(function (rows) {
        list.replaceChildren(UI.simpleTable([
          { label: 'Registered', render: function (r) { return UI.d(r.registeredAtUtc, true); } },
          { label: 'Name / company', render: function (r) { return el('div', {}, who(r)); } },
          { label: 'Email / mobile', render: function (r) { return el('div', {}, contact(r)); } },
          { label: 'Status', render: status },
          { label: 'Review', render: function (r) { return el('div', {}, review(r)); } },
          { label: '', num: true, render: actions }
        ], rows, state.status === 'PendingApproval' ? 'No registration requests are waiting for approval.' : 'No registrations here.'));
      }).catch(function (e) { list.replaceChildren(UI.error(e, loadList)); });
    }

    function loadCounts() {
      return A.api('/api/registrations/counts').then(function (c) { state.counts = c; renderTabs(); }).catch(function () { renderTabs(); });
    }
    function loadAll() { loadCounts(); loadList(); }

    function approve(r) {
      if (r.type === 'SecondaryCustomer') {                          // creates the secondary customer under the primary it named
        window.SecondaryReview.approve(r, '/api/registrations', function (t) { done(t)(); }).catch(fail);
        return;
      }
      if (r.type !== 'PrimaryCustomer') {
        UI.form({ title: 'Approve auditor ' + r.name, submit: 'Approve', fields: [
          { name: 'note', label: 'Note (optional)', max: 500, help: r.userName + ' will be able to sign in to the Auditor portal (read-only).' }
        ], onSubmit: function (v) {
          return A.api('/api/registrations/' + r.id + '/approve', { method: 'POST', body: { note: v.note || null } })
            .then(done(r.userName + ' approved. They can sign in now.'));
        } });
        return;
      }
      // A primary customer is a SAP customer: link the registration to an existing portal customer or a synchronised SAP customer.
      Promise.all([A.api('/api/customers'), A.api('/api/customers/available')]).then(function (res) {
        var options = res[0].filter(function (c) { return c.portalEnabled; }).map(function (c) { return { value: c.id, label: 'Existing portal customer: ' + c.name }; })
          .concat(res[1].map(function (c) { return { value: c.id, label: 'New portal customer: ' + c.cardName + ' (' + c.cardCode + ')' }; }));
        if (!options.length) { UI.flash(msg, 'There is no SAP customer to link this registration to. Synchronise customers from SAP first.'); return; }
        UI.form({ title: 'Approve ' + (r.companyName || r.name), submit: 'Approve', fields: [
          { name: 'sapCustomerId', label: 'Link to customer', type: 'select', options: options,
            help: 'Registered as "' + (r.companyName || '-') + '", contact ' + r.name + '. The login will see this customer’s orders, QR codes and documents.' },
          { name: 'note', label: 'Note (optional)', max: 500 }
        ], onSubmit: function (v) {
          return A.api('/api/registrations/' + r.id + '/approve', { method: 'POST', body: { sapCustomerId: parseInt(v.sapCustomerId, 10), note: v.note || null } })
            .then(done(r.userName + ' approved and linked. They can sign in now.'));
        } });
      }).catch(fail);
    }

    function reject(r) {
      UI.form({ title: 'Reject registration from ' + r.name, submit: 'Reject', fields: [
        { name: 'reason', label: 'Reason', required: true, max: 500, help: 'Kept with the registration and in the audit trail. ' + r.userName + ' will not be able to sign in.' }
      ], onSubmit: function (v) {
        return A.api('/api/registrations/' + r.id + '/reject', { method: 'POST', body: { reason: v.reason } }).then(done('Registration from ' + r.userName + ' rejected.'));
      } });
    }

    renderTabs();
    loadAll();
  });
})();
