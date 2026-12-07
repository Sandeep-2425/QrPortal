/* pages/reports.js - report catalogue. Only reports the backend can produce have a download; the rest are listed as not available yet. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  document.addEventListener('app:ready', function () {
    var box = document.getElementById('page');
    function load() {
      box.replaceChildren(UI.loading());
      A.api('/api/reports').then(function (list) {
        box.replaceChildren(el('section', { class: 'card' }, [UI.simpleTable([
          { label: 'Report', key: 'name' },
          { label: 'Status', render: function (r) { return UI.badge(r.available ? 'Available' : 'Not available yet'); } },
          { label: '', num: true, render: function (r) { return r.available ? el('a', { class: 'btn-link', href: r.url, download: '' }, 'Download') : ''; } }
        ], list)]));
      }).catch(function (e) { box.replaceChildren(UI.error(e, load)); });
    }
    load();
  });
})();
