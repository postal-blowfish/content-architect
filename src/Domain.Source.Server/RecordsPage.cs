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
  body { font: 14px/1.4 system-ui, sans-serif; color: #221c12; background: #8f8164; display: grid; grid-template-columns: 14rem 1fr 19rem; gap: 6px; padding: 6px; }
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
  .drawn { grid-column: 1 / -1; width: 100%; border: 1px solid #eee5cc; border-radius: 4px; height: 3rem; background: #fcf9f1; }
  .hint { grid-column: 1 / -1; font-size: 0.72rem; color: #8a7b58; margin-top: -0.2rem; }
  #status { font-size: 0.78rem; color: #6b5d3d; text-transform: none; letter-spacing: 0; }
</style>
</head>
<body>
<nav id="list" class="panel"><div class="panel-head">Species</div><ul id="species-list"></ul></nav>
<main id="form" class="panel"><div class="panel-head"><span id="form-title">Pick a species</span><span id="status"></span></div><div id="form-body"></div></main>
<aside id="score" class="panel"><div class="panel-head">Score</div><div id="score-body"><div class="empty" style="padding-top:0.8rem">The score shows here.</div></div></aside>
<div id="picker" hidden></div>
<script>
(function () {
  var $ = function (id) { return document.getElementById(id); };
  var view = null, current = null, saved = null, liveTimer = null;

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
    skills: 'Skill list (count)', attribute: 'Attribute (+1)', stamina: 'Stamina', mana: 'Mana', faith: 'Faith' };
  var choiceNames = { flight_limited_half: 'limited flight, half speed', flight_limited: 'limited flight, full speed', walk: 'walk (half-speed swim and climb)' };

  // ---- the species list ----
  function loadList() {
    return getJson('/api/records/species').then(function (d) {
      var ul = $('species-list');
      ul.innerHTML = '';
      if (d.problem) ul.appendChild(el('li', {}, [el('div', { className: 'empty', textContent: d.problem })]));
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

  // ---- one subspecies: its species stub, its own stub, their features ----
  function open(id, keepScroll) {
    var y = $('form').scrollTop;
    current = id;
    try { localStorage.setItem('records.current', id); } catch (e) {}
    return getJson('/api/records/view?sub=' + encodeURIComponent(id)).then(function (v) {
      view = v;
      render();
      if (keepScroll) $('form').scrollTop = y;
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
    } else if (f.type === 'text' || f.type === 'markup') {
      box = el('textarea', { value: f.value || '', rows: 2 });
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
    var other = inSpecies ? view.subspecies.id : view.species.id;
    var drawn = el('div', { style: 'display: contents' });
    withLinks(text, drawn);
    return el('div', { className: 'feature' }, [
      name, pts, text, drawn,
      el('div', { className: 'tools' }, [msg,
        el('button', { className: 'small', textContent: '\u2191', title: 'Move up', onclick: function () { act('/api/records/feature/reorder', { id: f.id, by: '-1' }); } }),
        el('button', { className: 'small', textContent: '\u2193', title: 'Move down', onclick: function () { act('/api/records/feature/reorder', { id: f.id, by: '1' }); } }),
        el('button', { className: 'small', textContent: inSpecies ? 'Move to subspecies' : 'Move to species',
          title: inSpecies ? 'Make it part of this subspecies (' + view.subspecies.name + ')' : 'Make it part of the species, shared by every subspecies',
          onclick: function () { act('/api/records/feature/move', { id: f.id, owner: other }); } }),
        el('button', { className: 'small danger', textContent: 'Delete', onclick: function () {
          if (confirm('Delete the feature ' + f.name + '? Its file goes too.')) act('/api/records/feature/delete', { id: f.id });
        } })])]);
  }

  function newFeatureBox(owner, holder) {
    var name = el('input', { placeholder: 'Name' });
    var pts = el('input', { inputMode: 'numeric', placeholder: 'Value', title: 'Value, typed in by hand' });
    var text = el('textarea', { placeholder: 'Description: the rules text' });
    var msg = el('div', { className: 'msg' });
    var drawn = el('div', { style: 'display: contents' });
    withLinks(text, drawn);
    var box = el('div', { className: 'feature new' }, [name, pts, text, drawn, el('div', { className: 'tools' }, [msg,
      el('button', { className: 'small', textContent: 'Cancel', onclick: function () { box.remove(); } }),
      el('button', { className: 'small go', textContent: 'Add feature', onclick: function () {
        if (!name.value.trim()) { msg.textContent = 'A feature needs a name.'; name.focus(); return; }
        post('/api/records/feature/new', { owner: owner, name: name.value, points: pts.value, text: text.value })
          .then(function (r) { status(r.message); open(current, true); })
          .catch(function (e) { msg.textContent = e.message; });
      } })])]);
    holder.appendChild(box);
    name.focus();
  }

  function act(url, body) {
    status('Saving\u2026');
    return post(url, body).then(function (r) { status(r.message); return open(current, true); }).catch(function (e) { status(e.message); });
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
  function withLinks(box, holder) {
    var frame = el('iframe', { className: 'drawn', title: 'The description as it reads' });
    var hint = el('div', { className: 'hint', textContent: 'Type @ to link a term; a link that doesn\u2019t resolve shows in red.' });
    holder.appendChild(frame); holder.appendChild(hint);
    var timer = null;
    function draw() {
      fetch('/api/records/preview', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify({ text: box.value }) })
        .then(function (r) { return r.text(); }).then(function (html) {
          frame.onload = function () {
            try { var d = frame.contentDocument; d.documentElement.style.background = 'transparent'; frame.style.height = Math.max(40, d.documentElement.scrollHeight + 4) + 'px'; } catch (e) {}
          };
          frame.srcdoc = html;
        }).catch(function () {});
    }
    box.addEventListener('input', function () { picker(box); clearTimeout(timer); timer = setTimeout(draw, 300); });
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
    var sum = list.reduce(function (n, f) { return n + (parseInt(f.points, 10) || 0); }, 0);
    return [el('h3', {}, [title + (list.length ? ' (' + sum + ')' : ''),
      el('button', { className: 'small', textContent: 'Add feature', onclick: function () { newFeatureBox(owner, holder); } })]),
      list.length ? null : el('div', { className: 'empty', textContent: 'No features here yet.' }), holder];
  }

  function render() {
    var v = view, body = $('form-body');
    body.innerHTML = '';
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
    b.appendChild(el('div', { className: 'split', textContent: 'Stats ' + c.stats + ' \u00b7 features ' + (c.usesBudget ? c.budget + ' (budget, none entered yet)' : c.featurePoints + ' of a budget of ' + c.budget) }));
    if (draft) b.appendChild(el('div', { className: 'draft', textContent: 'Showing what you\u2019re typing; it saves when you leave the field.' }));
    var t = el('table');
    t.appendChild(el('tr', { className: 'head' }, [el('td', { textContent: 'Stats', colSpan: 2 }), el('td', { textContent: c.stats + '' })]));
    var before = {};
    (saved && saved.lines || []).forEach(function (l) { before[l.label] = l.points; });
    c.lines.forEach(function (l) {
      t.appendChild(el('tr', { className: draft && before[l.label] !== l.points ? 'changed' : '', title: l.rule }, [el('td', { textContent: l.label }), el('td', { className: 'v', textContent: l.value }), el('td', { textContent: l.points + '' })]));
    });
    t.appendChild(el('tr', { className: 'head' }, [el('td', { textContent: 'Features', colSpan: 2 }), el('td', { textContent: (c.usesBudget ? c.budget : c.featurePoints) + '' })]));
    if (c.usesBudget) t.appendChild(el('tr', {}, [el('td', { textContent: 'Budget', colSpan: 2 }), el('td', { textContent: c.budget + '' })]));
    c.features.forEach(function (f) {
      t.appendChild(el('tr', {}, [el('td', { textContent: f.name }), el('td', { className: 'v', textContent: f.inSpecies ? 'species' : 'subspecies' }), el('td', { textContent: f.points + '' })]));
    });
    b.appendChild(t);
    if (c.problems.length) b.appendChild(el('ul', { className: 'problems' }, c.problems.map(function (p) { return el('li', { className: p.severity, textContent: p.message }); })));
  }

  // The window calls this when the Records tab is shown, to pick up changes made elsewhere.
  window.recordsRefresh = function () { if (current && !overlay()) open(current, true); };
  loadList().then(function (d) {
    var first = null;
    try { first = localStorage.getItem('records.current'); } catch (e) {}
    var all = [];
    d.species.forEach(function (sp) { sp.subspecies.forEach(function (s) { all.push(s.id); }); });
    if (all.indexOf(first) < 0) first = all[0];
    if (first) open(first);
  }).catch(function (e) { status(e.message); });
})();
</script>
</body>
</html>
""";
}
