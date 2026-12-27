namespace Domain.Source.Rendering;

/// <summary>The fixed parts of the screen page: layout CSS and the small script. Fonts come from the theme.</summary>
public static class PageAssets
{
    public const string BaseCss = """
        * { box-sizing: border-box; }
        html { background: #e9e1cc; }
        body { margin: 0; color: #221c12; }
        .page { max-width: 64rem; margin: 2rem auto; padding: 3.5rem 20rem 5rem 4.5rem; background: #fcf9f1;
                box-shadow: 0 1px 4px rgba(60, 45, 20, .18); line-height: 1.55; }
        @media (max-width: 1099.98px) { .page { padding: 2.5rem 2rem 4rem; margin: 0 auto; } }
        .chapter + .chapter { margin-top: 6rem; }
        .chapter::after { content: ""; display: block; clear: both; }

        .title { margin: 2rem 0 3rem; text-align: center; line-height: 1.1; font-weight: var(--role-title-weight); }
        .title-fit { display: inline-block; white-space: nowrap; }
        .headline { margin: 2.2rem 0 0.8rem; line-height: 1.2; }
        .header { margin: 1.6rem 0 0.5rem; line-height: 1.25; }

        p.body { margin: 0; text-indent: 1.5em; }
        p.body.first { text-indent: 0; }
        .box p.body { text-indent: 0; }
        .box p.body + p.body { margin-top: 0.6em; }
        ul.body, ol.body { margin: 0.7rem 0; padding-left: 1.6em; }
        ul.body li, ol.body li { margin: 0.2rem 0; }
        .box ul.body { margin: 0; padding-left: 1.1em; }

        [class*="preset-"].grid > .box { margin: 0; }
        .preset-table.cols-collapse { grid-template-columns: 1fr; }
        /* A table's own border is its outside edge; its cells' borders only draw the lines between
           them, so the two never add up along the outside (each cell keeps a line on its left,
           or above it once the cells stack on a narrow page). */
        [class*="preset-"].grid > .box { border-top-style: none !important; border-right-style: none !important; border-bottom-style: none !important; }
        [class*="preset-"].grid > .box:first-child { border-left-style: none !important; }
        @media (max-width: 700px) {
          [class*="preset-"].grid { grid-template-columns: 1fr; }
          [class*="preset-"].grid > .box { border-left-style: none !important; border-top-style: solid !important; }
          [class*="preset-"].grid > .box:first-child { border-top-style: none !important; }
        }

        .dropword { display: inline-block; line-height: 1; margin-right: 0.04em; }
        /* A drop cap sits beside the first lines of the paragraph; its preset sets its font, size and color. */
        .dropcap { float: left; font-size: 3.3em; line-height: 0.8; margin: 0.08em 0.1em 0 0; }
        /* Opening art draws at the drop cap's size: its preset's size, a little under one line of it. */
        img.dropcap.opening-art { height: 0.82em; width: auto; max-width: 60%; object-fit: contain; }
        .opening-small { display: none; }
        @media (max-width: 700px) { .opening-wide { display: none; } .opening-small { display: inline; } }

        .ref.pending { color: inherit; text-decoration: underline dashed; text-decoration-color: #c77d1a; text-decoration-thickness: 1.5px; text-underline-offset: 0.18em; cursor: help; }
        .ref.pending::after { content: "\2197"; font-size: 0.7em; vertical-align: super; color: #c77d1a; margin-left: 0.08em; }
        .ref.broken, .value.broken { color: #c0392b; text-decoration: underline wavy; text-underline-offset: 0.15em; }
        a.ref { color: inherit; text-decoration: underline; text-decoration-color: rgba(120, 90, 40, .5); text-underline-offset: 0.15em; }
        .domain-ref { color: var(--domain-color); text-decoration: none; white-space: nowrap; position: relative; font-style: normal; }
        .domain-ref .glyph { font-family: system-ui, sans-serif; font-size: 0.75em; margin-right: 0.18em; vertical-align: 0.08em; }
        /* Every symbol is a square box (its file's viewBox), --symbol-height tall, with its middle on the
           middle of the capitals (about 0.35em above the baseline) and the same gap before its word. */
        .domain-ref { --symbol-height: 0.82em; }
        svg.glyph.symbol { display: inline-block; height: var(--symbol-height); font-size: 1em; fill: currentColor; overflow: visible;
                           margin-right: 0.24em; vertical-align: calc(0.35em - var(--symbol-height) / 2); }
        .domain-ref:hover .word, .domain-ref:focus .word { text-decoration: underline; text-underline-offset: 0.15em; }
        .domain-ref .tip { display: none; position: absolute; left: 0; top: calc(100% + 0.3rem); z-index: 20; width: 17rem;
                           padding: 0.55rem 0.75rem; border-radius: 6px; background: #2b2418; color: #fcf9f1;
                           font-family: var(--role-table-font); font-size: 0.9rem; font-weight: 400; letter-spacing: 0;
                           white-space: normal; line-height: 1.4; text-transform: none; box-shadow: 0 3px 10px rgba(0,0,0,.25); }
        .domain-ref .tip b { color: var(--domain-color); filter: brightness(1.8); }
        .domain-ref:hover .tip, .domain-ref:focus .tip { display: block; }

        .value { border-bottom: 1px dotted rgba(120, 90, 40, .6); }
        button.roll { font: inherit; font-family: var(--role-table-font); font-size: 0.92em; padding: 0 0.4em; border-radius: 4px;
                      border: 1px solid #bfa877; background: #f4edda; color: inherit; cursor: pointer; }
        .card { margin: 1.2rem 0; padding: 0.8rem 1rem 0.9rem; border: 1px solid #bfa877; border-radius: 6px; background: #f8f2e2;
                font-family: var(--role-table-font); line-height: 1.4; break-inside: avoid; clear: both; }
        .card.nested { margin: 0.7rem 0 0; background: #fcf9f1; }
        .card-title { font-family: var(--role-header-font); font-weight: 700; font-size: 1.15em; margin-bottom: 0.4rem; }
        .card-summary { font-style: italic; margin-bottom: 0.5rem; }
        .card-rows { display: grid; grid-template-columns: max-content 1fr; gap: 0.15rem 0.8rem; margin: 0 0 0.5rem; }
        .card-row { display: contents; }
        .card-row dt { font-weight: 600; }
        .card-row dd { margin: 0; }
        .card-row .cell { white-space: nowrap; margin-right: 0.8em; }
        .card-row .cell .label { color: #7a6a48; }
        .card-text { margin: 0.3rem 0 0; font-family: var(--role-body-font); }
        .embed-placeholder { margin: 1rem 0; padding: 0.8rem; border: 1px dashed #bfa877; font-family: var(--role-table-font); }

        /* Black and white (build --mono, or the editor's switch): one ink for every word and symbol,
           and grays for backgrounds and borders. The tooltip keeps its own light text. */
        body.mono { --mono-ink: #221c12; }
        body.mono main :not(.tip):not(.tip *) { color: var(--mono-ink) !important; }
        body.mono .domain-ref, body.mono .glossary-entry { --domain-color: var(--mono-ink) !important; }
        body.mono main { filter: grayscale(1); }

        .glossary { margin-top: 6rem; clear: both; }
        .glossary dl { margin: 0; }
        .glossary-group { margin: 1.6rem 0 0.4rem; }
        .sample-line { margin: 0.5rem 0; }
        .sample-label { font-weight: 600; margin-right: 0.3em; }
        .glossary-entry { padding: 0.7rem 0.9rem; border-left: 4px solid var(--domain-color, #bfa877); margin: 0.8rem 0; border-radius: 3px; }
        .glossary-entry:target { background: #f4edda; }
        .glossary-entry dt { font-family: var(--role-header-font); font-weight: 700; color: var(--domain-color, inherit); }
        .glossary-entry dt .glyph { font-family: system-ui, sans-serif; font-size: 0.8em; margin-right: 0.3em; }
        .glossary-entry dt { --symbol-height: 0.85em; }
        .symtest { position: relative; margin: 0.6rem 0; padding: 0.1em 0; line-height: 1.6; overflow: hidden; }
        .symtest .capline, .symtest .baseline { display: inline-block; width: 0; height: 0; position: relative; }
        .symtest .capline { vertical-align: 0.35em; }
        .symtest .capline::before, .symtest .baseline::before { content: ""; position: absolute; left: -1rem; width: 80rem; border-top: 1px solid rgba(176, 68, 44, .55); }
        .symtest .baseline::before { border-top-color: rgba(60, 50, 30, .3); }
        .symtest svg.glyph.symbol { outline: 1px dashed rgba(60, 50, 30, .45); }
        .glossary-entry dd { margin: 0.2rem 0 0; }
        .page.sample { margin: 0; padding: 1.2rem 1.6rem; min-height: 100vh; box-shadow: none; }
        .sample .box.box { float: none; margin: 0.4rem 0 0; }
        .sample .sample-note { font-family: system-ui, sans-serif; font-size: 0.78rem; color: #7a6a48; margin: 0 0 0.4rem; }
        /* Front and back matter (Matt, 2026-12-26). A laid-out page keeps the printed page's shape,
           its sections boxes stacked down it, each with its height and its text placed up or down. */
        .matter-page { display: flex; flex-direction: column; aspect-ratio: var(--page-aspect, 8.5 / 11); width: 100%; }
        .matter-page > .region { display: flex; flex-direction: column; min-height: 0; }
        .matter-page > .region > :first-child { margin-top: 0; }
        .matter-page > .region > :last-child { margin-bottom: 0; }
        .kind-art { padding: 0; }
        .art-placeholder { flex: 1; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 0.4rem;
                           border: 2px dashed #bfa877; border-radius: 4px; color: #7a6a48; font-family: var(--role-table-font); }
        .art-placeholder span { font-size: 1.6rem; letter-spacing: 0.08em; text-transform: uppercase; }
        .matter-placeholder { padding: 1rem 1.2rem; border: 1px dashed #bfa877; border-radius: 4px; color: #7a6a48; font-family: var(--role-table-font); }
        ol.contents, ol.contents-sections { list-style: none; margin: 0; padding: 0; }
        ol.contents-sections { padding-left: 1.6em; margin: 0.15rem 0 0.6rem; }
        .contents-entry { margin: 0.4rem 0; }
        .contents-row { display: flex; align-items: baseline; gap: 0.4em; color: inherit; text-decoration: none; margin: 0 !important; }
        .contents-leader { flex: 1 1 auto; border-bottom: 1px dotted currentColor; opacity: 0.45; transform: translateY(-0.25em); min-width: 1.5em; }
        .contents-page { min-width: 2em; text-align: right; opacity: 0.35; font-variant-numeric: tabular-nums; }
        .covers { margin-bottom: 5rem; padding-bottom: 3rem; border-bottom: 2px dashed #bfa877; }
        .covers-note { font-family: system-ui, sans-serif; font-size: 0.78rem; color: #7a6a48; margin: 0 0 1rem; }
        .spine-view { margin: 1.5rem 0; }
        .spine-view figcaption { font-family: system-ui, sans-serif; font-size: 0.78rem; color: #7a6a48; margin-bottom: 0.4rem; }
        .spine-scroll { overflow: auto; max-width: 100%; }
        /* Its sections are boxes along it, sized and placed like a page's (flex runs along the text,
           so the same rules serve it flat and standing up). */
        .spine.box { display: flex; align-items: stretch; gap: 1.5rem; margin: 0 auto 0 0; overflow: hidden; float: none; }
        .spine-area { display: flex; align-items: center; gap: 1.5rem; }
        /* Room at the spine's ends unless the spine preset sets a padding of its own. */
        :where(.spine-flat) { padding: 0 2rem; }
        .spine-shelf { writing-mode: vertical-rl; margin: 0 auto; }
        :where(.spine-shelf) { padding: 2rem 0; }
        .spine-area > * { margin: 0 !important; white-space: nowrap; text-indent: 0; }
        .matter .value, .covers .value, .opener .value { border-bottom: 0; }
        /* A chapter's opener: across the page above its text, the chapter's title in it to start. */
        .opener { margin: 0 0 2rem; }
        .opener > :first-child { margin-top: 0; }
        /* A page or column break: only the printed pages act on it; the book on a screen reads on, and
           the editor's text panel shows where it is. */
        .break { margin: 0.8rem 0; border-top: 2px dashed #bfa877; text-align: center; line-height: 0; }
        .break > span { position: relative; top: -0.1em; padding: 0 0.6em; background: #fcf9f1; font: 11px system-ui, sans-serif; color: #7a6a48; }
        main .break { display: none; }
        .flash { outline: 3px solid #e0a526; outline-offset: 3px; transition: outline-color 1.2s; }
        """;

