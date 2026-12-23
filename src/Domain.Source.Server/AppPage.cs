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
  #text { margin: 0; padding: 0.9rem 1.1rem 3rem; overflow: auto; white-space: pre-wrap; font: 15px/1.6 'Inconsolata', ui-monospace, Consolas, monospace; color: #e9e1cd; }
  #text .empty { font-family: system-ui, sans-serif; color: #9c8f74; }
  #text::selection { background: #7a2e1c; }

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
    <div class="bar"><h2 id="text-title">Pick a section</h2><div class="file" id="text-file"></div></div>
    <pre id="text"><span class="empty">Pick a section or sidebar in the project tree to see its text here.</span></pre>
  </div>
  <div class="handle v" id="handle-right" title="Drag to resize"></div>
  <div class="right-panel"><div class="panel-head"><span id="preview-title">Preview</span></div>
    <iframe id="preview" src="/preview" title="Preview"></iframe></div>
</div>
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
    fetch('/api/markup?id=' + encodeURIComponent(id)).then(function (r) { return r.ok ? r.text() : ''; }).then(function (t) {
      $('text').textContent = t || '(no blocks yet)';
    });
    renderProps(found);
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
    body.appendChild(el('div', { className: 'note', textContent: 'Writing and changing properties here come with the next slices; for now edit the files, and the preview follows.' }));
  }
  function scrollPreview(id) {
    var doc = $('preview').contentDocument, e = doc && doc.getElementById(id);
    if (e) e.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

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
