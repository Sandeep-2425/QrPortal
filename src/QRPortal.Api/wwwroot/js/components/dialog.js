/* components/dialog.js - modal form built from a field list, using the native <dialog> and the existing dialog/field styles.
   UI.form({ title, intro, fields:[{name,label,type,required,help,value,options,rows,accept}]  (type 'file' gives the File), submit, onSubmit(values) -> Promise })
   (intro = optional explanatory paragraph; fields may be empty for a plain confirmation)
   The promise rejecting keeps the dialog open and shows the server's message. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;

  UI.form = function (o) {
    var err = el('p', { class: 'form-error', role: 'alert', hidden: true });
    var inputs = {};
    var fieldNodes = (o.fields || []).map(function (f, i) {
      var id = 'f-' + i + '-' + f.name, input;
      if (f.type === 'select') {
        input = el('select', { id: id }, (f.options || []).map(function (op) { return el('option', { value: op.value }, op.label); }));
        if (f.value != null) input.value = f.value;
      } else if (f.type === 'file') {
        input = el('input', { id: id, type: 'file', accept: f.accept || false });
      } else if (f.type === 'checkbox') {
        input = el('input', { id: id, type: 'checkbox', checked: !!f.value });
      } else {
        input = el('input', { id: id, type: f.type || 'text', autocomplete: f.type === 'password' ? 'new-password' : 'off', maxlength: f.max || 200, value: f.value == null ? false : f.value });
      }
      inputs[f.name] = input;
      if (f.type === 'checkbox') return el('div', { class: 'field' }, [el('div', { class: 'checks' }, [el('label', {}, [input, f.label])]), f.help ? el('p', { class: 'help' }, f.help) : '']);
      return el('div', { class: 'field' }, [el('label', { for: id }, f.label), input, f.help ? el('p', { class: 'help' }, f.help) : '']);
    });

    var save = el('button', { class: 'btn', type: 'submit' }, o.submit || 'Save');
    var cancel = el('button', { class: 'btn-light', type: 'button' }, 'Cancel');
    var intro = o.intro ? el('p', { class: 'muted' }, o.intro) : '';
    var form = el('form', { method: 'dialog', novalidate: true }, [el('h3', {}, o.title), intro, err].concat(fieldNodes, [el('div', { class: 'actions' }, [cancel, save])]));
    var dlg = el('dialog', {}, [form]);
    document.body.appendChild(dlg);

    function close() { dlg.close(); dlg.remove(); }
    cancel.addEventListener('click', close);
    dlg.addEventListener('cancel', function () { setTimeout(function () { dlg.remove(); }, 0); });

    form.addEventListener('submit', function (ev) {
      ev.preventDefault();
      var v = {};
      for (var i = 0; i < o.fields.length; i++) {
        var f = o.fields[i], inp = inputs[f.name];
        v[f.name] = f.type === 'checkbox' ? inp.checked : (f.type === 'file' ? (inp.files[0] || null) : (f.type === 'password' ? inp.value : inp.value.trim()));
        if (f.required && f.type !== 'checkbox' && !v[f.name]) { UI.flash(err, f.label + ' is required.'); return; }
      }
      UI.flash(err, '');
      save.disabled = true;
      Promise.resolve(o.onSubmit(v)).then(close, function (e) { UI.flash(err, e.message || 'Request failed.'); save.disabled = false; });
    });
    dlg.showModal();
    var first = form.querySelector('input,select'); if (first) first.focus();
    return dlg;
  };

  UI.confirm = function (text) { return window.confirm(text); };
})();
