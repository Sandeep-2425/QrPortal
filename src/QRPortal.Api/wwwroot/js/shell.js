/* shell.js - builds the app frame around each page: collapsible sidebar, top header (welcome, role, logout)
   and exposes window.App helpers (api, el, formatters) to the page scripts.
   The signed-in user comes from GET /api/auth/me; the menu is filtered by that user's roles
   (this is only for display - every API endpoint enforces access on the server). */
(function () {
  'use strict';

  var NS = 'http://www.w3.org/2000/svg';
  var ICONS = {
    dashboard: 'M3 3h7v9H3z M14 3h7v5h-7z M14 12h7v9h-7z M3 16h7v5H3z',
    users: 'M16 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2 M9 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Z M22 21v-2a4 4 0 0 0-3-3.9 M16 3.1a4 4 0 0 1 0 7.8',
    userplus: 'M15 21v-2a4 4 0 0 0-4-4H6a4 4 0 0 0-4 4v2 M8.5 11a4 4 0 1 0 0-8 4 4 0 0 0 0 8Z M19 8v6 M16 11h6',
    account: 'M12 12a4 4 0 1 0 0-8 4 4 0 0 0 0 8Z M4 21c0-4 3.6-6.5 8-6.5s8 2.5 8 6.5',
    collapse: 'M15 6l-6 6 6 6',
    menu: 'M4 7h16 M4 12h16 M4 17h16',
    orders: 'M6 3h12v18H6z M9 8h6 M9 12h6 M9 16h4',
    truck: 'M1 6h13v10H1z M14 9h4l4 4v3h-8z M4 18.5a2 2 0 1 0 4 0a2 2 0 1 0-4 0 M16 18.5a2 2 0 1 0 4 0a2 2 0 1 0-4 0',
    box: 'M3 7l9-4 9 4v10l-9 4-9-4z M3 7l9 4 9-4 M12 11v10',
    qr: 'M3 3h7v7H3z M14 3h7v7h-7z M3 14h7v7H3z M14 14h3v3h-3z M20 14v3 M14 20h7',
    doc: 'M6 2h9l5 5v15H6z M14 2v6h6 M9 13h8 M9 17h8',
    shield: 'M12 3l8 3v6c0 5-3.5 8-8 9-4.5-1-8-4-8-9V6z M9 12l2 2 4-4',
    chart: 'M4 20V4 M4 20h16 M8 16v-5 M13 16V8 M18 16v-8',
    settings: 'M12 15a3 3 0 1 0 0-6 3 3 0 0 0 0 6z M4 12h2 M18 12h2 M12 4v2 M12 18v2 M6.3 6.3l1.4 1.4 M16.3 16.3l1.4 1.4 M6.3 17.7l1.4-1.4 M16.3 7.7l1.4-1.4',
    history: 'M3 12a9 9 0 1 0 3-6.7 M3 4v5h5 M12 8v5l3 2',
    check: 'M4 4h16v16H4z M8 12l3 3 5-6'
  };
  // Add an entry here when a new module ships. `roles` omitted = every signed-in user.
  var NAV = [
    { path: '/dashboard.html', label: 'Dashboard', icon: 'dashboard' },
    { path: '/users.html', label: 'Users', icon: 'users', roles: ['Administrator'] },
    { path: '/account.html', label: 'My account', icon: 'account' }
  ];
  var STORE = 'qrportal.sidebar.collapsed';

  function svg(name) {
    var s = document.createElementNS(NS, 'svg');
    s.setAttribute('viewBox', '0 0 24 24');
    s.setAttribute('aria-hidden', 'true');
    var p = document.createElementNS(NS, 'path');
    p.setAttribute('d', ICONS[name] || ICONS.dashboard);
    s.appendChild(p);
    return s;
  }

  /** el('div', {class:'x', onclick: fn}, [child | 'text', ...]) - text is never parsed as HTML. */
  function el(tag, attrs, kids) {
    var n = document.createElement(tag);
    Object.keys(attrs || {}).forEach(function (k) {
      var v = attrs[k];
      if (v === false || v == null) return;
      if (k === 'class') n.className = v;
      else if (k.slice(0, 2) === 'on') n.addEventListener(k.slice(2), v);
      else n.setAttribute(k, v === true ? '' : v);
    });
    [].concat(kids == null ? [] : kids).forEach(function (c) {
      n.appendChild(typeof c === 'string' || typeof c === 'number' ? document.createTextNode(String(c)) : c);
    });
    return n;
  }

  /** Turns an ASP.NET ProblemDetails / validation response into one readable sentence. */
  function errorMessage(d) {
    if (d && d.errors) { var k = Object.keys(d.errors)[0]; if (k && d.errors[k][0]) return d.errors[k][0]; }
    return (d && (d.detail || d.title)) || 'Request failed.';
  }

  /** fetch JSON. 401 sends the user to the sign-in page (unless opts.noRedirect). 204 resolves to null. */
  function api(path, opts) {
    opts = opts || {};
    var init = { method: opts.method || 'GET', headers: { Accept: 'application/json' }, credentials: 'same-origin' };
    if (opts.body instanceof FormData) { init.body = opts.body; }   // file upload: the browser sets the multipart boundary itself
    else if (opts.body !== undefined) { init.headers['Content-Type'] = 'application/json'; init.body = JSON.stringify(opts.body); }
    return fetch(path, init).then(function (r) {
      if (r.status === 401 && !opts.noRedirect) { window.location.assign('/'); return new Promise(function () {}); }
      if (r.status === 429) { throw new Error('Too many requests. Please wait a moment.'); }
      return r.text().then(function (t) {
        var d = null;
        try { d = t ? JSON.parse(t) : null; } catch (e) { d = null; }
        if (!r.ok) { var err = new Error(errorMessage(d)); err.status = r.status; throw err; }
        return d;
      });
    });
  }

  function fmtDate(v, withTime) {
    if (!v) return '-';
    var d = new Date(/z$/i.test(v) || /[+-]\d\d:\d\d$/.test(v) ? v : v + 'Z'); // API times are UTC
    if (isNaN(d)) return '-';
    return withTime ? d.toLocaleString() : d.toLocaleDateString();
  }
  function splitType(s) { return String(s || '').replace(/([a-z])([A-Z])/g, '$1 $2'); }

  function storeGet() { try { return window.localStorage.getItem(STORE); } catch (e) { return null; } }
  function storeSet(v) { try { window.localStorage.setItem(STORE, v); } catch (e) { /* ignore */ } }
  function isMobile() { return window.matchMedia('(max-width: 899px)').matches; }

  function build(user) {
    var content = document.getElementById('content');
    var cfg = (window.QRNav || {})[user.portal];
    var items = cfg ? cfg.items : NAV;          // NAV (above) is only a fallback if nav.js is missing
    var nav = items.filter(function (n) { return !n.roles || n.roles.some(function (r) { return user.roles.indexOf(r) >= 0; }); });
    var title = document.body.getAttribute('data-title') || (nav.filter(function (n) { return n.path === window.location.pathname; })[0] || {}).label || 'Portal';
    document.title = title + ' | TriSquare QR Portal';

    var toggleBtn = el('button', { class: 'sb-toggle', type: 'button', 'aria-label': 'Collapse sidebar', 'aria-expanded': 'true' },
      [svg('collapse'), el('span', {}, 'Collapse')]);
    var links = nav.map(function (n) {
      var active = n.path === window.location.pathname;
      return el('a', { class: 'nav-item' + (active ? ' active' : ''), href: n.path, title: n.label, 'aria-current': active ? 'page' : false },
        [svg(n.icon), el('span', { class: 'nav-label' }, n.label)]);
    });
    var sidebar = el('aside', { class: 'sidebar', id: 'sidebar', 'aria-label': 'Main navigation' }, [
      el('div', { class: 'sb-brand' }, [
        el('div', { class: 'sb-logo' }, [el('img', { src: '/assets/trisquare-logo.jpg', alt: 'TriSquare', width: '34', height: '34' })]),
        el('div', { class: 'sb-name' }, [el('strong', {}, 'TriSquare'), el('span', {}, 'QR Traceability Portal')])
      ]),
      el('nav', { class: 'sb-nav' }, links),
      el('div', { class: 'sb-foot' }, [toggleBtn])
    ]);
    var overlay = el('div', { class: 'sb-overlay', id: 'sb-overlay' });

    var menuBtn = el('button', { class: 'tb-menu', type: 'button', 'aria-label': 'Open menu', 'aria-controls': 'sidebar' }, [svg('menu')]);
    var logoutBtn = el('button', { class: 'btn-outline', type: 'button' }, 'Logout');
    var topbar = el('header', { class: 'topbar' }, [
      el('div', { class: 'tb-left' }, [menuBtn, el('h1', { class: 'tb-title' }, title)]),
      el('div', { class: 'tb-right' }, [
        el('span', { class: 'tb-welcome' }, ['Welcome, ', el('strong', {}, user.displayName || user.userName)]),
        el('span', { class: 'role-badge' }, splitType(user.portal || user.roles[0] || user.userType)),
        logoutBtn
      ])
    ]);

    var main = el('div', { class: 'main' }, [topbar]);
    var layout = el('div', { class: 'layout' }, [sidebar, overlay, main]);
    content.parentNode.insertBefore(layout, content);
    main.appendChild(content);

    function setCollapsed(on, remember) {
      document.body.classList.toggle('collapsed', on);
      toggleBtn.setAttribute('aria-expanded', on ? 'false' : 'true');
      toggleBtn.setAttribute('aria-label', on ? 'Expand sidebar' : 'Collapse sidebar');
      toggleBtn.querySelector('span').textContent = on ? 'Expand' : 'Collapse';
      if (remember) storeSet(on ? '1' : '0');
    }
    function setDrawer(open) {
      document.body.classList.toggle('drawer-open', open);
      menuBtn.setAttribute('aria-expanded', open ? 'true' : 'false');
    }
    var saved = storeGet();
    setCollapsed(saved === null ? window.matchMedia('(max-width: 1099px)').matches : saved === '1', false);

    toggleBtn.addEventListener('click', function () { setCollapsed(!document.body.classList.contains('collapsed'), true); });
    menuBtn.addEventListener('click', function () { setDrawer(!document.body.classList.contains('drawer-open')); });
    overlay.addEventListener('click', function () { setDrawer(false); });
    document.addEventListener('keydown', function (e) { if (e.key === 'Escape') setDrawer(false); });
    window.addEventListener('resize', function () { if (!isMobile()) setDrawer(false); });
    links.forEach(function (a) { a.addEventListener('click', function () { if (isMobile()) setDrawer(false); }); });
    logoutBtn.addEventListener('click', function () {
      api('/api/auth/logout', { method: 'POST', body: {}, noRedirect: true }).catch(function () {}).then(function () {
        // back to this user's own login panel
        var slug = { Administrator: 'admin', PrimaryCustomer: 'primary', SecondaryCustomer: 'secondary', Auditor: 'auditor' }[user.portal];
        window.location.assign(slug ? '/?portal=' + slug : '/');
      });
    });

    document.body.classList.add('ready');
  }

  window.App = { api: api, el: el, fmtDate: fmtDate, splitType: splitType, user: null, svg: svg };

  /** A user who opens a page that belongs to another portal is sent to their own dashboard (the API refuses them anyway). */
  function guard(user) {
    var cfg = (window.QRNav || {})[user.portal];
    if (!cfg) return true;
    var allowed = (window.QRNav.shared || []).concat(cfg.items.map(function (n) { return n.path; }));
    if (allowed.indexOf(window.location.pathname) >= 0) return true;
    window.location.replace(cfg.home);
    return false;
  }

  // Page scripts (deferred, after this one) listen for app:ready. /api/auth/me can answer before they have downloaded, so
  // app:ready waits for DOMContentLoaded, which fires only after every deferred script has run; otherwise a page could
  // miss the event and stay empty.
  var scriptsLoaded = new Promise(function (resolve) {
    if (document.readyState === 'complete') resolve();
    else { document.addEventListener('DOMContentLoaded', resolve, { once: true }); window.addEventListener('load', resolve, { once: true }); }
  });

  Promise.all([api('/api/auth/me'), scriptsLoaded]).then(function (res) {
    var user = res[0];
    window.App.user = user;
    if (!guard(user)) return;
    build(user);
    document.dispatchEvent(new CustomEvent('app:ready', { detail: { user: user } }));
  }).catch(function () { window.location.assign('/'); });
})();


