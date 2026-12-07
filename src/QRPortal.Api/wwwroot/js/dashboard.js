(function () {
  'use strict';
  var A = window.App;

  function stat(cls, label, value, note) {
    return A.el('div', { class: 'stat ' + cls }, [
      A.el('div', { class: 'stat__label' }, label),
      A.el('div', { class: 'stat__value' }, value),
      A.el('div', { class: 'stat__note' }, note || '')
    ]);
  }

  document.addEventListener('app:ready', function (e) {
    var u = e.detail.user;
    var box = document.getElementById('stats');
    box.appendChild(stat('', 'Signed in as', u.displayName, u.userName));
    box.appendChild(stat('', 'Access', A.splitType(u.roles[0] || u.userType), A.splitType(u.userType) + ' user'));
    box.appendChild(stat('grey', 'Last sign-in', A.fmtDate(u.lastLoginUtc, true), ''));

    var dbCard = stat('grey', 'Database', 'Checking…', '');
    box.appendChild(dbCard);
    fetch('/api/health/ready', { headers: { Accept: 'application/json' } })
      .then(function (r) { return r.json().then(function (d) { return { ok: r.ok, d: d }; }); })
      .then(function (res) {
        dbCard.className = 'stat ' + (res.ok ? '' : 'red');
        dbCard.querySelector('.stat__value').textContent = res.ok ? 'Online' : 'Unavailable';
        dbCard.querySelector('.stat__note').textContent = 'Version ' + (res.d.version || '-');
      })
      .catch(function () {
        dbCard.className = 'stat red';
        dbCard.querySelector('.stat__value').textContent = 'Unreachable';
      });
  });
})();
