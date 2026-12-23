namespace Domain.Source.Server;

/// <summary>
/// The editor's main page (Milestone 3, slice 3): the project tree and the selected item's
/// properties on the left, its text in the middle, and the live preview on the right; the Format
/// tab holds the format editor. The text panel shows the saved markup for now: writing in it is
/// slice 4, and the properties become editable with the inspector in slice 5.
/// </summary>
public static class AppPage
{
    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>Domain Source</title>
<link rel="stylesheet" href="/fonts.css">
<style>
  @font-face { font-family: 'Inconsolata'; src: url('/fonts/Inconsolata/Inconsolata-Regular.ttf') format('truetype'); font-weight: 400; }
  @font-face { font-family: 'Inconsolata'; src: url('/fonts/Inconsolata/Inconsolata-Bold.ttf') format('truetype'); font-weight: 700; }
  * { box-sizing: border-box; }
  html, body { height: 100%; }
  body { margin: 0; font: 14px/1.4 system-ui, sans-serif; color: #221c12; background: #8f8164; display: grid; grid-template-rows: auto 1fr; }
  header { display: flex; align-items: center; gap: 1rem; padding: 0.35rem 0.8rem; background: #2b2418; color: #fcf9f1; }
  header h1 { font-size: 0.95rem; margin: 0; font-weight: 600; }
  header .tabs { display: flex; gap: 0.2rem; }
  header button { font: inherit; color: #e6dcc4; background: none; border: 1px solid transparent; border-radius: 4px; padding: 0.25rem 0.8rem; cursor: pointer; }
  header button.on { background: #fcf9f1; color: #221c12; }
  header button.tool { border-color: #6b5d3d; font-size: 0.85rem; }
  header .right { margin-left: auto; display: flex; align-items: center; gap: 0.8rem; }
  header label { display: flex; align-items: center; gap: 0.35rem; font-size: 0.85rem; }
  #status { font-size: 0.8rem; color: #cfc3a6; }
  .view { display: none; min-height: 0; }
  .view.on { display: grid; }

  /* Three panels with handles between them; the sizes are kept between sessions. */
  #write { --left: 17rem; --middle: 1fr; --props: 15rem;
           grid-template-columns: var(--left) 7px minmax(14rem, var(--middle)) 7px minmax(16rem, 1.35fr); }
  #format { grid-template-columns: 1fr; }
  #format iframe { width: 100%; height: 100%; border: 0; }
  .handle { background: #b9aa84; position: relative; z-index: 2; }
  .handle:hover, .handle.active { background: #7a2e1c; }
  .handle.v { cursor: col-resize; }
  .handle.h { cursor: row-resize; }
  .handle::after { content: ""; position: absolute; inset: 50% auto auto 50%; transform: translate(-50%, -50%); border-radius: 2px; }
  .handle.v::after { width: 3px; height: 2.2rem; background: repeating-linear-gradient(#fcf9f1 0 3px, transparent 3px 6px); }
  .handle.h::after { width: 2.2rem; height: 3px; background: repeating-linear-gradient(90deg, #fcf9f1 0 3px, transparent 3px 6px); }
  body.dragging iframe { pointer-events: none; }
  body.dragging { user-select: none; }

  .panel-head { display: flex; align-items: baseline; justify-content: space-between; gap: 0.5rem; padding: 0.45rem 0.8rem; border-bottom: 1px solid rgba(0,0,0,.12);
                font-size: 0.72rem; letter-spacing: 0.06em; text-transform: uppercase; font-weight: 600; }

  /* Project tree and properties: parchment, with a divider and handle between them. */
  .left { display: grid; grid-template-rows: 1fr 7px var(--props); min-height: 0; background: #faf7ef; }
  .left .panel-head { color: #7a6a48; background: #f1e9d4; }
  .tree-box, .props-box { display: grid; grid-template-rows: auto 1fr; min-height: 0; }
  #tree { overflow: auto; padding: 0.5rem 0.6rem 1rem; }
  #tree details { margin: 0.15rem 0 0.35rem; }
  #tree summary { cursor: pointer; font-weight: 600; padding: 0.15rem 0.2rem; border-radius: 3px; }
  #tree ul { list-style: none; margin: 0.1rem 0 0.2rem; padding-left: 0.9rem; }
  #tree li button { all: unset; display: block; width: 100%; box-sizing: border-box; padding: 0.15rem 0.35rem; border-radius: 3px; cursor: pointer; }
  #tree li button:hover { background: #efe4c4; }
  #tree li button.on { background: #7a2e1c; color: #fff; }
  #tree .count { color: #8c7b58; font-size: 0.8rem; }
  #tree li button.on .count { color: #f0d9c8; }
  #tree .group { font-size: 0.78rem; color: #7a6a48; margin: 0.3rem 0 0 0.2rem; }
  #tree .warn { color: #b0442c; font-size: 0.82rem; padding: 0.1rem 0.35rem; }
  .props-box { background: #f6f0e1; }
  #props-body { overflow: auto; padding: 0.6rem 0.8rem 0.9rem; }
  #props-body dl { display: grid; grid-template-columns: max-content 1fr; gap: 0.2rem 0.6rem; margin: 0; font-size: 0.85rem; }
  #props-body dt { color: #7a6a48; }
  #props-body dd { margin: 0; overflow-wrap: anywhere; }
  #props-body .note { font-size: 0.78rem; color: #8c7b58; margin-top: 0.6rem; }

  /* The manuscript: dark, in a monospaced font, the place where the typing goes. */
  .middle { display: grid; grid-template-rows: auto 1fr; min-height: 0; background: #1e1a15; color: #e9e1cd; }
  .middle .panel-head { color: #b8a98a; background: #2a241c; border-bottom-color: #3a3226; }
  .middle .bar { padding: 0.6rem 1rem 0.5rem; border-bottom: 1px solid #3a3226; }
  .middle .bar h2 { font-size: 1rem; margin: 0; color: #f4ead6; }
  .middle .bar .file { font-family: 'Inconsolata', ui-monospace, monospace; font-size: 0.85rem; color: #9c8f74; }
  .middle .bar { display: flex; align-items: flex-start; justify-content: space-between; gap: 0.6rem; }
  .modes { display: flex; gap: 2px; flex: none; }
  .modes button { font: 12px system-ui, sans-serif; color: #b8a98a; background: #2a241c; border: 1px solid #4a3f2f; padding: 0.2rem 0.6rem; cursor: pointer; }
  .modes button:first-child { border-radius: 4px 0 0 4px; }
  .modes button:last-child { border-radius: 0 4px 4px 0; }
  .modes button.on { background: #e9e1cd; color: #1e1a15; }
  #text { overflow: auto; min-height: 0; }
  #text .empty { font-family: system-ui, sans-serif; color: #9c8f74; padding: 1rem; }
  /* The right-click menu and the @ picker float over everything. */
  .float { position: fixed; z-index: 50; background: #fcf9f1; color: #221c12; border: 1px solid #a8925c; border-radius: 6px;
           box-shadow: 0 6px 18px rgba(0,0,0,.3); font: 13px/1.3 system-ui, sans-serif; padding: 0.25rem 0; min-width: 11rem; }
  .float[hidden] { display: none; }
  .float button { all: unset; display: block; box-sizing: border-box; width: 100%; padding: 0.3rem 0.9rem; cursor: pointer; }
  .float button:hover, .float button.on { background: #efe4c4; }
  .float button:disabled { color: #b5a98d; cursor: default; background: none; }
  .float hr { border: 0; border-top: 1px solid #e0d5b8; margin: 0.2rem 0; }
  #picker { max-height: 16rem; overflow: auto; min-width: 18rem; }
  #picker .addr { font: 11px ui-monospace, monospace; color: #8c7b58; margin-left: 0.4rem; }

  /* The preview: the page as a reader sees it, set on its own backdrop. */
  .right-panel { display: grid; grid-template-rows: auto 1fr; min-height: 0; background: #d8ccad; }
  .right-panel .panel-head { color: #5d4f31; background: #cdbf9c; }
  #preview { width: 100%; height: 100%; border: 0; }
</style>
</head>
<body>
<header>
  <h1>Domain Source</h1>
  <div class="tabs">
    <button id="tab-write" class="on">Write</button>
    <button id="tab-format">Format</button>
  </div>
  <div class="right">
    <span id="status"></span>
    <button id="symbol-check" class="tool" title="Every symbol beside its word, with guide lines, to check that they line up">Symbol check</button>
    <label><input type="checkbox" id="mono"> Black and white</label>
  </div>
</header>
<div id="write" class="view on">
  <div class="left">
    <section class="tree-box"><div class="panel-head">Project</div><nav id="tree"></nav></section>
    <div class="handle h" id="handle-props" title="Drag to resize"></div>
    <section class="props-box"><div class="panel-head">Properties</div><div id="props-body"></div></section>
  </div>
  <div class="handle v" id="handle-left" title="Drag to resize"></div>
  <div class="middle">
    <div class="bar"><div><h2 id="text-title">Pick a section</h2><div class="file" id="text-file"></div></div>
      <div class="modes"><button id="mode-formatted" class="on" title="Headlines and body in their fonts, symbols drawn">Formatted</button><button id="mode-markup" title="The text as it's saved, markup showing">Markup</button></div></div>
    <div id="text"><div class="empty">Pick a section or sidebar in the project tree to write in it here.</div></div>
  </div>
  <div class="handle v" id="handle-right" title="Drag to resize"></div>
  <div class="right-panel"><div class="panel-head"><span id="preview-title">Preview</span></div>
    <iframe id="preview" src="/preview" title="Preview"></iframe></div>
</div>
<div id="menu" class="float" hidden></div>
<div id="picker" class="float" hidden></div>
<div id="format" class="view">
  <iframe id="format-frame" title="Format editor"></iframe>
</div>
<script>
(function () {
  var $ = function (id) { return document.getElementById(id); };
  var project = null, selected = null, stamp = null;

  function el(tag, props, kids) {
    var e = document.createElement(tag);
    Object.keys(props || {}).forEach(function (k) {
      if (k.slice(0, 2) === 'on') e.addEventListener(k.slice(2), props[k]); else e[k] = props[k];
    });
    (kids || []).forEach(function (k) { if (k != null) e.appendChild(typeof k === 'string' ? document.createTextNode(k) : k); });
    return e;
  }
  function status(t) { $('status').textContent = t || ''; }
  function getJson(url) { return fetch(url).then(function (r) { if (!r.ok) throw new Error(r.statusText); return r.json(); }); }

  // ---- tabs ----
  function show(view) {
    ['write', 'format'].forEach(function (v) {
      $(v).className = 'view' + (v === view ? ' on' : '');
      $('tab-' + v).className = v === view ? 'on' : '';
    });
    if (view === 'format' && !$('format-frame').src) $('format-frame').src = '/format';
  }
  $('tab-write').addEventListener('click', function () { show('write'); });
  $('tab-format').addEventListener('click', function () { show('format'); });

  // ---- project tree ----
  function loadProject() {
    return getJson('/api/project').then(function (p) { project = p; renderTree(); if (selected) select(selected.id, true); });
  }
  function item(id) {
    var found = null;
    project.chapters.forEach(function (c) {
      c.sections.concat(c.sidebars).forEach(function (s) { if (s.id === id) found = { item: s, chapter: c }; });
    });
    return found;
  }
  function entry(s) {
    var label = s.name + (s.kind === 'sidebar' ? ' (' + s.preset + ')' : '');
    return el('li', {}, [el('button', { className: selected && selected.id === s.id ? 'on' : '', title: s.id,
      onclick: function () { select(s.id); } }, [label + ' ', el('span', { className: 'count', textContent: s.blocks + '' })])]);
  }
  function renderTree() {
    var tree = $('tree');
    tree.textContent = '';
    tree.appendChild(el('div', { textContent: project.title, title: project.file, style: 'font-weight:600;margin:0 0 0.3rem 0.2rem' }));
    project.chapters.forEach(function (c) {
      var d = el('details', { open: true }, [el('summary', { textContent: (c.number != null ? c.number + ': ' : '') + c.title, title: c.file })]);
      d.appendChild(el('ul', {}, c.sections.map(entry)));
      if (c.sidebars.length) {
        d.appendChild(el('div', { className: 'group', textContent: 'Sidebars and notes' }));
        d.appendChild(el('ul', {}, c.sidebars.map(entry)));
      }
      if (c.unplaced) d.appendChild(el('div', { className: 'warn', textContent: c.unplaced + ' block(s) in no section yet; run check to place them.' }));
      tree.appendChild(d);
    });
  }

  // ---- selection: text, properties, preview ----
  function select(id, quiet) {
    var found = item(id);
    if (!found) { selected = null; renderTree(); return; }
    selected = found.item;
    renderTree();
    $('text-title').textContent = selected.name;
    $('text-file').textContent = selected.file;
    if (!quiet || !editor.busy()) editor.open(selected.kind === 'passage' ? null : id, found.chapter);
    if (!editor.active()) renderProps(found);
    if (!quiet) scrollPreview(id);
  }
  function renderProps(found) {
    var s = found.item, c = found.chapter, rows = [
      ['Kind', s.kind === 'sidebar' ? 'Sidebar' : s.kind === 'section' ? 'Section' : 'Passage (old layout)'],
      ['Name', s.name], ['ID', s.id]];
    if (s.headline) rows.push(['Headline', s.headline]);
    if (s.preset) rows.push(['Preset', s.preset]);
    rows.push(['Blocks', s.blocks + ''], ['Chapter', c.title], ['File', s.file]);
    if (c.paragraphsFile) rows.push(['Text in', c.paragraphsFile]);
    var dl = el('dl');
    rows.forEach(function (r) { dl.appendChild(el('dt', { textContent: r[0] })); dl.appendChild(el('dd', { textContent: r[1] })); });
    var body = $('props-body');
    body.textContent = '';
    body.appendChild(dl);
    body.appendChild(el('div', { className: 'note', textContent: 'Changing properties here comes with the inspector (slice 5); for now edit the files.' }));
  }
  function showRows(rows, note) {
    var dl = el('dl');
    rows.forEach(function (r) { dl.appendChild(el('dt', { textContent: r[0] })); dl.appendChild(el('dd', { textContent: r[1] })); });
    var body = $('props-body');
    body.textContent = '';
    body.appendChild(dl);
    if (note) body.appendChild(el('div', { className: 'note', textContent: note }));
  }
  function scrollPreview(id) {
    var doc = $('preview').contentDocument, e = doc && doc.getElementById(id);
    if (e) e.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }


  // ---- the text panel: blocks drawn one by one; click one to write in it -----------
  var editor = (function () {
    var host = $('text'), root = null, owner = null, chapter = null, data = null;
    var mode = 'formatted', act = null, clip = null, queue = Promise.resolve(), pageCss = null, addresses = null;
    var KIND = { headline: 'headline', header: 'header', paragraph: 'paragraph', list: 'list', card: 'card', statblock: 'stat block', table: 'table', sidebar: 'sidebar' };

    function run(fn) { queue = queue.then(fn).catch(function (e) { status(e.message); }); return queue; }
    function post(url, body) {
      return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body) })
        .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); })
        .then(function (res) {
          var errs = (res.problems || []).filter(function (p) { return p.indexOf(': error:') >= 0; });
          status(res.message + (errs.length ? ' (check: ' + errs[0] + ')' : ''));
          return res;
        });
    }

    function css() {
      return pageCss + `
        :host { display: block; }
        .doc { min-height: 100%; padding: 1.2rem 1.6rem 5rem; }
        .doc.page { max-width: none; margin: 0; box-shadow: none; }
        .doc.formatted { background: #fcf9f1; color: #221c12; }
        .doc.markup { background: #1e1a15; color: #e9e1cd; font: 15px/1.6 'Inconsolata', ui-monospace, Consolas, monospace; }
        .blk { position: relative; border-radius: 4px; padding: 2px 8px; margin: 3px -8px; outline: 1px solid transparent; transition: outline-color .12s; cursor: text; }
        .blk:hover { outline-color: rgba(176, 68, 44, .5); }
        .blk.active { outline: 2px solid #b0442c; }
        .blk.cut { opacity: .4; }
        .blk > .tag { position: absolute; top: -0.8rem; right: 6px; z-index: 3; font: 11px/1.3 system-ui, sans-serif; background: #7a2e1c; color: #fff;
                      padding: 1px 6px; border-radius: 3px; opacity: 0; transition: opacity .12s; pointer-events: none; white-space: nowrap; }
        .blk:hover > .tag, .blk.active > .tag { opacity: 1; }
        .src { white-space: pre-wrap; margin: 0; font: inherit; }
        .formatted .src { font: 14px/1.55 'Inconsolata', ui-monospace, monospace; color: #5d4f31; }
        .sidebar-box { border: 1px dashed #a8925c; border-radius: 6px; padding: 0.9rem 0.9rem 0.5rem; margin: 0.8rem 0; }
        .markup .sidebar-box { border-color: #6b5d3d; }
        .sidebar-box > .label { font: 11px system-ui, sans-serif; letter-spacing: .06em; text-transform: uppercase; color: #8c7b58; margin-bottom: 0.3rem; }
        .doc .box { float: none !important; width: auto !important; margin: 0.4rem 0 !important; }
        .doc h2, .doc h3 { margin-top: 0.6rem; }
        .doc p.body { text-indent: 0; }
        textarea.ed { display: block; width: 100%; box-sizing: border-box; background: #1e1a15; color: #e9e1cd; border: 0; border-radius: 4px;
                      padding: 0.5rem 0.6rem; font: 15px/1.6 'Inconsolata', ui-monospace, Consolas, monospace; resize: none; overflow: hidden; outline: none; }
        .add { all: unset; display: inline-block; margin-top: 0.8rem; font: 13px system-ui, sans-serif; color: #8c7b58; cursor: pointer; padding: 0.2rem 0.4rem; border-radius: 4px; }
        .add:hover { background: rgba(176, 68, 44, .12); color: #7a2e1c; }
        .none { font: 13px system-ui, sans-serif; color: #8c7b58; }
      `;
    }

    function open(ownerId, ch) {
      if (act) return;   // never pull the text out from under the writer
      owner = ownerId; chapter = ch;
      if (!owner) {
        var r = host.shadowRoot || host;
        r.textContent = '';
        r.appendChild(el('div', { className: 'empty', textContent: 'This chapter is in the old passage layout; run domainsrc migrate to write in it here.' }));
        return;
      }
      return load();
    }
    function load() {
      var css$ = pageCss ? Promise.resolve() : fetch('/page.css').then(function (r) { return r.text(); }).then(function (t) { pageCss = t; });
      return css$.then(function () { return getJson('/api/blocks?owner=' + encodeURIComponent(owner)); }).then(function (d) { data = d; draw(); });
    }

    function draw() {
      if (!root) { host.textContent = ''; root = host.attachShadow ? (host.shadowRoot || host.attachShadow({ mode: 'open' })) : host; }
      root.innerHTML = '';
      root.appendChild(el('style', { textContent: css() }));
      var defs = document.createElement('div');
      defs.innerHTML = data.defs || '';
      root.appendChild(defs);
      var doc = el('div', { className: 'doc page ' + mode });
      data.blocks.forEach(function (b) { doc.appendChild(blockEl(b)); });
      if (!data.blocks.length) doc.appendChild(el('div', { className: 'none', textContent: 'Nothing here yet.' }));
      doc.appendChild(el('button', { className: 'add', textContent: '+ Add a paragraph', onclick: function () {
        var last = data.blocks.length ? data.blocks[data.blocks.length - 1].id : null;
        run(function () { return startNew(last); });
      } }));
      root.appendChild(doc);
      doc.addEventListener('contextmenu', onMenu);
    }

    function blockEl(b) {
      var e = el('div', { className: 'blk' + (clip && clip.mode === 'cut' && clip.id === b.id ? ' cut' : '') });
      e.dataset.id = b.id; e.dataset.owner = b.owner; e.dataset.kind = b.kind;
      e.appendChild(el('div', { className: 'tag', textContent: b.id + ' \u00b7 ' + (KIND[b.kind] || b.kind) + (b.style && b.kind !== 'sidebar' ? ' [' + b.style + ']' : '') }));
      if (b.kind === 'sidebar') {
        var box = el('div', { className: 'sidebar-box' }, [el('div', { className: 'label', textContent: b.style })]);
        b.children.forEach(function (c) { box.appendChild(blockEl(c)); });
        if (!b.children.length) box.appendChild(el('div', { className: 'none', textContent: 'Empty sidebar.' }));
        e.appendChild(box);
        return e;
      }
      var body = el('div', { className: 'content' });
      if (mode === 'formatted' && data.html[b.id]) body.innerHTML = data.html[b.id];
      else body.appendChild(el('pre', { className: 'src', textContent: b.markup }));
      e.appendChild(body);
      e.addEventListener('click', function (ev) {
        if (ev.target.tagName === 'TEXTAREA') return;
        ev.preventDefault(); ev.stopPropagation();
        run(function () { return activate(b.id); });
      });
      return e;
    }
    function find(id) { return root && root.querySelector('.blk[data-id="' + CSS.escape(id) + '"]'); }
    function info(id) {
      var hit = null;
      (function walk(list) { list.forEach(function (b) { if (b.id === id) hit = b; if (b.children) walk(b.children); }); })(data.blocks);
      return hit;
    }

    // ---- writing in one block ----
    function activate(id) {
      return (act ? commit() : Promise.resolve()).then(function () {
        var b = info(id), e = find(id);
        if (!b || !e || b.kind === 'sidebar') return;
        act = { id: id, owner: b.owner, original: b.markup, isNew: false };
        edit(e, b.markup, b);
      });
    }
    function startNew(afterId, ownerId) {
      return (act ? commit() : Promise.resolve()).then(function () {
        var o = ownerId || (afterId && info(afterId) ? info(afterId).owner : owner);
        act = { id: null, owner: o, after: afterId, original: '', isNew: true };
        var e = el('div', { className: 'blk' });
        var anchor = afterId ? find(afterId) : null;
        if (anchor) anchor.after(e); else root.querySelector('.doc').insertBefore(e, root.querySelector('.doc .add'));
        edit(e, '', null);
      });
    }
    function edit(e, text, b) {
      e.classList.add('active');
      var content = e.querySelector('.content');
      if (content) content.remove();
      var ta = el('textarea', { className: 'ed', value: text, spellcheck: true });
      e.appendChild(ta);
      act.ta = ta;
      size(ta);
      ta.focus();
      ta.setSelectionRange(ta.value.length, ta.value.length);
      ta.addEventListener('input', function () { size(ta); maybePick(ta); });
      ta.addEventListener('keydown', onKey);
      ta.addEventListener('blur', function () { setTimeout(function () { if (act && act.ta === ta && !keep) run(commit); }, 120); });
      showBlock(b);
      if (b) scrollPreview(b.id);
    }
    function size(ta) { ta.style.height = 'auto'; ta.style.height = ta.scrollHeight + 'px'; }

    /** Saves the block being written, if it changed, and redraws the panel. */
    function commit() {
      if (!act) return Promise.resolve();
      var a = act, text = a.ta.value.replace(/\s+$/, '');
      act = null;
      closePicker();
      var done;
      if (a.isNew) done = text ? post('/api/block/add', { owner: a.owner, after: a.after, markup: text }) : Promise.resolve(null);
      else if (text !== a.original.replace(/\s+$/, '')) {
        if (!text && !confirm('Delete this ' + (KIND[info(a.id).kind] || 'block') + '? Its text is empty.')) done = Promise.resolve(null);
        else done = post('/api/block/save', { id: a.id, markup: text });
      }
      else done = Promise.resolve(null);
      return done.then(function (res) { a.result = res; return load(); }).then(function () { return a; });
    }
    function cancel() { act = null; closePicker(); draw(); }

    function onKey(ev) {
      var ta = ev.target;
      if (picking && pickerKey(ev)) return;
      if (ev.key === 'Escape') { ev.preventDefault(); cancel(); return; }
      if ((ev.ctrlKey || ev.metaKey) && (ev.key === 'b' || ev.key === 'i')) { ev.preventDefault(); wrap(ta, ev.key === 'b' ? '**' : '*'); return; }
      // Enter at the end starts the next paragraph; Shift+Enter, or Enter mid-text, is a new line.
      if (ev.key === 'Enter' && !ev.shiftKey && ta.selectionStart === ta.value.length && ta.value.trim() && !/^:::/.test(ta.value)) {
        ev.preventDefault();
        run(function () {
          return commit().then(function (a) {
            var ids = a && a.result && a.result.ids;
            var last = ids && ids.length ? ids[ids.length - 1] : a.id;
            return startNew(last, a.owner);
          });
        });
      }
    }
    function wrap(ta, mark) {
      var s = ta.selectionStart, e = ta.selectionEnd, v = ta.value;
      ta.value = v.slice(0, s) + mark + v.slice(s, e) + mark + v.slice(e);
      ta.setSelectionRange(s + mark.length, e + mark.length);
      size(ta);
    }

    // ---- @: pick a symbol, record, section or heading to link ----
    var picking = null, keep = false;
    function maybePick(ta) {
      var upto = ta.value.slice(0, ta.selectionStart), m = /@\[?([\w.-]*)$/.exec(upto);
      if (!m) { closePicker(); return; }
      openPicker(ta, m.index, m[1], null);
    }
    function openPicker(ta, start, filter, label) {
      (addresses ? Promise.resolve() : getJson('/api/addresses').then(function (a) { addresses = a; })).then(function () {
        var f = (filter || '').toLowerCase();
        var list = addresses.filter(function (a) { return !f || a.address.toLowerCase().indexOf(f) >= 0 || a.name.toLowerCase().indexOf(f) >= 0; }).slice(0, 40);
        var p = $('picker');
        p.textContent = '';
        list.forEach(function (a, i) {
          p.appendChild(el('button', { className: i === 0 ? 'on' : '', onmousedown: function (ev) { ev.preventDefault(); choose(a.address); } },
            [a.name, el('span', { className: 'addr', textContent: a.address + (a.kind === 'symbol' || a.kind === 'alias' ? '' : ' \u00b7 ' + a.kind) })]));
        });
        if (!list.length) p.appendChild(el('div', { style: 'padding:0.3rem 0.9rem;color:#8c7b58', textContent: 'Nothing matches ' + filter }));
        var r = ta.getBoundingClientRect();
        p.style.left = Math.min(r.left + 12, window.innerWidth - 300) + 'px';
        p.style.top = Math.min(r.bottom + 4, window.innerHeight - 200) + 'px';
        p.hidden = false;
        picking = { ta: ta, start: start, end: ta.selectionEnd, label: label, list: list, at: 0 };
      });
    }
    function choose(address) {
      var k = picking; if (!k) return;
      var ref = '@[' + address + (k.label ? '|' + k.label : '') + ']';
      k.ta.value = k.ta.value.slice(0, k.start) + ref + k.ta.value.slice(k.end);
      var caret = k.start + ref.length;
      closePicker();
      k.ta.focus();
      k.ta.setSelectionRange(caret, caret);
      size(k.ta);
    }
    function pickerKey(ev) {
      var k = picking, btns = $('picker').querySelectorAll('button');
      if (ev.key === 'ArrowDown' || ev.key === 'ArrowUp') {
        ev.preventDefault();
        if (!btns.length) return true;
        btns[k.at].className = '';
        k.at = (k.at + (ev.key === 'ArrowDown' ? 1 : btns.length - 1)) % btns.length;
        btns[k.at].className = 'on';
        btns[k.at].scrollIntoView({ block: 'nearest' });
        return true;
      }
      if ((ev.key === 'Enter' || ev.key === 'Tab') && k.list.length) { ev.preventDefault(); choose(k.list[k.at].address); return true; }
      if (ev.key === 'Escape') { ev.preventDefault(); closePicker(); return true; }
      return false;
    }
    function closePicker() { picking = null; $('picker').hidden = true; }

    // ---- right-click: the selection, or the whole object ----
    function onMenu(ev) {
      var e = ev.target.closest && ev.target.closest('.blk');
      if (!e || !e.dataset.id) return;
      ev.preventDefault();
      var id = e.dataset.id, b = info(id), ta = act && act.id === id ? act.ta : null;
      var items = [];
      if (ta && ta.selectionStart !== ta.selectionEnd) {
        items = [
          ['Cut', function () { keepFocus(ta); document.execCommand('cut'); }],
          ['Copy', function () { keepFocus(ta); document.execCommand('copy'); }],
          ['Paste', function () { pasteInto(ta); }],
          null,
          ['Bold', function () { keepFocus(ta); wrap(ta, '**'); }],
          ['Italic', function () { keepFocus(ta); wrap(ta, '*'); }],
          ['Link or symbol\u2026', function () { keepFocus(ta); openPicker(ta, ta.selectionStart, '', ta.value.slice(ta.selectionStart, ta.selectionEnd)); picking.end = ta.selectionEnd; }],
        ];
      } else {
        var what = KIND[b.kind] || 'block';
        items = [
          ['Cut ' + what, function () { clip = { mode: 'cut', id: id, kind: b.kind }; toClipboard(b); draw(); status('Cut ' + id + '. Right-click where it should go and pick Paste after.'); }],
          ['Copy ' + what, function () { clip = { mode: 'copy', id: id, kind: b.kind }; toClipboard(b); status('Copied ' + id + '.'); }],
          ['Paste after this', clip ? function () { run(function () { return paste(b); }); } : null],
          ['Duplicate', b.kind === 'sidebar' ? null : function () { run(function () { return post('/api/block/duplicate', { id: id }).then(load); }); }],
          null,
          ['Delete', function () {
            if (!confirm('Delete this ' + what + (b.kind === 'sidebar' ? ', with its paragraphs' : '') + '?')) return;
            run(function () { act = null; return post('/api/block/delete', { id: id }).then(load); });
          }],
        ];
      }
      var m = $('menu');
      m.textContent = '';
      items.forEach(function (it) {
        if (!it) { m.appendChild(el('hr')); return; }
        m.appendChild(el('button', { textContent: it[0], disabled: !it[1], onmousedown: function (x) { x.preventDefault(); },
          onclick: function () { closeMenu(); if (it[1]) it[1](); } }));
      });
      m.style.left = Math.min(ev.clientX, window.innerWidth - 200) + 'px';
      m.style.top = Math.min(ev.clientY, window.innerHeight - 220) + 'px';
      m.hidden = false;
    }
    function closeMenu() { $('menu').hidden = true; }
    document.addEventListener('mousedown', function (ev) { if (!$('menu').contains(ev.target)) closeMenu(); if (!$('picker').contains(ev.target)) closePicker(); });
    function keepFocus(ta) { keep = true; ta.focus(); setTimeout(function () { keep = false; }, 200); }
    function toClipboard(b) {
      // The text goes on the system clipboard too, so it can always be pasted somewhere safe.
      var text = b.kind === 'sidebar' ? b.children.map(function (c) { return c.markup; }).join('\n\n') : b.markup;
      if (navigator.clipboard) navigator.clipboard.writeText(text).catch(function () { });
    }
    function pasteInto(ta) {
      keepFocus(ta);
      if (navigator.clipboard && navigator.clipboard.readText)
        navigator.clipboard.readText().then(function (t) { ta.setRangeText(t, ta.selectionStart, ta.selectionEnd, 'end'); size(ta); })
          .catch(function () { status('Press Ctrl+V to paste.'); });
      else status('Press Ctrl+V to paste.');
    }
    function paste(target) {
      var c = clip;
      if (!c) return Promise.resolve();
      var req = c.mode === 'cut' ? post('/api/block/move', { id: c.id, owner: target.owner, after: target.id })
                                 : post('/api/block/duplicate', { id: c.id, owner: target.owner, after: target.id });
      if (c.mode === 'cut') clip = null;
      return req.then(load);
    }

    // ---- properties of the active block ----
    function showBlock(b) {
      if (!b) { showRows([['Kind', 'New paragraph'], ['In', selected ? selected.name : '']], 'It is saved when you leave it, or press Enter at its end.'); return; }
      var rows = [['Kind', KIND[b.kind] || b.kind], ['ID', b.id]];
      if (b.style) rows.push(['Style', b.style]);
      rows.push(['In', b.owner === owner && selected ? selected.name : b.owner]);
      if (chapter && chapter.paragraphsFile) rows.push(['Text in', chapter.paragraphsFile + ', line ' + b.line]);
      showRows(rows, 'Changing properties here comes with the inspector (slice 5).');
    }

    function setMode(m) {
      mode = m;
      $('mode-formatted').className = m === 'formatted' ? 'on' : '';
      $('mode-markup').className = m === 'markup' ? 'on' : '';
      run(function () { return (act ? commit() : Promise.resolve()).then(function () { if (data) draw(); }); });
    }
    $('mode-formatted').addEventListener('click', function () { setMode('formatted'); });
    $('mode-markup').addEventListener('click', function () { setMode('markup'); });

    return {
      open: function (id, ch) { return run(function () { return open(id, ch); }); },
      active: function () { return !!act; },
      busy: function () { return !!act; },
      refresh: function () { if (!act && owner) return run(load); },
      forgetAddresses: function () { addresses = null; pageCss = null; },
    };
  })();

  // ---- preview: redraws when any source file changes ----
  function applyMono() {
    [$('preview'), $('format-frame')].forEach(function (f) {
      var b = f.contentDocument && f.contentDocument.body;
      if (b) b.classList.toggle('mono', $('mono').checked);
    });
  }
  $('mono').addEventListener('change', applyMono);
  $('preview').addEventListener('load', function () { applyMono(); });
  function reloadPreview() {
    var f = $('preview'), y = f.contentWindow ? f.contentWindow.scrollY : 0;
    f.addEventListener('load', function once() { f.removeEventListener('load', once); f.contentWindow.scrollTo(0, y); });
    f.contentWindow.location.reload();
  }
  function poll() {
    fetch('/api/changed').then(function (r) { return r.text(); }).then(function (t) {
      if (stamp !== null && t !== stamp) {
        status('Files changed; redrawn ' + new Date().toLocaleTimeString());
        reloadPreview();
        editor.forgetAddresses();
        loadProject();
      }
      stamp = t;
    }).catch(function () { status('The editor stopped answering.'); }).then(function () { setTimeout(poll, 1500); });
  }

  // ---- handles: drag to resize the panels; the sizes are kept for next time ----
  var layout = {};
  try { layout = JSON.parse(localStorage.getItem('domain-source-layout') || '{}'); } catch (e) { layout = {}; }
  function applyLayout() {
    var w = $('write').style;
    if (layout.left) w.setProperty('--left', layout.left + 'px');
    if (layout.middle) w.setProperty('--middle', layout.middle + 'px');
    if (layout.props) w.setProperty('--props', layout.props + 'px');
  }
  function drag(handle, onMove) {
    handle.addEventListener('pointerdown', function (e) {
      e.preventDefault();
      handle.setPointerCapture(e.pointerId);
      handle.classList.add('active');
      document.body.classList.add('dragging');
      function move(ev) { onMove(ev); applyLayout(); }
      function up() {
        handle.removeEventListener('pointermove', move);
        handle.removeEventListener('pointerup', up);
        handle.classList.remove('active');
        document.body.classList.remove('dragging');
        try { localStorage.setItem('domain-source-layout', JSON.stringify(layout)); } catch (e) { }
      }
      handle.addEventListener('pointermove', move);
      handle.addEventListener('pointerup', up);
    });
  }
  function clamp(v, lo, hi) { return Math.max(lo, Math.min(hi, v)); }
  drag($('handle-left'), function (ev) { layout.left = clamp(ev.clientX, 160, window.innerWidth - 500); });
  drag($('handle-right'), function (ev) {
    var start = $('handle-left').getBoundingClientRect().right;
    layout.middle = clamp(ev.clientX - start, 220, window.innerWidth - start - 260);
  });
  drag($('handle-props'), function (ev) {
    var box = document.querySelector('.left').getBoundingClientRect();
    layout.props = clamp(box.bottom - ev.clientY, 80, box.height - 120);
  });
  applyLayout();

  // ---- symbol check: every symbol beside its word, in the preview panel ----
  $('symbol-check').addEventListener('click', function () {
    var f = $('preview'), checking = f.src.indexOf('/symbol-check') >= 0;
    f.src = checking ? '/preview' : '/symbol-check';
    $('symbol-check').className = checking ? 'tool' : 'tool on';
    $('preview-title').textContent = checking ? 'Preview' : 'Symbol check';
  });

  loadProject().then(function () {
    var first = project.chapters.length && project.chapters[0].sections[0];
    if (first) select(first.id, true);
    poll();
  }).catch(function (e) { status(e.message); });
})();
</script>
</body>
</html>
""";
}
