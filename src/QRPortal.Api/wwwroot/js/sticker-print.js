/* sticker-print.js - the print view opened by Sticker.print(). The opener (same origin) puts the finished PNG in window.opener.__stickerPng,
   or an error text in window.opener.__stickerError; this page shows it and opens the print dialog. No inline script or style (the site's CSP forbids both). */
(function () {
  'use strict';
  var msg = document.getElementById('msg'), img = document.getElementById('sticker'), waited = 0;
  var timer = setInterval(function () {
    var o = window.opener, png = o && o.__stickerPng, err = o && o.__stickerError;
    waited += 50;
    if (png) {
      clearInterval(timer);
      img.onload = function () { msg.hidden = true; setTimeout(function () { window.print(); }, 100); };
      img.src = png; img.hidden = false;
    } else if (err || !o || waited > 20000) {
      clearInterval(timer);
      msg.textContent = err || 'The sticker could not be prepared. Close this tab and try again.';
    }
  }, 50);
})();
