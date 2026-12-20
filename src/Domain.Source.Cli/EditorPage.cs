namespace Domain.Source.Cli;

/// <summary>The format editor's page: preset form on the left, the real chapter on the right.</summary>
static class EditorPage
{
    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>Domain format editor</title>
<style>
  * { box-sizing: border-box; }
  body { margin: 0; font: 14px/1.4 system-ui, sans-serif; color: #221c12; background: #f2ede0; height: 100vh; display: grid; grid-template-columns: 21rem 1fr; }
  aside { border-right: 1px solid #d6c9a6; padding: 1rem; overflow: auto; background: #faf7ef; }
  h1 { font-size: 1.05rem; margin: 0 0 0.8rem; }
  label { display: block; font-weight: 600; margin: 0.7rem 0 0.2rem; font-size: 0.85rem; }
  select, input[type=text] { width: 100%; padding: 0.35rem 0.45rem; border: 1px solid #c9b98f; border-radius: 4px; font: inherit; background: #fff; }
  .row { display: flex; gap: 0.4rem; align-items: center; }
  .row input[type=color] { width: 2.4rem; height: 2rem; padding: 0; border: 1px solid #c9b98f; border-radius: 4px; background: none; }
  .kind { color: #6b5d3d; font-size: 0.85rem; margin-top: 0.3rem; }
  .changed label::after { content: " \2022 edited"; color: #b0442c; font-weight: 400; }
  .buttons { display: flex; gap: 0.5rem; margin-top: 1.2rem; flex-wrap: wrap; }
  button { font: inherit; padding: 0.45rem 0.9rem; border-radius: 4px; border: 1px solid #a8925c; background: #efe4c4; cursor: pointer; }
  button.primary { background: #7a2e1c; color: #fff; border-color: #7a2e1c; }
  button:disabled { opacity: 0.5; cursor: default; }
  #status { margin-top: 0.9rem; font-size: 0.85rem; white-space: pre-wrap; color: #4a3f2a; }
  #status.error { color: #b0442c; }
  iframe { width: 100%; height: 100vh; border: 0; background: #e9e1cc; }
  .hint { font-size: 0.8rem; color: #6b5d3d; margin-top: 1.2rem; }
</style>
</head>
<body>
<aside>
  <h1>Domain format editor</h1>
  <label for="preset">Preset</label>
  <select id="preset"></select>
  <div class="kind" id="kind"></div>
  <div id="fields"></div>
  <div class="buttons">
    <button class="primary" id="save" disabled>Save to theme.yaml</button>
    <button id="revert" disabled>Revert</button>
    <button id="show">Show in page</button>
  </div>
  <div id="status"></div>
  <p class="hint">Edits preview live in the chapter on the right. Save writes the changed values into theme.yaml in place, keeping its comments, and rebuilds out/index.html.</p>
</aside>
<iframe id="page" src="/preview" title="Chapter preview"></iframe>
<script>
(function () {
  var info = null, drafts = {}, current = null, timer = null, showIndex = 0;
  var $ = function (id) { return document.getElementById(id); };
  var frame = $('page');
  var HEADERS = { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' };

  function status(text, isError) { $('status').textContent = text; $('status').className = isError ? 'error' : ''; }
  function preset(name) { return info.presets.find(function (p) { return p.name === name; }); }
  function value(name, key) {
    return drafts[name] && key in drafts[name] ? drafts[name][key] : preset(name).props[key];
  }
  function dirty() { return Object.keys(drafts).some(function (k) { return Object.keys(drafts[k]).length > 0; }); }
  function isColorKey(key) { return key === 'color' || key === 'background' || /_color$/.test(key); }
  function toHex(v) {
    if (/^#[0-9a-f]{6}$/i.test(v)) return v;
    if (/^#[0-9a-f]{3}$/i.test(v)) return '#' + v[1] + v[1] + v[2] + v[2] + v[3] + v[3];
    return '#000000';
  }

  function load() {
    return fetch('/api/theme').then(function (r) { return r.json(); }).then(function (data) {
      info = data;
      drafts = data.drafts || {};
      var sel = $('preset');
      sel.textContent = '';
      info.presets.forEach(function (p) {
        var o = document.createElement('option');
        o.value = p.name; o.textContent = p.name + '  (' + p.kind + ')';
        sel.appendChild(o);
      });
      if (!current || !preset(current)) current = (preset('sidebar') || info.presets[0]).name;
      sel.value = current;
      renderForm();
    });
  }

  function renderForm() {
    var p = preset(current);
    $('kind').textContent = 'kind: ' + p.kind + (p.kind === 'container' ? ', placement: ' + value(current, 'placement') : '');
    var box = $('fields');
    box.textContent = '';
    Object.keys(p.props).forEach(function (key) {
      if (key === 'kind') return;
      var wrap = document.createElement('div');
      var edited = drafts[current] && key in drafts[current];
      if (edited) wrap.className = 'changed';
      var label = document.createElement('label');
      label.textContent = key;
      label.htmlFor = 'f-' + key;
      wrap.appendChild(label);
      var v = value(current, key), input;

      if (key === 'role' || key === 'placement') {
        input = document.createElement('select');
        (key === 'role' ? info.roles : info.placements).forEach(function (opt) {
          var o = document.createElement('option'); o.value = o.textContent = opt; input.appendChild(o);
        });
        input.value = v;
        input.id = 'f-' + key;
        input.addEventListener('change', function () { change(key, input.value); });
        wrap.appendChild(input);
      } else {
        var row = document.createElement('div');
        row.className = 'row';
        input = document.createElement('input');
        input.type = 'text'; input.value = v; input.id = 'f-' + key;
        if (isColorKey(key)) {
          var picker = document.createElement('input');
          picker.type = 'color'; picker.value = toHex(v);
          picker.addEventListener('input', function () { input.value = picker.value; change(key, picker.value); });
          input.addEventListener('input', function () { if (/^#[0-9a-f]{3,6}$/i.test(input.value)) picker.value = toHex(input.value); });
          row.appendChild(picker);
        }
        input.addEventListener('input', function () { change(key, input.value); });
        row.appendChild(input);
        wrap.appendChild(row);
      }
      box.appendChild(wrap);
    });
    $('save').disabled = $('revert').disabled = !dirty();
  }

  function change(key, v) {
    drafts[current] = drafts[current] || {};
    if (v === preset(current).props[key]) delete drafts[current][key]; else drafts[current][key] = v;
    $('save').disabled = $('revert').disabled = !dirty();
    var wrap = $('f-' + key).closest('div:not(.row)');
    if (wrap) wrap.className = drafts[current] && key in drafts[current] ? 'changed' : '';
    clearTimeout(timer);
    timer = setTimeout(function () { pushDraft(key === 'placement'); }, 120);
  }

  function pushDraft(reload) {
    return fetch('/api/draft', { method: 'POST', headers: HEADERS, body: JSON.stringify(drafts) })
      .then(function (r) { return r.text().then(function (t) { if (!r.ok) throw new Error(t); return t; }); })
      .then(function (css) {
        status('');
        if (reload) { reloadFrame(); return; }
        var doc = frame.contentDocument;
        var style = doc && doc.getElementById('theme-css');
        if (style) { style.textContent = css; if (frame.contentWindow.domainFitTitles) frame.contentWindow.domainFitTitles(); }
      })
      .catch(function (e) { status(e.message, true); });
  }

  function reloadFrame() {
    var y = frame.contentWindow ? frame.contentWindow.scrollY : 0;
    frame.addEventListener('load', function once() { frame.removeEventListener('load', once); frame.contentWindow.scrollTo(0, y); });
    frame.contentWindow.location.reload();
  }

  function showInPage() {
    var doc = frame.contentDocument;
    if (!doc) return;
    var els = doc.querySelectorAll('.preset-' + CSS.escape(current));
    if (!els.length) { status('No ' + current + ' in the page yet.'); return; }
    var el = els[showIndex++ % els.length];
    el.scrollIntoView({ behavior: 'smooth', block: 'center' });
    el.classList.add('flash');
    setTimeout(function () { el.classList.remove('flash'); }, 1300);
    status('Showing ' + current + ' ' + ((showIndex - 1) % els.length + 1) + ' of ' + els.length + '.');
  }

  $('preset').addEventListener('change', function () { current = this.value; showIndex = 0; renderForm(); showInPage(); });
  $('show').addEventListener('click', showInPage);
  $('revert').addEventListener('click', function () {
    var placement = Object.keys(drafts).some(function (k) { return 'placement' in drafts[k]; });
    drafts = {};
    renderForm();
    pushDraft(placement);
    status('Reverted to theme.yaml.');
  });
  $('save').addEventListener('click', function () {
    var changes = {};
    Object.keys(drafts).forEach(function (k) { if (Object.keys(drafts[k]).length) changes[k] = drafts[k]; });
    fetch('/api/save', { method: 'POST', headers: HEADERS, body: JSON.stringify(changes) })
      .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); })
      .then(function (res) {
        var msg = 'Saved ' + res.saved.join(', ') + ' to theme.yaml.' + (res.built ? ' Rebuilt out/index.html.' : ' Build skipped: the check found errors.');
        if (res.problems.length) msg += '\n' + res.problems.join('\n');
        status(msg, res.problems.length > 0);
        return load();
      })
      .catch(function (e) { status(e.message, true); });
  });

  load();
})();
</script>
</body>
</html>
""";
}
