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
  * { box-sizing: border-box; }
  html, body { height: 100%; }
  body { margin: 0; font: 14px/1.4 system-ui, sans-serif; color: #221c12; background: #f2ede0; display: grid; grid-template-rows: auto 1fr; }
  header { display: flex; align-items: center; gap: 1rem; padding: 0.35rem 0.8rem; background: #2b2418; color: #fcf9f1; }
  header h1 { font-size: 0.95rem; margin: 0; font-weight: 600; }
  header .tabs { display: flex; gap: 0.2rem; }
  header .tabs button { font: inherit; color: #e6dcc4; background: none; border: 1px solid transparent; border-radius: 4px; padding: 0.25rem 0.8rem; cursor: pointer; }
  header .tabs button.on { background: #fcf9f1; color: #221c12; }
  header label { display: flex; align-items: center; gap: 0.35rem; font-size: 0.85rem; margin-left: auto; }
  #status { font-size: 0.8rem; color: #cfc3a6; }
  .view { display: none; min-height: 0; }
  .view.on { display: grid; }
  #write { grid-template-columns: 17rem minmax(18rem, 1fr) minmax(24rem, 1.35fr); }
  #format { grid-template-columns: 1fr; }
  #format iframe, #preview { width: 100%; height: 100%; border: 0; }
  .left { display: grid; grid-template-rows: 1fr auto; min-height: 0; border-right: 1px solid #d6c9a6; background: #faf7ef; }
  .panel-title { font-size: 0.72rem; letter-spacing: 0.06em; text-transform: uppercase; color: #7a6a48; margin: 0 0 0.4rem; font-weight: 600; }
  #tree { overflow: auto; padding: 0.7rem 0.6rem 1rem; }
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
  #props { border-top: 1px solid #d6c9a6; padding: 0.7rem 0.8rem 0.9rem; max-height: 40vh; overflow: auto; }
  #props dl { display: grid; grid-template-columns: max-content 1fr; gap: 0.2rem 0.6rem; margin: 0; font-size: 0.85rem; }
  #props dt { color: #7a6a48; }
  #props dd { margin: 0; overflow-wrap: anywhere; }
  #props .note { font-size: 0.78rem; color: #8c7b58; margin-top: 0.6rem; }
  .middle { display: grid; grid-template-rows: auto 1fr; min-height: 0; border-right: 1px solid #d6c9a6; background: #fcf9f1; }
  .middle .bar { padding: 0.6rem 0.9rem 0.4rem; border-bottom: 1px solid #e6dcc4; }
  .middle .bar h2 { font-size: 1rem; margin: 0; }
  .middle .bar .file { font-family: ui-monospace, monospace; font-size: 0.78rem; color: #7a6a48; }
  #text { margin: 0; padding: 0.9rem 1rem 3rem; overflow: auto; white-space: pre-wrap; font: 13px/1.55 ui-monospace, SFMono-Regular, Menlo, Consolas, monospace; color: #2e261a; }
  #text .empty { font-family: system-ui, sans-serif; color: #8c7b58; }
</style>
</head>
<body>
<header>
  <h1>Domain Source</h1>
  <div class="tabs">
    <button id="tab-write" class="on">Write</button>
    <button id="tab-format">Format</button>
  </div>
  <span id="status"></span>
  <label><input type="checkbox" id="mono"> Black and white</label>
</header>
<div id="write" class="view on">
  <div class="left">
    <nav id="tree"><p class="panel-title">Project</p></nav>
    <section id="props"><p class="panel-title">Properties</p><div id="props-body"></div></section>
  </div>
  <div class="middle">
    <div class="bar"><h2 id="text-title">Pick a section</h2><div class="file" id="text-file"></div></div>
    <pre id="text"><span class="empty">Pick a section or sidebar in the project tree to see its text here.</span></pre>
  </div>
  <iframe id="preview" src="/preview" title="Preview"></iframe>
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
    tree.appendChild(el('p', { className: 'panel-title', textContent: 'Project' }));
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
