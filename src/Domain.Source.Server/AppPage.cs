namespace Domain.Source.Server;

/// <summary>
/// The editor's main page (Milestone 3): the project tree and the picked item's properties on the
/// left (slice 5: inherited values and where they come from, edited in place; slice 6: a Preset
/// tab beside it with the preset's box diagram), its text in the
/// middle (slice 4: written block by block), and the live preview on the right, whose Boxes switch
/// outlines every item, picks one by click and makes a section by drag (slice 5), and whose head
/// sizes it to a context and switches the reading theme (slice 7). The Format tab
/// holds the format editor.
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
  #write { --left: 17rem; --middle: 1fr; --props: 1fr;
           grid-template-columns: var(--left) 7px minmax(14rem, var(--middle)) 7px minmax(16rem, 1.35fr); }
  #format { grid-template-columns: 1fr; }
  #format iframe { width: 100%; height: 100%; border: 0; }
  #records { grid-template-columns: 1fr; }
  #records iframe { width: 100%; height: 100%; border: 0; }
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
  .props-box { grid-template-rows: auto 1fr; }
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
  /* Groups of sections (Matt, 2026-12-31), and sections picked together with Ctrl or Shift. */
  #tree details.sec-group { margin: 0.05rem 0 0.1rem; }
  #tree details.sec-group > summary { font-weight: 500; font-style: italic; color: #6b5d3d; }
  #tree details.sec-group > summary .count { font-style: normal; }
  #tree li button.picked { background: #e6d2a3; box-shadow: inset 3px 0 0 #7a2e1c; }
  #tree li button.on.picked { background: #7a2e1c; }
  #tree .warn { color: #b0442c; font-size: 0.82rem; padding: 0.1rem 0.35rem; }
  .props-box { background: #f6f0e1; }
  #props-body { overflow: auto; padding: 0.6rem 0.8rem 0.9rem; }
  #props-body dl { display: grid; grid-template-columns: max-content 1fr; gap: 0.2rem 0.6rem; margin: 0; font-size: 0.85rem; }
  #props-body dt { color: #7a6a48; }
  #props-body dd { margin: 0; overflow-wrap: anywhere; }
  #props-body .note { font-size: 0.78rem; color: #8c7b58; margin-top: 0.6rem; }
  #props-body h3 { font-size: 0.72rem; letter-spacing: 0.06em; text-transform: uppercase; color: #7a6a48; margin: 0.9rem 0 0.3rem; }
  .prop { display: grid; grid-template-columns: 6.2rem 1fr auto; align-items: center; gap: 0.1rem 0.4rem; margin: 0.22rem 0; font-size: 0.85rem; }
  .prop > label { color: #7a6a48; }
  .prop.own > label { color: #221c12; font-weight: 600; }
  .prop input, .prop select { font: inherit; font-size: 0.85rem; width: 100%; min-width: 0; padding: 0.12rem 0.3rem; border: 1px solid #d3c49d; border-radius: 3px; background: #fffdf7; color: #221c12; }
  .prop input::placeholder { color: #a89a78; }
  .prop .ro { color: #8c7b58; overflow-wrap: anywhere; }
  .prop .reset { all: unset; cursor: pointer; color: #b0442c; font-size: 0.9rem; padding: 0 0.2rem; border-radius: 3px; }
  .prop .reset:hover { background: #efe4c4; }
  .prop .from { grid-column: 2 / 4; font-size: 0.72rem; color: #a08f69; margin-top: -0.05rem; }
  .prop .swatch { display: inline-block; width: 0.8rem; height: 0.8rem; border: 1px solid #a8925c; border-radius: 2px; vertical-align: -0.1rem; margin-right: 0.25rem; }
  #tree .chap { all: unset; cursor: pointer; border-radius: 3px; padding: 0 0.2rem; }
  #tree .chap:hover { background: #efe4c4; }
  #tree .chap.on { background: #7a2e1c; color: #fff; }
  .props-box .panel-head { padding-top: 0.25rem; padding-bottom: 0.25rem; }
  .ptabs { display: flex; gap: 2px; }
  .ptabs button { all: unset; cursor: pointer; padding: 0.15rem 0.55rem; border-radius: 3px; }
  .ptabs button.on { background: #7a2e1c; color: #fff; }
  #preset-body { overflow: auto; padding: 0.6rem 0.8rem 0.9rem; }
  #preset-body[hidden], #props-body[hidden], #palette-body[hidden] { display: none; }
  /* The palette: one row per named color, its light and dark value side by side. */
  #palette-body { overflow: auto; padding: 0.6rem 0.8rem 0.9rem; font-size: 0.85rem; }
  .pal-move { background: #efe4c4; border: 1px solid #d3c49d; border-radius: 5px; padding: 0.5rem 0.6rem; margin-bottom: 0.7rem; font-size: 0.8rem; color: #5d4f31; }
  .pal-move button, .pal-add button { font: inherit; font-size: 0.8rem; margin-top: 0.35rem; padding: 0.15rem 0.7rem; border-radius: 4px; border: 1px solid #7a2e1c; background: #7a2e1c; color: #fff; cursor: pointer; }
  .pal-head, .pal-row { display: grid; grid-template-columns: minmax(4.5rem, 1fr) minmax(6.5rem, 1.2fr) auto minmax(6.5rem, 1.2fr) auto; gap: 0.25rem 0.35rem; align-items: center; }
  .pal-head { font-size: 0.68rem; letter-spacing: 0.06em; text-transform: uppercase; color: #7a6a48; margin-bottom: 0.2rem; }
  .pal-row { margin: 0.3rem 0 0; }
  .pal-row input { font: 12px ui-monospace, monospace; width: 100%; min-width: 0; padding: 0.1rem 0.25rem; border: 1px solid #d3c49d; border-radius: 3px; background: #fffdf7; color: #221c12; }
  .pal-row input.pal-name { font: 600 0.82rem system-ui, sans-serif; }
  .pal-row .suggest { all: unset; cursor: pointer; color: #2c64a8; font-size: 0.72rem; padding: 0 0.2rem; border-radius: 3px; }
  .pal-row .suggest:hover { background: #efe4c4; }
  .pal-row .reset { all: unset; cursor: pointer; color: #b0442c; padding: 0 0.2rem; border-radius: 3px; }
  .pal-row .reset:hover { background: #efe4c4; }
  .pal-used { grid-column: 1 / -1; font-size: 0.7rem; color: #a08f69; margin-top: -0.1rem; }
  .pal-add { margin-top: 0.8rem; padding-top: 0.6rem; border-top: 1px solid #e0d5b8; }
  #preset-body select.pick { font: inherit; font-size: 0.9rem; font-weight: 600; width: 100%; padding: 0.15rem 0.3rem; border: 1px solid #d3c49d; border-radius: 3px; background: #fffdf7; }
  #preset-body .meta { font-size: 0.78rem; color: #8c7b58; margin: 0.3rem 0 0.6rem; }
  /* The box diagram: border round padding round the content, as in a browser's F12 view. */
  .bx { margin: 0.4rem 0 0.7rem; font-size: 0.72rem; user-select: none; }
  .bx-border, .bx-pad { position: relative; display: grid; grid-template-columns: auto 1fr auto; grid-template-rows: auto 1fr auto; align-items: center; justify-items: center; }
  .bx-border { background: #f3dfb3; border: 1px dashed #a8925c; padding: 0.1rem 0.3rem 0.3rem; }
  .bx-pad { background: #cfe0c3; border: 1px dashed #6f9460; padding: 0.1rem 0.3rem 0.3rem; width: 100%; }
  .bx-content { background: #bcd1ea; border: 1px solid #7d9cc4; padding: 0.4rem 0.5rem; min-width: 5.5rem; text-align: center; color: #2c4a6e; }
  .bx-label { position: absolute; top: 1px; left: 4px; color: #6b5d3d; font-size: 0.66rem; pointer-events: none; }
  .bx-pad > .bx-label { color: #4a6b3d; }
  .bx input { width: 3.6rem; font: 11px ui-monospace, monospace; text-align: center; padding: 1px 2px; border: 1px solid transparent; border-radius: 2px; background: rgba(255,255,255,.55); color: #221c12; }
  .bx input:focus, .bx input:hover { border-color: #a8925c; background: #fffdf7; }
  /* Own class names (bx-t, bx-l...), so the panels' .left and .right rules never reach the diagram. */
  .bx .bx-t { grid-column: 2; grid-row: 1; } .bx .bx-b { grid-column: 2; grid-row: 3; }
  .bx .bx-l { grid-column: 1; grid-row: 2; } .bx .bx-r { grid-column: 3; grid-row: 2; }
  .bx .bx-mid { grid-column: 2; grid-row: 2; width: 100%; }
  .bx-border.drag-ns, .bx-pad.drag-ns { cursor: ns-resize; } .bx-border.drag-ew, .bx-pad.drag-ew { cursor: ew-resize; }
  .bx-hint { font-size: 0.7rem; color: #a08f69; margin-top: 0.2rem; }
  .bx-shadows { margin-top: 0.55rem; display: flex; flex-wrap: wrap; gap: 0.3rem; }
  .bx-shadow { display: grid; grid-template-columns: 5.4rem 2.6rem 2.6rem 2.6rem auto 1fr auto; gap: 0.2rem; align-items: center; width: 100%; }
  .bx-shadow > input { font: 11px ui-monospace, monospace; padding: 1px 3px; border: 1px solid #d3c49d; border-radius: 2px; background: #fffdf7; color: #221c12; min-width: 0; width: 100%; }
  .bx-shadow .cp-swatch { width: 1.1rem; height: 1.1rem; }
  .bx-shadow-name { font-size: 0.75rem; color: #7a6a48; }
  .bx-shadows .bx-add { all: unset; cursor: pointer; font-size: 0.75rem; color: #2c64a8; padding: 0.1rem 0.3rem; border-radius: 3px; }
  .bx-shadows .bx-add:hover { background: #efe4c4; }
  #tree details.part { margin: 0.35rem 0 0.6rem; }
  #tree .part-head { font-size: 0.72rem; font-weight: 600; letter-spacing: 0.08em; text-transform: uppercase; color: #7a6a48; }
  #tree details.part > details, #tree details.part > .page-row { margin-left: 0.7rem; }
  #tree details.bookpart { margin: 0.2rem 0 0.4rem; }
  #tree details.bookpart > details, #tree details.bookpart > .page-row { margin-left: 0.7rem; }
  #tree .bookpart-head { font-weight: 600; }
  #tree .page-row { margin: 0.15rem 0 0.35rem; }
  #tree .page-row .chap { font-weight: 600; }
  #tree .pub { all: unset; display: block; font-weight: 600; margin: 0 0 0.3rem 0; padding: 0.1rem 0.2rem; border-radius: 3px; cursor: pointer; }
  #tree .pub:hover { background: #efe4c4; }
  #tree .pub.on { background: #7a2e1c; color: #fff; }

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
  .right-panel { display: flex; flex-direction: column; min-height: 0; min-width: 0; background: #d8ccad; }
  .right-panel .panel-head { color: #5d4f31; background: #cdbf9c; }
  #preview { position: absolute; left: 0; top: 0; width: 100%; height: 100%; border: 0; display: block; background: #fff; }
  /* A context draws the page at its own width; the space it doesn't fill is shaded. */
  /* The preview always runs top to bottom of the panel and scrolls; a narrower context sits in
     the middle, with the width it leaves over shaded on either side. */
  #stage { flex: 1 1 auto; min-height: 0; position: relative; overflow: hidden; display: flex; justify-content: center; }
  #stage.sized { background: repeating-linear-gradient(45deg, #a99c79 0 9px, #a2956f 9px 18px); }
  #sizer { flex: 1 1 auto; position: relative; min-width: 0; }
  #stage.sized #sizer { flex: none; box-shadow: 0 0 12px rgba(0,0,0,.35); overflow: hidden; }
  #stage.sized #preview { transform-origin: 0 0; }
  .right-panel .panel-head select { font: 11px system-ui, sans-serif; letter-spacing: 0; text-transform: none; color: #5d4f31; background: #e6dcc0;
                                    border: 1px solid #a8925c; border-radius: 4px; padding: 0.05rem 0.2rem; }
  #preview-size { font-weight: 400; text-transform: none; letter-spacing: 0; color: #7a6a48; margin-left: 0.4rem; }
  .right-panel .panel-head button { font: 11px system-ui, sans-serif; letter-spacing: 0; text-transform: none; color: #5d4f31; background: #e6dcc0;
                                    border: 1px solid #a8925c; border-radius: 4px; padding: 0.1rem 0.6rem; cursor: pointer; }
  .right-panel .panel-head button.on { background: #2c64a8; color: #fff; border-color: #2c64a8; }
  .right-panel .panel-tools { display: flex; gap: 0.4rem; align-items: center; }
  .right-panel .panel-head .seg { display: inline-flex; }
  .right-panel .panel-head .seg button { border-radius: 0; margin-left: -1px; }
  .right-panel .panel-head .seg button:first-child { border-radius: 4px 0 0 4px; margin-left: 0; }
  .right-panel .panel-head .seg button:last-child { border-radius: 0 4px 4px 0; }
  #make-bar { display: flex; align-items: center; gap: 0.5rem; padding: 0.35rem 0.8rem; background: #2c64a8; color: #fff; font-size: 0.85rem; }
  #make-bar[hidden] { display: none; }
  #make-bar span { flex: 1; }
  #make-bar button { font: inherit; font-size: 0.8rem; border: 1px solid #fff; border-radius: 4px; background: #fff; color: #2c64a8; padding: 0.15rem 0.7rem; cursor: pointer; }
  #make-bar button.quiet { background: none; color: #fff; }

  /* The menu bar and its menus. */
  .menubar { display: flex; gap: 0.1rem; }
  .menubar > button { font: inherit; font-size: 0.88rem; color: #e6dcc4; background: none; border: 0; border-radius: 4px; padding: 0.2rem 0.6rem; cursor: pointer; }
  .menubar > button:hover, .menubar > button.open { background: #4a3f2f; color: #fff; }
  .float .key { float: right; color: #a08f69; margin-left: 1.5rem; font-size: 0.8rem; }
  .float .note { padding: 0.3rem 0.9rem; color: #8c7b58; font-size: 0.8rem; max-width: 22rem; }
  .float .head { padding: 0.35rem 0.9rem 0.1rem; color: #7a6a48; font-size: 0.72rem; letter-spacing: 0.05em; text-transform: uppercase; }
  /* Dialogs: one at a time, over everything. */
  #dialog-back { position: fixed; inset: 0; z-index: 60; background: rgba(30, 24, 16, .45); display: flex; align-items: flex-start; justify-content: center; padding-top: 9vh; }
  #dialog-back[hidden] { display: none; }
  .dialog { background: #fcf9f1; color: #221c12; border-radius: 8px; box-shadow: 0 10px 40px rgba(0,0,0,.4); width: min(34rem, 92vw); max-height: 80vh; display: flex; flex-direction: column; }
  .dialog h2 { margin: 0; padding: 0.8rem 1.1rem 0.5rem; font-size: 1.05rem; }
  .dialog .body { padding: 0.2rem 1.1rem 0.6rem; overflow: auto; font-size: 0.9rem; }
  .dialog .body p { margin: 0.4rem 0; color: #5d4f31; }
  .dialog label.field { display: block; margin: 0.6rem 0; }
  .dialog label.field > span { display: block; font-size: 0.8rem; color: #7a6a48; margin-bottom: 0.15rem; }
  .dialog input[type=text], .dialog select { font: inherit; width: 100%; padding: 0.3rem 0.45rem; border: 1px solid #c8b88e; border-radius: 4px; background: #fff; }
  .dialog .row { display: flex; gap: 0.4rem; }
  .dialog .row input { flex: 1; }
  .dialog .err { color: #b0442c; margin: 0.4rem 0; white-space: pre-wrap; }
  .dialog .list { border: 1px solid #e0d5b8; border-radius: 4px; max-height: 13rem; overflow: auto; padding: 0.3rem 0.5rem; margin: 0.2rem 0 0.6rem; background: #fff; }
  .dialog .list label { display: block; padding: 0.1rem 0; }
  .dialog .list .have { color: #a08f69; font-size: 0.8rem; }
  .dialog .group { font-weight: 600; margin-top: 0.6rem; display: flex; justify-content: space-between; align-items: baseline; }
  .dialog .group button { font: inherit; font-size: 0.75rem; font-weight: 400; background: none; border: 0; color: #2c64a8; cursor: pointer; }
  .dialog .problems { font: 12px/1.45 ui-monospace, Consolas, monospace; white-space: pre-wrap; background: #fff; border: 1px solid #e0d5b8; border-radius: 4px; padding: 0.4rem 0.6rem; max-height: 18rem; overflow: auto; }
  .dialog .buttons { display: flex; justify-content: flex-end; gap: 0.5rem; padding: 0.6rem 1.1rem 0.9rem; border-top: 1px solid #eee3c8; }
  .dialog button { font: inherit; font-size: 0.88rem; padding: 0.3rem 0.9rem; border-radius: 4px; border: 1px solid #a8925c; background: #f1e9d4; cursor: pointer; }
  .dialog button.primary { background: #7a2e1c; border-color: #7a2e1c; color: #fff; }
  .dialog button.recent { display: block; width: 100%; text-align: left; margin: 0.2rem 0; background: #fff; border-color: #e0d5b8; font-size: 0.82rem; }
  /* Opening art: the letter set and each chapter's word picture, in the properties panel. */
  .art-grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(3.1rem, 1fr)); gap: 0.35rem; margin: 0.3rem 0 0.6rem; }
  .art-slot { position: relative; border: 1px solid #d8cba8; border-radius: 4px; background: #fff; padding: 0.2rem; text-align: center; cursor: pointer; font-size: 0.72rem; color: #5d4f31; }
  .art-slot:hover { border-color: #a8925c; background: #faf5e6; }
  .art-slot.used { border-color: #a8925c; font-weight: 600; }
  .art-slot img { display: block; width: 100%; height: 2.4rem; object-fit: contain; }
  .art-slot .x { position: absolute; top: 0; right: 0.1rem; border: 0; background: none; color: #b0442c; cursor: pointer; font-size: 0.85rem; padding: 0; line-height: 1; }
  .art-row { display: flex; gap: 0.5rem; align-items: center; margin: 0.3rem 0; font-size: 0.82rem; }
  .art-row img { width: 3rem; height: 2.4rem; object-fit: contain; border: 1px solid #d8cba8; border-radius: 4px; background: #fff; flex: none; }
  .art-row .what { flex: 1; min-width: 0; }
  .art-row button { font: inherit; font-size: 0.75rem; padding: 0.1rem 0.5rem; border-radius: 4px; border: 1px solid #a8925c; background: #f1e9d4; cursor: pointer; }
  /* A shadow or outline on the letters, in its parts. */
  .fx { display: flex; gap: 0.2rem; align-items: center; min-width: 0; flex-wrap: wrap; }
  .fx input { width: 2.7rem; min-width: 0; }
  .fx input.fx-color { width: 6.2rem; }
  .fx .cp-wrap, .fx .cp-swatch { flex: none; }
  /* An art box's picture and how it sits in the box, in the properties panel. */
  .art-file { display: flex; gap: 0.5rem; align-items: center; margin: 0.3rem 0; font-size: 0.8rem; }
  .art-file code { overflow-wrap: anywhere; }
  .art-thumb { width: 4.2rem; height: 3.2rem; flex: none; border: 1px solid #d8cba8; border-radius: 4px; background: #fff; overflow: hidden; display: flex; align-items: center; justify-content: center; }
  .art-thumb img { width: 100%; height: 100%; object-fit: cover; }
  .art-thumb.missing { background: repeating-linear-gradient(135deg, #efe6cf 0 8px, #e8dec3 8px 16px); font-size: 0.62rem; color: #7a6a48; text-align: center; padding: 0.15rem; }
  .art-buttons { display: flex; flex-wrap: wrap; gap: 0.3rem; margin: 0.3rem 0 0.5rem; }
  .art-buttons button, .art-buttons select { font: inherit; font-size: 0.75rem; padding: 0.15rem 0.5rem; border-radius: 4px; border: 1px solid #a8925c; background: #f1e9d4; cursor: pointer; max-width: 100%; }
  .art-slide { display: flex; gap: 0.35rem; align-items: center; min-width: 0; }
  .art-slide input[type=range] { flex: 1; min-width: 3rem; }
  .art-slide .art-num { width: 3.6rem; flex: none; }
  /* Find, and find and replace: a panel that stays open while results are opened. */
  #find { position: fixed; z-index: 45; top: 3.2rem; right: 1rem; width: min(30rem, 90vw); max-height: calc(100vh - 5rem); display: flex; flex-direction: column;
          background: #fcf9f1; color: #221c12; border: 1px solid #a8925c; border-radius: 8px; box-shadow: 0 8px 26px rgba(0,0,0,.35); font: 13px/1.35 system-ui, sans-serif; }
  #find[hidden] { display: none; }
  #find .top { display: flex; justify-content: space-between; align-items: center; padding: 0.45rem 0.8rem 0.2rem; font-weight: 600; }
  #find .top button { font: inherit; font-weight: 400; background: none; border: 0; color: #7a6a48; cursor: pointer; font-size: 0.95rem; }
  #find .fields { padding: 0.2rem 0.8rem 0.4rem; display: grid; gap: 0.35rem; }
  #find input[type=text] { font: inherit; width: 100%; box-sizing: border-box; padding: 0.3rem 0.45rem; border: 1px solid #c8b88e; border-radius: 4px; background: #fff; color: #221c12; }
  #find .opts { display: flex; flex-wrap: wrap; gap: 0.3rem 0.8rem; align-items: center; color: #5d4f31; font-size: 0.82rem; }
  #find .opts select { font: inherit; border: 1px solid #c8b88e; border-radius: 4px; background: #fff; padding: 0.05rem 0.2rem; }
  #find .acts { display: flex; gap: 0.4rem; align-items: center; }
  #find .acts span { flex: 1; color: #7a6a48; font-size: 0.8rem; }
  #find .acts button, #find .hit button { font: inherit; font-size: 0.82rem; padding: 0.2rem 0.7rem; border-radius: 4px; border: 1px solid #a8925c; background: #f1e9d4; cursor: pointer; }
  #find .acts button.primary { background: #7a2e1c; border-color: #7a2e1c; color: #fff; }
  #find .note { padding: 0 0.8rem 0.3rem; color: #8c7b58; font-size: 0.76rem; }
  #find .hits { overflow: auto; border-top: 1px solid #e0d5b8; min-height: 0; }
  #find .hit { display: flex; gap: 0.5rem; align-items: flex-start; padding: 0.35rem 0.8rem; border-bottom: 1px solid #efe6cf; cursor: pointer; }
  #find .hit:hover { background: #efe4c4; }
  #find .hit .what { flex: 1; min-width: 0; }
  #find .hit .where { font-size: 0.75rem; color: #7a6a48; }
  #find .hit .line { font: 12px/1.4 Inconsolata, ui-monospace, Consolas, monospace; white-space: pre-wrap; word-break: break-word; }
  #find .hit mark { background: #f0c860; color: #221c12; border-radius: 2px; }
  #find .hit button { flex: none; padding: 0.1rem 0.5rem; font-size: 0.75rem; }
  #text .blk.found { outline: 2px solid #f0c860; outline-offset: 2px; }
  /* The user guide, over the window. */
  #guide-back { position: fixed; inset: 0; z-index: 55; background: rgba(30, 24, 16, .5); display: flex; justify-content: center; padding: 3vh 0; }
  #guide-back[hidden] { display: none; }
  #guide-box { width: min(60rem, 94vw); display: flex; flex-direction: column; background: #fcf9f1; border-radius: 8px; overflow: hidden; box-shadow: 0 10px 40px rgba(0,0,0,.45); }
  #guide-box .bar { display: flex; justify-content: space-between; align-items: center; padding: 0.35rem 0.8rem; background: #2b2418; color: #fcf9f1; font-size: 0.85rem; }
  #guide-box .bar button { font: inherit; color: #fcf9f1; background: none; border: 1px solid #6b5d3d; border-radius: 4px; padding: 0.15rem 0.7rem; cursor: pointer; }
  #guide-frame { flex: 1; border: 0; width: 100%; }
</style>
</head>
<body>
<header>
  <h1>Domain Source</h1>
  <nav class="menubar" id="menubar">
    <button data-menu="file">File</button><button data-menu="edit">Edit</button><button data-menu="arrange">Arrange</button><button data-menu="import">Import</button><button data-menu="build">Build</button><button data-menu="help">Help</button>
  </nav>
  <div class="tabs">
    <button id="tab-write" class="on">Write</button>
    <button id="tab-format">Format</button>
    <button id="tab-records" title="Species, subspecies and features, with their scores">Records</button>
  </div>
  <div class="right">
    <span id="status"></span>
    <button id="symbol-check" class="tool" title="Every symbol beside its word, with guide lines, to check that they line up">Symbol check</button>
    <label title="The editor window in dark colors; the book's previews keep their own theme"><input type="checkbox" id="ui-dark-toggle"> Dark window</label>
    <label><input type="checkbox" id="mono"> Black and white</label>
  </div>
</header>
<div id="write" class="view on">
  <div class="left">
    <section class="tree-box"><div class="panel-head">Project</div><nav id="tree"></nav></section>
    <div class="handle h" id="handle-props" title="Drag to resize"></div>
    <section class="props-box"><div class="panel-head"><span class="ptabs"><button id="ptab-props" class="on">Properties</button><button id="ptab-preset" title="The preset the picked item draws with, as in the Format tab">Preset</button><button id="ptab-palette" title="The theme's named colors, each with its light and dark value">Palette</button></span></div>
      <div id="props-body"></div><div id="preset-body" hidden></div><div id="palette-body" hidden></div></section>
  </div>
  <div class="handle v" id="handle-left" title="Drag to resize"></div>
  <div class="middle">
    <div class="bar"><div><h2 id="text-title">Pick a section</h2><div class="file" id="text-file"></div></div>
      <div class="modes"><button id="mode-formatted" class="on" title="Headlines and body in their fonts, symbols drawn">Formatted</button><button id="mode-markup" title="The text as it's saved, markup showing">Markup</button></div></div>
    <div id="text"><div class="empty">Pick a section or sidebar in the project tree to write in it here.</div></div>
  </div>
  <div class="handle v" id="handle-right" title="Drag to resize"></div>
  <div class="right-panel"><div class="panel-head"><span><span id="preview-title">Preview</span><span id="preview-size"></span></span>
      <span class="panel-tools"><span class="seg"><button id="view-book" class="on" title="The book: the front matter, the chapters and the back matter">Book</button><button id="view-covers" title="The front cover and the spine, apart from the book">Covers</button></span>
        <select id="context" title="Draw the page as it reads in one place: a hardcover page, a tablet, a phone, the helper app"><option value="">Fit the panel</option></select>
        <select id="scheme" title="The reading theme: light, dark, or whichever the computer is set to"><option value="light">Light</option><option value="device">As the computer is set</option></select>
        <button id="lock" title="Keep the panel's width when you pick a context; the page scales to fit">Lock width</button>
        <button id="boxes" title="Outline every chapter, section, sidebar and block; click one to pick it, drag over paragraphs to make a section">Boxes</button></span></div>
    <div id="make-bar" hidden><span id="make-text"></span><button id="make-go">Make section</button><button id="make-cancel" class="quiet">Cancel</button></div>
    <div id="stage"><div id="sizer"><iframe id="preview" src="/preview" title="Preview"></iframe></div></div></div>
</div>
<div id="menu" class="float" hidden></div>
<div id="topmenu" class="float" hidden></div>
<div id="dialog-back" hidden></div>
<div id="find" hidden></div>
<div id="guide-back" hidden><div id="guide-box"><div class="bar"><span>Domain Source user guide</span><button id="guide-close">Close (Esc)</button></div><iframe id="guide-frame" title="User guide"></iframe></div></div>
<div id="picker" class="float" hidden></div>
<div id="format" class="view">
  <iframe id="format-frame" title="Format editor"></iframe>
</div>
<div id="records" class="view">
  <iframe id="records-frame" title="Records"></iframe>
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
  // A shadow or an outline on the letters (Matt, 2026-12-31), in its parts: across, down, blur and
  // color for a shadow; width and color for an outline. Blur starts at 0, since he likes them sharp.
  // Empty parts take the start value (or what's inherited, shown greyed); commit gets the whole value.
  function effectInput(type, value, inherited, commit, live) {
    var keys = type === 'outline' ? ['w', 'color'] : ['x', 'y', 'blur', 'color'];
    var start = type === 'outline' ? { w: '1px', color: '#000000' } : { x: '2px', y: '2px', blur: '0px', color: '#000000b3' };
    var tips = { x: 'Across (negative goes left)', y: 'Down (negative goes up)', blur: 'Blur: 0 keeps the edge sharp', w: 'Width of the outline round the letters',
                 color: 'Color: a palette color, or one with an opacity' };
    function split(v) {
      v = (v || '').trim();
      if (!v || v === 'none') return {};
      var m = type === 'outline' ? /^(\S+)\s+(.+)$/.exec(v) : /^(-?[\d.]+[a-z]*)\s+(-?[\d.]+[a-z]*)(?:\s+([\d.]+[a-z]*))?\s+(.+)$/.exec(v);
      if (!m) return {};
      return type === 'outline' ? { w: m[1], color: m[2] } : { x: m[1], y: m[2], blur: m[3] || '0px', color: m[4] };
    }
    var own = split(value), from = split(inherited), inputs = {};
    function whole() { return keys.map(function (k) { return (inputs[k].value.trim() || from[k] || start[k]); }).join(' '); }
    var box = el('span', { className: 'fx fx-' + type });
    keys.forEach(function (k) {
      var i = el('input', { value: own[k] || '', placeholder: from[k] || start[k], title: tips[k], className: 'fx-' + k });
      i.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') i.blur(); });
      i.addEventListener('change', function () { commit(whole()); });
      if (k === 'color') i.addEventListener('input', function () { if (live) live(whole()); });
      inputs[k] = i;
      box.appendChild(i);
      if (k === 'color' && window.ColorPick) window.ColorPick.enhance(i, { alpha: true });
    });
    return box;
  }
  function getJson(url) { return fetch(url).then(function (r) { if (!r.ok) throw new Error(r.statusText); return r.json(); }); }

  // ---- the window's own theme (dark unless switched to light; every tab follows) ----
  (function () {
    var box = $('ui-dark-toggle');
    if (!box || !window.uiTheme) return;
    box.checked = document.documentElement.classList.contains('ui-dark');
    box.addEventListener('change', function () { window.uiTheme.set(box.checked ? 'dark' : 'light'); });
  })();

  // ---- where the window was (Matt, 2026-12-28): the tab, the picked item and the item in the
  // properties, kept per project, so the editor opens on the screen it was closed on. The Records
  // and Format tabs keep their own place the same way.
  function screenKey() { return 'domain-source-screen.' + (project ? project.id : ''); }
  function screen() { try { return JSON.parse(localStorage.getItem(screenKey()) || '{}') || {}; } catch (e) { return {}; } }
  function remember(change) {
    if (!project || restoring) return;
    var s = screen();
    Object.keys(change).forEach(function (k) { s[k] = change[k]; });
    try { localStorage.setItem(screenKey(), JSON.stringify(s)); } catch (e) { }
  }
  var restoring = false;

  // ---- tabs ----
  function show(view) {
    remember({ tab: view });
    ['write', 'format', 'records'].forEach(function (v) {
      $(v).className = 'view' + (v === view ? ' on' : '');
      $('tab-' + v).className = v === view ? 'on' : '';
    });
    // The Format tab's preview draws the book as saved when the tab opened; draw it again each time
    // the tab comes back, so what changed in the Write tab (the book's details too) shows there.
    if (view === 'format') { if (!$('format-frame').src) $('format-frame').src = '/format'; else refreshFormat(); }
    if (view === 'write' && typeof restorePreviewScroll === 'function') restorePreviewScroll();
    if (view === 'records') {
      var rf = $('records-frame');
      if (!rf.src) rf.src = '/records';
      else if (rf.contentWindow && rf.contentWindow.recordsRefresh) rf.contentWindow.recordsRefresh();
    }
  }
  function refreshFormat() {
    var w = $('format-frame').src && $('format-frame').contentWindow;
    if (w && w.formatRefresh) w.formatRefresh();
  }
  $('tab-write').addEventListener('click', function () { show('write'); });
  $('tab-format').addEventListener('click', function () { show('format'); });
  $('tab-records').addEventListener('click', function () { show('records'); });

  // ---- project tree ----
  function loadProject() {
    return getJson('/api/project').then(function (p) { project = p; renderTree(); if (selected) select(selected.id, true); if (typeof inspect !== 'undefined') inspect.relabel(); });
  }
  function item(id) {
    var found = null;
    project.chapters.forEach(function (c) {
      c.sections.concat(c.sidebars).forEach(function (s) { if (s.id === id) found = { item: s, chapter: c }; });
    });
    return found;
  }
  // Sections picked together (Matt, 2026-12-31: "select more than one item at a time and copy
  // the group"): Ctrl+click adds or takes away one, Shift+click picks the run from the last one,
  // all in one chapter. A plain click picks just the one, as before.
  var picked = [], pickedFrom = null;
  function pickSection(s, ev) {
    var c = project.chapters.filter(function (x) { return x.sections.some(function (y) { return y.id === s.id; }); })[0];
    var ids = c ? c.sections.map(function (x) { return x.id; }) : [];
    if (picked.length && !picked.every(function (id) { return ids.indexOf(id) >= 0; })) picked = [];
    if (!picked.length && selected && ids.indexOf(selected.id) >= 0) picked = [selected.id];
    if (ev.shiftKey && (pickedFrom || picked.length)) {
      var a = ids.indexOf(pickedFrom || picked[picked.length - 1]), b = ids.indexOf(s.id);
      picked = ids.slice(Math.min(a, b), Math.max(a, b) + 1);
    } else {
      var at = picked.indexOf(s.id);
      if (at >= 0) picked.splice(at, 1); else picked.push(s.id);
      pickedFrom = s.id;
    }
    picked = ids.filter(function (id) { return picked.indexOf(id) >= 0; });
    status(picked.length > 1 ? picked.length + ' sections picked: right-click one to group or copy them' : '');
    renderTree();
  }
  function entry(s) {
    var label = s.name + (s.kind === 'sidebar' ? ' (' + s.preset + ')' : '');
    var b = el('button', { className: (selected && selected.id === s.id ? 'on' : '') + (picked.length > 1 && picked.indexOf(s.id) >= 0 ? ' picked' : ''),
      title: s.id + (s.kind === 'section' ? ' (right-click to arrange; Ctrl or Shift+click to pick several)' : ' (right-click to arrange)'),
      onclick: function (ev) {
        if (s.kind === 'section' && (ev.ctrlKey || ev.metaKey || ev.shiftKey)) { ev.preventDefault(); pickSection(s, ev); return; }
        picked = []; pickedFrom = s.id; select(s.id);
      } }, [label + ' ', el('span', { className: 'count', textContent: s.blocks + '' })]);
    b.dataset.kind = s.kind; b.dataset.id = s.id;
    return el('li', {}, [b]);
  }
  /** A chapter's sections, each run that shares a group in a fold of its own named for it. */
  function sectionList(c) {
    var ul = el('ul'), i = 0;
    while (i < c.sections.length) {
      var s = c.sections[i], g = s.group;
      if (!g) { ul.appendChild(entry(s)); i++; continue; }
      var run = [];
      while (i < c.sections.length && c.sections[i].group === g) run.push(c.sections[i++]);
      var d = foldable('group:' + c.id + ':' + g, { className: 'sec-group' });
      if (run.some(function (x) { return selected && x.id === selected.id; })) d.open = true;
      var head = el('summary', { title: 'Group ' + g + ' (right-click to copy, rename or ungroup it)' }, [g + ' ', el('span', { className: 'count', textContent: run.length + '' })]);
      head.dataset.kind = 'group'; head.dataset.chapter = c.id; head.dataset.group = g;
      d.appendChild(head);
      d.appendChild(el('ul', {}, run.map(entry)));
      ul.appendChild(el('li', {}, [d]));
    }
    return ul;
  }
  // Which branches of the tree are open (Matt, 2026-12-26: everything starts folded, so the tree
  // opens on its headings, and a fold stays as he left it). Kept per project across reloads;
  // picking a section opens only its own chapter and group, and every other fold stays put.
  var treeOpen = null;
  function openKeys() {
    if (treeOpen && treeOpen.project === project.id) return treeOpen.keys;
    var keys = {};
    try { keys = JSON.parse(localStorage.getItem('domain-source-tree.' + project.id) || '{}') || {}; } catch (e) { }
    treeOpen = { project: project.id, keys: keys };
    return keys;
  }
  function setOpen(key, open) {
    var keys = openKeys();
    if (!!keys[key] === !!open) return;
    if (open) keys[key] = true; else delete keys[key];
    try { localStorage.setItem('domain-source-tree.' + project.id, JSON.stringify(keys)); } catch (e) { }
  }
  function foldable(key, props) {
    var d = el('details', props);
    d.open = !!openKeys()[key];
    d.addEventListener('toggle', function () { setOpen(key, d.open); });
    return d;
  }
  /** Opens the chapter (and its group) a section is in, leaving every other fold as it is. */
  function openPath(chapter) {
    if (!chapter) return;
    setOpen('chapter:' + chapter.id, true);
    if (chapter.part && chapter.part !== 'chapters') setOpen('part:' + chapter.part, true);
    if (chapter.bookPart) setOpen('bookpart:' + chapter.bookPart, true);
  }
  function renderTree() {
    var tree = $('tree');
    tree.textContent = '';
    var pub = el('button', { className: 'pub' + (props.current() === project.id ? ' on' : ''), textContent: project.title, title: project.file,
      onclick: function () { props.show(project.id); renderTree(); } });
    pub.dataset.kind = 'publication'; pub.dataset.id = project.id;
    tree.appendChild(pub);
    // The covers, front matter and back matter each sit in a group of their own, apart from the
    // chapters (Matt, 2026-12-26: "editable and distinct away from the main project, kind of like
    // Scrivener"). A page drawn from the project (contents, glossary, index, the art page) has no
    // sections; picking it shows what it is and scrolls the preview to it.
    var partLabels = { covers: 'Covers', front: 'Front matter', back: 'Back matter' };
    var lastPart = null, holder = tree;
    project.chapters.forEach(function (c) {
      var part = c.part || 'chapters';
      if (part !== lastPart) {
        lastPart = part;
        if (partLabels[part]) {
          var group = foldable('part:' + part, { className: 'part part-' + part });
          group.appendChild(el('summary', { className: 'part-head', textContent: partLabels[part] }));
          tree.appendChild(group);
          holder = group;
        } else holder = tree;
      }
      // A book part (Matt, 2027-01-01) folds the chapters after it, up to the next part, as a group
      // folds its sections. Chapters before the first part (an introduction) sit in none.
      if (c.kind === 'part') {
        var head = el('button', { className: 'chap bookpart-head' + (props.current() === c.id ? ' on' : ''),
          textContent: (c.number != null ? 'Part ' + c.number + ': ' : '') + c.title, title: c.file + ' (a book part: the chapters under it)',
          onclick: function (ev) {
            ev.preventDefault(); props.show(c.id); renderTree();
            // It draws nothing of its own, so the preview goes to its first chapter.
            var first = project.chapters.filter(function (x) { return x.bookPart === c.id; })[0];
            scrollPreview(first ? first.id : c.id);
          } });
        head.dataset.kind = 'chapter'; head.dataset.id = c.id;
        var fold = foldable('bookpart:' + c.id, { className: 'bookpart' });
        fold.appendChild(el('summary', {}, [head]));
        tree.appendChild(fold);
        holder = fold;
        return;
      }
      if (c.hasText === false) {
        var page = el('button', { className: 'chap page' + (props.current() === c.id ? ' on' : ''), textContent: c.title, title: c.file + ' (drawn from the project)',
          onclick: function () { props.show(c.id); renderTree(); scrollPreview(c.id); } });
        page.dataset.kind = 'chapter'; page.dataset.id = c.id;
        holder.appendChild(el('div', { className: 'page-row' }, [page]));
        return;
      }
      var name = el('button', { className: 'chap' + (props.current() === c.id ? ' on' : ''), textContent: (c.number != null ? c.number + ': ' : '') + c.title, title: c.file,
        onclick: function (ev) { ev.preventDefault(); props.show(c.id); renderTree(); scrollPreview(c.id); } });
      name.dataset.kind = 'chapter'; name.dataset.id = c.id;
      var d = foldable('chapter:' + c.id, {});
      d.appendChild(el('summary', {}, [name]));
      d.appendChild(sectionList(c));
      if (c.sidebars.length) {
        d.appendChild(el('div', { className: 'group', textContent: 'Sidebars and notes' }));
        d.appendChild(el('ul', {}, c.sidebars.map(entry)));
      }
      if (c.unplaced) d.appendChild(el('div', { className: 'warn', textContent: c.unplaced + ' block(s) in no section yet; run check to place them.' }));
      holder.appendChild(d);
    });
  }

  // ---- selection: text, properties, preview ----
  function select(id, quiet) {
    var found = item(id);
    if (!found) { selected = null; renderTree(); return Promise.resolve(); }
    var same = selected && selected.id === id;
    selected = found.item;
    if (!quiet) remember({ item: id });
    if (!quiet) { props.show(id); openPath(found.chapter); }
    else if (!editor.active()) props.refresh();
    renderTree();
    $('text-title').textContent = selected.name;
    $('text-file').textContent = selected.file;
    var opened = (!quiet || !editor.busy()) && !(same && !quiet && editor.isOpen(id)) ? editor.open(selected.kind === 'passage' ? null : id, found.chapter) : Promise.resolve();
    if (!quiet) scrollPreview(id);
    return opened || Promise.resolve();
  }

  // ---- properties: each one's own value, or what it inherits and from where ----
  var props = (function () {
    var current = null, seq = 0;
    function post(body) {
      return fetch('/api/props', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body) })
        .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); });
    }
    function show(id) {
      current = id;
      remember({ props: id });
      var mine = ++seq;
      return getJson('/api/props?id=' + encodeURIComponent(id)).then(function (d) { if (mine === seq) draw(d); })
        .catch(function () { if (mine === seq) showRows([['ID', id]], 'Nothing has this ID any more.'); });
    }
    function inherited(f) {
      if (f.inherited == null || f.inherited === '') return f.from === 'theme' ? 'the page default' : 'none';
      return f.inherited;
    }
    function control(f, d) {
      var own = f.value != null && f.value !== '';
      if (!f.editable) return el('span', { className: 'ro', textContent: inherited(f) });
      if (f.type === 'shadow' || f.type === 'outline')
        return effectInput(f.type, own ? f.value : '', f.inherited, function (v) { set(d, f, v); });
      var input;
      if (f.choices) {
        input = el('select');
        var blankLabel = f.group === 'format' ? 'inherit (' + inherited(f) + ')' : f.group === 'print' ? 'default (' + inherited(f) + ')' : f.key === 'preset' ? 'body text' : '';
        if (f.group === 'format' || f.group === 'print' || f.canReset || (f.key === 'preset' && d.kind === 'paragraph')) input.appendChild(el('option', { value: '', textContent: blankLabel }));
        f.choices.filter(function (c) { return c !== ''; }).forEach(function (c) { input.appendChild(el('option', { value: c, textContent: c })); });
        input.value = own ? f.value : '';
      } else {
        input = el('input', { type: 'text', value: own ? f.value : '', placeholder: f.group === 'format' || f.group === 'print' ? inherited(f) : '' });
        input.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') input.blur(); if (ev.key === 'Escape') { input.value = own ? f.value : ''; input.blur(); } });
      }
      input.addEventListener('change', function () { set(d, f, input.value); });
      if (f.type === 'color' && input.tagName === 'INPUT' && window.ColorPick) {
        var w = el('span', { className: 'cp-wrap' }, [input]);
        window.ColorPick.enhance(input, { alpha: true, transparent: f.key === 'background' });
        return w;
      }
      return input;
    }
    function set(d, f, v) {
      v = v.trim();
      if (f.group === 'item' && !v && !f.canReset && !(f.key === 'preset' && d.kind === 'paragraph')) { status(f.label + " can't be empty."); show(d.id); return; }
      return post({ id: d.id, key: f.key, value: v === '' ? null : v })
        .then(function (res) { status(res.message); if (f.group === 'details') refreshFormat(); }, function (e) { status(e.message); })
        .then(function () { return show(d.id); });
    }
    function row(f, d) {
      var own = f.value != null && f.value !== '';
      var r = el('div', { className: 'prop' + (own && f.group === 'format' ? ' own' : '') });
      r.dataset.key = f.key;
      r.appendChild(el('label', { textContent: f.label }));
      r.appendChild(control(f, d));
      r.appendChild(own && f.canReset ? el('button', { className: 'reset', textContent: '\u00d7', title: 'Take this away, so it inherits again',
        onclick: function () { set(d, f, ''); } }) : el('span'));
      if (f.group === 'format' && f.from) {
        var from = el('div', { className: 'from' });
        if (f.type === 'color' && f.inherited) from.appendChild(el('span', { className: 'swatch', style: 'background:' + (window.ColorPick ? window.ColorPick.css(f.inherited) : f.inherited) }));
        from.appendChild(document.createTextNode((own ? 'instead of ' + inherited(f) + ', ' : '') + 'from ' + f.from));
        r.appendChild(from);
      }
      return r;
    }
    function draw(d) {
      var body = $('props-body');
      body.textContent = '';
      var dl = el('dl');
      d.info.forEach(function (r) { dl.appendChild(el('dt', { textContent: r.label })); dl.appendChild(el('dd', { textContent: r.value })); });
      body.appendChild(dl);
      var item = d.fields.filter(function (f) { return f.group === 'item'; });
      var format = d.fields.filter(function (f) { return f.group === 'format'; });
      if (item.length) { body.appendChild(el('h3', { textContent: 'Properties' })); item.forEach(function (f) { body.appendChild(row(f, d)); }); }
      if (format.length) { body.appendChild(el('h3', { textContent: 'Format' })); format.forEach(function (f) { body.appendChild(row(f, d)); }); }
      // The book's details: what the covers, spine and title page print, saved in its records.
      var details = d.fields.filter(function (f) { return f.group === 'details'; });
      if (details.length) { body.appendChild(el('h3', { textContent: 'Book details', title: 'What the covers, the spine and the title page print. Saved in data/products and data/rulesets.' })); details.forEach(function (f) { body.appendChild(row(f, d)); }); }
      // The print page: one set of margins, header, footer and page numbers for the whole print version.
      var print = d.fields.filter(function (f) { return f.group === 'print'; });
      if (print.length) {
        body.appendChild(el('h3', { textContent: 'Print page', title: 'The printed page\u2019s margins, header, footer and page numbers, for the whole print version. Saved with the hardcover page in theme.yaml.' }));
        print.forEach(function (f) { body.appendChild(row(f, d)); });
        body.appendChild(el('div', { className: 'note', textContent: 'The Hardcover page preview draws real pages with these. Lengths like 0.75in, 18mm or 54pt. Columns are set under Format, for the book, a chapter or a section.' }));
      }
      if (d.fields.some(function (f) { return f.group === 'art'; })) artPanel(d, body);
      else artDrag.follow(null);
      if (d.note) body.appendChild(el('div', { className: 'note', textContent: d.note }));
      if (d.fields.some(function (f) { return f.key === 'opening'; })) openingArt(d, body);
      if (d.preset && typeof presets !== 'undefined') presets.follow(d.preset, d.id);
    }
    // Art (Matt, 2026-12-31): a box's picture, cropped at its edge, with its text drawn over it. The
    // picture is a file in the book's art/ folder; until it's there a placeholder stands in. Zoom and
    // the focus move the picture in its box (the sliders, or dragging it in the preview); past the
    // margins runs it to the paper's edge on a printed page.
    function artPanel(d, body) {
      var F = {};
      d.fields.filter(function (f) { return f.group === 'art'; }).forEach(function (f) { F[f.key] = f; });
      var pic = F.art && F.art.value ? F.art.value : null;
      body.appendChild(el('h3', { textContent: 'Art', title: 'A picture filling this box, cut off at its edge, with the box\u2019s text over it' }));
      var holder = el('div', { className: 'art-panel' });
      body.appendChild(holder);
      function upload() {
        var input = el('input', { type: 'file', accept: '.png,.jpg,.jpeg,.webp,.svg' });
        input.addEventListener('change', function () {
          var file = input.files && input.files[0];
          if (!file) return;
          status('Adding ' + file.name + '\u2026');
          var reader = new FileReader();
          reader.onload = function () {
            var data = String(reader.result).split(',')[1] || '';
            fetch('/api/art/upload', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify({ id: d.id, name: file.name, data: data }) })
              .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); })
              .then(function (r) { status(r.message); show(d.id); }, function (e) { status(e.message); });
          };
          reader.readAsDataURL(file);
        });
        input.click();
      }
      getJson('/api/art?id=' + encodeURIComponent(d.id)).then(function (a) {
        if (!pic) {
          holder.appendChild(el('div', { className: 'note', textContent: 'Make this box an art box: a picture fills it, cut off at its edge, and its text is drawn over the picture. Until the picture is in the book, a placeholder shows where it goes.' }));
          holder.appendChild(el('div', { className: 'art-buttons' }, [
            el('button', { textContent: 'Make it an art box', title: 'Shows a placeholder for ' + a.suggested + ' until you add the picture', onclick: function () { set(d, F.art, a.suggested); } }),
            el('button', { textContent: 'Add a picture\u2026', onclick: upload })]));
        } else {
          var thumb = el('div', { className: 'art-thumb' + (a.exists ? '' : ' missing') });
          if (a.exists) thumb.appendChild(el('img', { src: '/api/art/file?path=' + encodeURIComponent(pic) + '&t=' + Date.now(), alt: '' }));
          else thumb.appendChild(el('span', { textContent: 'Not in the book yet' }));
          holder.appendChild(el('div', { className: 'art-file' }, [thumb, el('div', {}, [el('code', { textContent: pic }),
            el('div', { className: 'from', textContent: a.exists ? 'in the book' : 'a placeholder shows until this file is in the book' })])]));
          var choose = el('select', { title: 'Show another picture that\u2019s in the book\u2019s art folder' });
          choose.appendChild(el('option', { value: '', textContent: a.pictures.length ? 'Pick one in the book\u2026' : 'No pictures in art/ yet' }));
          a.pictures.forEach(function (p) { choose.appendChild(el('option', { value: p, textContent: p })); });
          choose.addEventListener('change', function () { if (choose.value) set(d, F.art, choose.value); });
          holder.appendChild(el('div', { className: 'art-buttons' }, [
            el('button', { textContent: a.exists ? 'Replace\u2026' : 'Add the picture\u2026', onclick: upload }), choose,
            el('button', { textContent: 'Not an art box', title: 'Takes the picture setting off this box (the file stays in the book)', onclick: function () { set(d, F.art, ''); } })]));
          slider(F.art_zoom, 10, 400, 'Zoom');
          slider(F.art_x, 0, 100, 'Focus across');
          slider(F.art_y, 0, 100, 'Focus down');
          if (F.bleed) holder.appendChild(row(F.bleed, d));
          holder.appendChild(el('div', { className: 'note', textContent: 'Drag the picture in the preview to move it in its box, and hold Ctrl while scrolling over it to zoom. The box\u2019s text is drawn over the picture: set Height and Vertical align under Format, and the text\u2019s font, size, color and Align as for any box. Past the margins shows on the Hardcover page.' }));
        }
        artDrag.follow(pic ? d.id : null);
      }).catch(function (e) { holder.appendChild(el('div', { className: 'note', textContent: e.message })); });
      function slider(f, min, max, label) {
        if (!f) return;
        var now = parseFloat(f.value || f.inherited || '0');
        var range = el('input', { type: 'range', min: min, max: max, step: 1, value: now });
        var box = el('input', { type: 'text', value: f.value || '', placeholder: f.inherited || '', className: 'art-num' });
        range.addEventListener('input', function () { box.value = range.value + '%'; artDrag.live(d.id, f.key, range.value + '%'); });
        range.addEventListener('change', function () { set(d, f, range.value + '%'); });
        box.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') box.blur(); });
        box.addEventListener('change', function () { var v = box.value.trim(); set(d, f, v && !/%$/.test(v) ? v + '%' : v); });
        var r = el('div', { className: 'prop' + (f.value ? ' own' : '') }, [el('label', { textContent: label }), el('span', { className: 'art-slide' }, [range, box]),
          f.value ? el('button', { className: 'reset', textContent: '\u00d7', title: 'Back to ' + f.inherited, onclick: function () { set(d, f, ''); } }) : el('span')]);
        holder.appendChild(r);
      }
    }
    // Opening art (Matt, 2026-12-27): the publication shows the letter set and every chapter's word
    // picture; a chapter shows its own word picture and its letter. Click a slot to add or replace
    // its picture; the x takes it away. The pictures are saved where the openings look for them.
    function openingArt(d, body) {
      var holder = el('div');
      body.appendChild(el('h3', { textContent: 'Opening art', title: 'Pictures for chapters that open with letter art or word art' }));
      body.appendChild(holder);
      getJson('/api/opening-art').then(function (a) {
        var stamp = Date.now();
        function src(slot) { return '/api/opening-art/file?slot=' + encodeURIComponent(slot) + '&t=' + stamp; }
        function pick(slot) {
          var input = el('input', { type: 'file', accept: '.svg,.png,.webp,.jpg,.jpeg' });
          input.addEventListener('change', function () {
            var file = input.files && input.files[0];
            if (!file) return;
            var reader = new FileReader();
            reader.onload = function () {
              var data = String(reader.result).split(',')[1] || '';
              post2('/api/opening-art', { slot: slot, name: file.name, data: data }).then(function (r) { status(r.message); show(d.id); }, function (e) { status(e.message); });
            };
            reader.readAsDataURL(file);
          });
          input.click();
        }
        function remove(slot) {
          post2('/api/opening-art/remove', { slot: slot }).then(function (r) { status(r.message); show(d.id); }, function (e) { status(e.message); });
        }
        function wordRow(w) {
          return el('div', { className: 'art-row' }, [el('img', { src: src(w.slot), alt: '' }),
            el('div', { className: 'what' }, [el('div', { textContent: w.chapter }), el('div', { className: 'note', textContent: (w.word ? 'Opens with \u201c' + w.word + '\u201d. ' : '') + (w.file || 'No word picture yet.') })]),
            el('button', { textContent: w.file ? 'Replace\u2026' : 'Add\u2026', onclick: function () { pick(w.slot); } }),
            w.file ? el('button', { textContent: '\u00d7', title: 'Take the picture away', onclick: function () { remove(w.slot); } }) : null]);
        }
        function letterCell(l) {
          var cell = el('div', { className: 'art-slot' + (l.chapters.length ? ' used' : ''), title: (l.file || 'No picture for ' + l.letter + ' yet; click to add one') + (l.chapters.length ? '\nOpens: ' + l.chapters.join(', ') : ''),
            onclick: function () { pick(l.slot); } }, [el('img', { src: src(l.slot), alt: '' }), l.letter]);
          if (l.file) cell.appendChild(el('button', { className: 'x', textContent: '\u00d7', title: 'Take the picture away', onclick: function (ev) { ev.stopPropagation(); remove(l.slot); } }));
          return cell;
        }
        var mode = a.wide === a.small ? a.wide : a.wide + ', and ' + a.small + ' on small screens';
        if (d.kind === 'publication') {
          holder.appendChild(el('div', { className: 'note', textContent: 'The book opens its chapters with ' + mode + '. Letter art comes from ' + a.letterFolder + '/, one picture per letter; word art from a picture named dropword in each chapter\u2019s folder. A missing one draws the missing-art picture, in the preview and the built book alike.' }));
          holder.appendChild(el('div', { className: 'note', textContent: 'Letters (bold ones open a chapter):' }));
          var grid = el('div', { className: 'art-grid' });
          a.letters.forEach(function (l) { grid.appendChild(letterCell(l)); });
          holder.appendChild(grid);
          holder.appendChild(el('div', { className: 'note', textContent: 'Each chapter\u2019s word picture:' }));
          a.words.forEach(function (w) { holder.appendChild(wordRow(w)); });
        } else {
          var w = a.words.filter(function (x) { return x.chapterId === d.id; })[0];
          if (!w) return;
          holder.appendChild(wordRow(w));
          var key = w.word ? a.letters.filter(function (l) { return l.chapters.indexOf(w.chapter) >= 0; })[0] : null;
          if (key) holder.appendChild(el('div', { className: 'art-grid' }, [letterCell(key)]));
          holder.appendChild(el('div', { className: 'note', textContent: 'The letter is shared with every chapter that opens with it; the word picture is this chapter\u2019s own.' }));
        }
      }).catch(function (e) { holder.appendChild(el('div', { className: 'note', textContent: e.message })); });
    }
    function post2(url, body) {
      return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body) })
        .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); });
    }
    return { show: show, refresh: function () { if (current) return show(current); }, current: function () { return current; }, forget: function () { current = null; },
             set: function (id, key, value) { return post({ id: id, key: key, value: value }); } };
  })();
  function showRows(rows, note) {
    var dl = el('dl');
    rows.forEach(function (r) { dl.appendChild(el('dt', { textContent: r[0] })); dl.appendChild(el('dd', { textContent: r[1] })); });
    var body = $('props-body');
    body.textContent = '';
    body.appendChild(dl);
    if (note) body.appendChild(el('div', { className: 'note', textContent: note }));
  }
  /** Whether an ID is one of the covers' (a cover or spine page, or a section of one), which show in the Covers view. */
  function onCovers(id) {
    if (!project) return false;
    return project.chapters.some(function (c) {
      return c.part === 'covers' && (c.id === id || c.sections.some(function (s) { return s.id === id; }));
    });
  }
  // The preview follows what's being written (Matt, 2026-12-31: "when I click into a markup, I want
  // the preview to move to the relevant part of the document"): picking a section or clicking into a
  // block brings it into sight in the preview, unless it's in sight already. Only the preview scrolls
  // (not the window round it), it waits for a hardcover preview to finish laying out its pages, and a
  // redraw after a save keeps the followed block in sight rather than going back to where it was.
  var following = null, followedAt = 0;
  function bringIntoSight(id, smooth) {
    var f = $('preview'), w = f.contentWindow, doc = f.contentDocument, e = doc && doc.getElementById(id);
    if (!e) return;
    if (doc.documentElement.classList.contains('print-layout') && !w.domainPaged) {
      w.addEventListener('domain-paged', function once() { w.removeEventListener('domain-paged', once); bringIntoSight(id, smooth); });
      return;
    }
    var r = e.getBoundingClientRect(), h = w.innerHeight;
    if (r.top >= 0 && r.top < h * 0.85 && (r.bottom <= h || r.top < h * 0.3)) return;
    var top = Math.max(0, w.scrollY + r.top - Math.min(60, h * 0.1));
    if (smooth) w.scrollTo({ top: top, behavior: 'smooth' }); else w.scrollTo(0, top);
  }
  function scrollPreview(id) {
    following = id; followedAt = Date.now();
    function go() { bringIntoSight(id, true); }
    if (typeof display === 'undefined') return go();
    display.view(onCovers(id) ? 'covers' : 'book', go);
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
      // The page's stylesheet sets the theme's fonts, sizes and palette on :root, which matches
      // nothing inside this panel's shadow root; set them on the panel itself (:host) instead, or
      // every preset that draws from them (backgrounds, borders, headline fonts) comes out plain.
      // A redraw can start before a stylesheet asked for again has arrived (files changed while a
      // section opened): it draws with none rather than failing, and the load after it has one.
      return (pageCss || '').replace(/:root\b/g, ':host') + `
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
    function sheet() { return pageCss ? Promise.resolve() : fetch('/page.css').then(function (r) { return r.text(); }).then(function (t) { pageCss = t; }); }
    function load() {
      // The stylesheet is asked for again if it was let go while the blocks were on their way.
      return sheet().then(function () { return getJson('/api/blocks?owner=' + encodeURIComponent(owner)); })
        .then(function (d) { data = d; return sheet(); }).then(function () { draw(); });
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
    /** The block just before this one in the same section or sidebar, or null when it's the first. */
    function before(id) {
      var prev = null;
      (function walk(list) {
        list.forEach(function (b, i) {
          if (b.id === id) prev = i > 0 ? list[i - 1].id : null;
          if (b.children) walk(b.children);
        });
      })(data.blocks);
      return prev;
    }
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
    /** Starts a new block after one (or, with beforeId and no afterId, first in its owner, before that one). */
    function startNew(afterId, ownerId, beforeId) {
      return (act ? commit() : Promise.resolve()).then(function () {
        var o = ownerId || (afterId && info(afterId) ? info(afterId).owner : owner);
        act = { id: null, owner: o, after: afterId, original: '', isNew: true };
        var e = el('div', { className: 'blk' });
        var anchor = afterId ? find(afterId) : null, ahead = !afterId && beforeId ? find(beforeId) : null;
        if (anchor) anchor.after(e); else if (ahead) ahead.before(e); else root.querySelector('.doc').insertBefore(e, root.querySelector('.doc .add'));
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
          // Something new next to it (Matt, 2026-12-31): a paragraph, or whatever markup is typed (a heading, a box, an entry).
          ['Add before this', function () { run(function () { return startNew(before(id), b.owner, id); }); }],
          ['Add after this', function () { run(function () { return startNew(id, b.owner); }); }],
          null,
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
      m.style.top = Math.min(ev.clientY, window.innerHeight - 290) + 'px';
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
      props.show(b.id);
      renderTree();
    }
    /** Marks a block picked in the preview, scrolls to it and shows its properties, without opening it for writing. */
    function pick(id) {
      if (!root) return;
      root.querySelectorAll('.blk.active').forEach(function (x) { if (!act || x !== act.ta.parentNode) x.classList.remove('active'); });
      var e = find(id);
      if (e) { e.classList.add('active'); e.scrollIntoView({ block: 'center' }); }
      props.show(id);
      renderTree();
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
      pick: function (id) { return run(function () { pick(id); }); },
      startAtEnd: function () { return run(function () { var last = data && data.blocks.length ? data.blocks[data.blocks.length - 1].id : null; return startNew(last); }); },
      isOpen: function (id) { return owner === id && !!data; },
      active: function () { return !!act; },
      busy: function () { return !!act; },
      refresh: function () { if (!act && owner) return run(load); },
      // Saves the paragraph being typed in, as clicking out of it does (before the window closes).
      flush: function () { return run(function () { return act ? commit() : null; }); },
      forgetAddresses: function () { addresses = null; pageCss = null; },
    };
  })();

  // ---- the preset panel: the picked item's preset, with a box diagram to drag or type ----
  var presets = (function () {
    var theme = null, name = null, live = {}, followed = null;
    var BOX = ['padding', 'border_width', 'border_color', 'border_radius', 'width', 'drop_shadow', 'inner_shadow'];
    var STEP = { px: 1, rem: 0.05, em: 0.05, pt: 0.5, '%': 1 };

    function save(changes) {
      var body = { presets: {}, roles: {}, fonts: {} };
      body.presets[name] = changes;
      return fetch('/api/save', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body) })
        .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); })
        .then(function (res) { status(res.message + ' in theme.yaml'); }, function (e) { status(e.message); })
        .then(load);
    }
    function load() {
      return getJson('/api/theme').then(function (t) { theme = t; draw(); });
    }
    function preset() { return theme && theme.presets.filter(function (p) { return p.name === name; })[0]; }
    function specs(kind) {
      return theme.catalog.presets.filter(function (s) { return !s.kinds || s.kinds.indexOf(kind) >= 0; });
    }

    // ---- lengths: "0.8rem 1rem" <-> four sides, and a nudge by drag ----
    function sides(v) {
      var a = (v || '0px').trim().split(/\s+/);
      return [a[0], a[1] || a[0], a[2] || a[0], a[3] || a[1] || a[0]];
    }
    function shorthand(s) {
      if (s[0] === s[1] && s[1] === s[2] && s[2] === s[3]) return s[0];
      if (s[0] === s[2] && s[1] === s[3]) return s[0] + ' ' + s[1];
      if (s[1] === s[3]) return s[0] + ' ' + s[1] + ' ' + s[2];
      return s.join(' ');
    }
    function nudge(v, px) {
      var m = /^(-?[\d.]+)([a-z%]*)$/.exec((v || '0px').trim());
      if (!m) return v;
      var unit = m[2] || 'px', step = STEP[unit] || 0.05;
      var n = Math.max(0, parseFloat(m[1]) + Math.round(px / 3) * step);
      var digits = step < 1 ? 2 : 0;
      return (+n.toFixed(digits)) + unit;
    }

    // ---- live view in the preview while dragging; saved on release ----
    function showLive() {
      var d = $('preview').contentDocument;
      if (!d || !d.head) return;
      var st = d.getElementById('preset-live');
      if (!st) { st = d.createElement('style'); st.id = 'preset-live'; d.head.appendChild(st); }
      var css = [];
      if (live.padding) css.push('padding: ' + live.padding);
      if (live.border_width) css.push('border-width: ' + live.border_width);
      if (live.border_radius) css.push('border-radius: ' + live.border_radius);
      if (live.width) css.push('width: ' + live.width);
      var colorProp = { color: 'color', background: 'background', border_color: 'border-color' }[live.key];
      if (colorProp && live.value) css.push(colorProp + ': ' + cssValue(live.value));
      if (live.key === 'text_shadow' && live.value) css.push('text-shadow: ' + cssValue(live.value));
      if (live.key === 'text_outline' && live.value) {
        var ow = live.value.split(/\s+/);
        css.push('-webkit-text-stroke: calc(' + ow[0] + ' * 2) ' + cssValue(ow.slice(1).join(' ')) + '; paint-order: stroke fill');
      }
      if (live.drop_shadow || live.inner_shadow) {
        var p = preset(), drop = live.drop_shadow || (p && p.props.drop_shadow), inner = live.inner_shadow || (p && p.props.inner_shadow);
        var list = [];
        if (drop) list.push(cssValue(drop));
        if (inner) list.push('inset ' + cssValue(inner));
        if (list.length) css.push('box-shadow: ' + list.join(', '));
      }
      st.textContent = css.length ? '.preset-' + name + ' { ' + css.map(function (c) { return c + ' !important'; }).join('; ') + '; }' : '';
    }

    /** A preset value as CSS for the live view: a palette name becomes its variable, as on the page. */
    function cssValue(v) {
      v = (v || '').trim();
      var m = /^([a-z][a-z0-9-]*)(?:\s+(\d{1,3})%)?$/.exec(v);
      if (!m || !window.ColorPick || !window.ColorPick.palette().some(function (e) { return e.name === m[1]; })) {
        var sh = /^(.*\s)([a-z][a-z0-9-]*)(?:\s+(\d{1,3})%)?$/.exec(v);
        return sh && /\d/.test(sh[1]) && window.ColorPick && window.ColorPick.palette().some(function (e) { return e.name === sh[2]; }) ? sh[1] + cssValue(sh[2] + (sh[3] ? ' ' + sh[3] + '%' : '')) : v;
      }
      return m[2] && +m[2] < 100 ? 'color-mix(in srgb, var(--pal-' + m[1] + ') ' + m[2] + '%, transparent)' : 'var(--pal-' + m[1] + ')';
    }

    function boxInput(key, side, value, cls) {
      var i = el('input', { className: cls, value: value || '', placeholder: key === 'border_width' ? 'none' : key === 'border_radius' ? 'square' : '0', title: (key === 'border_radius' ? 'corner rounding' : key.replace('_', ' ')) + (side != null ? ' (' + ['top', 'right', 'bottom', 'left'][side] + ')' : '') });
      i.dataset.key = key;
      if (side != null) i.dataset.side = side;
      i.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') i.blur(); });
      i.addEventListener('change', function () { commitInput(i); });
      return i;
    }
    function commitInput(i) {
      var p = preset(), key = i.dataset.key, v = i.value.trim();
      if (key === 'padding') {
        var s = sides(p.props.padding);
        s[+i.dataset.side] = v || '0px';
        v = shorthand(s);
      }
      var change = {}; change[key] = v === '' ? null : v;
      save(change);
    }
    function diagram(p) {
      var pad = sides(p.props.padding || '0px');
      var padBox = el('div', { className: 'bx-pad' }, [el('span', { className: 'bx-label', textContent: 'padding' }),
        boxInput('padding', 0, pad[0], 'bx-t'), boxInput('padding', 3, pad[3], 'bx-l'),
        el('div', { className: 'bx-mid' }, [el('div', { className: 'bx-content' }, p.kind === 'container' && (p.props.placement || 'inline') === 'margin'
          ? ['width ', boxInput('width', null, p.props.width || '15rem', '')] : ['text'])]),
        boxInput('padding', 1, pad[1], 'bx-r'), boxInput('padding', 2, pad[2], 'bx-b')]);
      var border = el('div', { className: 'bx-border', style: 'border-radius:' + (p.props.border_radius || '0') }, [el('span', { className: 'bx-label', textContent: 'border' }),
        boxInput('border_width', null, p.props.border_width, 'bx-t'), el('span', { className: 'bx-l' }), el('div', { className: 'bx-mid' }, [padBox]),
        el('span', { className: 'bx-r' }), el('span', { className: 'bx-b', style: 'color:#6b5d3d' }, ['corners ', boxInput('border_radius', null, p.props.border_radius, '')])]);
      wireDrag(border, 'border_width', p);
      wireDrag(padBox, 'padding', p);
      return el('div', { className: 'bx' }, [border, el('div', { className: 'bx-hint', textContent: 'Type a value, or drag a side of the border or the padding.' }), shadows(p)]);
    }

    // ---- shadows: a drop shadow under the box and an inner one for an embossed look ----
    // Each is "across down blur color"; blur starts at 0, since Matt likes them sharp.
    var SHADOW = { drop_shadow: { label: 'Drop shadow', start: '2px 2px 0px #0000001f', help: 'under the box' },
                   inner_shadow: { label: 'Inner shadow', start: '1px 1px 0px #00000026', help: 'inside the edge, for an embossed look' } };
    function splitShadow(v) {
      var m = /^\s*(-?[\d.]+[a-z%]*)\s+(-?[\d.]+[a-z%]*)(?:\s+(-?[\d.]+[a-z%]*))?\s+(.+?)\s*$/.exec(v || '');
      return m ? { x: m[1], y: m[2], blur: m[3] || '0px', color: m[4] } : { x: '0px', y: '0px', blur: '0px', color: v || '' };
    }
    function shadows(p) {
      var box = el('div', { className: 'bx-shadows' });
      Object.keys(SHADOW).forEach(function (key) {
        var spec = SHADOW[key], v = p.props[key];
        if (v == null) {
          box.appendChild(el('button', { className: 'bx-add', textContent: '+ ' + spec.label, title: 'A sharp ' + spec.label.toLowerCase() + ', ' + spec.help,
            onclick: function () { var c = {}; c[key] = spec.start; save(c); } }));
          return;
        }
        var s = splitShadow(v);
        function part(name, title) {
          var i = el('input', { value: s[name], title: title });
          i.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') i.blur(); });
          i.addEventListener('change', function () { s[name] = i.value.trim() || '0px'; commit(); });
          return i;
        }
        var color = el('input', { value: s.color, title: 'Shadow color: a palette color, or one with an opacity' });
        color.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') color.blur(); });
        color.addEventListener('input', function () { s.color = color.value.trim(); live[key] = [s.x, s.y, s.blur, s.color].join(' '); showLive(); });
        color.addEventListener('change', function () { s.color = color.value.trim() || '#00000026'; commit(); });
        function commit() { var c = {}; c[key] = [s.x, s.y, s.blur, s.color].join(' '); live = {}; save(c); }
        var row = el('div', { className: 'bx-shadow' }, [el('span', { className: 'bx-shadow-name', textContent: spec.label, title: spec.help }),
          part('x', 'Across (negative goes left)'), part('y', 'Down (negative goes up)'), part('blur', 'Blur: 0 keeps the edge sharp'), color,
          el('button', { className: 'reset', textContent: '\u00d7', title: 'Take the ' + spec.label.toLowerCase() + ' off', onclick: function () { var c = {}; c[key] = null; save(c); } })]);
        box.appendChild(row);
        if (window.ColorPick) window.ColorPick.enhance(color, { alpha: true });
      });
      if (box.querySelector('.bx-shadow')) box.appendChild(el('div', { className: 'bx-hint', textContent: 'Across, down, blur, then the color.' }));
      return box;
    }
    function side(box, ev) {
      var r = box.getBoundingClientRect();
      var d = [ev.clientY - r.top, r.right - ev.clientX, r.bottom - ev.clientY, ev.clientX - r.left];
      return d.indexOf(Math.min.apply(null, d));
    }
    function wireDrag(box, key, p) {
      box.addEventListener('pointermove', function (ev) {
        if (box.dataset.dragging) return;
        if (ev.target !== box) { box.classList.remove('drag-ns', 'drag-ew'); return; }
        var s = side(box, ev);
        box.classList.toggle('drag-ns', s % 2 === 0); box.classList.toggle('drag-ew', s % 2 === 1);
      });
      box.addEventListener('pointerdown', function (ev) {
        if (ev.target !== box || ev.button !== 0) return;
        ev.preventDefault(); ev.stopPropagation();
        var s = side(box, ev), x = ev.clientX, y = ev.clientY;
        var start = key === 'padding' ? sides(p.props.padding || '0px') : (p.props.border_width || '0px');
        box.dataset.dragging = '1';
        if (box.setPointerCapture) box.setPointerCapture(ev.pointerId);
        document.body.classList.add('dragging');
        function move(e) {
          // Outward makes it bigger: up for the top, right for the right side, and so on.
          var out = [y - e.clientY, e.clientX - x, e.clientY - y, x - e.clientX][s];
          if (key === 'padding') {
            var n = start.slice(); n[s] = nudge(start[s], out);
            live.padding = shorthand(n);
            box.querySelector('input[data-side="' + s + '"]').value = n[s];
          } else {
            live.border_width = nudge(start, out);
            box.querySelector('input[data-key="border_width"]').value = live.border_width;
          }
          showLive();
        }
        function up() {
          box.removeEventListener('pointermove', move);
          box.removeEventListener('pointerup', up);
          delete box.dataset.dragging;
          document.body.classList.remove('dragging');
          var change = {}; change[key] = live[key];
          live = {};
          if (change[key] && change[key] !== (key === 'padding' ? p.props.padding : p.props.border_width)) save(change);
        }
        box.addEventListener('pointermove', move);
        box.addEventListener('pointerup', up);
      });
    }

    function row(p, spec) {
      var v = p.props[spec.key];
      var r = el('div', { className: 'prop own' });
      r.dataset.key = spec.key;
      r.appendChild(el('label', { textContent: spec.key.replace(/_/g, ' '), title: spec.help }));
      var input;
      var options = spec.type === 'role' ? theme.roles.map(function (x) { return x.name; })
                  : spec.type === 'font' ? theme.fonts.map(function (x) { return x.name; }) : spec.options;
      if (spec.type === 'shadow' || spec.type === 'outline') {
        r.appendChild(effectInput(spec.type, v, '', function (nv) { var c = {}; c[spec.key] = nv; live = {}; save(c); },
          function (nv) { live = { key: spec.key, value: nv }; showLive(); }));
        r.appendChild(el('button', { className: 'reset', textContent: '\u00d7', title: 'Take this property off the preset',
          onclick: function () { var c = {}; c[spec.key] = null; save(c); } }));
        r.appendChild(el('div', { className: 'from', textContent: spec.help }));
        return r;
      }
      if (options) {
        input = el('select');
        options.forEach(function (o) { input.appendChild(el('option', { value: o, textContent: o })); });
        input.value = v;
      } else {
        input = el('input', { type: 'text', value: v });
        input.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') input.blur(); });
      }
      input.addEventListener('change', function () { var c = {}; c[spec.key] = input.value.trim() || null; live = {}; save(c); });
      r.appendChild(input);
      if (spec.type === 'color' && window.ColorPick) {
        window.ColorPick.wrap(input, { alpha: true, transparent: spec.key === 'background' });
        input.addEventListener('input', function () { live = { key: spec.key, value: input.value }; showLive(); });
      }
      r.appendChild(spec.key === 'role' ? el('span') : el('button', { className: 'reset', textContent: '\u00d7', title: 'Take this property off the preset',
        onclick: function () { var c = {}; c[spec.key] = null; save(c); } }));
      if (spec.type === 'color') r.appendChild(el('div', { className: 'from', textContent: spec.help }));
      return r;
    }
    function draw() {
      var body = $('preset-body');
      body.textContent = '';
      if (!theme) return;
      if (!name || !preset()) name = theme.presets.length ? theme.presets[0].name : null;
      var pick = el('select', { className: 'pick' });
      ['container', 'paragraph', 'table', 'inline'].forEach(function (k) {
        var list = theme.presets.filter(function (p) { return p.kind === k; });
        if (!list.length) return;
        var g = el('optgroup', { label: { container: 'Boxes', paragraph: 'Paragraphs', table: 'Tables', inline: 'Drawn by the renderer' }[k] });
        list.forEach(function (p) { g.appendChild(el('option', { value: p.name, textContent: p.name })); });
        pick.appendChild(g);
      });
      pick.value = name;
      pick.addEventListener('change', function () { name = pick.value; draw(); });
      body.appendChild(pick);
      var p = preset();
      if (!p) return;
      body.appendChild(el('div', { className: 'meta', textContent: p.kind + (p.kind === 'container' ? ', ' + (p.props.placement || 'inline') : '') +
        ' \u00b7 used ' + p.uses + (p.uses === 1 ? ' time' : ' times') + (p.builtIn ? '. ' + p.builtIn : '.') + ' A change here reaches everything that uses it.' }));
      var boxed = p.kind !== 'inline';
      if (boxed) body.appendChild(diagram(p));
      var all = specs(p.kind), shown = all.filter(function (sp) { return p.props[sp.key] != null && !(boxed && BOX.indexOf(sp.key) >= 0 && sp.key !== 'border_color'); });
      shown.forEach(function (sp) { body.appendChild(row(p, sp)); });
      var missing = all.filter(function (sp) { return p.props[sp.key] == null && !(boxed && ['padding', 'border_width', 'border_radius', 'width', 'drop_shadow', 'inner_shadow'].indexOf(sp.key) >= 0); });
      if (missing.length) {
        var add = el('select', { className: 'pick', style: 'font-weight:400;margin-top:0.5rem' }, [el('option', { value: '', textContent: '+ Add a property' })]);
        missing.forEach(function (sp) { add.appendChild(el('option', { value: sp.key, textContent: sp.key.replace(/_/g, ' ') + ': ' + sp.help })); });
        add.addEventListener('change', function () {
          var sp = missing.filter(function (x) { return x.key === add.value; })[0];
          if (sp) { var c = {}; c[sp.key] = sp.default; save(c); }
        });
        body.appendChild(add);
      }
      body.appendChild(el('div', { className: 'note', textContent: 'New presets, renames and deletes, roles and fonts are in the Format tab.' }));
    }
    function showTab(which) {
      ['props', 'preset', 'palette'].forEach(function (t) { $(t + '-body').hidden = which !== t; $('ptab-' + t).className = which === t ? 'on' : ''; });
      if (which === 'preset' && !theme) load();
      if (which === 'palette') palette.load();
    }
    $('ptab-props').addEventListener('click', function () { showTab('props'); });
    $('ptab-preset').addEventListener('click', function () { showTab('preset'); });
    $('ptab-palette').addEventListener('click', function () { showTab('palette'); });
    return {
      // The Preset tab follows the picked item's preset when another item is picked, or its preset
      // changes; not when the same item is drawn again after a save, which would throw away a preset
      // picked in the tab's own list (Matt, 2026-12-27: editing the endnote preset flipped the tab back
      // to the sidebar's).
      follow: function (n, id) {
        var key = (id || '') + '\u0000' + n;
        if (key === followed) return;
        followed = key;
        if (n === name) return;
        name = n; if (theme) draw();
      },
      refresh: function () { if (theme && !$('preset-body').hidden) return load(); theme = null; },
      current: function () { return name; },
    };
  })();

  // ---- the palette: named colors, each with a light and a dark value, assigned from the color picker ----
  var palette = (function () {
    var entries = null, loose = 0;
    function post(url, body) {
      return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body) })
        .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); })
        .then(function (res) { status(res.message + ' in theme.yaml'); }, function (e) { status(e.message); })
        .then(function () { if (window.ColorPick) window.ColorPick.refresh(); presets.refresh(); return load(); });
    }
    function load() {
      return Promise.all([getJson('/api/palette'), getJson('/api/palette/loose')]).then(function (r) { entries = r[0]; loose = r[1].count; draw(); });
    }
    function colorBox(value, title, onChange) {
      var i = el('input', { value: value, title: title, spellcheck: false });
      i.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') i.blur(); });
      i.addEventListener('change', function () { onChange(i.value.trim()); });
      var w = el('span', { className: 'cp-wrap' }, [i]);
      if (window.ColorPick) window.ColorPick.enhance(i, { alpha: false, palette: false });
      return { box: i, node: w };
    }
    function row(e) {
      var name = el('input', { className: 'pal-name', value: e.name, title: 'Rename it; the presets that use it follow', spellcheck: false });
      name.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') name.blur(); });
      name.addEventListener('change', function () { var to = name.value.trim(); if (to && to !== e.name) post('/api/palette/rename', { from: e.name, to: to }); else name.value = e.name; });
      var light = colorBox(e.light, 'The color in the light theme', function (v) { post('/api/palette/set', { name: e.name, light: v }); });
      var dark = colorBox(e.dark, 'The color in the dark theme', function (v) { post('/api/palette/set', { name: e.name, dark: v }); });
      // Suggest fills one side from the other by the dark window's rule; it only sets the color, so it can still be picked by hand.
      var toLight = el('button', { className: 'suggest', textContent: '\u2190', title: 'Suggest a light color from the dark one',
        onclick: function () { if (window.ColorPick) post('/api/palette/set', { name: e.name, light: window.ColorPick.toLight(e.dark, e.use) }); } });
      var toDark = el('button', { className: 'suggest', textContent: 'Suggest', title: 'Suggest a dark color from the light one (as a ' + e.use + ')',
        onclick: function () { if (window.ColorPick) post('/api/palette/set', { name: e.name, dark: window.ColorPick.toDark(e.light, e.use) }); } });
      var del = el('button', { className: 'reset', textContent: '\u00d7', title: e.users.length ? 'Used by ' + e.users.join(', ') + '; give those another color first' : 'Take it out of the palette',
        onclick: function () { post('/api/palette/delete', { name: e.name }); } });
      return [el('div', { className: 'pal-row' }, [name, light.node, toLight, dark.node, el('span', {}, [toDark, del])]),
              el('div', { className: 'pal-used', textContent: e.users.length ? 'Used by ' + e.users.join(', ') : 'Not used yet' })];
    }
    function draw() {
      var body = $('palette-body');
      body.textContent = '';
      if (!entries) return;
      if (loose) body.appendChild(el('div', { className: 'pal-move' }, [
        document.createTextNode(loose === 1 ? 'One color is written out by hand in the presets or the dark scheme.' : loose + ' colors are written out by hand in the presets or the dark scheme.'),
        el('div', { textContent: 'Moving them gives each a name and its dark color (the dark scheme\u2019s, or a suggested one), and the presets name it instead. Both themes look the same afterwards.' }),
        el('button', { textContent: 'Move them into the palette', onclick: function () { post('/api/palette/move', {}); } })]));
      if (entries.length) {
        body.appendChild(el('div', { className: 'pal-head' }, [el('span', { textContent: 'Name' }), el('span', { textContent: 'Light' }), el('span'), el('span', { textContent: 'Dark' }), el('span')]));
        entries.forEach(function (e) { row(e).forEach(function (n) { body.appendChild(n); }); });
      }
      var nm = el('input', { placeholder: 'name, like parchment', spellcheck: false });
      var lc = colorBox('', 'Its light color', function () { if (window.ColorPick && /^#[0-9a-f]{6}$/i.test(lc.box.value.trim())) dc.box.value = window.ColorPick.toDark(lc.box.value.trim(), 'surface'); dc.box.dispatchEvent(new Event('input')); });
      var dc = colorBox('', 'Its dark color (suggested from the light one; pick another if you like)', function () { });
      lc.box.placeholder = '#f4edda'; dc.box.placeholder = 'suggested';
      body.appendChild(el('div', { className: 'pal-add' }, [
        el('div', { className: 'pal-head' }, [el('span', { textContent: 'New color' })]),
        el('div', { className: 'pal-row' }, [nm, lc.node, el('span'), dc.node, el('span')]),
        el('button', { textContent: 'Add to the palette', onclick: function () {
          var l = lc.box.value.trim(), d = dc.box.value.trim() || (window.ColorPick && /^#[0-9a-f]{6}$/i.test(l) ? window.ColorPick.toDark(l, 'surface') : '');
          post('/api/palette/add', { name: nm.value.trim(), light: l, dark: d });
        } })]));
      body.appendChild(el('div', { className: 'note', textContent: 'A preset (or a section\u2019s format) picks these by name from any color box\u2019s swatch, at any opacity. The dark reading theme draws each with its dark color.' }));
    }
    return { load: load, refresh: function () { if (!$('palette-body').hidden) return load(); } };
  })();

  // ---- contexts and reading themes: the page as it reads on a phone, a tablet, a printed page ----
  var display = (function () {
    var contexts = [];
    function ctx() { var n = $('context').value; return contexts.filter(function (c) { return c.name === n; })[0] || null; }
    function url() {
      var c = ctx(), q = [];
      if (c) q.push('context=' + encodeURIComponent(c.name));
      if (layout.view === 'covers') q.push('view=covers');
      return '/preview' + (q.length ? '?' + q.join('&') : '');
    }
    /** Shows the book or the covers (Matt, 2026-12-27: the covers get an area of their own, out of the book's pages). */
    function view(which, then) {
      which = which === 'covers' ? 'covers' : 'book';
      $('view-book').className = which === 'book' ? 'on' : '';
      $('view-covers').className = which === 'covers' ? 'on' : '';
      if ((layout.view || 'book') === which) { if (then) then(); return; }
      layout.view = which;
      try { localStorage.setItem('domain-source-layout', JSON.stringify(layout)); } catch (e) { }
      var f = $('preview');
      if (then) f.addEventListener('load', function once() { f.removeEventListener('load', once); setTimeout(then, 50); });
      if (f.src.indexOf('/symbol-check') < 0) f.src = url();
      fit();
    }
    $('view-book').addEventListener('click', function () { view('book'); });
    $('view-covers').addEventListener('click', function () { view('covers'); });
    function fit() {
      var c = ctx(), stage = $('stage'), sizer = $('sizer'), f = $('preview');
      stage.classList.toggle('sized', !!c);
      if (!c) { sizer.style.width = sizer.style.height = ''; f.style.width = f.style.height = f.style.transform = ''; $('preview-size').textContent = ''; return; }
      var room = Math.max(120, stage.clientWidth), s = Math.min(1, room / c.width);
      // Every context scrolls top to bottom; the frame is as tall as the panel, at the context's scale.
      var h = Math.max(200, stage.clientHeight) / s;
      f.style.width = c.width + 'px'; f.style.height = Math.ceil(h) + 'px';
      f.style.transform = s < 1 ? 'scale(' + s + ')' : '';
      sizer.style.width = Math.floor(c.width * s) + 'px'; sizer.style.height = '100%';
      $('preview-size').textContent = '\u00b7 ' + c.label + ', ' + c.width + ' px' + (s < 1 ? ' at ' + Math.round(s * 100) + '%' : '');
    }
    function widen() {
      // Unless the width is locked, the panel takes the context's width (as far as the window allows).
      var c = ctx();
      if (!c || layout.lock) return;
      var start = $('handle-left').getBoundingClientRect().right;
      layout.middle = clamp(window.innerWidth - start - 7 - (c.width + 30), 220, window.innerWidth - start - 260);
      applyLayout();
      try { localStorage.setItem('domain-source-layout', JSON.stringify(layout)); } catch (e) { }
    }
    function scheme() {
      var d = $('preview').contentDocument, h = d && d.documentElement;
      if (!h) return;
      Array.prototype.slice.call(h.classList).forEach(function (c) { if (c.indexOf('scheme-') === 0) h.classList.remove(c); });
      var v = $('scheme').value;
      if (v !== 'device') h.classList.add('scheme-' + v);
    }
    function save() {
      layout.context = $('context').value; layout.scheme = $('scheme').value;
      try { localStorage.setItem('domain-source-layout', JSON.stringify(layout)); } catch (e) { }
    }
    $('context').addEventListener('change', function () {
      save(); widen();
      if ($('preview').src.indexOf('/symbol-check') < 0) $('preview').src = url();
      fit();
    });
    $('scheme').addEventListener('change', function () { save(); scheme(); });
    $('lock').addEventListener('click', function () {
      layout.lock = !layout.lock;
      $('lock').className = layout.lock ? 'on' : '';
      $('lock').textContent = layout.lock ? 'Width locked' : 'Lock width';
      try { localStorage.setItem('domain-source-layout', JSON.stringify(layout)); } catch (e) { }
    });
    window.addEventListener('resize', fit);
    function load() {
      return getJson('/api/display').then(function (d) {
        contexts = d.contexts;
        var sel = $('context');
        while (sel.options.length > 1) sel.remove(1);
        contexts.forEach(function (c) { sel.appendChild(el('option', { value: c.name, textContent: c.label + ' (' + c.width + ' px)' })); });
        var sch = $('scheme');
        while (sch.options.length > 2) sch.remove(2);
        d.schemes.filter(function (n) { return n !== 'light'; }).forEach(function (n) {
          sch.insertBefore(el('option', { value: n, textContent: n.charAt(0).toUpperCase() + n.slice(1) }), sch.options[sch.options.length - 1]);
        });
        if (layout.context && contexts.some(function (c) { return c.name === layout.context; })) sel.value = layout.context;
        if (layout.scheme && Array.prototype.some.call(sch.options, function (o) { return o.value === layout.scheme; })) sch.value = layout.scheme;
        $('lock').className = layout.lock ? 'on' : '';
        $('lock').textContent = layout.lock ? 'Width locked' : 'Lock width';
        $('view-book').className = layout.view === 'covers' ? '' : 'on';
        $('view-covers').className = layout.view === 'covers' ? 'on' : '';
        if (layout.view === 'covers' && $('preview').src.indexOf('view=covers') < 0 && $('preview').src.indexOf('/symbol-check') < 0) $('preview').src = url();
        if (ctx() && $('preview').src.indexOf('/symbol-check') < 0 && $('preview').src.indexOf('context=') < 0) $('preview').src = url();
        fit();
      }).catch(function () { });
    }
    return { load: load, fit: fit, scheme: scheme, url: url, view: view, current: function () { return layout.view === 'covers' ? 'covers' : 'book'; } };
  })();

  // ---- art boxes in the preview: drag the picture of the box being edited, Ctrl+scroll to zoom ----
  var artDrag = (function () {
    var id = null, drag = null, hooked = null;
    function doc() { try { return $('preview').contentDocument; } catch (e) { return null; } }
    function box() { var d = doc(); return id && d ? d.getElementById(id) : null; }
    function num(v, dflt) { var n = parseFloat(v); return isNaN(n) ? dflt : n; }
    function vars(e) {
      var cs = e.ownerDocument.defaultView.getComputedStyle(e);
      return { x: num(cs.getPropertyValue('--art-x'), 50), y: num(cs.getPropertyValue('--art-y'), 50), zoom: num(cs.getPropertyValue('--art-zoom'), 1) * 100 };
    }
    /** Shows a setting on the preview's box at once, before it's saved. */
    function live(boxId, key, value) {
      var d = doc(), e = d && d.getElementById(boxId);
      if (!e) return;
      if (key === 'art_x') e.style.setProperty('--art-x', value);
      if (key === 'art_y') e.style.setProperty('--art-y', value);
      if (key === 'art_zoom') e.style.setProperty('--art-zoom', String(num(value, 100) / 100));
    }
    function mark() {
      var d = doc();
      if (!d || !d.body) return;
      Array.prototype.forEach.call(d.querySelectorAll('.art-editing'), function (x) { x.classList.remove('art-editing'); });
      var e = box();
      if (e) e.classList.add('art-editing');
      if (!d.getElementById('art-drag-css')) {
        var st = d.createElement('style'); st.id = 'art-drag-css';
        st.textContent = '.art-editing { cursor: grab; outline: 2px dashed rgba(176, 68, 44, .7); outline-offset: -2px; } .art-editing.art-dragging { cursor: grabbing; }';
        d.head.appendChild(st);
      }
    }
    function hook() {
      var d = doc();
      if (!d || hooked === d) return;
      hooked = d;
      d.addEventListener('pointerdown', function (ev) {
        var e = box();
        if (!e || ev.button !== 0 || (typeof inspect !== 'undefined' && inspect.on()) || !e.contains(ev.target)) return;
        var v = vars(e), r = e.getBoundingClientRect();
        drag = { e: e, x0: ev.clientX, y0: ev.clientY, ax: v.x, ay: v.y, w: Math.max(1, r.width), h: Math.max(1, r.height), moved: false };
        e.classList.add('art-dragging');
        ev.preventDefault();
      }, true);
      d.addEventListener('pointermove', function (ev) {
        if (!drag) return;
        var dx = ev.clientX - drag.x0, dy = ev.clientY - drag.y0;
        if (!drag.moved && Math.abs(dx) + Math.abs(dy) < 3) return;
        drag.moved = true;
        // Dragging the picture right shows more of its left: the focus moves the other way.
        drag.nx = Math.max(0, Math.min(100, Math.round(drag.ax - dx / drag.w * 100)));
        drag.ny = Math.max(0, Math.min(100, Math.round(drag.ay - dy / drag.h * 100)));
        drag.e.style.setProperty('--art-x', drag.nx + '%');
        drag.e.style.setProperty('--art-y', drag.ny + '%');
      }, true);
      d.addEventListener('pointerup', function () {
        if (!drag) return;
        var g = drag; drag = null;
        g.e.classList.remove('art-dragging');
        if (!g.moved) return;
        var at = id;
        props.set(at, 'art_x', g.nx + '%').then(function () { return props.set(at, 'art_y', g.ny + '%'); })
          .then(function (r) { status('Moved the picture: focus ' + g.nx + '% across, ' + g.ny + '% down'); props.refresh(); }, function (e) { status(e.message); });
      }, true);
      var zoomTimer = null;
      d.addEventListener('wheel', function (ev) {
        var e = box();
        if (!e || !ev.ctrlKey || !e.contains(ev.target)) return;
        ev.preventDefault();
        var z = Math.max(10, Math.min(1000, Math.round(vars(e).zoom + (ev.deltaY < 0 ? 5 : -5))));
        e.style.setProperty('--art-zoom', String(z / 100));
        status('Zoom ' + z + '%');
        clearTimeout(zoomTimer);
        var at = id;
        zoomTimer = setTimeout(function () { props.set(at, 'art_zoom', z + '%').then(function (r) { status(r.message); props.refresh(); }, function (e2) { status(e2.message); }); }, 500);
      }, { capture: true, passive: false });
    }
    /** Makes the box with this ID the one whose picture drags (null: none). */
    function follow(boxId) { id = boxId; hook(); mark(); }
    function attach() { hooked = null; hook(); mark(); }
    return { follow: follow, attach: attach, live: live };
  })();

  // ---- the inspector: boxes round everything in the preview, pick by click, a section by drag ----
  var inspect = (function () {
    var on = false, drag = null, picked = [];
    var CSS_TEXT = [
      'body.inspect [data-inspect] { outline: 1px dashed rgba(122, 46, 28, .45); outline-offset: 2px; position: relative; }',
      'body.inspect .chapter[data-inspect] { outline-color: rgba(44, 100, 168, .55); outline-offset: 6px; }',
      'body.inspect .passage[data-inspect] { outline-color: rgba(58, 138, 76, .6); outline-offset: 4px; }',
      'body.inspect [data-inspect]::before { content: attr(data-inspect); position: absolute; top: -1.05em; left: 0; z-index: 6; font: 10px/1.25 system-ui, sans-serif;',
      '  letter-spacing: 0; text-transform: none; font-style: normal; font-weight: 400; background: #7a2e1c; color: #fff; padding: 0 4px; border-radius: 2px; opacity: .78; pointer-events: none; white-space: nowrap; text-indent: 0; }',
      'body.inspect .chapter[data-inspect]::before { background: #2c64a8; top: -1.3em; left: auto; right: -6px; }',
      'body.inspect .passage[data-inspect]::before { background: #3a8a4c; left: auto; right: -4px; }',
      'body.inspect .inspect-hover { outline: 2px solid #b0442c !important; }',
      'body.inspect .inspect-picked { outline: 2px solid #2c64a8 !important; background-color: rgba(44, 100, 168, .09); }',
      'body.inspect { user-select: none; }',
      'body.inspect a { cursor: default; }',
      '#inspect-band { position: absolute; z-index: 40; border: 1px dashed #2c64a8; background: rgba(44, 100, 168, .1); pointer-events: none; }',
      '#inspect-tip { position: fixed; z-index: 41; max-width: 20rem; font: 11px/1.35 system-ui, sans-serif; background: #fcf9f1; color: #221c12;',
      '  border: 1px solid #a8925c; border-radius: 5px; padding: 0.35rem 0.55rem; box-shadow: 0 4px 12px rgba(0,0,0,.25); pointer-events: none; }',
      '#inspect-tip b { font-weight: 600; } #inspect-tip .k { color: #8c7b58; }',
    ].join('\n');
    var KINDS = { P: 'paragraph', H2: 'headline', H3: 'header', UL: 'list', OL: 'list', ASIDE: 'sidebar' };

    function doc() { var f = $('preview'); return f.src.indexOf('/symbol-check') < 0 ? f.contentDocument : null; }
    function names() {
      var n = {};
      if (project) project.chapters.forEach(function (c) {
        n[c.id] = { kind: 'chapter', name: (c.number != null ? c.number + ': ' : '') + c.title };
        c.sections.forEach(function (s) { n[s.id] = { kind: 'section', name: s.name }; });
        c.sidebars.forEach(function (s) { n[s.id] = { kind: 'sidebar', name: s.name, preset: s.preset }; });
      });
      return n;
    }
    function kindOf(e, n) {
      if (n[e.id]) return n[e.id].kind;
      if (e.classList.contains('card')) return e.classList.contains('statblock') ? 'stat block' : 'card';
      if (e.classList.contains('grid')) return 'table';
      if (e.classList.contains('preset-cell')) return 'cell';
      return KINDS[e.tagName] || 'block';
    }
    function presetOf(e) {
      var m = /(?:^|\s)preset-([a-z0-9-]+)/.exec(e.className || '');
      return m ? m[1] : null;
    }
    function label(d) {
      var n = names();
      d.querySelectorAll('.chapter[id], .passage[id], .chapter [id]').forEach(function (e) {
        if (e.closest('.card') && !e.classList.contains('card')) return;   // a card's own rows aren't blocks
        if (e.closest('.title')) return;
        var k = kindOf(e, n), item = n[e.id];
        e.setAttribute('data-inspect', item ? k + ' \u00b7 ' + item.name : e.id + ' \u00b7 ' + k + (presetOf(e) && k !== 'table' && k !== 'cell' ? ' [' + presetOf(e) + ']' : ''));
      });
    }
    function attach() {
      var d = doc();
      if (!d || !d.body) return;
      if (!d.getElementById('inspect-css')) {
        var st = d.createElement('style'); st.id = 'inspect-css'; st.textContent = CSS_TEXT; d.head.appendChild(st);
        d.addEventListener('mousemove', onMove, true);
        d.addEventListener('mouseleave', function () { hover(null); });
        d.addEventListener('pointerdown', onDown, true);
        d.addEventListener('pointermove', onDrag, true);
        d.addEventListener('pointerup', onUp, true);
        d.addEventListener('click', function (ev) { if (on) { ev.preventDefault(); ev.stopPropagation(); } }, true);
      }
      d.body.classList.toggle('inspect', on);
      if (on) label(d);
      picked = picked.filter(function (id) { var e = d.getElementById(id); if (e) e.classList.add('inspect-picked'); return !!e; });
    }
    function target(ev) {
      var t = ev.target;
      return t && t.closest ? t.closest('[data-inspect]') : null;
    }
    function tip(e, ev) {
      var d = doc(), t = d.getElementById('inspect-tip');
      if (!e) { if (t) t.remove(); return; }
      if (!t) { t = d.createElement('div'); t.id = 'inspect-tip'; d.body.appendChild(t); }
      var n = names(), item = n[e.id], k = kindOf(e, n);
      var lines = ['<b>' + esc(item ? item.name : k) + '</b> <span class="k">' + esc(k) + ' \u00b7 ' + esc(e.id) + '</span>'];
      var preset = presetOf(e);
      if (preset && k !== 'cell') lines.push('<span class="k">preset</span> ' + esc(preset));
      var own = e.getAttribute('style');
      if (own && k !== 'table') lines.push('<span class="k">its own format</span> ' + esc(own.replace(/var\(--role-([a-z]+)-[a-z]+\)/g, '$1 role')));
      if (k === 'chapter' || k === 'section' || k === 'sidebar' || k === 'paragraph') lines.push('<span class="k">click to pick, its properties show on the left</span>');
      t.innerHTML = lines.join('<br>');
      var w = d.defaultView;
      t.style.left = Math.min(ev.clientX + 14, w.innerWidth - 260) + 'px';
      t.style.top = (ev.clientY + 16) + 'px';
    }
    function esc(x) { return String(x).replace(/[&<>"]/g, function (c) { return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]; }); }
    var hovered = null;
    function hover(e, ev) {
      if (hovered && hovered !== e) hovered.classList.remove('inspect-hover');
      hovered = e;
      if (e) e.classList.add('inspect-hover');
      tip(e, ev);
    }
    function onMove(ev) { if (!on || drag) return; hover(target(ev), ev); }

    // ---- picking ----
    function pickEl(e) {
      if (!e) return;
      if (e.classList.contains('preset-cell')) e = e.parentElement.closest('[data-inspect]') || e;   // a cell is edited with its table
      var n = names(), item = n[e.id];
      if (item && item.kind === 'chapter') { props.show(e.id); renderTree(); return; }
      if (item && item.kind === 'section') { select(e.id); return; }
      var section = e.closest('.passage');
      // On the printed pages a section's later parts carry its ID as data-cont.
      var owner = section ? (section.id || section.getAttribute('data-cont')) : e.getAttribute('data-in');
      if (!owner) { var holder = e.closest('[data-in]'); owner = holder && holder.getAttribute('data-in'); }
      if (!owner) { props.show(e.id); return; }
      select(owner).then(function () { editor.pick(e.id); });
    }

    // ---- the drag box: snaps to whole blocks of one chapter ----
    function topBlocks(d) {
      return Array.prototype.slice.call(d.querySelectorAll('.passage > [id]'));
    }
    function onDown(ev) {
      if (!on || ev.button !== 0) return;
      var w = doc().defaultView;
      drag = { x: ev.clientX + w.scrollX, y: ev.clientY + w.scrollY, moved: false, target: target(ev) };
      ev.preventDefault();
    }
    function onDrag(ev) {
      if (!drag) return;
      var d = doc(), w = d.defaultView, x = ev.clientX + w.scrollX, y = ev.clientY + w.scrollY;
      if (!drag.moved && Math.abs(x - drag.x) + Math.abs(y - drag.y) < 7) return;
      drag.moved = true;
      hover(null);
      var band = d.getElementById('inspect-band');
      if (!band) { band = d.createElement('div'); band.id = 'inspect-band'; d.body.appendChild(band); }
      var box = { left: Math.min(x, drag.x), top: Math.min(y, drag.y), right: Math.max(x, drag.x), bottom: Math.max(y, drag.y) };
      band.style.left = box.left + 'px'; band.style.top = box.top + 'px';
      band.style.width = (box.right - box.left) + 'px'; band.style.height = (box.bottom - box.top) + 'px';
      var hits = topBlocks(d).filter(function (e) {
        var r = e.getBoundingClientRect();
        var l = r.left + w.scrollX, t = r.top + w.scrollY;
        return l < box.right && l + r.width > box.left && t < box.bottom && t + r.height > box.top;
      });
      if (hits.length) {
        var chapter = hits[0].closest('.chapter');
        hits = hits.filter(function (e) { return e.closest('.chapter') === chapter; });
      }
      mark(hits.map(function (e) { return e.id; }));
    }
    function onUp(ev) {
      if (!drag) return;
      var d = drag;
      drag = null;
      var band = doc().getElementById('inspect-band');
      if (band) band.remove();
      if (!d.moved) { mark([]); pickEl(d.target); return; }
      if (!picked.length) { offer(null); return; }
      offer(picked.slice());
    }
    function mark(ids) {
      var d = doc();
      picked.forEach(function (id) { var e = d && d.getElementById(id); if (e) e.classList.remove('inspect-picked'); });
      picked = ids;
      picked.forEach(function (id) { var e = d.getElementById(id); if (e) e.classList.add('inspect-picked'); });
    }
    function offer(ids) {
      if (!ids) { $('make-bar').hidden = true; return; }
      $('make-text').textContent = 'Make a new section from ' + (ids.length === 1 ? 'this block' : 'these ' + ids.length + ' blocks') + '?';
      $('make-bar').hidden = false;
      $('make-go').onclick = function () {
        $('make-bar').hidden = true;
        fetch('/api/section/new', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify({ ids: ids }) })
          .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); })
          .then(function (res) { status(res.message); mark([]); return loadProject().then(function () { select(res.ids[0]); }); })
          .catch(function (e) { status(e.message); });
      };
    }
    $('make-cancel').addEventListener('click', function () { $('make-bar').hidden = true; mark([]); });
    $('boxes').addEventListener('click', function () {
      on = !on;
      $('boxes').className = on ? 'on' : '';
      if (!on) { mark([]); hover(null); $('make-bar').hidden = true; }
      attach();
    });
    return { attach: attach, on: function () { return on; }, relabel: function () { var d = doc(); if (on && d) label(d); } };
  })();

  // ---- preview: redraws when any source file changes ----
  function applyMono() {
    [$('preview'), $('format-frame')].forEach(function (f) {
      var b = f.contentDocument && f.contentDocument.body;
      if (b) b.classList.toggle('mono', $('mono').checked);
    });
  }
  $('mono').addEventListener('change', applyMono);
  $('preview').addEventListener('load', function () { applyMono(); display.scheme(); inspect.attach(); artDrag.attach(); watchPreviewScroll(); });
  // Where the preview was last scrolled to while it showed (Matt, 2026-12-31: coming back to the Write
  // tab put the preview at the top). A hidden tab's preview has no height, so it can't keep its place
  // by itself, and a redraw while it's hidden would start at the top.
  var previewY = 0;
  function previewShows() { var w = $('preview').contentWindow; return !!(w && w.innerHeight > 0 && $('write').classList.contains('on')); }
  function watchPreviewScroll() {
    var w = $('preview').contentWindow;
    if (!w) return;
    w.addEventListener('scroll', function () { if (previewShows()) previewY = w.scrollY; });
  }
  function restorePreviewScroll() {
    var w = $('preview').contentWindow;
    if (!w) return;
    function go() { if (Math.abs(w.scrollY - previewY) > 2) w.scrollTo(0, previewY); }
    if (w.document.documentElement.classList.contains('print-layout') && !w.domainPaged)
      w.addEventListener('domain-paged', function once() { w.removeEventListener('domain-paged', once); go(); });
    else requestAnimationFrame(go);
  }
  // The preview is drawn again where it was. When the item being edited is in sight, it stays where
  // it was on screen, even if the change moved it (Matt, 2026-12-27: setting a sidebar to start on a
  // right page moved it past a blank page, so it seemed to vanish).
  function reloadPreview() {
    var f = $('preview'), w0 = f.contentWindow, y = w0 && previewShows() ? w0.scrollY : previewY, anchor = null;
    // Only while it's being written in, or just picked: a preview scrolled away by hand stays where it was put.
    var follow = following && (editor.active() || Date.now() - followedAt < 15000) ? following : null;
    try {
      // The block followed last (the one being written in) first, then the item in the properties panel.
      [follow, props.current(), selected && selected.id].some(function (id) {
        var e = id && w0.document.getElementById(id);
        if (!e) return false;
        var r = e.getBoundingClientRect();
        if (r.bottom > 0 && r.top < w0.innerHeight) { anchor = { id: id, top: r.top }; return true; }
        return false;
      });
    } catch (ex) { anchor = null; }
    function place(w) {
      var e = anchor && w.document.getElementById(anchor.id);
      if (e) { w.scrollTo(0, w.scrollY + e.getBoundingClientRect().top - anchor.top); return; }
      w.scrollTo(0, y);
      // Out of sight when the redraw began (still scrolling to it, say): it's brought into sight.
      if (follow) bringIntoSight(follow, false);
    }
    f.addEventListener('load', function once() {
      f.removeEventListener('load', once);
      var w = f.contentWindow;
      w.scrollTo(0, y);
      // The hardcover preview lays its pages out once the fonts are in, after the page loads.
      if (w.document.documentElement.classList.contains('print-layout') && !w.domainPaged)
        w.addEventListener('domain-paged', function () { place(w); inspect.attach(); artDrag.attach(); });
      else place(w);
    });
    f.contentWindow.location.reload();
  }
  // Everything drawn from the files, drawn again: after a pull brings in the book's or the rules'
  // new commits (Matt, 2026-12-28), so they show without restarting. Typing not yet saved stays:
  // the text panel waits for a paragraph being typed in, and the Records tab for unsaved markup.
  function reloadData() {
    reloadPreview();
    editor.forgetAddresses();
    editor.refresh();
    presets.refresh();
    palette.refresh();
    if (window.ColorPick) window.ColorPick.refresh();
    refreshFormat();
    var rf = $('records-frame');
    if (rf.src && rf.contentWindow && rf.contentWindow.recordsRefresh) rf.contentWindow.recordsRefresh();
    return loadProject();
  }

  function poll() {
    fetch('/api/changed').then(function (r) { return r.text(); }).then(function (t) {
      if (stamp !== null && t !== stamp) {
        status('Files changed; redrawn ' + new Date().toLocaleTimeString());
        reloadPreview();
        editor.forgetAddresses();
        presets.refresh();
        palette.refresh();
        if (window.ColorPick) window.ColorPick.refresh();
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
    handle.addEventListener('pointerup', function () { if (typeof display !== 'undefined') display.fit(); });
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
    f.src = checking ? display.url() : '/symbol-check';
    $('symbol-check').className = checking ? 'tool' : 'tool on';
    $('preview-title').textContent = checking ? 'Preview' : 'Symbol check';
  });

  // ---- find, and find and replace, across the whole project (Ctrl+F, Ctrl+H) ----
  var finder = (function () {
    var box = $('find'), replacing = false, last = null, built = false, ui = {};
    function post(url, body) {
      return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body) })
        .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); });
    }
    function build() {
      built = true;
      ui.title = el('span');
      ui.text = el('input', { type: 'text', placeholder: 'Find' });
      ui.with = el('input', { type: 'text', placeholder: 'Replace with' });
      ui.withRow = el('div', {}, [ui.with]);
      ui.mcase = el('input', { type: 'checkbox' });
      ui.words = el('input', { type: 'checkbox' });
      ui.scope = el('select', {}, [['all', 'Everything'], ['text', 'The book\u2019s text'], ['rules', 'The rules records']].map(function (o) { return el('option', { value: o[0], textContent: o[1] }); }));
      ui.count = el('span');
      ui.all = el('button', { className: 'primary', textContent: 'Replace all', onclick: function () { replace(null); } });
      ui.hits = el('div', { className: 'hits' });
      box.appendChild(el('div', { className: 'top' }, [ui.title, el('button', { textContent: '\u00d7', title: 'Close (Esc)', onclick: close })]));
      box.appendChild(el('div', { className: 'fields' }, [ui.text, ui.withRow,
        el('div', { className: 'opts' }, [el('label', {}, [ui.mcase, ' Match case']), el('label', {}, [ui.words, ' Whole words']), el('label', {}, ['In ', ui.scope])]),
        el('div', { className: 'acts' }, [ui.count, el('button', { textContent: 'Find all', onclick: find }), ui.all])]));
      ui.note = el('div', { className: 'note' });
      box.appendChild(ui.note);
      box.appendChild(ui.hits);
      [ui.text, ui.with].forEach(function (i) { i.addEventListener('keydown', function (ev) { if (ev.key === 'Enter') { ev.preventDefault(); find(); } }); });
      [ui.mcase, ui.words, ui.scope].forEach(function (i) { i.addEventListener('change', function () { if (ui.text.value) find(); }); });
      box.addEventListener('keydown', function (ev) { if (ev.key === 'Escape') { ev.preventDefault(); ev.stopPropagation(); close(); } });
    }
    function query() { return { text: ui.text.value, matchCase: ui.mcase.checked, words: ui.words.checked, scope: ui.scope.value }; }
    function open(withReplace) {
      if (!built) build();
      replacing = withReplace;
      ui.title.textContent = replacing ? 'Find and replace' : 'Find';
      ui.withRow.hidden = !replacing; ui.all.hidden = !replacing;
      ui.note.textContent = 'Looks through the text as it\u2019s saved, markup included, so @[domain.body] or **bold** is found as typed. IDs and field names are left alone.' +
        (replacing ? ' When case doesn\u2019t matter, a replacement starts with a capital where the word did. A replace that would leave an error is undone.' : '');
      var sel = (window.getSelection && String(window.getSelection())) || '';
      var ta = document.activeElement && document.activeElement.tagName === 'TEXTAREA' ? document.activeElement : null;
      if (ta && ta.selectionEnd > ta.selectionStart) sel = ta.value.slice(ta.selectionStart, ta.selectionEnd);
      if (sel && sel.indexOf('\n') < 0 && sel.length < 80) ui.text.value = sel;
      box.hidden = false;
      ui.text.focus(); ui.text.select();
      if (last) draw(last);
    }
    function close() { box.hidden = true; }
    function find() {
      if (!ui.text.value) { ui.count.textContent = 'Type what to look for.'; return Promise.resolve(); }
      return post('/api/find', query()).then(draw, function (e) { ui.count.textContent = e.message; });
    }
    function draw(r) {
      last = r;
      ui.hits.textContent = '';
      ui.count.textContent = r.count === 0 ? 'Not found.' : r.count + ' found';
      ui.all.disabled = r.count === 0;
      r.hits.forEach(function (h) {
        var row = el('div', { className: 'hit', title: h.file + ', line ' + h.line, onclick: function () { go(h); } }, [
          el('div', { className: 'what' }, [el('div', { className: 'where', textContent: h.where }),
            el('div', { className: 'line' }, [h.before, el('mark', { textContent: h.match }), h.after])]),
          replacing ? el('button', { textContent: 'Replace', title: 'Replace this one', onclick: function (ev) { ev.stopPropagation(); replace(h); } }) : null]);
        ui.hits.appendChild(row);
      });
    }
    function replace(one) {
      var q = query();
      q.with = ui.with.value;
      if (one) q.only = [{ file: one.file, line: one.line, column: one.column, match: one.match }];
      return post('/api/replace', q).then(function (r) {
        status(r.message);
        loadProject();
        return find();
      }, function (e) { ui.count.textContent = e.message; });
    }
    // Opens what a hit is in: a block in its section, a title or name's chapter, section or
    // sidebar, or a record in the Records tab where it has a form there.
    function go(h) {
      if (h.kind === 'record') {
        show('records');
        var rf = $('records-frame');
        var tryOpen = function () {
          var w = rf.contentWindow;
          if (w && w.recordsOpen) { if (!w.recordsOpen(h.target, h.type)) status('That record has no form in the Records tab yet; it\u2019s in ' + h.file + ', line ' + h.line + '.'); }
          else setTimeout(tryOpen, 150);
        };
        tryOpen();
        return;
      }
      show('write');
      if (!h.target) { status('It\u2019s in ' + h.file + ', line ' + h.line + '.'); return; }
      if (item(h.target)) {
        select(h.target).then(function () {
          if (!h.block) return;
          var b = document.querySelector('#text .blk[data-id="' + CSS.escape(h.block) + '"]');
          if (b) { b.scrollIntoView({ block: 'center' }); b.classList.add('found'); setTimeout(function () { b.classList.remove('found'); }, 1600); }
          scrollPreview(h.block);
        });
      } else { props.show(h.target); renderTree(); scrollPreview(h.target); }
    }
    return { open: open };
  })();

  // ---- menus: File, Arrange, Import, Build, Help, and the project tree's right-click menu ----
  var menus = (function () {
    var open = null, app = { root: '', recent: [] }, picks = {}, pickSeq = 0;
    var bridge = window.external && typeof window.external.sendMessage === 'function';
    if (bridge && typeof window.external.receiveMessage === 'function') {
      window.external.receiveMessage(function (raw) {
        try { var m = JSON.parse(raw); if (m.type === 'folder' && picks[m.id]) { picks[m.id](m.path || null); delete picks[m.id]; } } catch (e) { }
      });
    }
    function pickFolder(title) {
      return new Promise(function (resolve) {
        var id = ++pickSeq; picks[id] = resolve;
        window.external.sendMessage(JSON.stringify({ type: 'pick-folder', id: id, title: title }));
      });
    }
    function post(url, body) {
      return fetch(url, { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify(body || {}) })
        .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); });
    }
    function loadApp() { return getJson('/api/app').then(function (a) { app = a; }).catch(function () { }); }

    // ---- what the menus act on: the picked section or sidebar, its chapter, or the picked chapter ----
    function target() {
      var cur = props.current(), t = { section: null, sidebar: null, chapter: null };
      if (project) project.chapters.forEach(function (c) {
        if (c.id === cur) t.chapter = c;
        c.sections.forEach(function (x) { if (selected && x.id === selected.id) { t.section = x; t.chapter = t.chapter || c; } });
        c.sidebars.forEach(function (x) { if (selected && x.id === selected.id) { t.sidebar = x; t.chapter = t.chapter || c; } });
      });
      return t;
    }
    function chapterOf(id) {
      var hit = null;
      project.chapters.forEach(function (c) { if (c.id === id || c.sections.some(function (x) { return x.id === id; }) || c.sidebars.some(function (x) { return x.id === id; })) hit = hit || c; });
      return hit;
    }

    // ---- dialogs ----
    function dialog(o) {
      var back = $('dialog-back');
      back.textContent = '';
      var box = el('div', { className: 'dialog' });
      var body = el('div', { className: 'body' });
      var err = el('div', { className: 'err' });
      var inputs = {};
      (o.intro ? [o.intro] : []).forEach(function (t) { body.appendChild(el('p', { textContent: t })); });
      (o.fields || []).forEach(function (f) {
        if (f.type === 'node') { body.appendChild(f.node); return; }
        var input;
        if (f.type === 'select') {
          input = el('select');
          f.options.forEach(function (op) { input.appendChild(el('option', { value: op[0], textContent: op[1] })); });
          if (f.value != null) input.value = f.value;
        } else input = el('input', { type: 'text', value: f.value || '', placeholder: f.placeholder || '' });
        inputs[f.key] = input;
        var holder = input;
        if (f.type === 'folder') {
          holder = el('div', { className: 'row' }, [input]);
          if (bridge) holder.appendChild(el('button', { type: 'button', textContent: 'Choose\u2026', onclick: function () {
            pickFolder(f.label).then(function (p) { if (p) { input.value = p; if (f.onPick) f.onPick(p); } });
          } }));
        }
        body.appendChild(el('label', { className: 'field' }, [el('span', { textContent: f.label }), holder]));
        if (f.hint) body.appendChild(el('p', { textContent: f.hint, style: 'font-size:0.78rem;margin-top:-0.3rem' }));
      });
      body.appendChild(err);
      function close() { back.hidden = true; back.textContent = ''; document.removeEventListener('keydown', onKey, true); }
      function values() { var v = {}; Object.keys(inputs).forEach(function (k) { v[k] = inputs[k].value.trim(); }); return v; }
      function ok() {
        if (!o.onOk) { close(); return; }
        err.textContent = '';
        okBtn.disabled = true;
        Promise.resolve().then(function () { return o.onOk(values(), { body: body, error: function (t) { err.textContent = t; } }); })
          .then(function (keep) { if (keep !== false) close(); }, function (e) { err.textContent = e.message; })
          .then(function () { okBtn.disabled = false; });
      }
      function onKey(ev) {
        if (ev.key === 'Escape') { ev.preventDefault(); close(); }
        if (ev.key === 'Enter' && ev.target.tagName === 'INPUT') { ev.preventDefault(); ok(); }
      }
      var okBtn = el('button', { className: 'primary', textContent: o.ok || 'OK', onclick: ok });
      var buttons = el('div', { className: 'buttons' }, (o.cancel === false ? [] : [el('button', { textContent: o.cancel || 'Cancel', onclick: close })]).concat(o.ok === null ? [] : [okBtn]));
      box.appendChild(el('h2', { textContent: o.title }));
      box.appendChild(body);
      box.appendChild(buttons);
      back.appendChild(box);
      back.hidden = false;
      document.addEventListener('keydown', onKey, true);
      // A field that opens with text in it (a rename, say) opens with that text selected, so typing replaces it (Matt, 2026-12-31).
      var first = box.querySelector('input, select');
      if (first) { first.focus(); if (first.tagName === 'INPUT' && first.value) first.select(); }
      return { close: close, body: body, values: values, error: function (t) { err.textContent = t; } };
    }
    function message(title, lines, problems) {
      var fields = [];
      if (problems && problems.length) fields.push({ type: 'node', node: el('div', { className: 'problems', textContent: problems.join('\n') }) });
      return dialog({ title: title, intro: lines.filter(Boolean).join('\n'), fields: fields, ok: 'OK', cancel: false });
    }

    // ---- File ----
    function newProject() {
      dialog({ title: 'New project', intro: 'A blank project in its own folder, with this project\u2019s look (theme and fonts) and one chapter to start writing in. Bring rules, symbols and more presets in afterward with Import.',
        fields: [{ key: 'title', label: 'Title', placeholder: 'The Lost Mines' },
                 { key: 'folder', label: 'Folder (a new or empty one)', type: 'folder', placeholder: 'F:\\writing\\lost-mines' }],
        ok: 'Make the project',
        onOk: function (v) {
          if (!v.folder) throw new Error('Give it a folder.');
          return post('/api/project/new', { folder: v.folder, title: v.title }).then(function () { location.reload(); });
        } });
    }
    function openProject() {
      var recent = el('div');
      app.recent.forEach(function (r) { recent.appendChild(el('button', { className: 'recent', textContent: r, type: 'button', onclick: function () { go(r); } })); });
      var d = dialog({ title: 'Open a project', intro: 'Now open: ' + app.root,
        fields: [{ key: 'folder', label: 'Project folder (the one with theme.yaml in it)', type: 'folder', onPick: function (p) { go(p); } }]
          .concat(app.recent.length ? [{ type: 'node', node: el('div', {}, [el('div', { className: 'group', textContent: 'Recent projects' }), recent]) }] : []),
        ok: 'Open', onOk: function (v) { return go(v.folder, true); } });
      function go(folder, fromOk) {
        return post('/api/project/open', { folder: folder }).then(function () { location.reload(); }, function (e) { if (fromOk) throw e; d.error(e.message); });
      }
    }

    // ---- Arrange ----
    function need(t, what) { if (!t) { message('Pick something first', ['Pick ' + what + ' in the project tree, then try again.']); return false; } return true; }
    function arrange(body, then) {
      return post('/api/arrange', body).then(function (res) {
        status(res.message);
        return loadProject().then(function () { if (then) then(res); });
      });
    }
    function newChapter(after) {
      dialog({ title: 'New chapter', intro: 'It comes ' + (after ? 'after ' + after.title : 'last') + ', with one section, Opening, to write in.',
        fields: [{ key: 'title', label: 'Title', placeholder: 'The Ranger' }], ok: 'Add the chapter',
        onOk: function (v) {
          return arrange({ action: 'new-chapter', title: v.title, after: after ? after.id : '' }, function (res) {
            var c = project.chapters.filter(function (x) { return x.id === res.ids[0]; })[0];
            if (c && c.sections[0]) select(c.sections[0].id);
          });
        } });
    }
    // A book part (Matt, 2027-01-01): a heading over the chapters that follow it, up to the next part.
    function newPart(after) {
      dialog({ title: 'New part', intro: 'It comes ' + (after ? 'after ' + after.title : 'after the last chapter') + '. The chapters after it, up to the next part, are in it; move chapters up or down to bring them in or out.',
        fields: [{ key: 'title', label: 'Title', placeholder: 'Players and Characters' }], ok: 'Add the part',
        onOk: function (v) {
          return arrange({ action: 'new-part', title: v.title, after: after ? after.id : '' }, function (res) { props.show(res.ids[0]); renderTree(); });
        } });
    }
    function newSection(chapter, after) {
      dialog({ title: 'New section', intro: 'In ' + chapter.title + ', ' + (after ? 'after ' + after.name : 'at the end') + '. It starts with a header of its name.',
        fields: [{ key: 'name', label: 'Name', placeholder: 'Special Abilities' }], ok: 'Add the section',
        onOk: function (v) {
          return arrange({ action: 'new-section', chapter: chapter.id, name: v.name, after: after ? after.id : '' }, function (res) {
            select(res.ids[0]).then(function () { editor.startAtEnd(); });
          });
        } });
    }
    function newSidebar(section) {
      var boxes = [['sidebar', 'sidebar (beside the text)'], ['endnote', 'endnote (at the chapter\u2019s end)']];
      dialog({ title: 'New sidebar', intro: 'A box at the end of ' + section.name + ', with a paragraph to replace. Its look is its preset.',
        fields: [{ key: 'name', label: 'Name (for the project tree)', placeholder: section.name + ' sidebar' }, { key: 'preset', label: 'Preset', type: 'select', options: boxes }],
        ok: 'Add the sidebar',
        onOk: function (v) { return arrange({ action: 'new-sidebar', section: section.id, name: v.name, preset: v.preset }, function (res) { select(res.ids[0]); }); } });
    }
    function rename(kind, id, current) {
      var key = kind === 'chapter' || kind === 'publication' ? 'title' : 'name';
      dialog({ title: 'Rename', fields: [{ key: 'name', label: key === 'title' ? 'Title' : 'Name', value: current }], ok: 'Rename',
        onOk: function (v) {
          return fetch('/api/props', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Domain-Editor': '1' }, body: JSON.stringify({ id: id, key: key, value: v.name }) })
            .then(function (r) { return r.ok ? r.json() : r.text().then(function (t) { throw new Error(t); }); })
            .then(function (res) { status(res.message); return loadProject(); });
        } });
    }
    function moveToChapter(section) {
      var from = chapterOf(section.id);
      var options = project.chapters.filter(function (c) { return c !== from && c.hasText !== false; }).map(function (c) { return [c.id, (c.number != null ? c.number + ': ' : '') + c.title]; });
      if (!options.length) { message('Move to another chapter', ['There\u2019s only one chapter.']); return; }
      dialog({ title: 'Move ' + section.name + ' to another chapter', intro: 'It goes to the end of that chapter, text and all.',
        fields: [{ key: 'chapter', label: 'Chapter', type: 'select', options: options }], ok: 'Move it',
        onOk: function (v) { return arrange({ action: 'section-to-chapter', id: section.id, chapter: v.chapter }, function () { select(section.id); }); } });
    }
    function merge(section) {
      dialog({ title: 'Join ' + section.name + ' to the section before', intro: 'Its paragraphs become the end of the section before it, and the section itself goes. Nothing in the text is deleted.',
        ok: 'Join them', onOk: function () { return arrange({ action: 'merge-section', id: section.id }); } });
    }
    function deleteChapter(chapter) {
      dialog({ title: 'Delete ' + chapter.title, intro: 'Only a chapter with nothing written in it can be deleted here; one with text says so and stays.',
        ok: 'Delete it', onOk: function () { return arrange({ action: 'delete-chapter', id: chapter.id }); } });
    }
    function addMatter() {
      return arrange({ action: 'add-matter' }).catch(function (e) { status(e.message); });
    }
    function move(kind, id, delta) {
      return arrange({ action: kind === 'chapter' ? 'move-chapter' : 'move-section', id: id, delta: String(delta) }).catch(function (e) { status(e.message); });
    }
    // ---- groups of sections, and copies of several at once (Matt, 2026-12-31) ----
    function askGroup(ids) {
      var c = chapterOf(ids[0]), first = c && c.sections.filter(function (x) { return x.id === ids[0]; })[0];
      dialog({ title: 'Group ' + (ids.length === 1 ? 'this section' : 'these ' + ids.length + ' sections'),
        intro: 'A group is a fold in the project tree, so a run of sections can be opened, closed and copied together. The book is drawn just as before.',
        fields: [{ key: 'name', label: 'Group name', value: first ? first.name : '', placeholder: 'Drakeborn' }], ok: 'Group them',
        onOk: function (v) { return groupSections(ids, v.name); } });
    }
    function groupSections(ids, name) {
      picked = [];
      return arrange({ action: 'group-sections', ids: ids.join(','), name: name || '' }).catch(function (e) { status(e.message); });
    }
    function renameGroup(c, from) {
      dialog({ title: 'Rename the group', fields: [{ key: 'name', label: 'Name', value: from }], ok: 'Rename',
        onOk: function (v) { return arrange({ action: 'rename-group', chapter: c.id, from: from, to: v.name }); } });
    }
    function copySections(ids, renameAfter) {
      picked = [];
      return arrange({ action: 'duplicate-sections', ids: ids.join(',') }, function (res) {
        if (!res.ids || !res.ids.length) return;
        select(res.ids[0]);
        // A copied group is nearly always renamed next, so its rename opens straight away (Matt, 2026-12-31).
        if (!renameAfter) return;
        var c = chapterOf(res.ids[0]), made = c && c.sections.filter(function (x) { return x.id === res.ids[0]; })[0];
        if (made && made.group) renameGroup(c, made.group);
      }).catch(function (e) { status(e.message); });
    }

    // ---- Import ----
    function importFrom() {
      var from = '';
      var d = dialog({ title: 'Import from another project',
        intro: 'Bring in presets, symbols (with their glossary entries), rules (record types and their records) and aliases from another Domain Source project. Nothing is taken out of it.',
        fields: [{ key: 'folder', label: 'The other project\u2019s folder', type: 'folder', onPick: function (p) { scan(p); } }],
        ok: 'Look', onOk: function (v) { return scan(v.folder, true).then(function () { return false; }); } });
      function scan(folder, fromOk) {
        return post('/api/import/scan', { from: folder }).then(function (items) { from = folder; d.close(); choose(items); }, function (e) { if (fromOk) throw e; d.error(e.message); });
      }
      function choose(items) {
        var boxes = [], groups = { type: 'Rules (record types)', preset: 'Presets', symbol: 'Symbols', aliases: 'Aliases' };
        var holder = el('div');
        ['type', 'preset', 'symbol', 'aliases'].forEach(function (kind) {
          var list = items.filter(function (i) { return i.kind === kind; });
          if (!list.length) return;
          var box = el('div', { className: 'list' });
          list.forEach(function (i) {
            var cb = el('input', { type: 'checkbox' }); cb.dataset.kind = i.kind; cb.dataset.name = i.name;
            boxes.push(cb);
            box.appendChild(el('label', {}, [cb, ' ' + i.label + (i.kind === 'type' || i.kind === 'aliases' ? ' (' + i.count + ')' : '') + ' ', i.exists ? el('span', { className: 'have', textContent: 'this project has one' }) : null]));
          });
          var all = el('button', { type: 'button', textContent: 'all', onclick: function () { box.querySelectorAll('input').forEach(function (c) { c.checked = true; }); } });
          holder.appendChild(el('div', { className: 'group' }, [groups[kind], all]));
          holder.appendChild(box);
        });
        var replace = el('input', { type: 'checkbox' });
        holder.appendChild(el('label', { style: 'display:block;margin-top:0.4rem' }, [replace, ' Replace what this project already has by the same name']));
        dialog({ title: 'Import from ' + from, fields: [{ type: 'node', node: holder }], ok: 'Bring them in',
          onOk: function () {
            var pick = function (k) { return boxes.filter(function (c) { return c.checked && c.dataset.kind === k; }).map(function (c) { return c.dataset.name; }); };
            var body = { from: from, presets: pick('preset'), symbols: pick('symbol'), types: pick('type'), aliases: pick('aliases').length > 0, replace: replace.checked };
            if (!body.presets.length && !body.symbols.length && !body.types.length && !body.aliases) throw new Error('Tick something to bring in.');
            return post('/api/import', body).then(function (res) {
              presets.refresh(); loadProject();
              message('Imported', res.ids || [res.message], res.problems);
            });
          } });
      }
    }

    // ---- Build ----
    function check(fix) {
      post('/api/check', { fix: fix ? 'true' : '' }).then(function (r) {
        var lines = (r.done || []).slice();
        lines.push(r.errors + ' error(s), ' + r.warnings + ' warning(s).');
        var t = r.tidy;
        if (!fix && (t.ids || t.unplaced || t.aliases || t.dropwords))
          lines.push('Check and tidy would: ' + [t.ids ? 'give ' + t.ids + ' block(s) an ID' : '', t.unplaced ? 'place ' + t.unplaced + ' block(s) in a section' : '', t.aliases ? 'write ' + t.aliases + ' alias(es) out in full' : '', t.dropwords ? 'write ' + t.dropwords + ' drop word(s) into the text' : ''].filter(Boolean).join(', ') + '.');
        message(fix ? 'Checked and tidied' : 'Check', lines, r.problems);
      }).catch(function (e) { status(e.message); });
    }
    function build() {
      post('/api/build').then(function (r) {
        var d = message(r.ok ? 'Built' : 'Not built', [r.message, r.ok ? 'The page and the JSON bundle are in the project\u2019s out folder.' : ''], r.problems);
        if (r.ok) d.body.appendChild(el('button', { textContent: 'Open the built page', onclick: openBuilt }));
      }).catch(function (e) { status(e.message); });
    }
    function openBuilt() { post('/api/open-built').then(function (r) { status(r.message); }, function (e) { status(e.message); }); }

    // ---- Pull and push (Matt, 2026-12-27): the book, the rules and the editor, with GitHub ----
    function sync() {
      var holder = el('div', { className: 'sync' });
      var busy = false;
      // The commit messages typed so far, by repository: the rows are drawn again after every pull,
      // push or commit, and a message typed for one repository stays until that one commits.
      var typed = {};
      dialog({ title: 'Pull and push', intro: 'Your project\u2019s repositories and GitHub. Pull brings in what\u2019s new there (your own commits go on top, and changes you haven\u2019t committed are kept). Push sends your commits; commit your changes first to send them too.',
        fields: [{ type: 'node', node: holder }], ok: null, cancel: 'Close' });
      // A pull that brings in a new editor offers to rebuild and restart once the pulls are done.
      var editorPulled = false;
      function act(role, action, message) {
        if (busy) return Promise.resolve();
        busy = true;
        status((action === 'pull' ? 'Pulling' : action === 'push' ? 'Pushing' : 'Committing') + '\u2026');
        return post('/api/git', { role: role, action: action, message: message || '' })
          .then(function (r) {
            status(r.message);
            if (!r.ok) { note(r.message, true); return; }
            note(r.message);
            if (action === 'commit') delete typed[role];
            if (r.updated && role === 'editor') editorPulled = true;
            else if (r.updated) reloadData();
          }, function (e) { status(e.message); note(e.message, true); })
          .then(function () { busy = false; return load(false); });
      }
      function afterPull() {
        if (!editorPulled) return;
        editorPulled = false;
        offerRestart();
      }
      function commitAll(list) {
        if (busy) return Promise.resolve();
        var messages = {};
        list.forEach(function (r) { if (r.role !== 'editor') messages[r.role] = typed[r.role] || ''; });
        busy = true;
        status('Committing\u2026');
        return post('/api/git/commit-all', messages)
          .then(function (r) {
            status(r.message); note(r.message, !r.ok);
            // A repository that committed has its message cleared; the others keep theirs.
            return getJson('/api/git').then(function (now) { now.forEach(function (x) { if (!x.changed) delete typed[x.role]; }); draw(now); });
          }, function (e) { status(e.message); note(e.message, true); })
          .then(function () { busy = false; });
      }
      var noteEl = el('p', { className: 'sync-note' });
      function note(t, bad) { noteEl.textContent = t || ''; noteEl.style.color = bad ? '#b0442c' : ''; }
      function describe(r) {
        var parts = [];
        if (r.ahead) parts.push(r.ahead + (r.ahead === 1 ? ' commit' : ' commits') + ' to push');
        if (r.behind) parts.push(r.behind + ' to pull');
        if (r.changed) parts.push(r.changed + (r.changed === 1 ? ' changed file' : ' changed files') + ' not committed');
        return parts.length ? parts.join(' \u00b7 ') : 'Up to date';
      }
      function draw(list) {
        holder.textContent = '';
        if (!list.length) { holder.appendChild(el('p', { textContent: 'None of this project\u2019s folders is a git repository.' })); return; }
        list.forEach(function (r) {
          var box = el('div', { style: 'border:1px solid #e0d5b8;border-radius:6px;padding:0.5rem 0.7rem;margin:0.5rem 0;background:#fff' });
          box.appendChild(el('div', { style: 'font-weight:600' }, [r.label + ' ', el('span', { style: 'font-weight:400;color:#8c7b58;font-size:0.8rem', textContent: r.folder + (r.branch ? ' \u00b7 ' + r.branch : '') })]));
          box.appendChild(el('div', { style: 'margin:0.2rem 0 0.4rem', textContent: r.problem ? r.problem : describe(r) }));
          var row = el('div', { className: 'row', style: 'align-items:center;flex-wrap:wrap' });
          row.appendChild(el('button', { textContent: 'Pull', title: 'Bring in what\u2019s new on GitHub', onclick: function () { act(r.role, 'pull').then(afterPull); } }));
          if (r.role !== 'editor' || r.ahead) row.appendChild(el('button', { textContent: 'Push', disabled: !r.ahead, title: r.ahead ? 'Send your commits to GitHub' : 'No commits to send', onclick: function () { act(r.role, 'push'); } }));
          if (r.changed && r.role !== 'editor') {
            var msg = el('input', { type: 'text', placeholder: 'What changed, in a line', style: 'flex:1;min-width:10rem', value: typed[r.role] || '' });
            msg.addEventListener('input', function () { typed[r.role] = msg.value; });
            row.appendChild(msg);
            row.appendChild(el('button', { textContent: 'Commit', title: 'Save every change in this repository as one commit, with this message', onclick: function () { act(r.role, 'commit', msg.value); } }));
          }
          box.appendChild(row);
          if (r.role === 'editor') box.appendChild(el('p', { style: 'font-size:0.78rem;margin:0.4rem 0 0', textContent: 'What a pull brings in for the editor takes effect once the editor is rebuilt: after the pull, it offers to rebuild and restart.' }));
          holder.appendChild(box);
        });
        holder.appendChild(el('div', { className: 'row' }, [
          el('button', { textContent: 'Check GitHub again', onclick: function () { load(true); } }),
          el('button', { textContent: 'Pull everything', onclick: function () { list.reduce(function (p, r) { return p.then(function () { return act(r.role, 'pull'); }); }, Promise.resolve()).then(afterPull); } }),
          el('button', { textContent: 'Commit everything', title: 'Commit each repository with the message typed for it; one with no message is left as it is',
            disabled: !list.some(function (r) { return r.changed && r.role !== 'editor'; }), onclick: function () { commitAll(list); } }),
          el('button', { textContent: 'Push everything', onclick: function () { list.filter(function (r) { return r.ahead; }).reduce(function (p, r) { return p.then(function () { return act(r.role, 'push'); }); }, Promise.resolve()); } })]));
        holder.appendChild(noteEl);
      }
      function load(fetchToo) {
        if (fetchToo) { holder.textContent = ''; holder.appendChild(el('p', { textContent: 'Asking GitHub what\u2019s new\u2026' })); }
        return getJson('/api/git' + (fetchToo ? '?fetch=1' : '')).then(draw, function (e) { holder.textContent = ''; holder.appendChild(el('p', { textContent: e.message })); });
      }
      load(true);
    }

    // Rebuild and restart (Matt, 2026-12-28): offered when a pull brings in a new editor. The
    // window closes, a helper builds the new editor the way the shortcut script does, and opens it
    // again on this project; the book's and the rules' pulls need none of this.
    function offerRestart() {
      if (!app.canRestart) {
        dialog({ title: 'The editor was updated', intro: 'The pull brought in a new version of the editor. It takes effect once the editor is rebuilt: close it and run tools\\install-editor-shortcut.ps1 again.', ok: null, cancel: 'Close' });
        return;
      }
      dialog({ title: 'The editor was updated',
        intro: 'The pull brought in a new version of the editor, which takes effect once it\u2019s rebuilt. Rebuild and restart closes this window, builds the new version, and opens it again on this project. The paragraph you\u2019re typing in is saved first; save anything open in the Format and Records tabs before you go on.',
        ok: 'Rebuild and restart', cancel: 'Later',
        onOk: function () {
          return editor.flush().then(function () { return post('/api/editor/restart', {}); }).then(function (r) { status(r.message); });
        } });
    }

    // ---- Help ----
    function guide(anchor) {
      var f = $('guide-frame');
      var url = '/guide' + (anchor ? '#' + anchor : '');
      if (f.getAttribute('src') !== url) f.src = url;
      $('guide-back').hidden = false;
    }
    $('guide-close').addEventListener('click', function () { $('guide-back').hidden = true; });
    $('guide-back').addEventListener('click', function (ev) { if (ev.target === $('guide-back')) $('guide-back').hidden = true; });

    // ---- the menus themselves ----
    function items(name) {
      var t = target(), sec = t.section, ch = t.chapter;
      switch (name) {
        case 'file': return [
          ['New project\u2026', newProject], ['Open a project\u2026', openProject, 'Ctrl+O'], '-',
          ['Pull and push\u2026', sync], '-',
          ['head', 'Recent']].concat(app.recent.length ? app.recent.slice(0, 5).map(function (r) {
            return [r, function () { post('/api/project/open', { folder: r }).then(function () { location.reload(); }, function (e) { status(e.message); }); }];
          }) : [['note', 'None yet.']]).concat(['-', ['note', 'Everything saves as you go: each change is written to the project\u2019s files the moment you make it. This project: ' + app.root]]);
        case 'edit': return [
          ['Find\u2026', function () { finder.open(false); }, 'Ctrl+F'],
          ['Find and replace\u2026', function () { finder.open(true); }, 'Ctrl+H'], '-',
          ['note', 'Looks through the whole project as it\u2019s saved, markup included: the book\u2019s text, its titles and names, and the rules records.']];
        case 'arrange': return [
          ['New chapter\u2026', function () { newChapter(ch); }],
          ['New part\u2026', function () { newPart(ch && (ch.part || 'chapters') === 'chapters' ? ch : null); }],
          ['New section\u2026', function () { if (need(ch, 'a chapter or section')) newSection(ch, sec); }, null, !ch],
          ['New sidebar in this section\u2026', function () { if (need(sec, 'a section')) newSidebar(sec); }, null, !sec], '-',
          ['Rename\u2026', function () { var x = sec || t.sidebar; if (x) rename(x.kind, x.id, x.name); else if (ch) rename('chapter', ch.id, ch.title); else need(null, 'a chapter, section or sidebar'); }, 'F2', !(sec || t.sidebar || ch)],
          ['Move section up', function () { move('section', sec.id, -1); }, 'Alt+\u2191', !sec],
          ['Move section down', function () { move('section', sec.id, 1); }, 'Alt+\u2193', !sec],
          ['Move section to another chapter\u2026', function () { moveToChapter(sec); }, null, !sec],
          ['Join section to the one before\u2026', function () { merge(sec); }, null, !sec], '-',
          ['Move chapter up', function () { move('chapter', ch.id, -1); }, null, !ch],
          ['Move chapter down', function () { move('chapter', ch.id, 1); }, null, !ch],
          ['Delete an empty chapter\u2026', function () { deleteChapter(ch); }, null, !ch], '-',
          ['Add the standard front and back matter', addMatter],
          ['Add chapter openers', function () { arrange({ action: 'add-openers' }).catch(function (e) { status(e.message); }); }], '-',
          ['note', 'Tip: right-click a chapter or section in the project tree for the same choices.']];
        case 'import': return [['From another project\u2026', importFrom], '-',
          ['note', 'Presets, symbols, rules (record types with their records) and aliases. New presets can also be made in the Format tab, and symbols in its Glossary tab.']];
        case 'build': return [
          ['Check the project', function () { check(false); }],
          ['Check and tidy', function () { check(true); }],
          ['Build the book', build, 'Ctrl+B'], ['Open the built page', openBuilt], '-',
          ['note', 'Tidy gives new blocks their IDs, puts blocks that are in no section into one, and writes aliases out in full. Build makes out/index.html and the JSON bundle.']];
        case 'help': return [['User guide', function () { guide(); }, 'F1'], ['Right-click and keys', function () { guide('keys'); }], ['If something goes wrong', function () { guide('trouble'); }], '-',
          ['note', 'Domain Source, the editor for the Domain rulebook. Your work is plain files in the project folder; the window only edits them.']];
      }
      return [];
    }
    function show(list, x, y, holder) {
      var m = holder || $('topmenu');
      m.textContent = '';
      list.forEach(function (it) {
        if (it === '-') { m.appendChild(el('hr')); return; }
        if (it[0] === 'note') { m.appendChild(el('div', { className: 'note', textContent: it[1] })); return; }
        if (it[0] === 'head') { m.appendChild(el('div', { className: 'head', textContent: it[1] })); return; }
        var b = el('button', { disabled: !!it[3] || !it[1], onclick: function () { hide(); if (it[1]) it[1](); } }, [it[2] ? el('span', { className: 'key', textContent: it[2] }) : null, it[0]]);
        m.appendChild(b);
      });
      m.style.left = x + 'px'; m.style.top = y + 'px';
      m.hidden = false;
    }
    function hide() {
      $('topmenu').hidden = true;
      if (open) { open.classList.remove('open'); open = null; }
    }
    $('menubar').addEventListener('click', function (ev) {
      var b = ev.target.closest('button');
      if (!b) return;
      ev.stopPropagation();
      if (open === b) { hide(); return; }
      hide();
      open = b; b.classList.add('open');
      var r = b.getBoundingClientRect();
      loadApp().then(function () { if (open === b) show(items(b.dataset.menu), r.left, r.bottom + 2); });
    });
    $('menubar').addEventListener('mouseover', function (ev) {
      var b = ev.target.closest('button');
      if (open && b && b !== open) { var r = b.getBoundingClientRect(); open.classList.remove('open'); open = b; b.classList.add('open'); show(items(b.dataset.menu), r.left, r.bottom + 2); }
    });
    document.addEventListener('click', function (ev) { if (!$('topmenu').contains(ev.target)) hide(); });

    // The project tree's right-click menu.
    $('tree').addEventListener('contextmenu', function (ev) {
      var b = ev.target.closest('button[data-kind], summary[data-kind]');
      if (!b) return;
      ev.preventDefault();
      var kind = b.dataset.kind, id = b.dataset.id, list = [];
      if (kind === 'group') {
        var gc = project.chapters.filter(function (x) { return x.id === b.dataset.chapter; })[0], gname = b.dataset.group;
        var gids = gc.sections.filter(function (x) { return x.group === gname; }).map(function (x) { return x.id; });
        list = [['Copy the group', function () { copySections(gids, true); }],
                ['Rename the group\u2026', function () { renameGroup(gc, gname); }],
                ['Ungroup', function () { groupSections(gids, ''); }]];
      }
      if (kind === 'publication') list = [['Rename\u2026', function () { rename('publication', id, project.title); }], ['New chapter\u2026', function () { newChapter(null); }]];
      if (kind === 'chapter') {
        var c = project.chapters.filter(function (x) { return x.id === id; })[0];
        var part = c.part || 'chapters', where = c.kind === 'part' ? 'part' : part === 'chapters' ? 'chapter' : 'page';
        list = [['Rename\u2026', function () { rename('chapter', c.id, c.title); }],
                ['New section at the end\u2026', c.hasText === false ? null : function () { newSection(c, null); }],
                [part === 'back' ? 'New appendix or page after this\u2026' : c.kind === 'part' ? 'New chapter in this part\u2026' : 'New chapter after this\u2026', part === 'chapters' || part === 'back' ? function () { newChapter(c); } : null],
                ['New part after this\u2026', part === 'chapters' ? function () { newPart(c); } : null], '-',
                ['Move ' + where + ' up', function () { move('chapter', c.id, -1); }], ['Move ' + where + ' down', function () { move('chapter', c.id, 1); }], '-',
                ['Delete if empty\u2026', function () { deleteChapter(c); }]];
      }
      if (kind === 'section' && picked.length > 1 && picked.indexOf(id) >= 0) {
        var many = picked.slice();
        list = [['Group these ' + many.length + ' sections\u2026', function () { askGroup(many); }],
                ['Copy these ' + many.length + ' sections', function () { copySections(many); }],
                ['Take them out of their group', function () { groupSections(many, ''); }]];
      } else if (kind === 'section') {
        var c2 = chapterOf(id), s = c2.sections.filter(function (x) { return x.id === id; })[0];
        list = [['Copy this section', function () { copySections([s.id]); }],
                [s.group ? 'Take it out of ' + s.group : 'Put it in a group\u2026', function () { if (s.group) groupSections([s.id], ''); else askGroup([s.id]); }], '-',['Rename\u2026', function () { rename('section', s.id, s.name); }], ['New section after this\u2026', function () { newSection(c2, s); }],
                ['New sidebar here\u2026', function () { newSidebar(s); }], '-',
                ['Move up', function () { move('section', s.id, -1); }], ['Move down', function () { move('section', s.id, 1); }],
                ['Move to another chapter\u2026', function () { moveToChapter(s); }], ['Join to the section before\u2026', function () { merge(s); }]];
      }
      if (kind === 'sidebar') {
        var c3 = chapterOf(id), sb = c3.sidebars.filter(function (x) { return x.id === id; })[0];
        list = [['Rename\u2026', function () { rename('sidebar', sb.id, sb.name); }], ['Change its look in the Preset tab', function () { select(sb.id); }]];
      }
      hide();
      show(list, ev.clientX, ev.clientY);
    });

    // Keys: F1 the guide, Ctrl+O open, Ctrl+B build, F2 rename, Alt+arrows move the picked section.
    document.addEventListener('keydown', function (ev) {
      if (!$('dialog-back').hidden) return;
      if (ev.key === 'Escape' && !$('guide-back').hidden) { $('guide-back').hidden = true; return; }
      if (ev.key === 'Escape') hide();
      if (ev.key === 'F1') { ev.preventDefault(); guide(); }
      var typing = /^(INPUT|TEXTAREA|SELECT)$/.test((document.activeElement || {}).tagName || '') || editor.active();
      if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === 'o') { ev.preventDefault(); loadApp().then(openProject); }
      if ((ev.ctrlKey || ev.metaKey) && !ev.altKey && (ev.key.toLowerCase() === 'f' || ev.key.toLowerCase() === 'h')) { ev.preventDefault(); finder.open(ev.key.toLowerCase() === 'h'); }
      if ((ev.ctrlKey || ev.metaKey) && ev.key.toLowerCase() === 'b' && !typing) { ev.preventDefault(); build(); }
      if (ev.key === 'F2' && !typing) { ev.preventDefault(); var t = target(), x = t.section || t.sidebar; if (x) rename(x.kind, x.id, x.name); else if (t.chapter) rename('chapter', t.chapter.id, t.chapter.title); }
      if (ev.altKey && (ev.key === 'ArrowUp' || ev.key === 'ArrowDown') && !typing) { var s2 = target().section; if (s2) { ev.preventDefault(); move('section', s2.id, ev.key === 'ArrowUp' ? -1 : 1); } }
    });
    loadApp();
    return { guide: guide, dialog: dialog };
  })();

  display.load();
  loadProject().then(function () {
    // Back where it was: the picked section or sidebar (and its chapter opened in the tree), the
    // item in the properties, and the tab. A saved item that's gone falls back to the first section.
    var was = screen();
    restoring = true;
    var first = project.chapters.length && project.chapters[0].sections[0];
    var back = was.item && item(was.item) ? was.item : null;
    var opened = back ? select(back) : first ? select(first.id, true) : Promise.resolve();
    var propsBack = was.props && was.props !== back && (was.props === project.id || item(was.props) || project.chapters.some(function (c) { return c.id === was.props; }));
    return Promise.resolve(opened).then(function () {
      if (propsBack) { props.show(was.props); renderTree(); }
      if (was.tab === 'format' || was.tab === 'records') show(was.tab);
    }).then(function () { restoring = false; }, function () { restoring = false; });
  }).then(function () { poll(); }).catch(function (e) { restoring = false; status(e.message); poll(); });
})();
</script>
</body>
</html>
""";
}
