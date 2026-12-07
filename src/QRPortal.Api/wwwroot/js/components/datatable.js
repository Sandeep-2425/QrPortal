/* components/datatable.js - server-paged table with search, optional filters, pagination and loading / empty / error states.
   UI.table({ url, columns:[{label, render(row)|key, num}], searchPlaceholder, filters:[{name,label}], pageSize, toolbar:[nodes], empty })
   returns { el, reload, setParam(name, value) } - setParam sets one extra query parameter (e.g. from a toolbar select) and reloads page 1. The API does the searching and paging; nothing is filtered in the browser. */
(function () {
  'use strict';
  var A = window.App, el = A.el, UI = window.UI;

  UI.table = function (o) {
    var state = { page: 1, q: '', filters: {} };
    var size = o.pageSize || 25;
    var body = el('div', { class: 'table-wrap' }, [UI.loading()]);
    var count = el('span', { class: 'muted' });
    var pager = el('div', { class: 'pager' });
    var timer = null;

    var search = el('input', { type: 'search', class: 'search', placeholder: o.searchPlaceholder || 'Search\u2026', 'aria-label': 'Search' });
    search.addEventListener('input', function () {
      clearTimeout(timer);
      timer = setTimeout(function () { state.q = search.value.trim(); state.page = 1; load(); }, 300);
    });
    var tools = [search].concat(o.toolbar || [], [count]);
    var filterRow = null;
    if (o.filters && o.filters.length) {
      filterRow = el('div', { class: 'toolbar filters' }, o.filters.map(function (f) {
        var inp = el('input', { type: 'search', class: 'search', placeholder: f.label, 'aria-label': f.label });
        var t = null;
        inp.addEventListener('input', function () {
          clearTimeout(t);
          t = setTimeout(function () { state.filters[f.name] = inp.value.trim(); state.page = 1; load(); }, 300);
        });
        return inp;
      }));
    }

    function query() {
      var p = new URLSearchParams({ page: state.page, pageSize: size });
      if (state.q) p.set('q', state.q);
      Object.keys(state.filters).forEach(function (k) { if (state.filters[k]) p.set(k, state.filters[k]); });
      return o.url + (o.url.indexOf('?') >= 0 ? '&' : '?') + p.toString();
    }

    function render(d) {
      count.textContent = d.total.toLocaleString() + (d.total === 1 ? ' record' : ' records');
      if (!d.items.length) {
        body.replaceChildren(UI.empty(state.q || Object.keys(state.filters).some(function (k) { return state.filters[k]; })
          ? 'Nothing matches your search.' : (o.empty || 'No records yet.')));
      } else {
        var head = el('thead', {}, [el('tr', {}, o.columns.map(function (c) { return el('th', { class: c.num ? 'num' : false }, c.label); }))]);
        var rows = el('tbody', {}, d.items.map(function (row) {
          return el('tr', {}, o.columns.map(function (c) {
            var v = c.render ? c.render(row) : row[c.key];
            if (v == null || v === '') v = '-';
            return el('td', { class: c.num ? 'num' : false }, v instanceof Node ? v : String(v));
          }));
        }));
        body.replaceChildren(el('table', {}, [head, rows]));
      }
      var pages = Math.max(1, Math.ceil(d.total / size));
      var prev = el('button', { class: 'btn-light btn-sm', type: 'button', disabled: state.page <= 1, onclick: function () { state.page--; load(); } }, 'Previous');
      var next = el('button', { class: 'btn-light btn-sm', type: 'button', disabled: state.page >= pages, onclick: function () { state.page++; load(); } }, 'Next');
      pager.replaceChildren(el('span', { class: 'muted' }, 'Page ' + state.page + ' of ' + pages), el('div', { class: 'btns' }, [prev, next]));
    }

    function load() {
      body.setAttribute('aria-busy', 'true');
      return A.api(query()).then(render).catch(function (e) {
        body.replaceChildren(UI.error(e, load));
        pager.replaceChildren();
      }).then(function () { body.removeAttribute('aria-busy'); });
    }

    var root = el('section', { class: 'card' }, [el('div', { class: 'toolbar' }, tools), filterRow || '', body, pager]);
    load();
    function setParam(name, value) { state.filters[name] = value == null ? '' : String(value); state.page = 1; return load(); }
    return { el: root, reload: load, setParam: setParam };
  };

  /** Plain (unpaged) table for small lists the page already holds. */
  UI.simpleTable = function (columns, rows, emptyText) {
    if (!rows.length) return UI.empty(emptyText || 'Nothing to show.');
    var head = el('thead', {}, [el('tr', {}, columns.map(function (c) { return el('th', { class: c.num ? 'num' : false }, c.label); }))]);
    var body = el('tbody', {}, rows.map(function (r) {
      return el('tr', {}, columns.map(function (c) {
        var v = c.render ? c.render(r) : r[c.key];
        if (v == null || v === '') v = '-';
        return el('td', { class: c.num ? 'num' : false }, v instanceof Node ? v : String(v));
      }));
    }));
    return el('div', { class: 'table-wrap' }, [el('table', {}, [head, body])]);
  };
})();
