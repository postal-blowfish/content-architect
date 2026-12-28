namespace Domain.Source.Server;

/// <summary>
/// The format editor's page: Presets, Roles, Fonts and Glossary tabs on the left; a sample of the
/// selected preset (or every symbol) and the real chapter on the right, both updating live.
/// </summary>
public static class EditorPage
{
    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>Domain format editor</title>
<style>
  * { box-sizing: border-box; }
  body { margin: 0; font: 14px/1.4 system-ui, sans-serif; color: #221c12; background: #f2ede0; height: 100vh; display: grid; grid-template-columns: 23rem 1fr; }
  aside { border-right: 1px solid #d6c9a6; padding: 0.9rem 1rem 2rem; overflow: auto; background: #faf7ef; }
  h1 { font-size: 1.05rem; margin: 0 0 0.7rem; }
  .tabs { display: flex; gap: 0.25rem; margin-bottom: 0.8rem; border-bottom: 1px solid #d6c9a6; }
  .tabs button { border: 1px solid transparent; border-bottom: none; background: none; border-radius: 4px 4px 0 0; padding: 0.4rem 0.8rem; margin-bottom: -1px; }
  .tabs button.on { background: #faf7ef; border-color: #d6c9a6; font-weight: 600; }
  label { display: block; font-weight: 600; margin: 0.65rem 0 0.2rem; font-size: 0.85rem; }
  label .help { font-weight: 400; color: #7a6a48; }
  select, input[type=text] { width: 100%; min-width: 0; padding: 0.35rem 0.45rem; border: 1px solid #c9b98f; border-radius: 4px; font: inherit; background: #fff; }
  .row { display: flex; gap: 0.35rem; align-items: center; }
  .row input[type=color] { flex: none; width: 2.3rem; height: 2rem; padding: 0; border: 1px solid #c9b98f; border-radius: 4px; background: none; }
  .row .x { flex: none; width: 2rem; padding: 0.3rem 0; color: #8a3a26; }
  .changed > label::after { content: " \2022 edited"; color: #b0442c; font-weight: 400; }
  .info { color: #5d4f31; font-size: 0.85rem; margin-top: 0.4rem; }
  .info .uses { font-family: ui-monospace, monospace; font-size: 0.78rem; color: #7a6a48; }
  .actions, .buttons { display: flex; gap: 0.4rem; margin-top: 0.6rem; flex-wrap: wrap; }
  button { font: inherit; padding: 0.4rem 0.8rem; border-radius: 4px; border: 1px solid #a8925c; background: #efe4c4; cursor: pointer; }
  button.small { padding: 0.25rem 0.6rem; font-size: 0.85rem; }
  button.primary { background: #7a2e1c; color: #fff; border-color: #7a2e1c; }
  button:disabled { opacity: 0.45; cursor: default; }
  .form { margin-top: 0.7rem; padding: 0.6rem 0.8rem 0.8rem; border: 1px solid #d6c9a6; border-radius: 6px; background: #f4efe0; }
  .form h2 { font-size: 0.95rem; margin: 0; }
  .add { margin-top: 1rem; }
  hr { border: 0; border-top: 1px solid #e0d5b8; margin: 1rem 0 0.4rem; }
  #status { margin-top: 0.9rem; font-size: 0.85rem; white-space: pre-wrap; color: #4a3f2a; }
  #status.error { color: #b0442c; }
  .hint { font-size: 0.8rem; color: #6b5d3d; margin-top: 1rem; }
  main { display: grid; grid-template-rows: auto 1fr; height: 100vh; }
  /* Each frame keeps its own row: with the sample hidden (Roles, Fonts), the chapter preview would
     otherwise drop into the sample's auto row, draw at an iframe's default 150px and leave the rest empty. */
  #sample { grid-row: 1; width: 100%; height: 240px; resize: vertical; overflow: auto; border: 0; border-bottom: 1px solid #d6c9a6; background: #fcf9f1; }
  #sample.hidden { display: none; }
  #sample.tall { height: 46vh; }
  textarea { width: 100%; min-height: 4.5rem; padding: 0.35rem 0.45rem; border: 1px solid #c9b98f; border-radius: 4px; font: inherit; background: #fff; resize: vertical; }
  .mono-switch { display: flex; align-items: center; gap: 0.35rem; font-weight: 400; margin: 0.6rem 0 0; font-size: 0.9rem; }
  .aliases { margin: 0.3rem 0 0; padding: 0; list-style: none; }
  .aliases li { display: flex; justify-content: space-between; align-items: center; gap: 0.4rem; padding: 0.15rem 0; font-family: ui-monospace, monospace; font-size: 0.85rem; }
  details.parts { margin-top: 0.7rem; }
  details.parts summary { cursor: pointer; font-weight: 600; font-size: 0.85rem; }
  #page { grid-row: 2; width: 100%; height: 100%; border: 0; background: #e9e1cc; }
</style>
</head>
<body>
<aside>
  <h1>Domain format editor</h1>
  <div class="tabs" id="tabs"></div>
  <div id="panel"></div>
  <hr>
  <div class="buttons">
    <button class="primary" id="save" disabled>Save to theme.yaml</button>
    <button id="revert" disabled>Revert</button>
    <button id="show">Show in page</button>
  </div>
  <label class="mono-switch"><input type="checkbox" id="mono"> Black and white preview <span class="help">(build --mono)</span></label>
  <div id="status"></div>
  <p class="hint">Property edits preview live and are written by Save. Creating, renaming and deleting
  write theme.yaml straight away; a rename also updates the text that uses the preset. Every write keeps
  theme.yaml's comments and rebuilds out/index.html. In the Glossary tab, colors preview live and
  Save symbol writes the symbol's record.</p>
</aside>
<main>
  <iframe id="sample" title="Preset sample"></iframe>
  <iframe id="page" src="/preview" title="Chapter preview"></iframe>
</main>
<script>
(function () {
  var SECTIONS = { presets: 'Presets', roles: 'Roles', fonts: 'Fonts' };
  var info = null, glossary = null, tab = 'presets', current = { presets: null, roles: null, fonts: null };
  // Where the tab was left (Matt, 2026-12-28: the editor opens on the screen it was closed on): its
  // section and the preset, role or font picked in each.
  (function () {
    try {
      var was = JSON.parse(localStorage.getItem('domain-source-format') || '{}') || {};
      if (['presets', 'roles', 'fonts', 'glossary'].indexOf(was.tab) >= 0) tab = was.tab;
      ['presets', 'roles', 'fonts'].forEach(function (s) { if (was.current && typeof was.current[s] === 'string') current[s] = was.current[s]; });
    } catch (e) { }
  })();
  function keepPlace() { try { localStorage.setItem('domain-source-format', JSON.stringify({ tab: tab, current: current })); } catch (e) { } }
  var gl = { id: null, edit: null, isNew: false };
  var drafts = { presets: {}, roles: {}, fonts: {} }, timer = null, showIndex = 0, form = null;
  var HEADERS = { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' };
  var $ = function (id) { return document.getElementById(id); };

  // ---- small DOM helper: el('div', {className: 'x'}, [children or text]) ----
  function el(tag, props, kids) {
    var e = document.createElement(tag);
    Object.keys(props || {}).forEach(function (k) {
      if (k.slice(0, 2) === 'on') e.addEventListener(k.slice(2), props[k]); else e[k] = props[k];
    });
    (kids || []).forEach(function (k) { if (k != null) e.appendChild(typeof k === 'string' ? document.createTextNode(k) : k); });
    return e;
  }
  function options(select, list, value) {
    list.forEach(function (o) {
      var opt = typeof o === 'string' ? { value: o, label: o } : o;
      select.appendChild(el('option', { value: opt.value, textContent: opt.label }));
    });
    if (value !== undefined) select.value = value;
    return select;
  }
  function status(text, isError) { $('status').textContent = text; $('status').className = isError ? 'error' : ''; }

  // ---- model ----
  function item(sec, name) { return info[sec].find(function (x) { return x.name === name; }); }
  function specs(sec) { return info.catalog[sec]; }
  function spec(sec, key) { return specs(sec).find(function (s) { return s.key === key; }); }
  function edited(sec, name, key) { return !!drafts[sec][name] && key in drafts[sec][name]; }
  function value(sec, name, key) { return edited(sec, name, key) ? drafts[sec][name][key] : item(sec, name).props[key]; }
  function keys(sec, name) {
    var list = Object.keys(item(sec, name).props);
    Object.keys(drafts[sec][name] || {}).forEach(function (k) { if (list.indexOf(k) < 0) list.push(k); });
    return list.filter(function (k) { var v = value(sec, name, k); return k !== 'kind' && v !== null && v !== undefined; });
  }
  function applies(sec, name, s) {
    if (sec === 'presets') return !s.kinds || s.kinds.indexOf(item(sec, name).kind) >= 0;
    if (sec === 'roles') return !s.roles || s.roles.indexOf(name) >= 0;
    return true;
  }
  function dirty() {
    return Object.keys(drafts).some(function (s) {
      return Object.keys(drafts[s]).some(function (n) { return Object.keys(drafts[s][n]).length > 0; });
    });
  }
  function set(sec, name, key, v) {
    var d = drafts[sec][name] = drafts[sec][name] || {};
    var saved = item(sec, name).props[key];
    if (v === saved || (v === null && saved === undefined)) delete d[key]; else d[key] = v;
    $('save').disabled = $('revert').disabled = !dirty();
    clearTimeout(timer);
    timer = setTimeout(function () { pushDraft(key === 'placement'); }, 120);
  }

  // ---- server ----
  function post(url, body) {
    return fetch(url, { method: 'POST', headers: HEADERS, body: JSON.stringify(body) }).then(function (r) {
      return r.ok ? (r.headers.get('content-type') || '').indexOf('json') >= 0 ? r.json() : r.text()
                  : r.text().then(function (t) { throw new Error(t); });
    });
  }
  function load() {
    return Promise.all([fetch('/api/theme').then(function (r) { return r.json(); }),
                        fetch('/api/glossary').then(function (r) { return r.json(); })]).then(function (both) {
      var data = both[0];
      info = data;
      glossary = both[1];
      if (!gl.isNew && (!gl.id || !entry(gl.id))) { gl.id = glossary.entries.length ? glossary.entries[0].id : null; gl.edit = null; }
      Object.keys(SECTIONS).forEach(function (s) {
        if (!current[s] || !item(s, current[s])) current[s] = info[s].length ? (s === 'presets' && item(s, 'sidebar') ? 'sidebar' : info[s][0].name) : null;
      });
      render();
    });
  }
  function pushDraft(reload) {
    return post('/api/draft', drafts).then(function (css) {
      if (reload) { reloadFrames(); return; }
      [$('page'), $('sample')].forEach(function (f) {
        var doc = f.contentDocument, style = doc && doc.getElementById('theme-css');
        if (style) style.textContent = css;
        if (f.contentWindow && f.contentWindow.domainFitTitles) f.contentWindow.domainFitTitles();
      });
    }).catch(function (e) { status(e.message, true); });
  }
  // The editor window calls this when the Format tab opens again and after the book's details
  // change, so the previews draw the book as it's saved now, with this tab's drafts still on.
  window.formatRefresh = function () { return pushDraft(true); };
  function reloadFrames() {
    var page = $('page'), y = page.contentWindow ? page.contentWindow.scrollY : 0;
    page.addEventListener('load', function once() { page.removeEventListener('load', once); page.contentWindow.scrollTo(0, y); });
    page.contentWindow.location.reload();
    loadSample();
  }
  function loadSample() {
    var s = $('sample');
    if (tab === 'glossary') { s.className = 'tall'; s.src = '/symbols?t=' + Date.now(); return; }
    s.className = tab === 'presets' && current.presets ? '' : 'hidden';
    if (tab === 'presets' && current.presets) s.src = '/sample?preset=' + encodeURIComponent(current.presets) + '&t=' + Date.now();
  }
  /** Writes something now (create, rename, delete), then reloads everything. */
  function act(url, body, after) {
    return post(url, body).then(function (res) {
      if (after) after();
      form = null;
      var msg = res.message + '.' + (res.built ? ' Rebuilt out/index.html.' : ' Build skipped: the check found errors.');
      var problems = res.problems || [];
      if (problems.length) msg += '\n' + problems.slice(0, 8).join('\n') + (problems.length > 8 ? '\n...' : '');
      status(msg, problems.some(function (p) { return p.indexOf(': error:') >= 0; }));
      return load().then(function () { return pushDraft(true); });
    }).catch(function (e) { status(e.message, true); });
  }

  // ---- rendering ----
  function render() {
    keepPlace();
    var tabs = $('tabs');
    tabs.textContent = '';
    Object.keys(SECTIONS).forEach(function (s) {
      tabs.appendChild(el('button', { className: s === tab ? 'on' : '', textContent: SECTIONS[s] + ' (' + info[s].length + ')',
        onclick: function () { tab = s; form = null; render(); loadSample(); } }));
    });
    tabs.appendChild(el('button', { className: tab === 'glossary' ? 'on' : '', textContent: 'Glossary (' + glossary.entries.length + ')',
      onclick: function () { tab = 'glossary'; form = null; render(); loadSample(); } }));
    var panel = $('panel');
    panel.textContent = '';
    if (tab === 'glossary') { renderGlossary(panel); $('save').disabled = $('revert').disabled = !dirty(); return; }
    var name = current[tab];

    var select = el('select', { id: 'item', onchange: function () { current[tab] = this.value; form = null; showIndex = 0; render(); loadSample(); if (tab === 'presets') showInPage(); } });
    options(select, info[tab].map(function (x) {
      var label = x.name;
      if (tab === 'presets') label += '  (' + x.kind + ', ' + (x.uses ? x.uses + ' use' + (x.uses > 1 ? 's' : '') : 'unused') + ')';
      if (tab === 'roles') label += '  (' + value('roles', x.name, 'font') + ')';
      return { value: x.name, label: label };
    }), name);
    panel.appendChild(el('label', { htmlFor: 'item', textContent: { presets: 'Preset', roles: 'Role', fonts: 'Font family' }[tab] }));
    panel.appendChild(select);

    if (tab === 'presets') presetHeader(panel, name);
    if (tab === 'roles') panel.appendChild(el('div', { className: 'info', textContent: 'The five roles are fixed by SPEC.md; their fonts, weights and sizes are yours to set.' }));
    if (tab === 'fonts') fontHeader(panel, name);
    if (form) panel.appendChild(form());
    if (name) fields(panel, tab, name);
    $('save').disabled = $('revert').disabled = !dirty();
  }

  function presetHeader(panel, name) {
    var p = name && item('presets', name);
    panel.appendChild(el('div', { className: 'actions' }, [
      el('button', { className: 'small', textContent: 'New preset', onclick: function () { form = newPresetForm; render(); } }),
      el('button', { className: 'small', textContent: 'Rename', disabled: !p || !!p.builtIn, title: p && p.builtIn || '', onclick: function () { renamePreset(p); } }),
      el('button', { className: 'small', textContent: 'Delete', disabled: !p || !!p.builtIn, title: p && p.builtIn || '', onclick: function () { deletePreset(p); } }),
    ]));
    if (!p) return;
    var lines = [el('div', {}, ['Kind: ' + p.kind + (p.builtIn ? '. Built in: ' + p.builtIn : '')])];
    if (p.uses) lines.push(el('div', { className: 'uses', textContent: 'Used at ' + p.usedAt.join(', ') + (p.uses > p.usedAt.length ? ' ...' : '') }));
    else if (!p.builtIn) lines.push(el('div', { textContent: 'Not used in the text yet. Write ' + (p.kind === 'paragraph' ? '[' + p.name + '] text' : (p.kind === 'table' ? ':::: ' : '::: ') + p.name) + ' to use it.' }));
    panel.appendChild(el('div', { className: 'info' }, lines));
  }

  function fontHeader(panel, name) {
    var f = name && item('fonts', name);
    panel.appendChild(el('div', { className: 'actions' }, [
      el('button', { className: 'small', textContent: 'New font family', onclick: function () { form = newFontForm; render(); } }),
      el('button', { className: 'small', textContent: 'Delete', disabled: !f, onclick: function () { deleteFont(f); } }),
    ]));
    if (f) panel.appendChild(el('div', { className: 'info', textContent: f.usedBy.length ? 'Used by ' + f.usedBy.join(', ') + '.' : 'Not used by any role or preset.' }));
  }

  function fields(panel, sec, name) {
    keys(sec, name).forEach(function (key) {
      var s = spec(sec, key);
      var wrap = el('div', { className: edited(sec, name, key) ? 'changed' : '' });
      wrap.appendChild(el('label', { htmlFor: 'f-' + key, title: s ? s.help : '' }, [key, s ? el('span', { className: 'help', textContent: '  ' + s.help }) : el('span', { className: 'help', textContent: '  (not a property the renderer uses)' })]));
      var row = el('div', { className: 'row' });
      row.appendChild(input(sec, name, key, s));
      if (!(s && s.required)) row.appendChild(el('button', { className: 'x', textContent: '\u00d7', title: 'Remove ' + key, onclick: function () { set(sec, name, key, null); render(); } }));
      wrap.appendChild(row);
      panel.appendChild(wrap);
    });

    var have = keys(sec, name);
    var addable = specs(sec).filter(function (s) { return have.indexOf(s.key) < 0 && applies(sec, name, s); });
    if (addable.length) {
      var add = el('select', { id: 'add', onchange: function () {
        var s = spec(sec, this.value);
        var v = s.type === 'role' ? (info.roles[0] || {}).name : s.type === 'font' ? (info.fonts[0] || {}).name : s.type === 'file' ? (info.fontFiles[0] || '') : s['default'];
        set(sec, name, this.value, v || '');
        render();
      } });
      options(add, [{ value: '', label: 'Add a property...' }].concat(addable.map(function (s) { return { value: s.key, label: s.key + ' \u2014 ' + s.help }; })), '');
      panel.appendChild(el('div', { className: 'add' }, [add]));
    }
  }

  function input(sec, name, key, s) {
    var v = value(sec, name, key), type = s ? s.type : 'text', e;
    function onSelect() { set(sec, name, key, this.value === '' ? null : this.value); render(); }
    if (type === 'role') {
      e = options(el('select', { onchange: onSelect }), info.roles.map(function (r) { return { value: r.name, label: r.name + ' \u2014 ' + value('roles', r.name, 'font') }; }), v);
    } else if (type === 'font') {
      e = options(el('select', { onchange: onSelect }), info.fonts.map(function (f) { return f.name; }), v);
    } else if (type === 'file') {
      var files = info.fontFiles.slice();
      if (v && files.indexOf(v) < 0) files.unshift(v);
      e = options(el('select', { onchange: onSelect }), (s.required ? [] : [{ value: '', label: '(none)' }]).concat(files), v || '');
    } else if (type === 'select') {
      var opts = s.options.slice();
      if (v && opts.indexOf(v) < 0) opts.unshift(v);
      e = options(el('select', { onchange: onSelect }), opts, v);
    } else {
      e = el('input', { type: 'text', value: v, oninput: function () { set(sec, name, key, this.value); markEdited(this, sec, name, key); } });
      if (type === 'color') {
        // The shared picker: the palette, a color of its own, and opacity (it types into the box).
        e.id = 'f-' + key;
        var wrap = el('span', { className: 'cp-wrap' }, [e]);
        if (window.ColorPick) window.ColorPick.enhance(e, { alpha: true, transparent: key === 'background' });
        return wrap;
      }
    }
    e.id = 'f-' + key;
    return e;
  }
  function markEdited(node, sec, name, key) {
    var wrap = node.closest('.row').parentNode;
    wrap.className = edited(sec, name, key) ? 'changed' : '';
  }
  function toHex(v) {
    if (/^#[0-9a-f]{6}$/i.test(v)) return v;
    if (/^#[0-9a-f]{3}$/i.test(v)) return '#' + v[1] + v[1] + v[2] + v[2] + v[3] + v[3];
    return '#000000';
  }

  // ---- forms and actions ----
  function newPresetForm() {
    var name = el('input', { type: 'text', id: 'np-name', placeholder: 'margin-note' });
    var kind = options(el('select', { id: 'np-kind' }), info.kinds, 'container');
    var from = options(el('select', { id: 'np-from' }), [{ value: '', label: 'Defaults for the kind' }].concat(
      info.presets.filter(function (p) { return info.kinds.indexOf(p.kind) >= 0; }).map(function (p) { return { value: p.name, label: 'A copy of ' + p.name + ' (' + p.kind + ')' }; })), '');
    from.addEventListener('change', function () { kind.disabled = !!from.value; if (from.value) kind.value = item('presets', from.value).kind; });
    setTimeout(function () { name.focus(); }, 0);
    return el('div', { className: 'form' }, [
      el('h2', { textContent: 'New preset' }),
      el('label', { htmlFor: 'np-name', textContent: 'Name' }), name,
      el('label', { htmlFor: 'np-kind' }, ['Kind', el('span', { className: 'help', textContent: '  container: ::: box   paragraph: [style] text   table: :::: grid of cells' })]), kind,
      el('label', { htmlFor: 'np-from', textContent: 'Start from' }), from,
      el('div', { className: 'actions' }, [
        el('button', { className: 'small primary', textContent: 'Create', onclick: function () {
          var n = name.value.trim();
          act('/api/preset/create', { name: n, kind: kind.value, copyFrom: from.value || null }, function () { current.presets = n; });
        } }),
        el('button', { className: 'small', textContent: 'Cancel', onclick: function () { form = null; render(); } }),
      ]),
    ]);
  }

  function newFontForm() {
    var name = el('input', { type: 'text', id: 'nf-name', placeholder: 'Alegreya' });
    var regular = options(el('select', { id: 'nf-regular' }), info.fontFiles, info.fontFiles[0]);
    var italic = options(el('select', { id: 'nf-italic' }), [{ value: '', label: '(none)' }].concat(info.fontFiles), '');
    var weights = el('input', { type: 'text', id: 'nf-weights', value: '400' });
    var fallback = options(el('select', { id: 'nf-fallback' }), spec('fonts', 'fallback').options, 'serif');
    setTimeout(function () { name.focus(); }, 0);
    return el('div', { className: 'form' }, [
      el('h2', { textContent: 'New font family' }),
      el('div', { className: 'info', textContent: 'Put the font files in the fonts/ folder first (with their license); they then appear in the lists below.' }),
      el('label', { htmlFor: 'nf-name', textContent: 'Family name' }), name,
      el('label', { htmlFor: 'nf-regular', textContent: 'Regular file' }), regular,
      el('label', { htmlFor: 'nf-italic', textContent: 'Italic file' }), italic,
      el('label', { htmlFor: 'nf-weights' }, ['Weights', el('span', { className: 'help', textContent: '  400 900 for a variable font, 400 for a static one' })]), weights,
      el('label', { htmlFor: 'nf-fallback', textContent: 'Fallback' }), fallback,
      el('div', { className: 'actions' }, [
        el('button', { className: 'small primary', textContent: 'Add family', onclick: function () {
          var n = name.value.trim();
          act('/api/font/create', { name: n, regular: regular.value, italic: italic.value || null, weights: weights.value, fallback: fallback.value }, function () { current.fonts = n; });
        } }),
        el('button', { className: 'small', textContent: 'Cancel', onclick: function () { form = null; render(); } }),
      ]),
    ]);
  }

  function renamePreset(p) {
    var to = prompt('New name for the ' + p.name + ' preset (lowercase letters, digits, hyphens):', p.name);
    if (!to || (to = to.trim()) === p.name) return;
    if (p.uses && !confirm('Rename ' + p.name + ' to ' + to + '?\n\nThe text uses ' + p.name + ' in ' + p.uses + ' place(s); they will be changed to ' + to + ' to match:\n' + p.usedAt.join('\n') + (p.uses > p.usedAt.length ? '\n...' : ''))) return;
    act('/api/preset/rename', { from: p.name, to: to }, function () {
      if (drafts.presets[p.name]) { drafts.presets[to] = drafts.presets[p.name]; delete drafts.presets[p.name]; }
      current.presets = to;
    });
  }

  function deletePreset(p) {
    var msg = p.uses
      ? 'The text still uses ' + p.name + ' in ' + p.uses + ' place(s):\n' + p.usedAt.join('\n') + (p.uses > p.usedAt.length ? '\n...' : '') +
        '\n\nAfter deleting it, check reports those places as errors (and the build stops) until the text uses another preset.\n\nDelete ' + p.name + ' anyway?'
      : 'Delete the ' + p.name + ' preset? Nothing in the text uses it.';
    if (!confirm(msg)) return;
    act('/api/preset/delete', { name: p.name }, function () { delete drafts.presets[p.name]; current.presets = null; });
  }

  function deleteFont(f) {
    if (f.usedBy.length) { status(f.name + ' is used by ' + f.usedBy.join(', ') + '. Give those another font first.', true); return; }
    if (!confirm('Remove the ' + f.name + ' family from theme.yaml? Its files stay in fonts/.')) return;
    act('/api/font/delete', { name: f.name }, function () { delete drafts.fonts[f.name]; current.fonts = null; });
  }


  // ---- glossary: symbols, their glossary entries and aliases ----
  var PART_HELP = { color: 'the whole symbol, icon and text', icon_color: 'only the icon, when it has a color of its own',
                    text_color: 'only the text, when it has a color of its own' };
  function entry(id) { return glossary.entries.find(function (e) { return e.id === id; }); }
  function typeOf(id) { return glossary.types.find(function (t) { return id.indexOf(t.prefix) === 0; }); }
  function startEdit() {
    var e = entry(gl.id);
    gl.edit = {};
    if (e) Object.keys(e.values).forEach(function (k) { gl.edit[k] = e.values[k] || ''; });
  }
  function glFields() {
    if (gl.isNew) { var t = glossary.types.find(function (t) { return t.type === gl.edit.type; }); return t ? t.fields : []; }
    return entry(gl.id).fields;
  }

  function renderGlossary(panel) {
    if (!gl.edit && (gl.id || gl.isNew)) startEdit();
    var select = el('select', { id: 'gl-item', onchange: function () { gl.id = this.value; gl.isNew = false; gl.edit = null; render(); showSymbolInPage(); } });
    var groups = {};
    glossary.entries.forEach(function (e) {
      var g = groups[e.group] = groups[e.group] || el('optgroup', { label: e.group });
      g.appendChild(el('option', { value: e.id, textContent: (e.values.name || e.id) + '  (' + e.id + ')' }));
      select.appendChild(g);
    });
    if (gl.id) select.value = gl.id;
    select.disabled = gl.isNew;
    panel.appendChild(el('label', { htmlFor: 'gl-item', textContent: 'Symbol' }));
    panel.appendChild(select);
    panel.appendChild(el('div', { className: 'actions' }, [
      el('button', { className: 'small', textContent: 'New symbol', disabled: gl.isNew || !glossary.types.length, onclick: function () {
        var t = glossary.types.find(function (t) { return t.type === 'term'; }) || glossary.types[0];
        gl.isNew = true; gl.edit = { type: t.type, slug: '', name: '', symbol: '', color: '', summary: '' }; render();
      } }),
    ]));
    if (gl.isNew || gl.id) panel.appendChild(symbolForm());
    panel.appendChild(aliasSection());
  }

  function symbolForm() {
    var e = gl.isNew ? null : entry(gl.id), v = gl.edit, kids = [];
    kids.push(el('h2', { textContent: gl.isNew ? 'New symbol' : (v.name || gl.id) }));
    if (gl.isNew) {
      var type = options(el('select', { id: 'gl-type', onchange: function () { v.type = this.value; render(); } }),
        glossary.types.map(function (t) { return { value: t.type, label: t.label + ' (' + t.prefix + ')' }; }), v.type);
      var slug = el('input', { type: 'text', id: 'gl-slug', value: v.slug, placeholder: 'critical', oninput: function () { v.slug = this.value; } });
      kids.push(el('label', { htmlFor: 'gl-type' }, ['Address', el('span', { className: 'help', textContent: '  where it sits in the glossary, like term.critical' })]), type,
                el('div', { className: 'row' }, [el('span', { textContent: (glossary.types.find(function (t) { return t.type === v.type; }) || {}).prefix }), slug]));
    } else {
      kids.push(el('div', { className: 'info' }, ['Address ' + e.id + ', written in ' + e.file + '. Write @[' + e.id + '] to use it.']));
    }
    var fields = glFields();
    if (fields.indexOf('name') >= 0) kids.push(textField('name', 'Text', 'the word after the icon'));
    if (fields.indexOf('symbol') >= 0) kids.push(iconField());
    if (fields.indexOf('color') >= 0) kids.push(colorField('color', 'Color'));
    else if (e && e.colorFrom) kids.push(el('div', { className: 'info', textContent: 'Drawn in its domain\u2019s color (' + ((entry(e.colorFrom) || {}).values || {}).name + '). Change the color there.' }));
    var parts = ['icon_color', 'text_color', 'style'].filter(function (k) { return fields.indexOf(k) >= 0; });
    if (parts.length) {
      var d = el('details', { className: 'parts', open: !!(v.icon_color || v.text_color || v.style) }, [el('summary', { textContent: 'Mark out a part, or change its style' })]);
      if (parts.indexOf('icon_color') >= 0) d.appendChild(colorField('icon_color', 'Icon color'));
      if (parts.indexOf('text_color') >= 0) d.appendChild(colorField('text_color', 'Text color'));
      if (parts.indexOf('style') >= 0) {
        var st = options(el('select', { id: 'gl-style', onchange: function () { v.style = this.value; } }),
          [{ value: '', label: 'domain (the default)' }].concat(glossary.styles.filter(function (x) { return x !== 'domain'; })), v.style || '');
        d.appendChild(el('label', { htmlFor: 'gl-style' }, ['Style', el('span', { className: 'help', textContent: '  the inline preset that formats it' })]));
        d.appendChild(st);
      }
      kids.push(d);
    }
    if (fields.indexOf('summary') >= 0) {
      var ta = el('textarea', { id: 'gl-summary', value: v.summary || '', oninput: function () { v.summary = this.value; } });
      kids.push(el('label', { htmlFor: 'gl-summary' }, ['Glossary text', el('span', { className: 'help', textContent: '  shown in the glossary and on hover' })]), ta);
    }
    kids.push(el('div', { className: 'actions' }, [
      el('button', { className: 'small primary', textContent: gl.isNew ? 'Create symbol' : 'Save symbol', onclick: saveSymbol }),
      el('button', { className: 'small', textContent: 'Cancel', onclick: function () { gl.isNew = false; gl.edit = null; render(); loadSample(); reloadFrames(); } }),
    ]));
    return el('div', { className: 'form' }, kids);
  }

  function textField(key, label, help) {
    var input = el('input', { type: 'text', id: 'gl-' + key, value: gl.edit[key] || '', oninput: function () { gl.edit[key] = this.value; } });
    return el('div', {}, [el('label', { htmlFor: 'gl-' + key }, [label, el('span', { className: 'help', textContent: '  ' + help })]), input]);
  }

  function colorField(key, label) {
    var v = gl.edit;
    var text = el('input', { type: 'text', id: 'gl-' + key, value: v[key] || '', placeholder: key === 'color' ? '#b0442c' : '(same as the color)' });
    text.addEventListener('input', function () { v[key] = this.value; tint(); });
    var row = el('div', { className: 'row' }, [text]);
    // A symbol's colors are plain colors (no palette, no opacity): records keep #rrggbb.
    if (window.ColorPick) window.ColorPick.enhance(text, { alpha: false, palette: false });
    if (key !== 'color' || gl.isNew || (entry(gl.id) && entry(gl.id).required.indexOf('color') < 0))
      row.appendChild(el('button', { className: 'x', textContent: '\u00d7', title: 'Remove ' + label.toLowerCase(), onclick: function () { v[key] = ''; render(); tint(); } }));
    return el('div', {}, [el('label', { htmlFor: 'gl-' + key }, [label, el('span', { className: 'help', textContent: '  ' + PART_HELP[key] })]), row]);
  }

  function iconField() {
    var v = gl.edit;
    var files = glossary.symbolFiles.slice();
    var sel = options(el('select', { id: 'gl-symbol', onchange: function () { v.symbol = this.value; } }),
      [{ value: '', label: '(no icon)' }].concat(files), v.symbol || '');
    var folder = options(el('select', { id: 'gl-folder' }), [{ value: '', label: 'symbols/' }].concat(glossary.folders.map(function (f) { return { value: f, label: 'symbols/' + f + '/' }; })), '');
    var file = el('input', { type: 'file', accept: '.svg,image/svg+xml', onchange: function () {
      var f = this.files[0];
      if (!f) return;
      f.text().then(function (svg) {
        var name = f.name.toLowerCase().replace(/[^a-z0-9.-]+/g, '-');
        return post('/api/symbol/upload', { folder: folder.value || null, fileName: name, svg: svg }).then(function (res) {
          v.symbol = (folder.value ? folder.value + '/' : '') + name;
          status(res.message + '. Save the symbol to use it.');
          return load();
        });
      }).catch(function (e) { status(e.message, true); });
    } });
    return el('div', {}, [
      el('label', { htmlFor: 'gl-symbol' }, ['Icon', el('span', { className: 'help', textContent: '  an SVG in symbols/, drawn in the symbol\u2019s color' })]), sel,
      el('div', { className: 'row', title: 'Shapes should use fill="currentColor" so the color applies.' }, [el('span', { textContent: 'Add an SVG to' }), folder]), file,
    ]);
  }

  function aliasSection() {
    var list = el('ul', { className: 'aliases' });
    glossary.aliases.forEach(function (a) {
      list.appendChild(el('li', {}, ['@[' + a.name + '] \u2192 @[' + a.target + ']', el('button', { className: 'x', textContent: '\u00d7', title: 'Remove ' + a.name, onclick: function () {
        if (confirm('Remove the alias ' + a.name + '? Text that still writes @[' + a.name + '] will be reported by check.')) act('/api/alias/remove', { name: a.name });
      } })]));
    });
    var name = el('input', { type: 'text', id: 'al-name', placeholder: 'crit' });
    var target = el('input', { type: 'text', id: 'al-target', value: gl.isNew ? '' : (gl.id || ''), placeholder: 'term.critical' });
    return el('div', { className: 'form' }, [
      el('h2', { textContent: 'Aliases' }),
      el('div', { className: 'info', textContent: 'Shorthand for an address: typing @[body] means @[domain.body]. check writes the full address into the text.' }),
      list,
      el('label', { htmlFor: 'al-name', textContent: 'New alias' }),
      el('div', { className: 'row' }, [name, el('span', { textContent: '\u2192' }), target]),
      el('div', { className: 'actions' }, [el('button', { className: 'small', textContent: 'Add alias', onclick: function () {
        act('/api/alias/set', { name: name.value.trim(), target: target.value.trim() });
      } })]),
    ]);
  }

  /** Recolors the symbol being edited in both previews, before anything is saved. */
  function tint() {
    var id = gl.isNew ? null : gl.id, v = gl.edit;
    if (!id) return;
    var ids = [id].concat(glossary.entries.filter(function (e) { return e.colorFrom === id; }).map(function (e) { return e.id; }));
    [$('page'), $('sample')].forEach(function (f) {
      var doc = f.contentDocument;
      if (!doc) return;
      ids.forEach(function (rid) {
        doc.querySelectorAll('[data-ref="' + CSS.escape(rid) + '"]').forEach(function (n) {
          if (v.color) n.style.setProperty('--domain-color', v.color);
          if (rid !== id) return;
          n.querySelectorAll('.glyph').forEach(function (g) { g.style.color = v.icon_color || ''; });
          n.querySelectorAll('.word').forEach(function (w) { w.style.color = v.text_color || ''; });
        });
      });
    });
  }

  function saveSymbol() {
    var v = gl.edit, id = gl.isNew ? (glossary.types.find(function (t) { return t.type === v.type; }) || {}).prefix + (v.slug || '').trim() : gl.id;
    var body = { id: id, isNew: gl.isNew, name: v.name, symbol: v.symbol, color: v.color, iconColor: v.icon_color,
                 textColor: v.text_color, style: v.style, summary: v.summary };
    act('/api/symbol/save', body, function () { gl.id = id; gl.isNew = false; gl.edit = null; }).then(loadSample);
  }

  function showSymbolInPage() {
    var doc = $('page').contentDocument;
    if (!doc || !gl.id) return;
    var els = doc.querySelectorAll('a[data-ref="' + CSS.escape(gl.id) + '"]');
    if (!els.length) { status('The chapter doesn\u2019t use ' + gl.id + ' yet; the symbols above show it.'); return; }
    var e = els[0];
    e.scrollIntoView({ behavior: 'smooth', block: 'center' });
    status('Showing ' + gl.id + ' (1 of ' + els.length + ').');
  }

  /** The black-and-white switch: a class on each preview's body, the same one build --mono writes. */
  function applyMono() {
    [$('page'), $('sample')].forEach(function (f) {
      var body = f.contentDocument && f.contentDocument.body;
      if (body) body.classList.toggle('mono', $('mono').checked);
    });
  }

  function showInPage() {
    var doc = $('page').contentDocument;
    if (!doc || !current.presets) return;
    var els = doc.querySelectorAll('.preset-' + CSS.escape(current.presets));
    if (!els.length) { status('No ' + current.presets + ' in the chapter; the sample above shows it.'); return; }
    var e = els[showIndex++ % els.length];
    e.scrollIntoView({ behavior: 'smooth', block: 'center' });
    e.classList.add('flash');
    setTimeout(function () { e.classList.remove('flash'); }, 1300);
    status('Showing ' + current.presets + ' ' + ((showIndex - 1) % els.length + 1) + ' of ' + els.length + '.');
  }

  $('show').addEventListener('click', function () { if (tab === 'glossary') showSymbolInPage(); else showInPage(); });
  $('mono').addEventListener('change', applyMono);
  $('page').addEventListener('load', function () { applyMono(); if (tab === 'glossary') tint(); });
  $('sample').addEventListener('load', function () { applyMono(); if (tab === 'glossary') tint(); });
  $('revert').addEventListener('click', function () {
    var placement = Object.keys(drafts.presets).some(function (k) { return 'placement' in drafts.presets[k]; });
    drafts = { presets: {}, roles: {}, fonts: {} };
    render();
    pushDraft(placement);
    status('Reverted to theme.yaml.');
  });
  $('save').addEventListener('click', function () {
    post('/api/save', drafts).then(function (res) {
      drafts = { presets: {}, roles: {}, fonts: {} };
      var problems = res.problems || [];
      status(res.message + ' to theme.yaml.' + (res.built ? ' Rebuilt out/index.html.' : ' Build skipped: the check found errors.') +
             (problems.length ? '\n' + problems.slice(0, 8).join('\n') : ''), problems.some(function (p) { return p.indexOf(': error:') >= 0; }));
      return load();
    }).catch(function (e) { status(e.message, true); });
  });

  load().then(loadSample);
})();
</script>
</body>
</html>
""";
}
