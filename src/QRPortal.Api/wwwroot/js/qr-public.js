/* qr-public.js - the page a scanned QR code opens (no login). Shows product details only; documents need the document password.
   The last successful product response is kept on the device by sw.js so a site without network still shows it. */
(function () {
  'use strict';
  var token = decodeURIComponent((window.location.pathname.match(/^\/qr\/([^/]+)/) || [])[1] || '');
  var box = document.getElementById('product');

  function text(tag, t, cls) { var n = document.createElement(tag); n.textContent = t; if (cls) n.className = cls; return n; }

  function show(d) {
    var dl = document.createElement('dl');
    [['Customer', d.customerName], ['Product', d.productName], ['Product type', d.productType], ['Product ID (panel)', d.panelCode || d.qrCode], ['QR code ID', d.qrCode],
     ['Item code', d.fgCode], ['SAP sales order', d.salesOrderNo], ['Delivery', d.deliveryNo], ['Delivery date', d.deliveryDate ? new Date(d.deliveryDate).toLocaleDateString('en-GB') : null],
     ['Unit price', d.unitPrice != null ? (d.currency ? d.currency + ' ' : '') + Number(d.unitPrice).toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 }) : null], ['Dispatch advice', d.dispatchAdviceNo], ['Project', d.project], ['Panel', d.panelInfo]]
      .forEach(function (r) { dl.appendChild(text('dt', r[0])); dl.appendChild(text('dd', r[1] == null || r[1] === '' ? '-' : String(r[1]))); });
    box.replaceChildren(text('h1', d.productName || d.fgCode), text('p', 'Verified TriSquare product', 'muted'), dl);
    document.getElementById('docs').hidden = false;
  }

  function failure(msg) { box.replaceChildren(text('p', msg, 'state bad')); }

  if (!token) { failure('QR not found.'); }
  else {
    fetch('/api/public/qr/' + encodeURIComponent(token), { headers: { Accept: 'application/json' } })
      .then(function (r) {
        if (r.status === 404) { failure('QR not found. This code is not valid.'); return; }
        if (r.status === 429) { failure('Too many requests. Please wait a moment and try again.'); return; }
        if (!r.ok) { failure('Something went wrong. Please try again.'); return; }
        return r.json().then(show);
      })
      .catch(function () {
        failure('You are offline and this product has not been opened on this device before.');
        document.getElementById('offline').hidden = false;
      });
  }

  document.getElementById('pw-form').addEventListener('submit', function (ev) {
    ev.preventDefault();
    var msg = document.getElementById('pw-msg'), pw = document.getElementById('pw'), btn = ev.target.querySelector('button');
    if (!pw.value) { msg.textContent = 'Enter the document password.'; msg.hidden = false; return; }
    btn.disabled = true; msg.hidden = true;
    fetch('/api/public/qr/' + encodeURIComponent(token) + '/documents', { method: 'POST', headers: { 'Content-Type': 'application/json', Accept: 'application/json' }, body: JSON.stringify({ password: pw.value }) })
      .then(function (r) { return r.json().catch(function () { return {}; }).then(function (d) { msg.textContent = d.detail || d.title || 'Request failed.'; msg.hidden = false; }); })
      .catch(function () { msg.textContent = 'You are offline. Documents already downloaded on this device can be opened from there.'; msg.hidden = false; })
      .then(function () { btn.disabled = false; pw.value = ''; });
  });

  if ('serviceWorker' in navigator) { navigator.serviceWorker.register('/sw.js').catch(function () { /* offline cache is optional */ }); }
})();
