/* pages/qr-detail.js - the shared QR detail page: product details, lifecycle, and the four document folders.
   Buttons follow the permissions the API returns for the signed-in user (an auditor sees everything but no actions).
   Upload, QR download/sticker printing and document download have no backend yet, so they say so instead of pretending. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;
  document.addEventListener('app:ready', function () {
    var box = document.getElementById('page');
    var id = parseInt(new URLSearchParams(window.location.search).get('id'), 10);
    if (!id) { box.replaceChildren(UI.empty('No QR code selected.')); return; }

    /** Upload dialog for one folder. Rules (size, file types) come from the API; the API validates again and stores the file
        (until document storage is built it answers "not available yet" and nothing is saved). */
    function upload(f, msg) {
      A.api('/api/qr-codes/upload-rules').then(function (rules) {
        var mb = Math.round(rules.maxFileSizeBytes / 1048576);
        UI.form({
          title: 'Upload to ' + f.name,
          intro: 'A document with the same title in this folder becomes a new version; earlier versions are kept.',
          submit: 'Upload',
          fields: [
            { name: 'title', label: 'Document title', required: true, max: 200 },
            { name: 'file', label: 'File', type: 'file', required: true, accept: rules.allowedExtensions.join(','),
              help: 'Allowed: ' + rules.allowedExtensions.join(', ') + '. Up to ' + mb + ' MB.' },
            { name: 'changeNote', label: 'Change note (optional)', max: 500 },
            { name: 'visible', label: 'Visible to the customer', type: 'checkbox', value: true }
          ],
          onSubmit: function (v) {
            var ext = '.' + v.file.name.split('.').pop().toLowerCase();
            if (rules.allowedExtensions.indexOf(ext) < 0) return Promise.reject(new Error('This file type is not allowed.'));
            if (v.file.size > rules.maxFileSizeBytes) return Promise.reject(new Error('The file is larger than ' + mb + ' MB.'));
            var fd = new FormData();
            fd.append('folderTypeId', f.typeId); fd.append('title', v.title); fd.append('file', v.file);
            fd.append('changeNote', v.changeNote || ''); fd.append('visibleToCustomer', v.visible ? 'true' : 'false');
            return A.api('/api/qr-codes/' + id + '/documents', { method: 'POST', body: fd }).then(function () { load(); });
          }
        });
      }).catch(function (e) { UI.flash(msg, e.message); });
    }

    function folder(f, perms, msg) {
      var head = el('div', { class: 'folder__head' }, [el('h4', {}, f.name), UI.badge(f.status)]);
      var docs = f.documents.length ? f.documents.map(function (d) {
        return el('div', { class: 'doc' }, [
          el('div', { class: 'doc__title' }, d.title),
          el('div', { class: 'doc__meta' }, UI.badge(d.status).textContent + ' \u00b7 ' + UI.d(d.uploadedAtUtc) + (d.uploadedBy ? ' \u00b7 ' + d.uploadedBy : '')),
          d.versions.length ? el('details', {}, [el('summary', {}, 'Version history (' + d.versions.length + ')'),
            el('ul', {}, d.versions.map(function (v) { return el('li', {}, 'v' + v.versionNo + ' \u2013 ' + v.fileName + ' \u2013 ' + UI.d(v.uploadedAtUtc) + (v.uploadedBy ? ' \u2013 ' + v.uploadedBy : '') + (v.isCurrent ? ' (current)' : '')); }))]) : '',
          perms.readOnly ? '' : el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { UI.flash(msg, 'Document download is not available yet (no document download service).'); } }, 'Download')
        ]);
      }) : [UI.empty('No Documents Available')];
      var up = perms.canUpload ? el('button', { class: 'btn btn-sm', type: 'button', onclick: function () { upload(f, msg); } }, 'Upload') : '';
      return el('div', { class: 'folder' }, [head].concat(docs, [up]));
    }

    /** Lifecycle and generation history (staff only: the API refuses customers, in which case the card is simply left out). */
    function historyCard() {
      var holder = el('section', { class: 'card', hidden: true }, [el('h3', {}, 'History')]);
      A.api('/api/qr-codes/' + id + '/history').then(function (rows) {
        holder.appendChild(UI.simpleTable([
          { label: 'When', render: function (r) { return UI.d(r.occurredAtUtc, true); } },
          { label: 'Event', key: 'event' },
          { label: 'From', key: 'fromStatus' }, { label: 'To', key: 'toStatus' },
          { label: 'By', key: 'actor' }, { label: 'Note', key: 'note' }], rows, 'No history yet.'));
        holder.hidden = false;
      }).catch(function () { /* not allowed or unavailable: no history card */ });
      return holder;
    }

    function load() {
      box.replaceChildren(UI.loading());
      A.api('/api/qr-codes/' + id).then(function (q) {
        var msg = el('p', { role: 'status', hidden: true });
        var kv = el('dl', { class: 'kv' });
        [['QR code ID', q.qrCode], ['Item code', q.fgCode], ['Item description', q.productName], ['Product type', q.productType],
         ['Customer', q.customerName], ['SAP sales order', q.salesOrderNo], ['Delivery', q.deliveryNo], ['Delivery date', q.deliveryDate ? UI.d(q.deliveryDate) : null],
         ['Unit price', q.unitPrice != null ? UI.money(q.unitPrice, q.currency) : null], 
         ['QR generated', UI.d(q.generatedAtUtc, true)], ['Lifecycle status', q.status]]
          .forEach(function (r) { kv.appendChild(el('dt', {}, r[0])); kv.appendChild(el('dd', {}, r[1] == null || r[1] === '' ? '-' : String(r[1]))); });
        var actions = [];
        if (q.permissions.canDownloadQr) {
          actions.push(
            el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { run('Download QR', window.Sticker.download); } }, 'Download QR'),
            el('button', { class: 'btn-light btn-sm', type: 'button', onclick: function () { run('Print sticker', window.Sticker.print); } }, 'Print sticker'));
        }
        function run(label, fn) {
          UI.flash(msg, '');
          fn({ id: q.id, qrCode: q.qrCode }).catch(function (e) { UI.flash(msg, e.message || (label + ' failed.')); });
        }
        box.replaceChildren(
          el('section', { class: 'card' }, [el('h3', {}, [q.qrCode, q.permissions.readOnly ? el('span', { class: 'readonly-tag' }, 'Read-only') : '']),
            el('p', { class: 'sub' }, 'Product and panel details.'), kv, el('div', { class: 'toolbar' }, actions), msg]),
          el('section', { class: 'card' }, [el('h3', {}, 'Documents'), el('p', { class: 'sub' }, 'Four folders per QR code. Documents are never public.'),
            el('div', { class: 'folders' }, q.folders.map(function (f) { return folder(f, q.permissions, msg); }))]),
          historyCard());
      }).catch(function (e) { box.replaceChildren(e.status === 404 ? UI.empty('QR code not found.') : UI.error(e, load)); });
    }
    load();
  });
})();
