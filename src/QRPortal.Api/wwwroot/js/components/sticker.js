/* components/sticker.js - the QR sticker (company name, "scan below" line, the QR in a black frame, three certification / brand logos).
   Sticker.download(qr) saves it as a PNG; Sticker.print(qr) opens it ready to print. qr = { id, qrCode } from the QR detail API.
   The QR image comes from GET /api/qr-codes/{id}/qr.svg (it encodes only the secure scan URL; the API refuses voided QR codes and users who may not download).
   Layout numbers are CSS pixels of the approved design (376 x 446); the PNG is drawn at 4x so it stays sharp when printed. */
(function () {
  'use strict';
  var W = 376, H = 446, SCALE = 4;
  var COMPANY = 'TRISQUARE SWITCHGEARS PVT. LTD.';
  var CAPTION = 'SCAN BELOW QR CODE FOR SOFT DOCUMENTS';
  var LOGOS = [
    { src: '/assets/sticker/urs.png', x: 22, y: 344, w: 72, h: 72 },
    { src: '/assets/sticker/make-in-india.png', x: 126, y: 350, w: 124, h: 60 },
    { src: '/assets/sticker/trisquare.png', x: 285, y: 345, w: 61, h: 61 }
  ];
  var FONT = '"Segoe UI", Inter, Arial, sans-serif';

  function loadImage(src) {
    return new Promise(function (resolve, reject) {
      var img = new Image();
      img.onload = function () { resolve(img); };
      img.onerror = function () { reject(new Error('Could not load ' + src)); };
      img.src = src;
    });
  }

  function fetchQrSvg(id) {
    return fetch('/api/qr-codes/' + encodeURIComponent(id) + '/qr.svg', { credentials: 'same-origin' }).then(function (r) {
      if (r.status === 401) { window.location.assign('/'); return new Promise(function () {}); }
      if (!r.ok) {
        return r.text().then(function (t) {
          var msg = 'The QR image could not be created.';
          try { var d = JSON.parse(t); msg = d.detail || d.title || msg; } catch (e) { /* not JSON */ }
          throw new Error(msg);
        });
      }
      return r.text();
    });
  }

  /** Greedy word wrap for the company name (two lines at this width, as in the design). */
  function wrap(ctx, text, maxWidth) {
    var words = text.split(' '), lines = [], line = '';
    words.forEach(function (w) {
      var test = line ? line + ' ' + w : w;
      if (line && ctx.measureText(test).width > maxWidth) { lines.push(line); line = w; } else line = test;
    });
    if (line) lines.push(line);
    return lines;
  }

  function roundRect(ctx, x, y, w, h, r) {
    ctx.beginPath(); ctx.moveTo(x + r, y); ctx.arcTo(x + w, y, x + w, y + h, r); ctx.arcTo(x + w, y + h, x, y + h, r);
    ctx.arcTo(x, y + h, x, y, r); ctx.arcTo(x, y, x + w, y, r); ctx.closePath();
  }

  function draw(svgText) {
    var svgUrl = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svgText);   // a data: URL (the site's CSP allows img data:, not blob:)
    return Promise.all([loadImage(svgUrl)].concat(LOGOS.map(function (l) { return loadImage(l.src); }))).then(function (imgs) {
      var canvas = document.createElement('canvas');
      canvas.width = W * SCALE; canvas.height = H * SCALE;
      var ctx = canvas.getContext('2d');
      ctx.scale(SCALE, SCALE);
      ctx.imageSmoothingQuality = 'high';

      ctx.fillStyle = '#ffffff'; ctx.fillRect(0, 0, W, H);                       // card
      roundRect(ctx, 0.5, 0.5, W - 1, H - 1, 12); ctx.strokeStyle = '#d9dee5'; ctx.lineWidth = 1; ctx.stroke();

      ctx.fillStyle = '#18222f'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
      ctx.font = '700 20px ' + FONT;
      wrap(ctx, COMPANY, W - 32).forEach(function (t, i) { ctx.fillText(t, W / 2, 38 + i * 28); });

      ctx.fillStyle = '#5b6b7c'; ctx.font = '500 11.5px ' + FONT;
      if ('letterSpacing' in ctx) ctx.letterSpacing = '1px';
      ctx.fillText(CAPTION, W / 2, 90);
      if ('letterSpacing' in ctx) ctx.letterSpacing = '0px';

      var qx = (W - 200) / 2, qy = 113;                                          // QR in a thin black frame
      ctx.fillStyle = '#ffffff'; ctx.fillRect(qx, qy, 200, 200);
      ctx.imageSmoothingEnabled = false;                                         // keep the QR modules crisp
      ctx.drawImage(imgs[0], qx + 1, qy + 1, 198, 198);
      ctx.imageSmoothingEnabled = true;
      ctx.strokeStyle = '#111111'; ctx.lineWidth = 1; ctx.strokeRect(qx + 0.5, qy + 0.5, 199, 199);

      LOGOS.forEach(function (l, i) { ctx.drawImage(imgs[i + 1], l.x, l.y, l.w, l.h); });
      return canvas;
    });
  }

  function canvasOf(qr) { return fetchQrSvg(qr.id).then(draw); }

  window.Sticker = {
    /** Saves the sticker as <QR code>.png. */
    download: function (qr) {
      return canvasOf(qr).then(function (canvas) {
        return new Promise(function (resolve, reject) {
          canvas.toBlob(function (blob) {
            if (!blob) { reject(new Error('The sticker image could not be created.')); return; }
            var a = document.createElement('a');
            a.href = URL.createObjectURL(blob); a.download = (qr.qrCode || 'qr') + '.png';
            document.body.appendChild(a); a.click(); a.remove();
            setTimeout(function () { URL.revokeObjectURL(a.href); }, 5000);
            resolve();
          }, 'image/png');
        });
      });
    },
    /** Opens the sticker in a print view (90 mm wide, no page margins). The view is a static page; the finished PNG is handed over through this window. */
    print: function (qr) {
      window.__stickerPng = null; window.__stickerError = null;
      var w = window.open('/sticker-print.html', '_blank');
      if (!w) return Promise.reject(new Error('Allow pop-ups for this site to print the sticker.'));
      return canvasOf(qr).then(function (canvas) {
        window.__stickerPng = canvas.toDataURL('image/png');
      }).catch(function (e) { window.__stickerError = e.message; throw e; });
    }
  };
})();