    /// <summary>Fits each chapter title to its target share of the text width, and refits on resize.</summary>
    public const string Script = """
        (function () {
          function fitTitles() {
            var target = parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--title-target')) || 0.67;
            document.querySelectorAll('.title-fit').forEach(function (el) {
              var avail = el.parentElement.clientWidth;
              el.style.fontSize = '100px';
              var w = el.getBoundingClientRect().width || 1;
              var size = 100 * Math.min(target, 1) * avail / w;
              el.style.fontSize = size + 'px';
              if (el.getBoundingClientRect().width > avail) el.style.fontSize = (size * avail / el.getBoundingClientRect().width) + 'px';
            });
          }
          window.domainFitTitles = fitTitles;
          fitTitles();
          if (document.fonts && document.fonts.ready) document.fonts.ready.then(fitTitles);
          window.addEventListener('resize', fitTitles);

          // Roll buttons: plain dice only for now; Domain.Dice takes over in the game and helper.
          document.addEventListener('click', function (e) {
            var b = e.target.closest && e.target.closest('button.roll');
            if (!b) return;
            var expr = b.getAttribute('data-roll'), total = 0, ok = true;
            expr.replace(/\|.*$/, '').split(/(?=[+-])/).forEach(function (term) {
              var t = term.replace(/\s+/g, ''), sign = t[0] === '-' ? -1 : 1;
              t = t.replace(/^[+-]/, '');
              var m = /^(\d*)d(\d+)$/.exec(t);
              if (m) { for (var i = 0; i < (parseInt(m[1] || '1', 10)); i++) total += sign * (1 + Math.floor(Math.random() * parseInt(m[2], 10))); }
              else if (/^\d+$/.test(t)) total += sign * parseInt(t, 10);
              else ok = false;
            });
            b.title = expr + ' = ' + total + (ok ? '' : ' (attributes not counted)');
            b.setAttribute('data-last', total);
            b.textContent = expr + ' \u2192 ' + total;
          });
        })();
        """;
}
