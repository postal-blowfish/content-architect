namespace Domain.Source.Server;

/// <summary>
/// One color picker for every page of the editor (Matt, 2026-12-26: "it would probably be a nice
/// thing to have anywhere that colors are assigned"). A swatch sits beside each color box; clicking
/// it opens the picker: the theme's palette, a custom color, and opacity where the value can take
/// it. It writes the value into the box as if typed (a color like #f4edda, #f4edda99 with opacity,
/// or a palette name like parchment, or parchment 80%), so each page saves it as it always has.
/// The suggest functions turn a light color into a dark counterpart and back, by the same rule as
/// the dark window (UiTheme.Flip).
/// </summary>
public static class ColorPick
{
    /// <summary>The page with the picker's style and script added before its &lt;/head&gt;.</summary>
    public static string Into(string html)
    {
        var inject = $"<style>\n{Css}</style>\n<script src=\"/colorpick.js\"></script>\n";
        var at = html.IndexOf("</head>", StringComparison.Ordinal);
        return at < 0 ? inject + html : html.Insert(at, inject);
    }

    public const string Css = """
          .cp-swatch { all: unset; box-sizing: border-box; display: inline-block; flex: none; width: 1.35rem; height: 1.35rem; border: 1px solid #a8925c; border-radius: 3px; cursor: pointer; vertical-align: middle;
                       background-image: linear-gradient(45deg, #d9d0bd 25%, transparent 25%, transparent 75%, #d9d0bd 75%), linear-gradient(45deg, #d9d0bd 25%, transparent 25%, transparent 75%, #d9d0bd 75%);
                       background-size: 8px 8px; background-position: 0 0, 4px 4px; background-color: #ffffff; position: relative; overflow: hidden; }
          .cp-swatch > i { position: absolute; inset: 0; }
          .cp-swatch:hover, .cp-swatch:focus-visible { border-color: #7a2e1c; }
          .cp-wrap { display: flex; gap: 0.3rem; align-items: center; min-width: 0; }
          .cp-wrap > input { flex: 1; min-width: 0; }
          .cp-pop { position: fixed; z-index: 80; width: 15.5rem; background: #fcf9f1; color: #221c12; border: 1px solid #a8925c; border-radius: 6px; box-shadow: 0 6px 18px rgba(0,0,0,.3);
                    font: 12px/1.35 system-ui, sans-serif; padding: 0.55rem 0.65rem 0.6rem; }
          .cp-pop[hidden] { display: none; }
          .cp-pop h4 { margin: 0.35rem 0 0.25rem; font-size: 0.68rem; letter-spacing: 0.06em; text-transform: uppercase; color: #7a6a48; font-weight: 600; }
          .cp-pop h4:first-child { margin-top: 0; }
          .cp-pal { display: grid; grid-template-columns: repeat(8, 1fr); gap: 4px; }
          .cp-pal button { all: unset; box-sizing: border-box; aspect-ratio: 1; border: 1px solid #a8925c; border-radius: 3px; cursor: pointer; }
          .cp-pal button.on { outline: 2px solid #7a2e1c; outline-offset: 1px; }
          .cp-pal-name { min-height: 1.1em; color: #7a6a48; margin-top: 0.2rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
          .cp-row { display: flex; gap: 0.35rem; align-items: center; margin: 0.2rem 0; }
          .cp-row input[type=color] { width: 2.4rem; height: 1.7rem; padding: 0; border: 1px solid #a8925c; border-radius: 3px; background: none; cursor: pointer; }
          .cp-row input[type=text], .cp-row input[type=number] { font: 12px ui-monospace, monospace; padding: 0.15rem 0.3rem; border: 1px solid #d3c49d; border-radius: 3px; background: #fffdf7; color: #221c12; min-width: 0; }
          .cp-row input[type=text] { flex: 1; }
          .cp-row input[type=number] { width: 3.4rem; }
          .cp-row input[type=range] { flex: 1; accent-color: #7a2e1c; }
          .cp-chip { flex: 1; height: 1.4rem; border: 1px solid #a8925c; border-radius: 3px; position: relative; overflow: hidden;
                     background-image: linear-gradient(45deg, #d9d0bd 25%, transparent 25%, transparent 75%, #d9d0bd 75%), linear-gradient(45deg, #d9d0bd 25%, transparent 25%, transparent 75%, #d9d0bd 75%);
                     background-size: 8px 8px; background-position: 0 0, 4px 4px; background-color: #ffffff; }
          .cp-chip > i { position: absolute; inset: 0; }
          .cp-foot { display: flex; justify-content: space-between; gap: 0.4rem; margin-top: 0.5rem; }
          .cp-foot button { font: inherit; padding: 0.2rem 0.7rem; border-radius: 4px; border: 1px solid #a8925c; background: #f1e9d4; color: #221c12; cursor: pointer; }
          .cp-foot button.primary { background: #7a2e1c; border-color: #7a2e1c; color: #ffffff; }
          .cp-note { color: #8c7b58; font-size: 0.72rem; margin-top: 0.15rem; }

        """;

