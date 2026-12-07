/* pages/notice.js - for admin modules whose backend does not exist yet. States exactly what is missing; shows no sample data. */
(function () {
  'use strict';
  document.addEventListener('app:ready', function () {
    var b = document.body;
    document.getElementById('page').appendChild(window.UI.notice(b.getAttribute('data-notice-title') || 'Not available yet', b.getAttribute('data-notice') || ''));
  });
})();
