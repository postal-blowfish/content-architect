namespace Domain.Source.Server;

/// <summary>
/// The Records tab (Milestone 4, slice 1): species, subspecies and feature records in forms made
/// from their schemas, with the score worked out from the valuation rates as you type. The species
/// stub comes first, then the picked subspecies (shaded), each with its features; a feature is a
/// name, a value and a description, all typed in by hand (Matt, 2026-12-24). A field saves when you
/// leave it, like everything else in the editor.
/// </summary>
public static class RecordsPage
{
    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>Records</title>
<link rel="stylesheet" href="/fonts.css">
<style>
  @font-face { font-family: 'Inconsolata'; src: url('/fonts/Inconsolata/Inconsolata-Regular.ttf') format('truetype'); font-weight: 400; }
  * { box-sizing: border-box; }
  html, body { height: 100%; margin: 0; }
  body { font: 14px/1.4 system-ui, sans-serif; color: #221c12; background: #8f8164; display: grid; --list: 14rem; --side: 26rem; grid-template-columns: var(--list) 7px minmax(18rem, 1fr) 7px var(--side); gap: 0; padding: 6px; }
  /* Handles between the panels, and between the entry and its markup, as in the Write tab (Matt, 2026-12-28); the sizes are kept for next time. */
  .handle { background: #b9aa84; position: relative; z-index: 2; border-radius: 3px; }
  .handle:hover, .handle.active { background: #7a2e1c; }
  .handle.v { cursor: col-resize; margin: 0 1px; }
  .handle.h { cursor: row-resize; flex: none; height: 7px; }
  .handle::after { content: ""; position: absolute; inset: 50% auto auto 50%; transform: translate(-50%, -50%); border-radius: 2px; }
  .handle.v::after { width: 3px; height: 2.2rem; background: repeating-linear-gradient(#fcf9f1 0 3px, transparent 3px 6px); }
  .handle.h::after { width: 2.2rem; height: 3px; background: repeating-linear-gradient(90deg, #fcf9f1 0 3px, transparent 3px 6px); }
  body.dragging iframe { pointer-events: none; }
  body.dragging { user-select: none; }
  .panel { background: #fcf9f1; border-radius: 5px; min-height: 0; overflow: auto; }
  .panel-head { font-size: 0.72rem; letter-spacing: 0.08em; text-transform: uppercase; color: #6b5d3d; padding: 0.5rem 0.8rem; border-bottom: 1px solid #e0d5b8; position: sticky; top: 0; background: inherit; z-index: 1; display: flex; justify-content: space-between; align-items: center; }
  #list ul { list-style: none; margin: 0; padding: 0.3rem 0; }
  #list li > b { display: block; padding: 0.45rem 0.8rem 0.1rem; font-size: 0.8rem; color: #6b5d3d; font-weight: 600; }
  #list button { display: flex; justify-content: space-between; width: 100%; font: inherit; text-align: left; background: none; border: 0; padding: 0.22rem 0.8rem 0.22rem 1.3rem; cursor: pointer; color: #221c12; }
  #list button:hover { background: #f1e9d4; }
  #list button.on { background: #e6d9b5; }
  .badge { font-size: 0.78rem; font-variant-numeric: tabular-nums; border-radius: 9px; padding: 0 0.45rem; background: #e3efd9; color: #2f6b3a; }
  .badge.off { background: #f6e3c8; color: #8a4a12; }
  .badge.err { background: #f7dcd4; color: #9b2f1b; }
  main { padding: 0 0 3rem; }
  .card { margin: 0.8rem; border: 1px solid #e0d5b8; border-radius: 6px; background: #fffdf8; }
  .card.sub { background: #f4edda; border-color: #d8caa4; }
  .card h2 { margin: 0; font: 600 1rem/1.3 system-ui, sans-serif; padding: 0.6rem 0.9rem; border-bottom: 1px solid #e0d5b8; display: flex; justify-content: space-between; align-items: baseline; gap: 1rem; }
  .card h2 small { font-weight: 400; color: #6b5d3d; font-size: 0.8rem; }
  .fields { display: grid; grid-template-columns: repeat(auto-fill, minmax(9.5rem, 1fr)); gap: 0.6rem 0.8rem; padding: 0.8rem 0.9rem; }
  .field { display: flex; flex-direction: column; gap: 0.15rem; }
  .field.wide { grid-column: 1 / -1; }
  .field label { font-size: 0.75rem; color: #6b5d3d; }
  input, select, textarea { font: inherit; color: inherit; background: #fff; border: 1px solid #cdbf98; border-radius: 4px; padding: 0.25rem 0.4rem; width: 100%; }
  input:focus, select:focus, textarea:focus { outline: 2px solid #c9a86a; border-color: #a88b52; }
  input.bad, select.bad, textarea.bad { border-color: #b0442c; background: #fbefea; }
  .msg { font-size: 0.75rem; color: #9b2f1b; min-height: 0; }
  .note { font-size: 0.72rem; color: #8a7b58; }
  h3 { margin: 0.2rem 0.9rem 0.3rem; font: 600 0.8rem system-ui, sans-serif; color: #6b5d3d; text-transform: uppercase; letter-spacing: 0.06em; display: flex; justify-content: space-between; align-items: center; }
  .feature { margin: 0 0.9rem 0.6rem; border: 1px solid #e0d5b8; border-radius: 5px; background: #fff; padding: 0.5rem 0.6rem; display: grid; grid-template-columns: 1fr 5rem; gap: 0.35rem 0.6rem; }
  .feature textarea { grid-column: 1 / -1; min-height: 4.5rem; resize: vertical; font: 14px/1.45 'Inconsolata', Consolas, monospace; }
  .feature .tools { grid-column: 1 / -1; display: flex; gap: 0.3rem; justify-content: flex-end; align-items: center; }
  .feature .tools .msg { margin-right: auto; }
  .feature.new { border-style: dashed; background: #fffdf3; }
  button.small { font: inherit; font-size: 0.78rem; color: #4a3f2f; background: #f1e9d4; border: 1px solid #d8caa4; border-radius: 4px; padding: 0.1rem 0.5rem; cursor: pointer; }
  button.small:hover { background: #e6d9b5; }
  button.small:disabled { opacity: 0.45; cursor: default; }
  button.small.danger { color: #9b2f1b; }
  button.go { background: #4a3f2f; color: #fcf9f1; border-color: #4a3f2f; }
  .empty { padding: 0 0.9rem 0.8rem; color: #8a7b58; font-size: 0.85rem; }
  .subs { padding: 0 0.9rem 0.8rem; display: flex; flex-wrap: wrap; gap: 0.4rem; align-items: center; }
  /* The score panel. */
  #score .total { display: flex; align-items: baseline; gap: 0.5rem; padding: 0.8rem 0.9rem 0.2rem; }
  #score .total b { font: 700 2.4rem/1 system-ui, sans-serif; font-variant-numeric: tabular-nums; color: #2f6b3a; }
  #score .total.off b { color: #a0580f; }
  #score .total span { color: #6b5d3d; }
  #score .split { padding: 0 0.9rem 0.6rem; color: #6b5d3d; font-size: 0.85rem; }
  #score table { width: 100%; border-collapse: collapse; font-size: 0.85rem; font-variant-numeric: tabular-nums; }
  #score td { padding: 0.18rem 0.9rem; border-top: 1px solid #eee5cc; vertical-align: top; }
  #score td:last-child { text-align: right; font-weight: 600; width: 3rem; }
  #score td.v { color: #4a3f2f; }
  #score tr.head td { color: #6b5d3d; font-size: 0.72rem; letter-spacing: 0.06em; text-transform: uppercase; border-top: 0; padding-top: 0.7rem; }
  #score tr.changed td { background: #fff4d6; }
  #score .problems { list-style: none; margin: 0.6rem 0.9rem; padding: 0; font-size: 0.82rem; }
  #score .problems li { padding: 0.3rem 0.5rem; border-radius: 4px; margin-bottom: 0.3rem; }
  #score .problems .error { background: #f7dcd4; color: #7d2412; }
  #score .problems .warning { background: #f6e3c8; color: #7a420f; }
  #score .problems .info { background: #ede6d2; color: #4a3f2f; }
  #score .draft { margin: 0 0.9rem; font-size: 0.75rem; color: #8a5a12; }
  /* The @ picker and the drawn description under each feature. */
  #picker { position: fixed; z-index: 10; background: #fffdf8; border: 1px solid #a88b52; border-radius: 5px; box-shadow: 0 6px 18px rgba(40, 30, 10, .25); max-height: 16rem; overflow: auto; min-width: 18rem; font-size: 0.85rem; }
  #picker div { padding: 0.25rem 0.6rem; cursor: pointer; display: flex; justify-content: space-between; gap: 1rem; }
  #picker div.on, #picker div:hover { background: #e6d9b5; }
  #picker small { color: #8a7b58; font-family: 'Inconsolata', Consolas, monospace; }
  .drawn { grid-column: 1 / -1; width: 100%; border: 1px solid #eee5cc; border-radius: 4px; height: 3rem; background: #fcf9f1; /*light*/ }
  .hint { grid-column: 1 / -1; font-size: 0.72rem; color: #8a7b58; margin-top: -0.2rem; }
  .color-row { display: flex; gap: 0.3rem; align-items: center; }
  .swatch { width: 1.6rem; height: 1.6rem; border-radius: 4px; border: 1px solid #cdbf98; flex: none; }
  .entry-drawn { width: 100%; height: 2.6rem; border: 0; border-radius: 4px; background: #fcf9f1; /*light*/ }
  .card .head-tools { display: flex; gap: 0.3rem; }
  #status { font-size: 0.78rem; color: #6b5d3d; text-transform: none; letter-spacing: 0; }
  /* The builder (Matt, 2026-12-28): the entry as it prints over the markup it's drawn from; the record's fields in the side panel. */
  main#form { display: flex; flex-direction: column; padding-bottom: 0; }
  #form-body { flex: none; }
  #form-body:not(:empty) { padding-bottom: 3rem; }
  #stage { flex: 1; min-height: 0; display: flex; flex-direction: column; }
  #stage[hidden] { display: none; }
  #preview-wrap { flex: 1; min-height: 6rem; background: #fcf9f1; /*light*/ }
  #preview { width: 100%; height: 100%; border: 0; display: block; background: #fcf9f1; /*light*/ }
  #markup-pane { flex: none; height: var(--markup, 18rem); min-height: 6rem; padding: 0.5rem 0.8rem 0.6rem; display: flex; flex-direction: column; gap: 0.35rem; }
  .markup-head { display: flex; gap: 0.5rem; align-items: center; flex-wrap: wrap; font-size: 0.8rem; color: #6b5d3d; }
  .markup-head select { width: auto; max-width: 18rem; font-size: 0.82rem; padding: 0.1rem 0.3rem; }
  .markup-head .spacer { flex: 1; }
  #markup-state { font-size: 0.75rem; border-radius: 9px; padding: 0 0.5rem; background: #e3efd9; color: #2f6b3a; }
  #markup-state.own { background: #f6e3c8; color: #8a4a12; }
  #markup { flex: 1; min-height: 3rem; resize: none; font: 14px/1.5 'Inconsolata', Consolas, monospace; background: #1f1b16; color: #e8dfc9; border-color: #4a3f2f; /*light*/ tab-size: 2; }
  #markup:focus { outline-color: #c9a86a; }
  aside#score .card { margin: 0.6rem; }
  aside#score .fields { grid-template-columns: repeat(auto-fill, minmax(10.5rem, 1fr)); }
  #score details summary { cursor: pointer; padding: 0 0.9rem 0.4rem; font-size: 0.78rem; color: #6b5d3d; }
  .tokens { list-style: none; margin: 0; padding: 0.3rem 0.9rem 0.8rem; font-size: 0.82rem; }
  .tokens li { display: flex; justify-content: space-between; gap: 0.6rem; padding: 0.15rem 0; border-top: 1px solid #eee5cc; align-items: baseline; }
  .tokens code { font-family: 'Inconsolata', Consolas, monospace; cursor: pointer; color: #4a3f2f; }
  .tokens code:hover { text-decoration: underline; }
  .tokens small { color: #8a7b58; }
  .side-text { padding: 0.6rem 0.9rem; font-size: 0.85rem; color: #4a3f2f; }
  /* The record-type selector at the top of the list (Matt, 2026-12-28): species, Origins, Histories. */
  #type-head { gap: 0.4rem; }
  #list #new-record { width: auto; flex: none; display: inline-block; padding: 0.1rem 0.5rem; font-size: 0.75rem; text-transform: none; letter-spacing: 0; }
  #list #new-record[hidden] { display: none; }
  #record-type { width: auto; flex: 1; min-width: 0; font: 600 0.8rem system-ui, sans-serif; text-transform: none; letter-spacing: 0; padding: 0.1rem 0.3rem; color: #4a3f2f; }
  /* A list field (an Origin's languages, a History's skills): every record it can name, ticked or not. */
  .ticks { display: grid; grid-template-columns: repeat(auto-fill, minmax(9rem, 1fr)); gap: 0.1rem 0.6rem; border: 1px solid #e0d5b8; border-radius: 4px; padding: 0.3rem 0.5rem; background: #fff; }
  .ticks label { font-size: 0.82rem; color: #221c12; display: flex; gap: 0.3rem; align-items: center; cursor: pointer; }
  .ticks input { width: auto; margin: 0; }
  .ticks .group { grid-column: 1 / -1; font-size: 0.7rem; color: #8a7b58; text-transform: uppercase; letter-spacing: 0.06em; margin-top: 0.2rem; }
</style>
</head>
<body>
<nav id="list" class="panel"><div class="panel-head" id="type-head"><select id="record-type" title="The kind of record the list shows"><option value="species">Species</option></select><button class="small" id="new-record" hidden title="A new one, starting from the values of the one open">New&hellip;</button></div><ul id="species-list"></ul>
  <div class="panel-head">Layouts</div><ul id="layout-list"></ul>
  <div class="panel-head">Glossary <button class="small" id="new-branch" title="A new branch of linkable terms, like bonus">New branch&hellip;</button></div><ul id="branch-list"></ul></nav>
<div class="handle v" id="handle-left" title="Drag to resize"></div>
<main id="form" class="panel"><div class="panel-head"><span id="form-title">Pick a species</span><span id="status"></span></div><div id="form-body"></div>
  <div id="stage" hidden>
    <div id="preview-wrap"><iframe id="preview" title="The entry as it prints"></iframe></div>
    <div class="handle h" id="handle-markup" title="Drag to resize"></div>
    <div id="markup-pane">
      <div class="markup-head"><label><span id="markup-label">Markup of</span> <select id="markup-pick" title="The record whose markup is below: the entry's own, or one drawn inside it"></select></label>
        <span id="markup-state"></span><span class="spacer"></span>
        <button class="small" id="markup-layout" title="Open the layout every record of this type follows">Edit the layout</button>
        <button class="small" id="markup-revert" title="Throw away this record's own markup, so it follows its type's layout again">Revert to the layout</button></div>
      <textarea id="markup" spellcheck="false"></textarea>
      <div class="msg" id="markup-msg"></div>
    </div>
  </div>
</main>
<div class="handle v" id="handle-right" title="Drag to resize"></div>
<aside id="score" class="panel"><div class="panel-head" id="side-title">Score</div><div id="score-body"><div class="empty" style="padding-top:0.8rem">The score shows here.</div></div><div id="side-body"></div></aside>
<div id="picker" hidden></div>
<script>
(function () {
  var $ = function (id) { return document.getElementById(id); };
  var view = null, current = null, saved = null, liveTimer = null, glossary = null, branch = null;
  // The builder: which view the middle shows (record, layout or branch), the records whose markup the panel can show, and the one it shows.
  var mode = null, parts = [], markupId = null, layoutView = null, entryTimer = null;
  // The kind of record the list shows (species, origin, history), kept for next time.
  var recordType = (function () { try { return localStorage.getItem('records.type') || 'species'; } catch (e) { return 'species'; } })();

  function el(tag, props, kids) {
    var e = document.createElement(tag);
    Object.keys(props || {}).forEach(function (k) {
      if (k.slice(0, 2) === 'on') e.addEventListener(k.slice(2), props[k]); else e[k] = props[k];
    });
    (kids || []).forEach(function (k) { if (k != null) e.appendChild(typeof k === 'string' ? document.createTextNode(k) : k); });
    return e;
  }
  function status(t) { $('status').textContent = t || ''; }
  function getJson(url) { return fetch(url).then(function (r) { if (!r.ok) return r.text().then(function (t) { throw new Error(t || r.statusText); }); return r.json(); }); }
  function post(url, body) {
    return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body) })
      .then(function (r) { if (!r.ok) return r.text().then(function (t) { throw new Error(t || r.statusText); }); return r.json(); });
  }
  function label(key) { return key.charAt(0).toUpperCase() + key.slice(1).replace(/_/g, ' '); }
  var labels = { skill_points: 'Skill points', feature_points: 'Feature budget', vision_range: 'Vision range', vision_type: 'Vision type',
    skills: 'Skill list (count)', attribute: 'Attribute (+1)', stamina: 'Stamina', mana: 'Mana', faith: 'Faith',
    attributes: 'Attribute (+1 to one of)', languages: 'Also at rank 1', language_points: 'Language points', language_list: 'Language list',
    language_list_open: 'Open beyond the list', language_list_limit: 'Beyond the list (as the book says it)', contact_kind: 'Contact is',
    starting_languages: 'Languages at rank 1', skill_list: 'Skill list', weapon_or_armor: 'Brutal weapon or heavy armor', questions: 'Questions for your DM' };
  var choiceNames = { flight_limited_half: 'limited flight, half speed', flight_limited: 'limited flight, full speed', walk: 'walk (half-speed swim and climb)' };

  // ---- the record-type selector: species, Origins, Histories ----
  function loadTypes() {
    return getJson('/api/records/types').then(function (types) {
      var sel = $('record-type');
      sel.innerHTML = '';
      types.forEach(function (t) { sel.appendChild(el('option', { value: t.type, textContent: t.label })); });
      if (!types.some(function (t) { return t.type === recordType; })) recordType = 'species';
      sel.value = recordType;
    }).catch(function () {});
  }
  $('record-type').addEventListener('change', function () {
    recordType = this.value;
    try { localStorage.setItem('records.type', recordType); } catch (e) {}
    loadList().then(function (d) {
      // Open the first of the kind picked, unless one of that kind is open already.
      if (recordType === 'species') { var s = d.species[0] && d.species[0].subspecies[0]; if (s && !(view && !view.kind)) open(s.id); }
      else if (d.records && d.records[0] && !(view && view.kind === 'background' && view.type === recordType)) openRecord(d.records[0].id);
    });
  });
  $('new-record').addEventListener('click', function () {
    var from = view && view.kind === 'background' && view.type === recordType ? view.id : null;
    if (!from) { status('Open one first: a new one starts from its values.'); return; }
    var n = prompt('Name of the new ' + (recordType === 'origin' ? 'Origin' : 'History') + ' (it starts with ' + view.form.name + '\u2019s values; its prose, questions and features start empty):');
    if (n && n.trim()) post('/api/records/new-like', { from: from, name: n }).then(function (r) { status(r.message); openRecord(r.ids[0]); }).catch(function (e) { status(e.message); });
  });

  // ---- the list: species with their subspecies, or the Origins or Histories ----
  function loadList() {
    $('new-record').hidden = recordType === 'species';
    if (recordType !== 'species') return loadRecords();
    return getJson('/api/records/species').then(function (d) {
      var ul = $('species-list');
      ul.innerHTML = '';
      if (d.problem) ul.appendChild(el('li', {}, [el('div', { className: 'empty', textContent: d.problem })]));
      loadBranches();
      loadLayouts();
      d.species.forEach(function (sp) {
        var li = el('li', {}, [el('b', { textContent: sp.name })]);
        sp.subspecies.forEach(function (s) {
          var cls = s.errors ? 'badge err' : (s.drift != null && Math.abs(s.drift) > d.tolerance ? 'badge off' : 'badge');
          li.appendChild(el('button', { className: current === s.id ? 'on' : '', title: s.id, onclick: function () { open(s.id); } },
            [el('span', { textContent: s.isDefault ? 'Default' : s.name }), s.total == null ? null : el('span', { className: cls, textContent: s.total + '' })]));
        });
        ul.appendChild(li);
      });
      return d;
    });
  }

  function loadBranches() {
    return getJson('/api/records/glossary').then(function (g) {
      glossary = g;
      var ul = $('branch-list');
      ul.innerHTML = '';
      g.branches.forEach(function (b) {
        ul.appendChild(el('li', {}, [el('button', { className: branch === b.type && !current ? 'on' : '', title: b.prefix + '\u2026 (' + b.file + ')' + ((b.names || []).length ? '\n\n' + b.names.join('\n') : '\n\nNo entries yet'), onclick: function () { openBranch(b.type); } },
          [el('span', { textContent: b.label }), el('span', { className: 'badge', textContent: b.count + '' })])]));
      });
      return g;
    });
  }
  // A new branch: a small form in the middle panel, so the two names can't be mixed up.
  $('new-branch').addEventListener('click', function () {
    current = null; branch = null; view = null; layoutView = null;
    setMode('branch');
    $('form-title').textContent = 'New glossary branch';
    status('');
    var body = $('form-body');
    body.innerHTML = '';
    var name = el('input', { placeholder: 'vision' });
    var heading = el('input', { placeholder: 'Visions' });
    var shows = el('div', { className: 'note', textContent: 'Links will read @[vision.ultravision]. The entries (like ultravision) are added after, in the branch.' });
    function plural(n) { return n ? n.charAt(0).toUpperCase() + n.slice(1).replace(/-/g, ' ') + (/s$/.test(n) ? 'es' : 's') : 'Visions'; }
    name.addEventListener('input', function () {
      var n = name.value.trim().toLowerCase().replace(/\.$/, '');
      heading.placeholder = plural(n);
      shows.textContent = 'Links will read @[' + (n || 'vision') + '.\u2026]. The entries are added after, in the branch.';
    });
    var msg = el('div', { className: 'msg' });
    body.appendChild(el('section', { className: 'card' }, [
      el('h2', {}, ['New glossary branch', el('small', { textContent: 'A kind of term, like Skills or Damage types' })]),
      el('div', { className: 'fields' }, [
        el('div', { className: 'field' }, [el('label', { textContent: 'Branch name (what links start with)' }), name]),
        el('div', { className: 'field' }, [el('label', { textContent: 'Heading in the glossary (optional)' }), heading]),
        el('div', { className: 'field wide' }, [shows])]),
      el('div', { className: 'subs' }, [msg,
        el('button', { className: 'small go', textContent: 'Make branch', onclick: function () {
          var n = name.value.trim().toLowerCase().replace(/\.$/, '');
          post('/api/records/branch/new', { name: n, label: heading.value }).then(function (r) { status(r.message); openBranch(n); })
            .catch(function (e) { msg.textContent = e.message; });
        } })])]));
    $('score-body').innerHTML = '';
    $('score-body').appendChild(el('div', { className: 'empty', style: 'padding-top:0.8rem', textContent: 'A branch is a kind of term. Its name is what links start with; its heading is what the glossary calls the group. Both can be changed later in the branch: the heading by typing over it, the branch by deleting it while it\u2019s empty and making it again.' }));
    name.focus();
  });

  // ---- one glossary branch: its entries, each with its name, symbol, colors and text ----
  function openBranch(type, keepScroll) {
    var y = $('form').scrollTop;
    current = null; branch = type; addresses = null; layoutView = null;
    try { localStorage.setItem('records.current', 'branch:' + type); } catch (e) {}
    return Promise.all([getJson('/api/records/branch?type=' + encodeURIComponent(type)), loadBranches()]).then(function (res) {
      renderBranch(res[0]);
      if (keepScroll) $('form').scrollTop = y;
      loadList();
    }).catch(function (e) { status(e.message); });
  }

  function drawLink(id, holder) {
    var frame = el('iframe', { className: 'entry-drawn', title: 'How a link to it reads' });
    holder.appendChild(frame);
    post2('/api/records/preview', { text: 'A link to it: @[' + id + '].' }).then(function (html) {
      frame.onload = function () { try { frame.contentDocument.documentElement.style.background = 'transparent'; } catch (e) {} };
      frame.srcdoc = html;
    });
  }
  function post2(url, body) {
    return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body) }).then(function (r) { return r.text(); });
  }

  function renderBranch(b) {
    setMode('branch');
    var body = $('form-body');
    body.innerHTML = '';
    view = null; saved = null;
    $('form-title').textContent = 'Glossary: ' + b.label;
    status('');
    // A new entry: its name, and whatever else the branch requires (a skill's domain, say).
    var nameBox = el('input', { placeholder: 'Name, as it reads in a sentence' });
    var needs = b.needs.map(function (f) { var x = input('new', f); return { key: f.key, field: x }; });
    var msg = el('div', { className: 'msg' });
    var upload = el('input', { type: 'file', accept: '.svg,image/svg+xml', style: 'display:none' });
    upload.addEventListener('change', function () {
      var file = upload.files[0];
      if (!file) return;
      file.text().then(function (svg) {
        return post('/api/symbol/upload', { folder: b.type, fileName: file.name.toLowerCase().replace(/[^a-z0-9.-]+/g, '-'), svg: svg });
      }).then(function (r) { status(r.message || 'Added the SVG'); openBranch(b.type, true); }).catch(function (e) { status(e.message); alert(e.message); });
      upload.value = '';
    });
    // The branch itself: its heading (editable), how its links read, and Delete for an empty branch made here.
    var headBox = el('input', { value: b.label });
    var headMsg = el('div', { className: 'msg' });
    headBox.addEventListener('change', function () {
      post('/api/records/branch/label', { type: b.type, label: headBox.value }).then(function (r) { status(r.message); headMsg.textContent = ''; $('form-title').textContent = 'Glossary: ' + headBox.value.trim(); loadBranches(); })
        .catch(function (e) { headMsg.textContent = e.message; });
    });
    body.appendChild(el('section', { className: 'card' }, [
      el('h2', {}, ['Branch ' + b.type, el('span', { className: 'head-tools' }, [el('small', { textContent: 'Links read @[' + b.prefix + '\u2026] \u00b7 ' + b.file }),
        b.madeHere ? el('button', { className: 'small danger', textContent: 'Delete branch', title: 'Only while it has no entries', onclick: function () {
          if (!confirm('Delete the ' + b.type + ' branch? Only possible while it has no entries.')) return;
          post('/api/records/branch/delete', { type: b.type }).then(function (r) { status(r.message); branch = null; $('form-body').innerHTML = ''; $('form-title').textContent = 'Pick a species or a branch'; loadBranches(); })
            .catch(function (e) { alert(e.message); });
        } }) : null])]),
      el('div', { className: 'fields' }, [el('div', { className: 'field wide' }, [el('label', { textContent: 'Heading in the glossary' }), headBox, headMsg])])]));
    body.appendChild(el('section', { className: 'card' }, [
      el('h2', {}, ['New entry in ' + b.label, el('small', { textContent: 'Linked as @[' + b.prefix + '\u2026] \u00b7 ' + b.folder + '/' })]),
      el('div', { className: 'fields' }, [el('div', { className: 'field wide' }, [el('label', { textContent: 'Name' }), nameBox])].concat(needs.map(function (n) { return n.field; }))),
      el('div', { className: 'subs' }, [msg,
        el('button', { className: 'small go', textContent: 'Add entry', onclick: function () {
          var values = {};
          needs.forEach(function (n) { var c = n.field.querySelector('[data-key]'); values[n.key] = c ? c.value : ''; });
          post('/api/records/entry/new', { type: b.type, name: nameBox.value, values: values })
            .then(function (r) { status(r.message); openBranch(b.type, true); })
            .catch(function (e) { msg.textContent = e.message; });
        } }),
        el('button', { className: 'small', textContent: 'Add an SVG\u2026', title: 'Put a new SVG in symbols/' + b.type + '/, to pick as an entry\u2019s symbol', onclick: function () { upload.click(); } }),
        upload])]));
    // The inputs in the new entry form aren't saved one by one.
    needs.forEach(function (n) { var c = n.field.querySelector('[data-key]'); if (c) { c.removeAttribute('data-rec'); c.replaceWith(c.cloneNode(true)); } });
    if (!b.entries.length) body.appendChild(el('div', { className: 'empty', textContent: 'No entries yet.' }));
    b.entries.forEach(function (form) {
      var drawn = el('div', { style: 'padding: 0 0.9rem 0.6rem' });
      body.appendChild(el('section', { className: 'card' }, [
        el('h2', {}, [form.name, el('span', { className: 'head-tools' }, [el('small', { textContent: form.id + ' \u00b7 ' + form.file }),
          el('button', { className: 'small danger', textContent: 'Delete', onclick: function () {
            if (confirm('Delete ' + form.name + ' (' + form.id + ')? Only possible when nothing links to it.'))
              post('/api/records/entry/delete', { id: form.id }).then(function (r) { status(r.message); openBranch(b.type, true); }).catch(function (e) { alert(e.message); });
          } })])]),
        fields(form), drawn]));
      drawLink(form.id, drawn);
      body.lastChild.querySelectorAll('[data-key]').forEach(function (x) { x.onSaved = function () { drawn.innerHTML = ''; drawLink(form.id, drawn); }; });
    });
    var sb = $('score-body');
    sb.innerHTML = '';
    sb.appendChild(el('div', { className: 'empty', style: 'padding-top:0.8rem', textContent: b.entries.length + ' entr' + (b.entries.length === 1 ? 'y' : 'ies') + ' in ' + b.label +
      '. Link one from a description by typing @ and its name. Each change saves when you leave the box; a change to the name or symbol shows in every link.' }));
  }

  function loadRecords() {
    return getJson('/api/records/list?type=' + encodeURIComponent(recordType)).then(function (d) {
      var ul = $('species-list');
      ul.innerHTML = '';
      if (d.problem) ul.appendChild(el('li', {}, [el('div', { className: 'empty', textContent: d.problem })]));
      loadBranches();
      loadLayouts();
      var li = el('li', {}, [el('b', { textContent: d.label + (d.target != null ? ' \u00b7 budget ' + d.target : '') })]);
      d.records.forEach(function (r) {
        var cls = r.errors ? 'badge err' : (r.drift != null && Math.abs(r.drift) > d.tolerance ? 'badge off' : 'badge');
        li.appendChild(el('button', { className: current === r.id ? 'on' : '', title: r.id, onclick: function () { openRecord(r.id); } },
          [el('span', { textContent: r.name }), r.total == null ? null : el('span', { className: cls, textContent: r.total + '' })]));
      });
      if (!d.records.length) li.appendChild(el('div', { className: 'empty', textContent: 'None yet.' }));
      ul.appendChild(li);
      return d;
    });
  }

  // ---- one Origin or History: its values, its features, its score (Matt, 2026-12-28) ----
  function openRecord(id, keepScroll) {
    var y = $('score').scrollTop;
    current = id; branch = null; addresses = null; layoutView = null;
    try { localStorage.setItem('records.current', id); } catch (e) {}
    return getJson('/api/records/record?id=' + encodeURIComponent(id)).then(function (v) {
      v.kind = 'background'; v.id = v.form.id; v.type = v.form.type;
      if (recordType !== v.type) { recordType = v.type; $('record-type').value = v.type; try { localStorage.setItem('records.type', v.type); } catch (e) {} }
      view = v;
      renderRecord();
      if (keepScroll) $('score').scrollTop = y;
      loadList();
    }).catch(function (e) { status(e.message); });
  }
  /** Opens the record that's open again, from the files: a subspecies, or an Origin or History. */
  function reopen() { return view && view.kind === 'background' ? openRecord(current, true) : open(current, true); }

  function renderRecord() {
    var v = view;
    setMode('record');
    var body = $('side-body');
    var kind = v.type === 'origin' ? 'Origin' : 'History';
    $('form-title').textContent = kind + ': ' + v.form.name;
    status(v.problem || '');
    body.appendChild(el('section', { className: 'card' }, [
      el('h2', {}, [v.form.name, el('span', { className: 'head-tools' }, [el('small', { textContent: kind + ' \u00b7 ' + v.form.file }),
        el('button', { className: 'small danger', textContent: 'Delete', title: 'Delete this ' + kind + ' and its features', onclick: function () {
          if (!confirm('Delete the ' + kind + ' ' + v.form.name + ' and its ' + v.features.length + ' feature(s)? Their files go too.')) return;
          post('/api/records/delete-record', { id: v.id }).then(function (r) {
            status(r.message); current = null; view = null;
            loadList().then(function (d) { if (d.records && d.records[0]) openRecord(d.records[0].id); else { setMode('record'); $('form-title').textContent = 'None yet'; } });
          }).catch(function (e) { status(e.message); });
        } })])]),
      fields(v.form)].concat(featureList('Features', v.id, v.features, null))));
    saved = v.score;
    drawScore(v.score, false);
    loadParts(true).then(function () { drawEntry(true); });
  }

  // ---- one subspecies: its species stub, its own stub, their features ----
  function open(id, keepScroll) {
    var y = $('score').scrollTop;
    if (recordType !== 'species') { recordType = 'species'; $('record-type').value = 'species'; try { localStorage.setItem('records.type', 'species'); } catch (e) {} }
    current = id; branch = null; addresses = null; layoutView = null;
    try { localStorage.setItem('records.current', id); } catch (e) {}
    return getJson('/api/records/view?sub=' + encodeURIComponent(id)).then(function (v) {
      view = v;
      render();
      if (keepScroll) $('score').scrollTop = y;
      loadList();
    }).catch(function (e) { status(e.message); });
  }

  function input(rec, f) {
    var box;
    if (f.type === 'choice') {
      box = el('select', {}, f.values.map(function (x) { return el('option', { value: x, textContent: choiceNames[x] || x, selected: x === f.value }); }));
      if (!f.required) box.insertBefore(el('option', { value: '', textContent: '(none)', selected: !f.value }), box.firstChild);
    } else if (f.type === 'ref') {
      box = el('select', {}, f.options.map(function (o) { return el('option', { value: o.id, textContent: o.name, selected: o.id === f.value }); }));
      if (!f.required) box.insertBefore(el('option', { value: '', textContent: '(none)', selected: !f.value }), box.firstChild);
    } else if (f.type === 'symbol' || f.type === 'preset') {
      var opts = f.type === 'symbol' ? (glossary ? glossary.symbols : []) : (glossary ? glossary.styles : []);
      box = el('select', {}, [el('option', { value: '', textContent: f.type === 'symbol' ? '(no symbol)' : '(default)' })].concat(
        opts.map(function (x) { return el('option', { value: x, textContent: x, selected: x === f.value }); })));
      if (f.value && opts.indexOf(f.value) < 0) box.appendChild(el('option', { value: f.value, textContent: f.value, selected: true }));
    } else if (f.type === 'color') {
      // An entry with a domain takes that domain's color (Matt, 2026-12-24): the box stays empty and
      // the swatch shows the domain's color; typing a color here overrides it for this entry only.
      var fromDomain = function () {
        var d = document.querySelector('[data-rec="' + rec + '"][data-key="domain"]');
        return d && glossary && glossary.domainColors ? glossary.domainColors[d.value] || null : null;
      };
      box = el('input', { value: f.value || '', placeholder: '#b0442c' });
      var row = el('div', { className: 'color-row' }, [box]);
      // The shared picker (plain colors here: a record keeps #rrggbb); its swatch shows the domain's color when the box is empty.
      var cpick = window.ColorPick ? window.ColorPick.enhance(box, { alpha: false, palette: false }) : null;
      var sw = cpick ? cpick.firstChild : el('span', { className: 'swatch' });
      if (!cpick) row.insertBefore(sw, box);
      var paint = function () {
        var own = /^#([0-9a-f]{3}|[0-9a-f]{6})$/i.test(box.value.trim()) ? box.value.trim() : null;
        var dc = f.key === 'color' ? fromDomain() : null;
        sw.style.background = own || dc || 'transparent';
        box.placeholder = dc && f.key === 'color' ? 'from its domain' : '#b0442c';
        (cpick || sw).title = (own ? 'Its own color' : dc ? 'Its domain\u2019s color' : 'The text color') + ': click to pick';
      };
      box.addEventListener('input', paint);
      setTimeout(function () {
        paint();
        var d = document.querySelector('[data-rec="' + rec + '"][data-key="domain"]');
        if (d) d.addEventListener('change', paint);
      }, 0);
      box.dataset.rec = rec; box.dataset.key = f.key; box.dataset.saved = f.value || '';
      var cmsg = el('div', { className: 'msg' });
      box.addEventListener('input', live);
      box.addEventListener('change', function () { save(box, cmsg); });
      return el('div', { className: 'field' }, [el('label', { textContent: labels[f.key] || label(f.key), title: f.note || '' }), row, cmsg]);
    } else if (f.type === 'refs') {
      // A list (an Origin's languages, a History's skill list): a tick for each record it can name.
      // The ticked ones' IDs sit in a hidden box, so the score and the entry follow them as you tick,
      // and the list saves at each tick. A language field offers only languages.
      var hidden = el('input', { type: 'hidden', value: f.value || '' });
      var chosen = function () { return hidden.value.split(',').map(function (x) { return x.trim(); }).filter(Boolean); };
      var options = /language/.test(f.key) ? f.options.filter(function (o) { return o.group === 'language'; }) : f.options;
      var grid = el('div', { className: 'ticks' });
      var lastGroup;
      options.forEach(function (o) {
        var g = o.group === 'language' ? 'Languages' : null;
        if (options.some(function (x) { return x.group === 'language'; }) && options.some(function (x) { return x.group !== 'language'; }) && g !== lastGroup && g) grid.appendChild(el('div', { className: 'group', textContent: g }));
        lastGroup = g;
        var tick = el('input', { type: 'checkbox', checked: chosen().indexOf(o.id) >= 0 });
        tick.addEventListener('change', function () {
          var now = chosen().filter(function (x) { return x !== o.id; });
          if (tick.checked) now.push(o.id);
          hidden.value = now.join(', ');
          live();
          save(hidden, rmsg);
        });
        grid.appendChild(el('label', { title: o.id }, [tick, o.name]));
      });
      hidden.dataset.rec = rec; hidden.dataset.key = f.key; hidden.dataset.saved = f.value || '';
      var rmsg = el('div', { className: 'msg' });
      return el('div', { className: 'field wide' }, [el('label', { textContent: labels[f.key] || label(f.key), title: f.note || '' }), hidden, grid, rmsg]);
    } else if (f.type === 'text' || f.type === 'markup') {
      box = el('textarea', { value: f.value || '', rows: f.type === 'markup' ? 4 : 2, placeholder: f.type === 'markup' ? 'Prose for the book; type @ to link a term' : '' });
      if (f.type === 'markup') withLinks(box, null, null);
    } else {
      box = el('input', { value: f.value || '', type: 'text', inputMode: f.type === 'int' ? 'numeric' : 'text' });
    }
    box.dataset.rec = rec; box.dataset.key = f.key; box.dataset.saved = f.value || '';
    var msg = el('div', { className: 'msg' });
    box.addEventListener('input', live);
    box.addEventListener('change', function () { save(box, msg); });
    var wide = f.type === 'text' || f.type === 'markup' || f.key === 'name';
    return el('div', { className: 'field' + (wide ? ' wide' : '') }, [el('label', { textContent: labels[f.key] || label(f.key), title: f.note || '' }), box, msg]);
  }

  function fields(form) {
    return el('div', { className: 'fields' }, form.fields.map(function (f) { return input(form.id, f); }));
  }

  function save(box, msg) {
    var value = box.value.trim();
    if (value === box.dataset.saved) return;
    status('Saving\u2026');
    post('/api/records/set', { id: box.dataset.rec, key: box.dataset.key, value: value }).then(function (r) {
      box.dataset.saved = value; box.classList.remove('bad'); msg.textContent = '';
      status(r.message);
      if (box.onSaved) box.onSaved();
      if (!current) return loadBranches();
      drawEntry(true);
      return refreshScore().then(loadList);
    }).catch(function (e) { box.classList.add('bad'); msg.textContent = e.message; status('Not saved'); });
  }

  function featureBox(f, inSpecies) {
    var name = el('input', { value: f.name, placeholder: 'Name' });
    var pts = el('input', { value: f.points || '', inputMode: 'numeric', placeholder: 'Value', title: 'Value, typed in by hand' });
    var text = el('textarea', { value: f.text || '', placeholder: 'Description: the rules text' });
    [[name, 'name'], [pts, 'points'], [text, 'text']].forEach(function (p) {
      p[0].dataset.rec = f.id; p[0].dataset.key = p[1]; p[0].dataset.saved = (p[1] === 'name' ? f.name : p[1] === 'points' ? f.points : f.text) || '';
    });
    var msg = el('div', { className: 'msg' });
    [name, pts, text].forEach(function (b) { b.addEventListener('input', live); b.addEventListener('change', function () { save(b, msg); }); });
    var other = inSpecies == null ? null : inSpecies ? view.subspecies.id : view.species.id;
    withLinks(text, null, null);
    return el('div', { className: 'feature' }, [
      name, pts, text,
      el('div', { className: 'tools' }, [msg,
        el('button', { className: 'small', textContent: '\u2191', title: 'Move up', onclick: function () { act('/api/records/feature/reorder', { id: f.id, by: '-1' }); } }),
        el('button', { className: 'small', textContent: '\u2193', title: 'Move down', onclick: function () { act('/api/records/feature/reorder', { id: f.id, by: '1' }); } }),
        other == null ? null : el('button', { className: 'small', textContent: inSpecies ? 'Move to subspecies' : 'Move to species',
          title: inSpecies ? 'Make it part of this subspecies (' + view.subspecies.name + ')' : 'Make it part of the species, shared by every subspecies',
          onclick: function () { act('/api/records/feature/move', { id: f.id, owner: other }); } }),
        el('button', { className: 'small danger', textContent: 'Delete', onclick: function () {
          if (confirm('Delete the feature ' + f.name + '? Its file goes too.')) act('/api/records/feature/delete', { id: f.id });
        } })])]);
  }

  // Features being written but not added yet. They're kept here (and in the window's storage), so
  // adding one feature, or redrawing the page, never throws away another that's still open.
  var drafts = (function () { try { return JSON.parse(localStorage.getItem('records.drafts') || '[]'); } catch (e) { return []; } })();
  function keepDrafts() { try { localStorage.setItem('records.drafts', JSON.stringify(drafts)); } catch (e) {} }
  function dropDraft(d) { drafts = drafts.filter(function (x) { return x !== d; }); keepDrafts(); }

  function newFeatureBox(owner, holder, draft) {
    var fresh = !draft;
    if (fresh) { draft = { owner: owner, name: '', points: '', text: '' }; drafts.push(draft); keepDrafts(); }
    var name = el('input', { placeholder: 'Name', value: draft.name });
    var pts = el('input', { inputMode: 'numeric', placeholder: 'Value', title: 'Value, typed in by hand', value: draft.points });
    var text = el('textarea', { placeholder: 'Description: the rules text', value: draft.text });
    [[name, 'name'], [pts, 'points'], [text, 'text']].forEach(function (p) {
      p[0].addEventListener('input', function () { draft[p[1]] = p[0].value; keepDrafts(); });
    });
    var msg = el('div', { className: 'msg', textContent: fresh ? '' : 'Not added yet.' });
    withLinks(text, null, null);
    var box = el('div', { className: 'feature new' }, [name, pts, text, el('div', { className: 'tools' }, [msg,
      el('button', { className: 'small', textContent: 'Cancel', onclick: function () {
        if ((name.value.trim() || text.value.trim()) && !confirm('Throw away this unsaved feature?')) return;
        dropDraft(draft); box.remove();
      } }),
      el('button', { className: 'small go', textContent: 'Add feature', onclick: function () {
        if (!name.value.trim()) { msg.textContent = 'A feature needs a name.'; name.focus(); return; }
        post('/api/records/feature/new', { owner: owner, name: name.value, points: pts.value, text: text.value })
          .then(function (r) { dropDraft(draft); status(r.message); reopen(); })
          .catch(function (e) { msg.textContent = e.message; });
      } })])]);
    holder.appendChild(box);
    if (fresh) name.focus();
  }

  function act(url, body) {
    status('Saving\u2026');
    return post(url, body).then(function (r) { status(r.message); return reopen(); }).catch(function (e) { status(e.message); });
  }

  // ---- links in a description: the @ picker, and the description drawn with its symbols ----
  var addresses = null;
  function loadAddresses() { return addresses ? Promise.resolve(addresses) : getJson('/api/addresses').then(function (a) { addresses = a.filter(function (x) { return x.kind !== 'heading' && x.kind !== 'alias'; }); return addresses; }); }
  var pick = { box: null, at: 0, items: [], on: 0 };
  function closePicker() { $('picker').hidden = true; pick.box = null; }
  function picker(box) {
    var before = box.value.slice(0, box.selectionStart);
    var m = /@[\[{]?([A-Za-z0-9._-]*)$/.exec(before);
    if (!m) { closePicker(); return; }
    loadAddresses().then(function (all) {
      var q = m[1].toLowerCase();
      var hits = all.filter(function (a) { return !q || a.address.toLowerCase().indexOf(q) >= 0 || a.name.toLowerCase().indexOf(q) >= 0; })
        .sort(function (a, b) { return (a.address.toLowerCase().indexOf(q) === 0 ? 0 : 1) - (b.address.toLowerCase().indexOf(q) === 0 ? 0 : 1); }).slice(0, 12);
      if (!hits.length) { closePicker(); return; }
      pick = { box: box, at: m.index, items: hits, on: 0 };
      var p = $('picker'); p.innerHTML = '';
      hits.forEach(function (h, i) {
        p.appendChild(el('div', { className: i === 0 ? 'on' : '', onmousedown: function (ev) { ev.preventDefault(); choose(i); } },
          [el('span', { textContent: h.name }), el('small', { textContent: h.address })]));
      });
      var r = box.getBoundingClientRect();
      p.style.left = Math.max(4, Math.min(r.left, window.innerWidth - 300)) + 'px';
      p.style.top = Math.min(r.bottom + 2, window.innerHeight - 120) + 'px';
      p.hidden = false;
    });
  }
  function choose(i) {
    var box = pick.box, h = pick.items[i];
    if (!box || !h) return;
    var end = box.selectionStart, rest = box.value.slice(end);
    // A closing bracket the writer already typed is replaced, not doubled.
    if (/^[\]}]/.test(rest)) rest = rest.slice(1);
    var link = '@[' + h.address + ']';
    box.value = box.value.slice(0, pick.at) + link + rest;
    box.selectionStart = box.selectionEnd = pick.at + link.length;
    closePicker();
    box.dispatchEvent(new Event('input'));
    box.focus();
  }
  // With a holder, the text is drawn under the box as it reads (a glossary entry); without one, the
  // box only gets the @ picker, and the entry in the middle shows it as it prints.
  function withLinks(box, holder, nameBox) {
    var frame = null, timer = null;
    if (holder) {
      frame = el('iframe', { className: 'drawn', title: 'The description as it reads' });
      holder.appendChild(frame);
      holder.appendChild(el('div', { className: 'hint', textContent: 'Drawn as it reads, under its name. Type @ to link a term. A term that doesn\u2019t exist shows in red; a section link still to come, like @{advice.near-stone}near stone{}, is underlined in orange.' }));
    }
    function draw() {
      if (!frame) return;
      fetch('/api/records/preview', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify({ text: box.value, name: nameBox ? nameBox.value : '' }) })
        .then(function (r) { return r.text(); }).then(function (html) {
          frame.onload = function () {
            try { var d = frame.contentDocument; d.documentElement.style.background = 'transparent'; frame.style.height = Math.max(40, d.documentElement.scrollHeight + 4) + 'px'; } catch (e) {}
          };
          frame.srcdoc = html;
        }).catch(function () {});
    }
    box.addEventListener('input', function () { picker(box); clearTimeout(timer); timer = setTimeout(draw, 300); });
    if (nameBox) nameBox.addEventListener('input', function () { clearTimeout(timer); timer = setTimeout(draw, 300); });
    box.addEventListener('click', function () { picker(box); });
    box.addEventListener('blur', function () { setTimeout(function () { if (pick.box === box) closePicker(); }, 150); });
    box.addEventListener('keydown', function (ev) {
      if ($('picker').hidden || pick.box !== box) return;
      var p = $('picker');
      if (ev.key === 'ArrowDown' || ev.key === 'ArrowUp') {
        ev.preventDefault();
        pick.on = (pick.on + (ev.key === 'ArrowDown' ? 1 : -1) + pick.items.length) % pick.items.length;
        [].forEach.call(p.children, function (c, i) { c.className = i === pick.on ? 'on' : ''; });
      } else if (ev.key === 'Enter' || ev.key === 'Tab') { ev.preventDefault(); choose(pick.on); }
      else if (ev.key === 'Escape') { ev.preventDefault(); closePicker(); }
    });
    draw();
  }

  function featureList(title, owner, list, inSpecies) {
    var holder = el('div');
    list.forEach(function (f) { holder.appendChild(featureBox(f, inSpecies)); });
    drafts.filter(function (d) { return d.owner === owner; }).forEach(function (d) { newFeatureBox(owner, holder, d); });
    var sum = list.reduce(function (n, f) { return n + (parseInt(f.points, 10) || 0); }, 0);
    return [el('h3', {}, [title + (list.length ? ' (' + sum + ')' : ''),
      el('button', { className: 'small', textContent: 'Add feature', onclick: function () { newFeatureBox(owner, holder); } })]),
      list.length ? null : el('div', { className: 'empty', textContent: 'No features here yet.' }), holder];
  }

  function render() {
    var v = view;
    setMode('record');
    var body = $('side-body');
    $('form-title').textContent = v.species.name + (v.isDefault ? '' : ': ' + v.subspecies.name);
    status(v.problem || '');
    body.appendChild(el('section', { className: 'card' }, [
      el('h2', {}, [v.species.name, el('small', { textContent: 'Species: the same for every subspecies \u00b7 ' + v.species.file })]),
      fields(v.species)].concat(featureList('Features in the species', v.species.id, v.speciesFeatures, true))));
    body.appendChild(el('section', { className: 'card sub' }, [
      el('h2', {}, [(v.isDefault ? 'Default subspecies' : 'Subspecies: ' + v.subspecies.name),
        el('small', { textContent: (v.isDefault ? 'The standard ' + v.species.name + '; another subspecies replaces this part \u00b7 ' : 'Replaces the default \u00b7 ') + v.subspecies.file })]),
      fields(v.subspecies)].concat(featureList('Features in the subspecies', v.subspecies.id, v.subspeciesFeatures, false))));
    var subs = el('div', { className: 'subs' });
    body.appendChild(el('section', { className: 'card' }, [el('h2', {}, ['Subspecies of ' + v.species.name]), subs]));
    getJson('/api/records/species').then(function (d) {
      var sp = d.species.filter(function (s) { return s.id === v.species.id; })[0];
      (sp ? sp.subspecies : []).forEach(function (s) {
        subs.appendChild(el('button', { className: 'small' + (s.id === current ? ' go' : ''), textContent: (s.isDefault ? 'Default' : s.name) + (s.total == null ? '' : ' \u00b7 ' + s.total),
          onclick: function () { open(s.id); } }));
      });
      subs.appendChild(el('button', { className: 'small', textContent: 'New subspecies\u2026', onclick: function () {
        var n = prompt('Name of the new ' + v.species.name + ' subspecies (it starts with the default\u2019s values):');
        if (n && n.trim()) post('/api/records/subspecies/new', { species: v.species.id, name: n }).then(function (r) { status(r.message); open(r.ids[0]); }).catch(function (e) { status(e.message); });
      } }));
    });
    saved = v.score;
    drawScore(v.score, false);
    loadParts(true).then(function () { drawEntry(true); });
  }

  // ---- the score: saved values, or drafts as you type ----
  function overlay() {
    var o = {}, any = false;
    document.querySelectorAll('[data-rec]').forEach(function (b) {
      if (b.value.trim() === b.dataset.saved) return;
      (o[b.dataset.rec] = o[b.dataset.rec] || {})[b.dataset.key] = b.value.trim();
      any = true;
    });
    return any ? o : null;
  }
  function live() {
    if (!current) return;
    drawEntry();
    clearTimeout(liveTimer);
    liveTimer = setTimeout(function () {
      var o = overlay();
      if (!o) { drawScore(saved, false); return; }
      post('/api/records/score', { sub: current, overlay: o }).then(function (c) { drawScore(c, true); }).catch(function () {});
    }, 120);
  }
  function refreshScore() {
    return post('/api/records/score', { sub: current }).then(function (c) { saved = c; var o = overlay(); if (o) live(); else drawScore(c, false); });
  }

  function drawScore(c, draft) {
    var b = $('score-body');
    b.innerHTML = '';
    if (!c) { b.appendChild(el('div', { className: 'empty', style: 'padding-top:0.8rem', textContent: view && view.problem || 'No score.' })); return; }
    var off = Math.abs(c.drift) > c.tolerance;
    b.appendChild(el('div', { className: 'total' + (off ? ' off' : '') }, [el('b', { textContent: c.total + '' }), el('span', { textContent: 'of ' + c.target + (c.drift ? ' (' + (c.drift > 0 ? '+' : '') + c.drift + ')' : '') })]));
    b.appendChild(el('div', { className: 'split', textContent: c.kind === 'background'
      ? 'Grants ' + c.stats + ' \u00b7 features ' + c.featurePoints + ' \u00b7 every ' + (c.type === 'origin' ? 'Origin' : 'History') + ' aims for ' + c.target
      : 'Stats ' + c.stats + ' \u00b7 features ' + (c.usesBudget ? c.budget + ' (budget, none entered yet)' : c.featurePoints + ' of a budget of ' + c.budget) }));
    if (draft) b.appendChild(el('div', { className: 'draft', textContent: 'Showing what you\u2019re typing; it saves when you leave the field.' }));
    var t = el('table');
    t.appendChild(el('tr', { className: 'head' }, [el('td', { textContent: c.kind === 'background' ? 'Grants' : 'Stats', colSpan: 2 }), el('td', { textContent: c.stats + '' })]));
    var before = {};
    (saved && saved.lines || []).forEach(function (l) { before[l.label] = l.points; });
    c.lines.forEach(function (l) {
      t.appendChild(el('tr', { className: draft && before[l.label] !== l.points ? 'changed' : '', title: l.rule }, [el('td', { textContent: l.label }), el('td', { className: 'v', textContent: l.value }), el('td', { textContent: l.points + '' })]));
    });
    t.appendChild(el('tr', { className: 'head' }, [el('td', { textContent: 'Features', colSpan: 2 }), el('td', { textContent: (c.usesBudget ? c.budget : c.featurePoints) + '' })]));
    if (c.usesBudget) t.appendChild(el('tr', {}, [el('td', { textContent: 'Budget', colSpan: 2 }), el('td', { textContent: c.budget + '' })]));
    c.features.forEach(function (f) {
      t.appendChild(el('tr', {}, [el('td', { textContent: f.name }), el('td', { className: 'v', textContent: c.kind === 'background' ? '' : f.inSpecies ? 'species' : 'subspecies' }), el('td', { textContent: f.points + '' })]));
    });
    var det = el('details', { open: scoreOpen() }, [el('summary', { textContent: 'Breakdown' }), t]);
    det.addEventListener('toggle', function () { try { localStorage.setItem('records.scoreOpen', det.open ? '1' : '0'); } catch (e) {} });
    b.appendChild(det);
    if (c.problems.length) b.appendChild(el('ul', { className: 'problems' }, c.problems.map(function (p) { return el('li', { className: p.severity, textContent: p.message }); })));
  }

  function scoreOpen() { try { return localStorage.getItem('records.scoreOpen') !== '0'; } catch (e) { return true; } }

  // ---- the builder: the entry as it prints, and the markup it's drawn from ----
  function setMode(m) {
    mode = m;
    $('stage').hidden = m === 'branch';
    if (m !== 'branch') $('form-body').innerHTML = '';
    $('side-body').innerHTML = '';
    if (m !== 'record') $('score-body').innerHTML = '';
    $('side-title').textContent = m === 'record' ? 'Fields and score' : m === 'layout' ? 'What the layout can use' : 'Score';
    $('markup-msg').textContent = '';
  }

  /** The record whose entry the middle draws: an Origin or History itself, or a subspecies' species. */
  function entryId() { return view.kind === 'background' ? view.id : view.species.id; }
  // The entry drawn in the middle: the record's species (or the layout's example), with whatever is
  // typed and not saved yet, in the fields and in the markup.
  function drawEntry(now) {
    clearTimeout(entryTimer);
    entryTimer = setTimeout(function () {
      var id = mode === 'layout' ? layoutView && layoutView.example : mode === 'record' && view ? entryId() : null;
      if (!id) { if (mode === 'layout') paint('<p style="font: 14px system-ui; color: #6b5d3d; padding: 1rem">There\u2019s no record of this type yet to show the layout with.</p>'); return; }
      var mk = $('markup'), body = { id: id, values: mode === 'record' ? overlay() : null };
      if (mode === 'layout') {
        body.layouts = {}; body.layouts[layoutView.type] = mk.value;
        // The example is shown with the layout, even if it has markup of its own.
        body.markups = {}; body.markups[id] = mk.value;
      } else if (markupId && mk.value !== mk.dataset.saved) { body.markups = {}; body.markups[markupId] = mk.value; }
      post2('/api/records/entry', body).then(paint).catch(function () {});
    }, now ? 0 : 250);
  }
  function paint(html) {
    var f = $('preview'), y = 0;
    try { y = f.contentWindow.scrollY || 0; } catch (e) {}
    f.onload = function () { try { f.contentWindow.scrollTo(0, y); } catch (e) {} };
    f.srcdoc = html;
  }

  // The records the entry draws (the species, its subspecies, their features), any of whose markup the panel shows.
  function loadParts(keep) {
    if (!view) return Promise.resolve();
    return getJson('/api/records/markup?id=' + encodeURIComponent(entryId())).then(function (list) {
      parts = list;
      if (!(keep && list.some(function (p) { return p.id === markupId; }))) markupId = list.length ? list[0].id : null;
      $('markup-label').textContent = 'Markup of';
      var pick = $('markup-pick');
      pick.innerHTML = '';
      list.forEach(function (p) {
        pick.appendChild(el('option', { value: p.id, selected: p.id === markupId, textContent: p.name + ' \u00b7 ' + p.type + (p.own ? ' (its own markup)' : '') }));
      });
      showMarkup();
    });
  }
  function showMarkup() {
    var p = parts.filter(function (x) { return x.id === markupId; })[0], mk = $('markup');
    $('markup-layout').hidden = false;
    $('markup-revert').textContent = 'Revert to the layout';
    if (!p) { mk.value = ''; mk.dataset.saved = ''; mk.disabled = true; return; }
    mk.disabled = false;
    mk.value = p.text; mk.dataset.saved = p.text;
    var state = $('markup-state');
    state.className = p.own ? 'own' : '';
    state.textContent = p.own ? 'Its own markup \u00b7 ' + p.file : 'Follows the ' + p.type + ' layout';
    state.title = p.own ? 'Changes to the ' + p.type + ' layout don\u2019t reach it until it\u2019s reverted' : 'Type here to adjust it for this record alone';
    $('markup-layout').textContent = 'Edit the ' + p.type + ' layout';
    $('markup-revert').disabled = !p.own;
  }
  $('markup-pick').addEventListener('change', function () {
    if (mode === 'layout') { layoutView.example = this.value; drawEntry(true); return; }
    markupId = this.value; showMarkup(); drawEntry(true);
  });
  $('markup').addEventListener('input', function () {
    $('markup-state').textContent = 'Not saved yet: it saves when you leave the box';
    drawEntry();
  });
  $('markup').addEventListener('blur', function () {
    var mk = $('markup');
    if (mk.disabled || mk.value === mk.dataset.saved) return;
    var text = mk.value;
    if (mode === 'layout') {
      status('Saving\u2026');
      post('/api/records/layout', { type: layoutView.type, text: text }).then(function (r) { status(r.message); $('markup-msg').textContent = ''; openLayout(layoutView.type); })
        .catch(function (e) { $('markup-msg').textContent = e.message; status('Not saved'); });
      return;
    }
    if (mode !== 'record' || !markupId) return;
    status('Saving\u2026');
    post('/api/records/markup', { id: markupId, text: text }).then(function (r) { status(r.message); $('markup-msg').textContent = ''; return loadParts(true); })
      .then(function () { drawEntry(true); })
      .catch(function (e) { $('markup-msg').textContent = e.message; status('Not saved'); });
  });
  $('markup-revert').addEventListener('click', function () {
    if (mode === 'layout') {
      if (!confirm('Throw away the saved ' + layoutView.type + ' layout and go back to the built-in one? Records with their own markup keep it.')) return;
      post('/api/records/layout/reset', { type: layoutView.type }).then(function (r) { status(r.message); openLayout(layoutView.type); }).catch(function (e) { status(e.message); });
      return;
    }
    var p = parts.filter(function (x) { return x.id === markupId; })[0];
    if (!p || !confirm('Throw away ' + p.name + '\u2019s own markup? It follows the ' + p.type + ' layout again, values and all.')) return;
    post('/api/records/markup/revert', { id: p.id }).then(function (r) { status(r.message); return loadParts(true); })
      .then(function () { drawEntry(true); loadLayouts(); }).catch(function (e) { status(e.message); });
  });
  $('markup-layout').addEventListener('click', function () {
    var p = parts.filter(function (x) { return x.id === markupId; })[0];
    if (p) openLayout(p.type);
  });

  // ---- the layouts: one per record type, shown with its first record ----
  function loadLayouts() {
    return getJson('/api/records/layouts').then(function (list) {
      var ul = $('layout-list');
      ul.innerHTML = '';
      list.forEach(function (l) {
        ul.appendChild(el('li', {}, [el('button', { className: mode === 'layout' && layoutView && layoutView.type === l.type ? 'on' : '',
          title: (l.saved ? 'Saved in layouts/' + l.type + '.layout' : 'The built-in layout, until you change it') + (l.adjusted ? '; ' + l.adjusted + ' with markup of their own' : ''),
          onclick: function () { openLayout(l.type); } },
          [el('span', { textContent: l.label }), l.adjusted ? el('span', { className: 'badge off', textContent: l.adjusted + ' own' }) : null])]));
      });
    }).catch(function () {});
  }

  function openLayout(type) {
    return getJson('/api/records/layout?type=' + encodeURIComponent(type)).then(function (L) {
      var example = layoutView && layoutView.type === type && L.examples.some(function (x) { return x.id === layoutView.example; }) ? layoutView.example : (L.examples[0] || {}).id;
      current = null; branch = null; view = null;
      layoutView = { type: type, example: example };
      try { localStorage.setItem('records.current', 'layout:' + type); } catch (e) {}
      setMode('layout');
      $('form-title').textContent = 'Layout: ' + L.label;
      status('');
      $('markup-label').textContent = 'Shown with';
      var pick = $('markup-pick');
      pick.innerHTML = '';
      L.examples.forEach(function (x, i) { pick.appendChild(el('option', { value: x.id, selected: x.id === example, textContent: x.name + (i === 0 ? ' (the first)' : '') })); });
      var mk = $('markup');
      mk.disabled = false; mk.value = L.text; mk.dataset.saved = L.text;
      var state = $('markup-state');
      state.className = '';
      state.textContent = L.saved ? 'Every ' + type + ' follows it \u00b7 ' + L.file : 'Built in: saved to ' + L.file + ' once you change it';
      state.title = '';
      $('markup-layout').hidden = true;
      $('markup-revert').textContent = 'Back to the built-in layout';
      $('markup-revert').disabled = !L.saved;
      renderLayoutSide(L);
      drawEntry(true);
      loadLayouts();
      loadList();
    }).catch(function (e) { status(e.message); });
  }

  function insertAt(text) {
    var t = $('markup'), a = t.selectionStart, b = t.selectionEnd;
    t.value = t.value.slice(0, a) + text + t.value.slice(b);
    t.selectionStart = t.selectionEnd = a + text.length;
    t.focus();
    t.dispatchEvent(new Event('input'));
  }

  function renderLayoutSide(L) {
    var side = $('side-body');
    side.innerHTML = '';
    side.appendChild(el('div', { className: 'side-text', textContent: 'Every ' + L.type + ' is drawn from this layout, in the book and here, shown with the record picked above the box. ' +
      'A token like ' + (L.tokens[0] ? L.tokens[0].token : '{' + L.type + '.name}') + ' puts in that record\u2019s own value; click one to add it where the cursor is. ' +
      'A line that\u2019s only a prose field is left out of the book while the field is empty. It saves when you leave the box.' }));
    side.appendChild(el('h3', { textContent: 'Values' }));
    side.appendChild(el('ul', { className: 'tokens' }, L.tokens.map(function (t) {
      return el('li', {}, [el('code', { textContent: t.token, title: t.note || '', onmousedown: function (ev) { ev.preventDefault(); insertAt(t.token); } }),
        el('small', { textContent: t.type === 'markup' || t.type === 'text' ? 'prose' : t.type === 'ref' ? 'a link' : t.type })]);
    })));
    if (L.entries.length) {
      side.appendChild(el('h3', { textContent: 'Entries under it' }));
      side.appendChild(el('ul', { className: 'tokens' }, L.entries.map(function (x) {
        return el('li', {}, [el('code', { textContent: x, onmousedown: function (ev) { ev.preventDefault(); insertAt('\n' + x + '\n'); } }),
          el('small', { textContent: 'each from its own layout' })]);
      })));
    }
    side.appendChild(el('h3', { textContent: 'Records with their own markup' }));
    if (!L.adjusted.length) side.appendChild(el('div', { className: 'empty', textContent: 'None: every ' + L.type + ' follows this layout.' }));
    else side.appendChild(el('ul', { className: 'tokens' }, L.adjusted.map(function (r) {
      return el('li', {}, [el('span', { textContent: r.name, title: r.id + ': keeps its own markup when this layout changes' }),
        el('button', { className: 'small', textContent: 'Revert', title: 'Throw away its own markup, so it follows this layout', onclick: function () {
          if (!confirm('Throw away ' + r.name + '\u2019s own markup? It follows the ' + L.type + ' layout again.')) return;
          post('/api/records/markup/revert', { id: r.id }).then(function (x) { status(x.message); openLayout(L.type); }).catch(function (e) { status(e.message); });
        } })]);
    })));
  }

  // ---- handles: drag to resize the panels and the markup box; the sizes are kept for next time ----
  var sizes = {};
  try { sizes = JSON.parse(localStorage.getItem('records.layout') || '{}'); } catch (e) { sizes = {}; }
  function applySizes() {
    var b = document.body.style;
    if (sizes.list) b.setProperty('--list', sizes.list + 'px');
    if (sizes.side) b.setProperty('--side', sizes.side + 'px');
    if (sizes.markup) b.setProperty('--markup', sizes.markup + 'px');
  }
  function clamp(v, lo, hi) { return Math.max(lo, Math.min(hi, v)); }
  function drag(handle, onMove) {
    handle.addEventListener('pointerdown', function (e) {
      e.preventDefault();
      handle.setPointerCapture(e.pointerId);
      handle.classList.add('active');
      document.body.classList.add('dragging');
      function move(ev) { onMove(ev); applySizes(); }
      function up() {
        handle.removeEventListener('pointermove', move);
        handle.removeEventListener('pointerup', up);
        handle.classList.remove('active');
        document.body.classList.remove('dragging');
        try { localStorage.setItem('records.layout', JSON.stringify(sizes)); } catch (e) {}
      }
      handle.addEventListener('pointermove', move);
      handle.addEventListener('pointerup', up);
    });
  }
  drag($('handle-left'), function (ev) { sizes.list = clamp(ev.clientX - 6, 150, window.innerWidth - 700); });
  drag($('handle-right'), function (ev) { sizes.side = clamp(window.innerWidth - 6 - ev.clientX - 7, 240, window.innerWidth - $('handle-left').getBoundingClientRect().right - 320); });
  drag($('handle-markup'), function (ev) {
    var stage = $('stage').getBoundingClientRect();
    sizes.markup = clamp(stage.bottom - ev.clientY - 4, 90, stage.height - 110);
  });
  applySizes();

  // The window calls this when the Records tab is shown, to pick up changes made elsewhere.
  // Opens a record found by Find: a subspecies (a species or feature opens its subspecies), or a
  // glossary entry's branch. Returns false when the record has no form here.
  window.recordsOpen = function (id, type) {
    if (/^subspecies\./.test(id || '')) { open(id); return true; }
    if (/^(origin|history)\./.test(id || '')) { openRecord(id); return true; }
    if (/^species\./.test(id || '')) { open('subspecies.' + id.slice(8)); return true; }
    if (type && !glossary) { loadBranches().then(function () { window.recordsOpen(id, type); }); return true; }
    if (type && glossary && (glossary.branches || []).some(function (b) { return b.type === type; })) { openBranch(type); return true; }
    return false;
  };
  window.recordsRefresh = function () {
    var mk = $('markup');
    if (mk.value !== mk.dataset.saved) return;   // something typed in the markup and not saved yet stays
    if (mode === 'layout' && layoutView) openLayout(layoutView.type);
    else if (current && !overlay()) reopen();
    else if (branch) openBranch(branch, true);
  };
  loadTypes().then(loadList).then(function (d) {
    var first = null;
    try { first = localStorage.getItem('records.current'); } catch (e) {}
    if (first && /^(origin|history)\./.test(first)) { openRecord(first); return; }
    if (recordType !== 'species') { if (d.records && d.records[0]) openRecord(d.records[0].id); return; }
    var all = [];
    d.species.forEach(function (sp) { sp.subspecies.forEach(function (s) { all.push(s.id); }); });
    if (first && first.indexOf('branch:') === 0) { openBranch(first.slice(7)); return; }
    if (first && first.indexOf('layout:') === 0) { openLayout(first.slice(7)); return; }
    if (all.indexOf(first) < 0) first = all[0];
    if (first) open(first);
  }).catch(function (e) { status(e.message); });
})();
</script>
</body>
</html>
""";
}