    public const string Js = """
        (function () {
          'use strict';
          var palette = [];
          var NAME = /^([a-z][a-z0-9-]*)(?:\s+(\d{1,3})%)?$/;

          function hex2(n) { n = Math.max(0, Math.min(255, Math.round(n))); return (n < 16 ? '0' : '') + n.toString(16); }
          function full(h) {
            h = (h || '').trim().toLowerCase();
            if (/^#[0-9a-f]{3}$/.test(h)) return '#' + h[1] + h[1] + h[2] + h[2] + h[3] + h[3];
            return /^#[0-9a-f]{6}([0-9a-f]{2})?$/.test(h) ? h : null;
          }
          function entry(name) { for (var i = 0; i < palette.length; i++) if (palette[i].name === name) return palette[i]; return null; }

          /** A value as { name | hex, alpha }; null when it isn't a color the picker reads (left as typed). */
          function parse(v) {
            v = (v || '').trim();
            if (!v) return null;
            if (v === 'transparent') return { hex: '#ffffff', alpha: 0, transparent: true };
            var m = NAME.exec(v);
            if (m && entry(m[1])) return { name: m[1], alpha: m[2] != null ? Math.min(100, +m[2]) / 100 : 1 };
            var h = full(v);
            if (!h) return null;
            return { hex: h.slice(0, 7), alpha: h.length === 9 ? parseInt(h.slice(7), 16) / 255 : 1 };
          }
          function format(s, opts) {
            var a = opts && opts.alpha === false ? 1 : s.alpha;
            if (s.name) return s.name + (a < 1 ? ' ' + Math.round(a * 100) + '%' : '');
            if (s.transparent) return 'transparent';
            return s.hex + (a < 1 ? hex2(a * 255) : '');
          }
          function rgba(hex, a) {
            var h = full(hex) || '#000000';
            return 'rgba(' + parseInt(h.slice(1, 3), 16) + ',' + parseInt(h.slice(3, 5), 16) + ',' + parseInt(h.slice(5, 7), 16) + ',' + (a == null ? 1 : +a.toFixed(3)) + ')';
          }
          /** A CSS color to paint a swatch with (a palette name shows its light value). */
          function css(v) {
            var s = parse(v);
            if (!s) return /^[a-z]+$/i.test((v || '').trim()) || /^(rgb|hsl)a?\(/i.test((v || '').trim()) ? v.trim() : 'transparent';
            if (s.transparent) return 'transparent';
            return rgba(s.name ? entry(s.name).light : s.hex, s.alpha);
          }

          // ---- light and dark counterparts (UiTheme.Flip, and its reverse) ----
          function hsl(hex) {
            var h = full(hex) || '#000000';
            var r = parseInt(h.slice(1, 3), 16) / 255, g = parseInt(h.slice(3, 5), 16) / 255, b = parseInt(h.slice(5, 7), 16) / 255;
            var max = Math.max(r, g, b), min = Math.min(r, g, b), l = (max + min) / 2, s = 0, hu = 0;
            if (max > min) {
              var d = max - min;
              s = l > 0.5 ? d / (2 - max - min) : d / (max + min);
              hu = max === r ? (g - b) / d + (g < b ? 6 : 0) : max === g ? (b - r) / d + 2 : (r - g) / d + 4;
              hu /= 6;
            }
            return [hu, s, l];
          }
          function fromHsl(h, s, l) {
            function hue(p, q, t) { if (t < 0) t += 1; if (t > 1) t -= 1; if (t < 1 / 6) return p + (q - p) * 6 * t; if (t < 1 / 2) return q; if (t < 2 / 3) return p + (q - p) * (2 / 3 - t) * 6; return p; }
            var r, g, b;
            if (s === 0) r = g = b = l;
            else { var q = l < 0.5 ? l * (1 + s) : l + s - l * s, p = 2 * l - q; r = hue(p, q, h + 1 / 3); g = hue(p, q, h); b = hue(p, q, h - 1 / 3); }
            return '#' + hex2(r * 255) + hex2(g * 255) + hex2(b * 255);
          }
          var RULE = { surface: [0.075, 0.34], line: [0.2, 0.4], text: [0.42, 0.48] };
          /** The dark counterpart of a light color: lightness turned over, hue kept (surface, line or text). */
          function toDark(hex, use) {
            var c = hsl(hex), k = RULE[use] || RULE.surface;
            return fromHsl(c[0], c[2] > 0.85 ? c[1] * 0.45 : c[1], k[0] + k[1] * (1 - c[2]));
          }
          /** The light counterpart of a dark color, by the same rule run backwards. */
          function toLight(hex, use) {
            var c = hsl(hex), k = RULE[use] || RULE.surface;
            var l = Math.max(0, Math.min(1, 1 - (c[2] - k[0]) / k[1]));
            return fromHsl(c[0], l > 0.85 ? Math.min(1, c[1] / 0.45) : c[1], l);
          }

          // ---- the swatch beside a box, and the picker it opens ----
          var pop = null, current = null, boxes = [];
          function paint(sw, v) { sw.firstChild.style.background = css(v); sw.title = (v ? v + ': ' : '') + 'pick a color'; }

          /**
           * Puts a swatch before a text box that holds a color. opts.alpha (default true): offer
           * opacity. opts.palette (default true): offer the theme's palette. The box gets 'input'
           * events while picking and one 'change' when the picker closes with a new value.
           */
          function enhance(input, opts) {
            opts = opts || {};
            var sw = document.createElement('button');
            sw.type = 'button';
            sw.className = 'cp-swatch';
            sw.appendChild(document.createElement('i'));
            input.parentNode.insertBefore(sw, input);
            paint(sw, input.value || input.placeholder);
            input.addEventListener('input', function () { paint(sw, input.value || input.placeholder); });
            sw.addEventListener('click', function (ev) { ev.preventDefault(); ev.stopPropagation(); open(input, sw, opts); });
            boxes.push({ input: input, sw: sw });
            return sw;
          }
          /** Wraps the box and its new swatch in one row, for layouts that want them side by side. */
          function wrap(input, opts) {
            var w = document.createElement('span');
            w.className = 'cp-wrap';
            input.parentNode.insertBefore(w, input);
            w.appendChild(input);
            enhance(input, opts);
            return w;
          }

          function el(tag, cls, text) { var e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; }

          function open(input, sw, opts) {
            close(true);
            var start = input.value;
            var s = parse(start) || parse(input.placeholder) || { hex: '#000000', alpha: 1 };
            if (!parse(start)) s = { hex: s.name ? entry(s.name).light : s.hex, alpha: 1, name: s.name };
            pop = el('div', 'cp-pop');
            current = { input: input, sw: sw, start: start };
            var alpha = opts.alpha !== false, usePal = opts.palette !== false && palette.length > 0;
            var chip = el('div', 'cp-chip'), chipFill = el('i');
            chip.appendChild(chipFill);
            var picker = el('input'); picker.type = 'color';
            var text = el('input'); text.type = 'text'; text.spellcheck = false;
            var range = el('input'), num = el('input'), palName = el('div', 'cp-pal-name');
            var palButtons = [];

            function set(next, quiet) {
              s = next;
              var v = format(s, opts);
              chipFill.style.background = css(v);
              var base = s.name ? entry(s.name).light : s.hex;
              picker.value = full(base).slice(0, 7);
              if (document.activeElement !== text) text.value = s.name || s.transparent ? (s.name || 'transparent') : base;
              if (alpha) { range.value = Math.round(s.alpha * 100); if (document.activeElement !== num) num.value = Math.round(s.alpha * 100); }
              palButtons.forEach(function (b) { b.classList.toggle('on', b.dataset.name === s.name); });
              palName.textContent = s.name ? s.name + ' \u00b7 ' + entry(s.name).light + ' light, ' + entry(s.name).dark + ' dark' : '\u00a0';
              if (!quiet) { input.value = v; input.dispatchEvent(new Event('input', { bubbles: true })); }
            }

            if (usePal) {
              pop.appendChild(el('h4', null, 'Palette'));
              var grid = el('div', 'cp-pal');
              palette.forEach(function (p) {
                var b = document.createElement('button');
                b.type = 'button'; b.dataset.name = p.name; b.title = p.name;
                b.style.background = p.light;
                b.addEventListener('mouseenter', function () { palName.textContent = p.name + ' \u00b7 ' + p.light + ' light, ' + p.dark + ' dark'; });
                b.addEventListener('mouseleave', function () { set(s, true); });
                b.addEventListener('click', function () { set({ name: p.name, alpha: s.alpha }); });
                palButtons.push(b); grid.appendChild(b);
              });
              pop.appendChild(grid);
              pop.appendChild(palName);
            }
            pop.appendChild(el('h4', null, usePal ? 'Or a color of its own' : 'Color'));
            var r1 = el('div', 'cp-row');
            picker.addEventListener('input', function () { set({ hex: picker.value, alpha: s.transparent ? 1 : s.alpha }); });
            text.placeholder = '#f4edda';
            text.addEventListener('input', function () {
              var t = text.value.trim(), p = parse(t);
              if (p && !p.name && !p.transparent) set({ hex: p.hex, alpha: full(t) && full(t).length === 9 ? p.alpha : s.alpha });
              else if (p) set(p);
            });
            r1.appendChild(picker); r1.appendChild(text);
            pop.appendChild(r1);
            if (alpha) {
              pop.appendChild(el('h4', null, 'Opacity'));
              var r2 = el('div', 'cp-row');
              range.type = 'range'; range.min = 0; range.max = 100;
              num.type = 'number'; num.min = 0; num.max = 100;
              range.addEventListener('input', function () { set({ name: s.name, hex: s.hex, alpha: +range.value / 100 }); });
              num.addEventListener('input', function () { var n = Math.max(0, Math.min(100, +num.value || 0)); set({ name: s.name, hex: s.hex, alpha: n / 100 }); });
              r2.appendChild(range); r2.appendChild(num); r2.appendChild(el('span', null, '%'));
              pop.appendChild(r2);
            }
            var r3 = el('div', 'cp-row'); r3.appendChild(chip); pop.appendChild(r3);
            if (opts.note) pop.appendChild(el('div', 'cp-note', opts.note));
            var foot = el('div', 'cp-foot');
            var left = el('span');
            if (opts.transparent) {
              var none = el('button', null, 'None');
              none.type = 'button'; none.title = 'transparent: no fill';
              none.addEventListener('click', function () { set({ hex: '#ffffff', alpha: 0, transparent: true }); });
              left.appendChild(none);
            }
            var cancel = el('button', null, 'Cancel'), done = el('button', 'primary', 'Done');
            cancel.type = done.type = 'button';
            cancel.addEventListener('click', function () { input.value = start; input.dispatchEvent(new Event('input', { bubbles: true })); close(true); });
            done.addEventListener('click', function () { close(false); });
            var right = el('span'); right.appendChild(cancel); right.appendChild(document.createTextNode(' ')); right.appendChild(done);
            foot.appendChild(left); foot.appendChild(right);
            pop.appendChild(foot);
            document.body.appendChild(pop);
            set(s, true);
            var r = sw.getBoundingClientRect(), h = pop.offsetHeight, w = pop.offsetWidth;
            pop.style.left = Math.max(4, Math.min(window.innerWidth - w - 4, r.left)) + 'px';
            pop.style.top = (r.bottom + h + 6 > window.innerHeight ? Math.max(4, r.top - h - 4) : r.bottom + 4) + 'px';
          }
          /** Closes the picker; a new value sends one 'change', unless cancelled. */
          function close(cancelled) {
            if (!pop) return;
            var c = current;
            pop.remove(); pop = null; current = null;
            if (!cancelled && c && c.input.value !== c.start) c.input.dispatchEvent(new Event('change', { bubbles: true }));
          }
          document.addEventListener('pointerdown', function (ev) { if (pop && !pop.contains(ev.target) && !(current && current.sw === ev.target)) close(false); }, true);
          document.addEventListener('keydown', function (ev) {
            if (!pop) return;
            if (ev.key === 'Escape') { current.input.value = current.start; current.input.dispatchEvent(new Event('input', { bubbles: true })); close(true); }
            if (ev.key === 'Enter' && ev.target.tagName !== 'BUTTON') { ev.preventDefault(); close(false); }
          });

          function setPalette(list) {
            palette = (list || []).filter(function (p) { return p && p.name && full(p.light); });
            boxes = boxes.filter(function (b) { return document.body.contains(b.input); });
            boxes.forEach(function (b) { paint(b.sw, b.input.value || b.input.placeholder); });
          }

          /** Reads the theme's palette again (after it changes) and repaints every swatch. */
          function refresh() {
            return fetch('/api/palette').then(function (r) { return r.ok ? r.json() : []; }).then(setPalette, function () { });
          }
          refresh();

          window.ColorPick = { enhance: enhance, wrap: wrap, setPalette: setPalette, refresh: refresh, css: css, parse: parse, format: format,
                               toDark: toDark, toLight: toLight, palette: function () { return palette.slice(); } };
        })();
        """;
}
