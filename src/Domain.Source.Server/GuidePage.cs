namespace Domain.Source.Server;

/// <summary>
/// The user guide behind Help > User guide (F1): how to do each thing in the editor, written for
/// someone coming back after months away. Set in the project's own fonts (/fonts.css).
/// </summary>
public static class GuidePage
{
    public const string Html = """
<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>Domain Source user guide</title>
<link rel="stylesheet" href="/fonts.css">
<style>
  :root { --ink: #221c12; --soft: #5d4f31; --rule: #e0d5b8; --accent: #7a2e1c; --paper: #fcf9f1; --tint: #f4edda; }
  * { box-sizing: border-box; }
  html { background: var(--paper); }
  body { margin: 0; color: var(--ink); font: 17px/1.6 'Source Serif 4', Georgia, serif; }
  .wrap { display: grid; grid-template-columns: 15rem 1fr; min-height: 100vh; }
  nav { position: sticky; top: 0; align-self: start; height: 100vh; overflow: auto; padding: 1.6rem 1rem 2rem 1.4rem; border-right: 1px solid var(--rule); background: #f6f0e1;
        font: 14px/1.5 'Source Sans 3', system-ui, sans-serif; }
  nav .brand { font: 700 1.05rem/1.2 'Cinzel', serif; color: var(--accent); margin-bottom: 1rem; letter-spacing: 0.04em; }
  nav a { display: block; color: var(--soft); text-decoration: none; padding: 0.12rem 0.4rem; border-radius: 3px; }
  nav a:hover { background: #efe4c4; color: var(--ink); }
  main { padding: 2.2rem 3.2rem 6rem; max-width: 50rem; }
  h1 { font: 700 2.1rem/1.15 'Cinzel', serif; margin: 0 0 0.4rem; letter-spacing: 0.02em; }
  .lede { font-size: 1.12rem; color: var(--soft); margin: 0 0 2rem; }
  h2 { font: 700 1.35rem/1.25 'Cinzel', serif; margin: 2.8rem 0 0.6rem; padding-top: 0.6rem; border-top: 1px solid var(--rule); color: var(--accent); }
  h3 { font: 600 1.02rem/1.3 'Source Sans 3', system-ui, sans-serif; margin: 1.4rem 0 0.3rem; letter-spacing: 0.01em; }
  p { margin: 0.5rem 0; }
  ul, ol { margin: 0.4rem 0 0.8rem; padding-left: 1.4rem; }
  li { margin: 0.2rem 0; }
  b.ui, .ui { font-family: 'Source Sans 3', system-ui, sans-serif; font-weight: 600; font-size: 0.92em; background: var(--tint); border: 1px solid #d8caa4; border-radius: 3px; padding: 0 0.3em; white-space: nowrap; }
  kbd { font: 600 0.82em 'Source Sans 3', system-ui, sans-serif; background: #fff; border: 1px solid #c8b88e; border-bottom-width: 2px; border-radius: 3px; padding: 0 0.35em; white-space: nowrap; }
  code { font: 0.88em 'Inconsolata', Consolas, monospace; background: #f1e9d4; padding: 0.05em 0.3em; border-radius: 3px; }
  pre { font: 14px/1.5 'Inconsolata', Consolas, monospace; background: #1e1a15; color: #e9e1cd; padding: 0.8rem 1rem; border-radius: 6px; overflow: auto; }
  table { border-collapse: collapse; width: 100%; margin: 0.6rem 0 1rem; font: 15px/1.45 'Source Sans 3', system-ui, sans-serif; }
  th, td { text-align: left; vertical-align: top; padding: 0.35rem 0.6rem; border-bottom: 1px solid var(--rule); }
  th { color: var(--soft); font-weight: 600; background: #f6f0e1; }
  td:first-child { white-space: nowrap; }
  .tip { background: #eef3e6; border-left: 4px solid #3a8a4c; padding: 0.55rem 0.9rem; border-radius: 0 4px 4px 0; margin: 0.9rem 0; }
  .warn { background: #f7e9e2; border-left: 4px solid #b0442c; padding: 0.55rem 0.9rem; border-radius: 0 4px 4px 0; margin: 0.9rem 0; }
  .panels { display: grid; grid-template-columns: 1fr 1.4fr 1.6fr; gap: 6px; margin: 1rem 0 1.2rem; font: 13px/1.35 'Source Sans 3', system-ui, sans-serif; }
  .panels div { border-radius: 5px; padding: 0.6rem 0.7rem; min-height: 6rem; }
  .panels .l { background: #faf7ef; border: 1px solid var(--rule); }
  .panels .m { background: #1e1a15; color: #e9e1cd; }
  .panels .r { background: #d8ccad; }
  .panels b { display: block; font-size: 11px; letter-spacing: 0.06em; text-transform: uppercase; margin-bottom: 0.3rem; }
  @media (max-width: 760px) { .wrap { grid-template-columns: 1fr; } nav { position: static; height: auto; } main { padding: 1.4rem; } }
</style>
</head>
<body>
<div class="wrap">
<nav>
  <div class="brand">Domain Source</div>
  <a href="#start">Getting started</a>
  <a href="#window">The window</a>
  <a href="#projects">Projects</a>
  <a href="#writing">Writing</a>
  <a href="#markup">Markup at a glance</a>
  <a href="#find">Find and replace</a>
  <a href="#arranging">Chapters and sections</a>
  <a href="#properties">Properties and formatting</a>
  <a href="#presets">Presets and the look</a>
  <a href="#preview">The preview</a>
  <a href="#symbols">Symbols and the glossary</a>
  <a href="#records">Species and features</a>
  <a href="#import">Importing</a>
  <a href="#build">Checking and building</a>
  <a href="#keys">Right-click and keys</a>
  <a href="#files">Where things are on disk</a>
  <a href="#trouble">If something goes wrong</a>
</nav>
<main>
<h1>Using Domain Source</h1>
<p class="lede">Domain Source is the editor for the Domain rulebook: one set of plain files that becomes the printed book, the digital rulebook, and the data the game and the helper app read. This guide covers where everything is and how to do each thing.</p>

<div class="tip"><b>The one thing to remember:</b> your work is the files in the project folder. The window only edits them, and every change is saved the moment you make it. There is no Save button because there's nothing waiting to be saved.</div>

<h2 id="start">Getting started</h2>
<h3>Opening the editor</h3>
<p>Double-click the <b class="ui">Domain Source</b> shortcut on the desktop. It opens the project it was made for, or the one you had open last.</p>
<h3>After pulling new changes</h3>
<p>The shortcut runs a built copy of the editor, so rebuild it after each pull. In the project folder, run:</p>
<pre>git pull
powershell -ExecutionPolicy Bypass -File tools\install-editor-shortcut.ps1</pre>
<p>If the editor is still open, the script says so and offers to close it first, since the build can't replace files a running program holds.</p>
<h3>In a browser instead</h3>
<p><code>domainsrc edit</code> starts the same editor and opens it in your browser. Everything works the same, except that folders are typed rather than picked with <b class="ui">Choose…</b>.</p>

<h2 id="window">The window</h2>
<p>Across the top are the menus (<b class="ui">File</b>, <b class="ui">Arrange</b>, <b class="ui">Import</b>, <b class="ui">Build</b>, <b class="ui">Help</b>) and three tabs: <b class="ui">Write</b>, where you spend most of your time, <b class="ui">Format</b>, the full format editor for presets, type roles, fonts and the glossary, and <b class="ui">Records</b>, where species, subspecies, Origins, Histories and their features are entered and scored.</p>
<div class="panels">
  <div class="l"><b>Left</b>The project tree: the publication, its chapters, their sections in reading order, and their sidebars. Under it, the <b style="display:inline;text-transform:none;letter-spacing:0">Properties</b> and <b style="display:inline;text-transform:none;letter-spacing:0">Preset</b> tabs for whatever is picked.</div>
  <div class="m"><b>Middle</b>The text of the picked section or sidebar, block by block. This is where you write.</div>
  <div class="r"><b>Right</b>The live preview: the page as a reader sees it, redrawn whenever a file changes.</div>
</div>
<p>The window is dark by default, since you spend long stretches in it. <b class="ui">Dark window</b> at the top right switches it to light and back, for every tab at once. The book's previews keep their own reading theme, set beside each preview.</p>
<p>Drag the striped handles between the panels to resize them. The sizes, the preview's context and its theme are remembered for next time.</p>

<h2 id="projects">Projects</h2>
<p>A project is one folder holding a whole publication: its text, its rules data, its symbols and its theme.</p>
<h3>Start a new project</h3>
<ol>
  <li>Choose <b class="ui">File › New project…</b></li>
  <li>Give it a title, and a folder that's new or empty (type it, or press <b class="ui">Choose…</b>).</li>
  <li>Press <b class="ui">Make the project</b>. The window switches to it straight away.</li>
</ol>
<p>A new project starts with the current project's look (its theme and fonts) and one chapter, <i>First Chapter</i>, with one section, <i>Opening</i>, ready to write in. Rename them from the tree. To bring in rules, symbols or presets from another project, see <a href="#import">Importing</a>.</p>
<h3>Open a project</h3>
<p><b class="ui">File › Open a project…</b> (<kbd>Ctrl</kbd>+<kbd>O</kbd>) takes the folder with <code>theme.yaml</code> in it. Recent projects are listed there and in the <b class="ui">File</b> menu for one click.</p>

<h2 id="writing">Writing</h2>
<p>Pick a section or sidebar in the project tree. Its text appears in the middle panel as separate blocks: headers, paragraphs, lists, tables, cards.</p>
<h3>Two ways to see the text</h3>
<ul>
  <li><b class="ui">Formatted</b> shows each block as it prints, in its fonts, with symbols drawn.</li>
  <li><b class="ui">Markup</b> shows the text exactly as it's saved, codes and all.</li>
</ul>
<p>IDs (like <code>^p.eba5</code>) never show in either. Hover a block to see its outline, with its ID and kind in a small tag.</p>
<h3>Editing a block</h3>
<ul>
  <li><b>Click a block</b> to open its markup in a dark box, and type.</li>
  <li><b>Click outside it</b> to save. That's all saving is.</li>
  <li><kbd>Enter</kbd> at the very end of the text saves it and starts a new paragraph after it. <kbd>Enter</kbd> anywhere else is a new line; <kbd>Shift</kbd>+<kbd>Enter</kbd> always is.</li>
  <li>A <b>blank line</b> in the box splits it into two blocks when it saves.</li>
  <li><b>Emptying</b> the box deletes the block (it asks first).</li>
  <li><kbd>Esc</kbd> drops your changes to that block.</li>
  <li><kbd>Ctrl</kbd>+<kbd>B</kbd> and <kbd>Ctrl</kbd>+<kbd>I</kbd> make the selection bold or italic.</li>
  <li><b class="ui">+ Add a paragraph</b> under the last block adds one at the end.</li>
</ul>
<h3>Linking and symbols: the @ picker</h3>
<p>Type <kbd>@</kbd> while writing and a list opens of every symbol, alias, record, section and heading. Keep typing to narrow it, use the arrow keys, and press <kbd>Enter</kbd> or <kbd>Tab</kbd> to put it in. <code>@[body]</code> draws the Body symbol with its word in its color.</p>
<h3>Right-click in the text</h3>
<ul>
  <li><b>With text selected:</b> cut, copy, paste, bold, italic, or turn it into a link or symbol.</li>
  <li><b>With nothing selected:</b> act on the whole block. <b class="ui">Add before this</b> and <b class="ui">Add after this</b> open a new block there to type in: a paragraph, or any markup (a heading, a box, an entry). <b class="ui">Cut</b> or <b class="ui">Copy</b> it, then right-click another block and <b class="ui">Paste after this</b>. A cut block moves (it fades until you paste); a copied one is pasted with new IDs. <b class="ui">Duplicate</b> and <b class="ui">Delete</b> are there too.</li>
</ul>

<h2 id="markup">Markup at a glance</h2>
<table>
  <tr><th>You type</th><th>You get</th></tr>
  <tr><td><code># Headline</code></td><td>A chapter-level headline</td></tr>
  <tr><td><code>## Header</code></td><td>A header</td></tr>
  <tr><td><code>**bold**</code>, <code>*italic*</code></td><td>Bold and italic</td></tr>
  <tr><td><code>- item</code> or <code>1. item</code></td><td>A list (one item per line)</td></tr>
  <tr><td><code>[callout] Text…</code></td><td>A paragraph drawn with a paragraph preset</td></tr>
  <tr><td><code>@[domain.body]</code>, <code>@[body]</code></td><td>A link, or a symbol with its word; <code>@[target|label]</code> changes the words</td></tr>
  <tr><td><code>@[advice.near-stone|near stone]</code></td><td>A link in your own words to an entry in a section: the section's short ID, then the entry's ID inside it. Typed as <code>@{advice.near-stone}near stone{}</code>, it's saved this way</td></tr>
  <tr><td><code>{power.uppercut.cost}</code></td><td>A record's current value, which updates when the record does</td></tr>
  <tr><td><code>{roll:2d20 + TAL}</code></td><td>A roll button</td></tr>
  <tr><td><code>{dropword:Marshalls}</code></td><td>A chapter's opening word, drawn as the chapter opening says (see <a href="#properties">Properties</a>). Every chapter's first paragraph gets one: opening the section writes it in for you</td></tr>
  <tr><td><code>@@card[power.uppercut]</code></td><td>A whole record drawn as a card (<code>@@statblock[…]</code> for a creature)</td></tr>
  <tr><td><code>&lt;!-- note --&gt;</code></td><td>A note to yourself that never prints</td></tr>
</table>

<h2 id="find">Find and replace</h2>
<p><b class="ui">Edit › Find…</b> (<kbd>Ctrl</kbd>+<kbd>F</kbd>) looks through the whole project; <b class="ui">Edit › Find and replace…</b> (<kbd>Ctrl</kbd>+<kbd>H</kbd>) adds a box for the new text. Text you've selected is filled in for you. The panel stays open while you work, at the top right; <kbd>Esc</kbd> closes it.</p>
<ul>
  <li>It searches the text as it's saved, markup included, so <code>@[domain.body]</code>, <code>**bold**</code> or <code>{dropword:Imagine}</code> is found as typed. It reads the book's paragraphs, the titles and names of the publication, chapters, sections and sidebars, and every value in the rules records. IDs, field names and the lists of IDs are left alone, so a replace can't break them.</li>
  <li><b>Match case</b> and <b>Whole words</b> narrow it; <b>In</b> keeps it to the book's text or the rules records.</li>
  <li>Each result says where it is. Click one to open it: a paragraph in its section, a name in the tree, a species, feature or glossary entry in the Records tab.</li>
  <li><b>Replace</b> on a result changes that one; <b>Replace all</b> changes every one listed. When case doesn't matter, a replacement starts with a capital where the word did, and is in capitals where it was.</li>
  <li>If a replace would leave an error the project didn't have (a link to nothing, a file that won't read), nothing is changed and it says why.</li>
</ul>

<h2 id="arranging">Chapters and sections</h2>
<p>A chapter is a folder of text; its sections are runs of that text in reading order. Sidebars and end notes are boxes a section places.</p>
<h3>Groups, and copying sections</h3>
<p>Hold Ctrl and click sections in the tree to pick several, or Shift+click to pick a run of them (in one chapter). Right-click one of them for <b class="ui">Group these sections</b> (a fold in the tree with a name of its own) or <b class="ui">Copy these sections</b>. A single section's right-click menu has <b class="ui">Copy this section</b> and <b class="ui">Put it in a group</b>; a group's has <b class="ui">Copy the group</b>, <b class="ui">Rename the group</b> and <b class="ui">Ungroup</b>. A copy goes right after what it was copied from, named with <i>copy</i> on the end: every block in it is new (its sidebars too), with the same text, format and art, so change the name and the record it shows in each copy. A group copied whole makes a new group, and its rename opens straight away. Any rename opens with the old name selected, so typing replaces it. Groups only fold the tree: the book is drawn the same with or without them.</p>
<h3>Book parts</h3>
<p>A book part (<i>Part 1: Players and Characters</i>) is a heading over the chapters that follow it, up to the next part. In the tree it is a fold with its chapters under it; in the contents its title stands above them, with the page its first chapter starts on. Chapters before the first part, like an introduction, are in no part, and neither is the front or back matter. A part draws no page of its own: the page that announces it is laid out in a chapter, like any art page. <b class="ui">Arrange &gt; New part…</b> adds one after the picked chapter; moving a chapter up or down past a part takes it in or out. A part is a folder under <code>text/</code> like a chapter, listed in <code>chapters:</code>, with <code>kind: part</code>, a <code>number</code> and a <code>title</code> in its chapter.yaml.</p>
<h3>From the Arrange menu</h3>
<p>The <b class="ui">Arrange</b> menu works on whatever is picked in the tree:</p>
<ul>
  <li><b class="ui">New chapter…</b> adds one after the picked chapter, with an <i>Opening</i> section, and opens it.</li>
  <li><b class="ui">New part…</b> adds a book part after the picked chapter, numbered after the last part.</li>
  <li><b class="ui">New section…</b> adds one after the picked section, with a header of its name, and opens a new paragraph for you to type in.</li>
  <li><b class="ui">New sidebar in this section…</b> adds a box at the section's end, as a sidebar (beside the text) or an end note (at the chapter's end).</li>
  <li><b class="ui">Rename…</b> (<kbd>F2</kbd>) renames the picked chapter, section or sidebar. A section's name is for the tree; its header is a block of text, edited like any other.</li>
  <li><b class="ui">Move section up</b> and <b class="ui">down</b> (<kbd>Alt</kbd>+<kbd>↑</kbd> <kbd>Alt</kbd>+<kbd>↓</kbd>), and <b class="ui">Move chapter up</b> and <b class="ui">down</b>.</li>
  <li><b class="ui">Move section to another chapter…</b> takes it, text and all, to the end of that chapter.</li>
  <li><b class="ui">Join section to the one before…</b> makes its blocks the end of the previous section. No text is lost.</li>
  <li><b class="ui">Delete an empty chapter…</b> only deletes a chapter with nothing written in it; one with text says so and stays.</li>
</ul>
<h3>From the project tree</h3>
<p>Right-click a chapter, section or sidebar in the tree for the same choices, aimed at that item.</p>
<h3>Making a section by dragging</h3>
<p>Turn on <b class="ui">Boxes</b> in the preview, then drag across the paragraphs that should become a section. The box snaps to whole blocks; press <b class="ui">Make section</b> in the blue bar. The run has to start or end a section, or run from the end of one into the start of the next, so the reading order never changes. The new section is called <i>Section N</i> until you rename it.</p>

<h2 id="matter">Covers, front matter and back matter</h2>
<p>The project tree keeps them apart from the chapters, the way Scrivener does, in groups of their own:</p>
<ul>
  <li><b>Covers:</b> the <i>Front cover</i> and the <i>Spine</i>. They have their own view in the preview: <b class="ui">Covers</b> beside <b class="ui">Book</b> in its head (picking one in the tree switches to it), and the built book leaves them out. The spine is drawn twice, lying flat with the cover up and standing on a shelf. Each of its sections is a box along it (system name, book title, product code to start), laid out like the cover's boxes below; on the spine a height is a share of its length, and <i>top</i> is its top end on a shelf.</li>
  <li><b>Front matter:</b> the <i>Inside cover</i> (a laid-out page like the title page, with full-page art behind its boxes), the <i>Title page</i>, and the <i>Contents</i>, which is built from the chapters and their sections every time, with a place for each page number.</li>
  <li><b>Back matter:</b> <i>Appendix A</i> (written like a chapter, with no number or drop word), the <i>Glossary</i> (every glossary entry the text links to), the <i>Index</i> (a placeholder for now) and the <i>Credits</i>.</li>
</ul>
<p>The title page, the cover and the credits are laid-out pages: one printed page, each section a box on it. The spine works the same way, its boxes running along it. Pick a section to set its <b class="ui">Height</b> (<i>auto</i> as tall as its text, <i>fill</i> a share of what's left, or a share of the page like <i>67%</i>) and its <b class="ui">Vertical align</b>. The look of each part is its preset (<i>title</i>, <i>byline</i>, <i>systeminfo</i> and <i>system</i>, <i>copyright</i>, <i>cover-title</i>, <i>spine</i>, <i>spine-title</i> and the rest) in the Format tab. The <i>systeminfo</i> box has its width set to <i>fit-content</i>, so it shrinks to its widest line and sits centered, while its lines start at its left edge.</p>
<p>What the covers and the title page print (the book's title, byline and code, the system's name, version and date, the copyright line) is under <b class="ui">Book details</b> in the Properties tab when the publication, a cover or a front matter page is picked. It's kept in records, so the text shows it as <code>{product.core-codex.name}</code> and the like, and one change reaches every place it's printed.</p>
<p>A right-click on a back matter page offers <b class="ui">New appendix or page after this…</b>. A project without these pages gets them from <b class="ui">Arrange &gt; Add the standard front and back matter</b>.</p>
<h3>Chapter openers</h3>
<h3 id="art-boxes">Art boxes</h3>
<p>Any box can hold art: a section (in a chapter, or a box on a laid-out page), a sidebar, or a laid-out page as a whole (the inside cover, the front cover). Pick it and look under <b class="ui">Art</b> in the properties panel. <b class="ui">Make it an art box</b> sets the place its picture goes (under the book's <code>art/</code> folder, by chapter and box) and shows a striped placeholder there until the picture is in the book; <b class="ui">Add a picture</b> or <b class="ui">Replace</b> puts a picture there, and <b class="ui">Pick one in the book</b> shows one that's already in <code>art/</code>. The picture always fills its box and is cut off at the box's edge. Drag it in the preview to move it in the box, and hold Ctrl while scrolling over it to zoom (or use the <b class="ui">Zoom</b>, <b class="ui">Focus across</b> and <b class="ui">Focus down</b> sliders: zoom 100% just covers the box, and the focus is the point of the picture kept in view). <b class="ui">Past the margins</b> runs the art to the paper's edge on the sides you choose, on the Hardcover page.</p>
<p>The box's own text is drawn over the picture, with every text setting a box has (font role, size, color, Align for left, center or right), and its <b class="ui">Height</b> and <b class="ui">Vertical align</b> (top, middle or bottom of the box) under Format. In a chapter, an art box's height is a share of the printed page's text area, like <i>33%</i> for a third of the page, and the box stays whole on its page. A box inside it, such as an end note, stays over the art where you put it. To keep text readable over a busy picture, give it a <b class="ui">Text shadow</b> (how far across, how far down, the blur, then a color; blur 0 keeps it sharp) or a <b class="ui">Text outline</b> (a width, then a color, drawn behind the letters so they keep their shape). Both are under Format on a box, where the text inside takes them, and on any preset in the Preset tab (<b class="ui">+ Add a property</b>). For a full page of art with a title two thirds down, give a laid-out page (or a chapter's opener with <i>Height</i> 100%) the art, and put the title in a box over it.</p>
<p>A chapter's <i>Opener</i> is a section at its start, drawn across the page above the chapter's columns, in place of its plain title. It holds the chapter's title as a data token, <code>[title] {chapter.title}</code>, so renaming the chapter renames it too (<code>{chapter.number}</code> gives its number). Write in it like any section, and give it art to make it an art box. Its look is the <i>title</i> preset's, and the section's own Format can change it for one chapter. New chapters get one; <b class="ui">Arrange &gt; Add chapter openers</b> gives one to every chapter that lacks it. A chapter without one draws its title as before.</p>

<h2 id="properties">Properties and formatting</h2>
<p>The <b class="ui">Properties</b> tab shows the picked item: click the publication's or a chapter's name in the tree, pick a section or sidebar, or click a block in the text.</p>
<ul>
  <li>The top part lists what it is and where its file is, then its own fields: title, name, headline, preset.</li>
  <li>Under <b class="ui">Format</b> is every formatting property. <b>Bold</b> means this item sets it. Faded means it takes it from above, and the small line says from where: <i>from chapter 3: The Marshall</i>, <i>from preset sidebar</i>, <i>from theme</i>.</li>
  <li>Type a value to set it for this item only. The <b class="ui">×</b> takes it away so it inherits again.</li>
</ul>
<p><b class="ui">Align</b> <i>justify</i> lines up both edges of the text by widening the gaps between words, and it turns on <b class="ui">Hyphens</b> so a narrow column doesn't open wide gaps. Set Hyphens to <i>none</i> to keep justified text from breaking words. Set it on the publication to justify the whole book.</p>
<p><b class="ui">Chapter opening</b>, on the publication and on each chapter, says how a chapter's first word is drawn: <i>none</i>, <i>drop-word</i> (the word in the dropword preset, the default), <i>drop-cap</i> (its first letter large, in the dropcap preset, beside the lines it drops into), <i>letter-art</i> (the letter drawn as its picture from the book's <code>art/letters/</code> folder, then the rest of the word), or <i>word-art</i> (the chapter's own picture of its whole word). Set it on the publication for every chapter at once, and on a chapter to differ. <b class="ui">Opening on small screens</b> gives phones and the helper app a plainer opening of their own; it follows the chapter opening unless you set it. The word is always the text, so turning the opening off changes nothing in the chapters.</p>
<p><b class="ui">Opening art</b>, under the publication's properties, shows the letter set (the letters that open a chapter in bold) and every chapter's word picture; under a chapter's, its own word picture and its letter. Click a letter, or <b class="ui">Add…</b>, to pick a picture (SVG, PNG, WebP or JPEG); it's saved where the openings look for it, as <code>art/letters/i.png</code> or <code>dropword.png</code> in the chapter's folder, replacing what was there. The <b class="ui">×</b> takes it away. A picture that isn't there yet draws the missing-art picture, and Check names the file to add. Build puts the pictures into the page itself, so the built book shows what the preview does.</p>
<p>Text properties pass down: set a chapter's font role and its paragraphs follow. Box properties (background, border, padding, columns) stay on the box they're set on, as on a web page. A paragraph shows what it inherits; change it through its preset or its section.</p>

<h2 id="presets">Presets and the look</h2>
<p>A preset is a named style: <i>sidebar</i>, <i>endnote</i>, <i>callout</i>, <i>table</i> and so on. Text names a preset; the preset decides how it looks.</p>
<h3>The Preset tab</h3>
<p>Beside Properties, <b class="ui">Preset</b> opens on the picked item's preset, or any other from its list. It says how many places use it, since a change reaches all of them.</p>
<ul>
  <li><b>The box diagram</b> works like a browser's inspector: the outer ring is the border (its thickness on top, its corners at the bottom), the inner ring is the padding (one value per side), and the middle is the content (a margin box shows its width there). Type a value, or drag a side of a ring outward or inward; the preview follows the drag and the value saves when you let go.</li>
  <li><b>Shadows</b> sit under the box diagram: <b class="ui">+ Drop shadow</b> (under the box) and <b class="ui">+ Inner shadow</b> (inside the edge, for an embossed look). Each takes how far across, how far down, the blur and a color. Blur starts at 0, so the edge stays sharp; a faint color (a low opacity) keeps it subtle.</li>
  <li>The preset's other properties are listed under it. <b class="ui">×</b> removes one; <b class="ui">+ Add a property</b> adds one with a starting value.</li>
</ul>
<h3>Picking a color</h3>
<p>Every color box, in the panels, the Format tab and the records, has a swatch beside it. Click it for the color picker: the theme's palette at the top, then a color of its own (the computer's own picker, or a hex code typed in), then <b class="ui">Opacity</b>, from 0 (see-through) to 100. <b class="ui">Done</b> (or Enter, or a click elsewhere) keeps it; <b class="ui">Cancel</b> (or Esc) puts it back. A color with an opacity is saved like <code>#f4edda99</code>; a palette color at an opacity like <code>parchment 85%</code>. A symbol's colors take no opacity.</p>
<h3>The Palette tab</h3>
<p>The third tab beside Properties holds the theme's named colors, each with its light value and its dark one. Presets and sections pick them by name from any color box's swatch, so a color is set in one place and changes everywhere it's used; the dark reading theme draws each with its dark value.</p>
<ul>
  <li><b class="ui">Suggest</b>, beside a dark color, picks a dark counterpart for the light one, the way the dark window turns its own colors; <b class="ui">←</b>, beside the light color, does the same the other way. It only fills in the color: click the swatch to pick another.</li>
  <li>Rename a color in its name box, and the presets that use it follow. <b class="ui">×</b> takes it out once nothing uses it.</li>
  <li>If the presets still write colors out by hand, the tab offers <b class="ui">Move them into the palette</b>: each color gets a name (from the dark scheme's notes where it has one) and its dark value, and the presets name it instead. Both themes look the same afterwards; rename the colors to taste.</li>
</ul>
<h3>The Format tab</h3>
<p>The full format editor: <b class="ui">Presets</b> (create, rename, delete), <b class="ui">Roles</b> (the five type roles: title, headline, header, body, table), <b class="ui">Fonts</b>, and <b class="ui">Glossary</b> (symbols). Edits there wait for its <b class="ui">Save</b> button; the Preset tab saves straight away.</p>

<h2 id="sync">Pull and push</h2>
<p><b class="ui">File &gt; Pull and push…</b> shows the project's repositories (the book, the rules beside it, and the editor) and where each stands with GitHub: commits to push, commits to pull, and changes not yet committed.</p>
<ul>
  <li><b class="ui">Pull</b> brings in what's new on GitHub. Your own commits go on top of it and changes you haven't committed are kept. If the same lines changed here and on GitHub, nothing is changed and it names the files; that one needs sorting out in git.</li>
  <li><b class="ui">Commit</b> saves every change in that repository as one commit, with the line you type. A line typed for one repository stays while you commit another. <b class="ui">Commit everything</b> commits each repository with its own line, and says which it left alone: one with nothing changed, or with no line typed.</li>
  <li><b class="ui">Push</b> sends your commits. If GitHub has commits you don't, it says to pull first.</li>
  <li>What a pull brings in for the book or the rules shows straight away: the tree, the text, the preview and the Records tab are drawn again (a paragraph you're typing in, or markup not yet saved in the Records tab, is left as it is).</li>
  <li>When a pull brings in a new version of the editor, it offers <b class="ui">Rebuild and restart</b> or <b class="ui">Later</b>. Rebuild and restart saves the paragraph you're typing in, closes the window, builds the new editor the way <code>tools\install-editor-shortcut.ps1</code> does (in a window of its own, so you can see it working), and opens it again on the same project. If the build fails, it says why and opens the editor as it was. Save anything open in the Format and Records tabs first. With <b class="ui">Later</b>, running the shortcut script again does the same.</li>
</ul>
<p>It uses the git installed on your computer and the GitHub sign-in it already has.</p>

<h2 id="remembered">What the editor remembers</h2>
<p>The window opens where you left it, at its size, and maximized if it was; a place no longer on any screen is centered instead. It opens on the screen you closed it on, too: the same tab, the same section or sidebar picked, the Format tab on the preset you had open, and the Records tab on the same record. The panels' sizes, the preview's view and context, the tree's folds, the dark window and the Records tab's choices are kept too. The tree starts folded for a project it hasn't seen; after that it keeps the folds you leave, and picking a section opens its own chapter. These live in your settings folder (DomainSource, beside the list of recent projects), so they carry over from one run to the next.</p>

<h2 id="preview">The preview</h2>
<p>The right panel is the page as a reader sees it. It redraws by itself a moment after any file changes. It follows what you're writing: pick a section, or click into a paragraph in the text panel (formatted or markup), and the preview brings it into sight unless it's in sight already; after a save it keeps that paragraph where it was on screen.</p>
<h3>Boxes</h3>
<p><b class="ui">Boxes</b> outlines every chapter (blue), section (green) and block (red), each with a small label. Hover one to see its preset and its own format. Click one to pick it: the tree, the text and the properties all go to it. Drag to make a section (see <a href="#arranging">Chapters and sections</a>).</p>
<h3>Contexts</h3>
<p>The first list in the preview's head picks where the book is read: <i>Hardcover page</i>, <i>Tablet</i>, <i>Phone</i> or <i>Helper app rulebook</i>. The page is drawn at that width with that context's rules, centered, with the space around it shaded, and shrunk to fit if the panel is narrower. <b class="ui">Fit the panel</b> goes back to the panel's own width.</p>
<ul>
  <li>Picking a context widens the panel to fit it, unless <b class="ui">Lock width</b> is on.</li>
</ul>
<h3>The printed pages</h3>
<p>The <i>Hardcover page</i> draws the print version as real pages, numbered from the first page of the front matter. Each page has its margins (the inside one toward the spine, so it swaps sides between left and right pages), a header and a footer in the margins, and its page number. A chapter starts a new page and has no header on its first page; the contents fill in their page numbers.</p>
<ul>
  <li><b>Columns</b> are for print only: set <b class="ui">Columns in print</b> under Format on the publication for the whole book, and change it on a chapter or a section. A section set to 1 runs across the page. Screens ignore columns and lay the text out for the reader's screen.</li>
  <li>Text flows down one column and on into the next. A paragraph or a list splits where a column or a page ends; boxes, cards and tables stay whole. A heading always stays with what follows it. When a section changes the number of columns, or a box runs across them, the columns above it end level.</li>
  <li><b class="ui">Starts on</b> (on a chapter, section or sidebar) starts it in a new column, on a new page, or on the next left or right page. In the text, <code>@@break[page]</code> starts a new page and <code>@@break[column]</code> a new column, wherever they stand.</li>
  <li><b class="ui">Across columns</b> (<i>all</i>) runs a box across every column: a sidebar's own setting, or a preset's <i>span</i> for every box that uses it, such as a wide table.</li>
  <li>A sidebar (a margin box) flows in its column on the printed page, at its preset's <i>print width</i> (like 88%) and against its <i>box side</i>. Small screens draw it full width, and a wide screen still sets it beside the text.</li>
  <li>The margins, the gap between columns, the header, the footer and where the page numbers go are under <b class="ui">Print page</b> in the publication's properties. The header and footer can print the book's title, the chapter's, or the book's on left pages and the chapter's on right ones.</li>
  <li>The type is drawn at each role's <i>print</i> size there.</li>
</ul>
<h3>Themes and other switches</h3>
<ul>
  <li>The second list shows the page <b class="ui">Light</b>, <b class="ui">Dark</b>, or <b class="ui">As the computer is set</b>. The built book itself goes dark whenever a reader's device is set to dark.</li>
  <li><b class="ui">Black and white</b> (top right) shows the page as a photocopy would.</li>
  <li><b class="ui">Symbol check</b> shows every symbol beside its word with guide lines, to check that they sit right.</li>
</ul>
<p>Contexts and the dark theme's colors live in <code>theme.yaml</code>, under <code>contexts:</code> and <code>schemes:</code>.</p>

<h2 id="symbols">Symbols and the glossary</h2>
<p>A symbol is an SVG picture drawn before a word wherever the text refers to it, like the blood drop before BODY. Each one belongs to a record (a domain, an attribute, an outcome, a term) that gives its word and color.</p>
<ul>
  <li>Make and edit symbols in <b class="ui">Format › Glossary</b>: pick a symbol file, a name, a color, and an alias.</li>
  <li>An <b>alias</b> is a short name for typing: <code>@[body]</code> stands for <code>@[domain.body]</code>. <b class="ui">Check and tidy</b> writes aliases out in full in the files.</li>
  <li>Symbols draw in one color from their record, and stay legible in black and white.</li>
</ul>

<h2 id="records">Species and features</h2>
<p>The <b class="ui">Records</b> tab holds the species, their subspecies and their features, with each subspecies' score worked out as you go.</p>
<h3>Find a species</h3>
<p>The list on the left shows every species with its subspecies under it, each with its score. A green score is within 1 of the target of 28, an orange one is further off, and a red one has an error to fix, like a pool under 12.</p>
<h3>See the entry as it prints</h3>
<p>Picking a subspecies draws its species' whole entry in the middle, as the book prints it: the headline, the lead-in prose, the species' own numbers and features, then each subspecies under its own header, with its blurb, numbers and features (the default first). The fields are in the panel on the right, with the score at its top; the entry follows what you type before it's saved. A prose field still to write shows as a dashed note here and is left out of the book.</p>
<p>Under the entry is the markup it's drawn from. <i>Markup of</i> picks whose: the species, a subspecies or a feature. Each follows its type's layout until you change its markup here; then it keeps its own copy (saved when you leave the box, in <code>layouts/species/stoneborn.layout</code> in the book), still with its data tokens, so its numbers keep following the fields. <b class="ui">Revert to the layout</b> throws the copy away, and the record follows the layout again.</p>
<h3>Edit a layout</h3>
<p>Every species is drawn from one layout, and so is every subspecies and every feature: <b class="ui">Layouts</b> in the list on the left, or <b class="ui">Edit the species layout</b> under the entry. A layout is ordinary markup with data tokens for the record's values: <code>{species.name}</code> is the name of the species being drawn, the way <code>{chapter.title}</code> is a chapter's title. A token for a record (an attribute) draws as a link with its symbol, and a line that's only a prose field brings in all its paragraphs. <code>@@entries[species.features]</code> draws the features the species lists, and <code>@@entries[subspecies]</code> each of its subspecies, each from its own layout. The panel on the right lists every token and entries line the layout can use (click one to add it), and the records with markup of their own, which don't follow changes to the layout until they're reverted. The layout is shown with the first record, or another picked above the box; it saves to <code>layouts/species.layout</code> when you leave the box, and <b class="ui">Back to the built-in layout</b> undoes that.</p>
<p>To put an entry in the book, write <code>@@entry[species.stoneborn]</code> on a line of its own in a chapter: it's drawn there from its markup, the same as in the Records tab.</p>
<h3>Origins and Histories</h3>
<p>The selector at the top of the list switches it between <b class="ui">Species</b>, <b class="ui">Origins</b> and <b class="ui">Histories</b>. A player picks one Origin and one History to establish their background. An Origin or a History works like a species: its entry is drawn in the middle from its layout (closing with its questions for the DM), its markup is under it, and its fields, features and score are in the panel on the right. Each is scored against its own budget, 10 for an Origin and 8 for a History, since Origins only balance against Origins and Histories against Histories. A list, like an Origin's language list or a History's skill list, is a set of ticks that saves at each tick. <b class="ui">New…</b> beside the selector makes another, starting from the values of the one open; its prose, questions and features start empty. <b class="ui">Delete</b> on its card deletes it and its features. A line in an entry for something it doesn't give, like a language it doesn't grant, is left out, and so is a <code>:::</code> box in the layout when every line of values in it is left out, its heading too. The two attributes an Origin's +1 picks between read with "or" (Physique or Talent). To put one in the book, write <code>@@entry[origin.harborfolk]</code> on a line of its own.</p>
<h3>Edit its numbers</h3>
<p>The top card is the species itself: what every subspecies shares (size, speed, skill points, the feature budget). The shaded card under it is the picked subspecies: the attribute focus, the three pools, vision, movement and the skill list. Type in a box and the score on the right follows at once, with the lines that moved marked; the change is saved when you leave the box (<kbd>Tab</kbd> or a click elsewhere). If a value can't be used, the box turns red and says why, and nothing is saved until it's fixed.</p>
<h3>Add a feature</h3>
<ol>
  <li>Press <b class="ui">Add feature</b> on the species card (for a feature every subspecies has) or the subspecies card (for one this subspecies brings).</li>
  <li>Type its name, its value and its description. The value is yours to set: nothing works it out.</li>
  <li>Press <b class="ui">Add feature</b> under the boxes. The feature gets its own file in <code>data/features/</code>.</li>
</ol>
<p>Each feature can be edited in place, moved up or down, moved to the other card with <b class="ui">Move to subspecies</b> or <b class="ui">Move to species</b>, or deleted. At least one feature has to stay in the species itself.</p>
<h3>Link the rules words</h3>
<p>In a feature's description, or a species' or subspecies' description, type <kbd>@</kbd> and the start of a word: a list of what you can link pops up (domains, skills, damage types, cooldowns, properties, difficulties and the rest). Pick one with the arrow keys and <kbd>Enter</kbd>, or a click, and the link goes in as <code>@[damage.blunt]</code>. The entry in the middle draws it as it will read, with its symbols; a link to something that doesn't exist yet shows in red, and the check reports it.</p>
<p>A link typed with curly braces, <code>@{damage.blunt}</code>, is saved as <code>@[damage.blunt]</code>. Linking every rules word keeps the wording the same everywhere, since the link always draws the record's own name.</p>
<h3>Link to a section entry</h3>
<p>To point a reader at a ruling, like the advice on what counts as near stone, write the words yourself and link them: <code>@{advice.near-stone}near stone{}</code>. The first part is the section's short ID (<i>advice</i>, wherever that section sits), the second the entry's ID inside it (<i>near-stone</i>, a heading written <code>^h.near-stone</code>). It's saved as <code>@[advice.near-stone|near stone]</code> and draws as ordinary linked words, with no symbol. Until the entry exists, the words show with a dashed orange underline and a small arrow, and the check lists it as a warning, so you can write the link first and the entry later.</p>
<p>Names are written as they read in the middle of a sentence (<i>once per encounter</i>, <i>blunt</i>); a link at the start of a sentence is capitalized for you.</p>
<h3>Build the glossary</h3>
<p>Under the species on the left is the <b class="ui">Glossary</b>: one branch per kind of term (Skills, Damage types, Cooldowns, Bonuses…), each with its count; rest the pointer on a branch to see its entries listed. A link names the branch and the entry, as in <code>@[damage.blunt]</code>.</p>
<ol>
  <li>Pick a branch. At the top, type the new entry's name as it reads in a sentence (and anything else the branch needs, like a skill's domain), then press <b class="ui">Add entry</b>.</li>
  <li>Under it, every entry has its name, domain, symbol, colors, style and glossary text. Each saves when you leave the box, and the line under the entry shows how a link to it reads, symbol and all.</li>
  <li>For a new icon, press <b class="ui">Add an SVG…</b>; it goes into <code>symbols/</code> under the branch's name and can then be picked as a symbol.</li>
</ol>
<p><b class="ui">New branch…</b> (beside the Glossary heading) makes a new kind of term. It asks for two things: the branch name, which is what links start with (<code>vision</code> gives links like <code>@[vision.ultravision]</code>), and, optionally, its heading in the glossary (<i>Visions</i> if left empty). The entries themselves, like ultravision, are added afterwards inside the branch. Entries can each belong to a domain, and then draw in that domain's color, symbol or no symbol: pick the domain and leave the color empty (the swatch shows the domain's color). A color typed in overrides it for that one entry.</p>
<p>At the top of a branch, type over its heading to rename it. A branch you made here can be deleted with <b class="ui">Delete branch</b> once it has no entries; an entry can be deleted only when nothing links to it, so no link is left pointing at nothing. To rename a branch itself (what its links start with), delete it while it's empty and make it again.</p>
<h3>Reading the score</h3>
<p>The score is the stats (each line shows its value and what it scored) plus the features' values. Until a species has any features, its feature budget stands in for them, so every species starts at 28. A feature worth more than 6 is flagged as a warning sign, and so is a total more than 1 off the target.</p>
<h3>A new subspecies</h3>
<p>At the bottom, <b class="ui">New subspecies…</b> asks for a name and makes a subspecies starting from the default's numbers, with no features of its own yet.</p>
<div class="tip">The scoring rates are in <code>data/valuations/core.yaml</code>. Change one there and every species is rescored; <code>domainsrc score</code> lists them all. A form for the rates comes later.</div>

<h2 id="import">Importing</h2>
<p><b class="ui">Import › From another project…</b> brings things in from another Domain Source project. Point it at that project's folder and tick what you want:</p>
<table>
  <tr><th>Group</th><th>What comes in</th></tr>
  <tr><td>Rules</td><td>A record type (classes, powers, species…) with every record of it, and the symbols those records use</td></tr>
  <tr><td>Presets</td><td>Named styles, with any font they need</td></tr>
  <tr><td>Symbols</td><td>The pictures, with their glossary entries</td></tr>
  <tr><td>Aliases</td><td>Short names like <code>@[body]</code></td></tr>
</table>
<p>What this project already has by the same name stays, unless you tick <b class="ui">Replace</b>. Nothing is taken out of the other project. When imported records refer to a type you didn't bring (attributes name their natures, say), the result says which to import too.</p>

<h2 id="build">Checking and building</h2>
<ul>
  <li><b class="ui">Build › Check the project</b> lists every problem: a link to nothing, a bad value, a paragraph in no section.</li>
  <li><b class="ui">Check and tidy</b> also fixes the routine ones: gives new blocks their IDs, puts blocks that are in no section into the section of the block before them, and writes aliases out in full.</li>
  <li><b class="ui">Build the book</b> (<kbd>Ctrl</kbd>+<kbd>B</kbd>) makes <code>out/index.html</code>, the readable page, and <code>out/domain-source.json</code>, the bundle the game and the helper app read. It stops if the check finds errors.</li>
  <li><b class="ui">Open the built page</b> opens it in your browser.</li>
</ul>
<p>The editor also checks the project after each edit and, when there are no errors, rebuilds <code>out/index.html</code>, so the built page stays current while you work. Build the book makes the JSON bundle too.</p>

<h2 id="keys">Right-click and keys</h2>
<table>
  <tr><th>Where</th><th>What</th><th>It does</th></tr>
  <tr><td>Text, block</td><td>Click</td><td>Opens the block to write in</td></tr>
  <tr><td>Text, block</td><td>Right-click, nothing selected</td><td>Cut, copy, paste after, duplicate or delete the whole block</td></tr>
  <tr><td>Text, selection</td><td>Right-click</td><td>Cut, copy, paste, bold, italic, link or symbol</td></tr>
  <tr><td>Writing</td><td><kbd>Enter</kbd> at the end</td><td>Saves and starts a new paragraph</td></tr>
  <tr><td>Writing</td><td><kbd>Esc</kbd></td><td>Drops the changes to this block</td></tr>
  <tr><td>Writing</td><td><kbd>Ctrl</kbd>+<kbd>B</kbd> / <kbd>Ctrl</kbd>+<kbd>I</kbd></td><td>Bold / italic</td></tr>
  <tr><td>Writing</td><td><kbd>@</kbd></td><td>Opens the link and symbol picker</td></tr>
  <tr><td>Project tree</td><td>Right-click</td><td>Rename, add, move, join, delete</td></tr>
  <tr><td>Anywhere</td><td><kbd>F2</kbd></td><td>Rename the picked item</td></tr>
  <tr><td>Anywhere</td><td><kbd>Alt</kbd>+<kbd>↑</kbd> / <kbd>↓</kbd></td><td>Move the picked section up or down</td></tr>
  <tr><td>Anywhere</td><td><kbd>Ctrl</kbd>+<kbd>O</kbd></td><td>Open a project</td></tr>
  <tr><td>Anywhere</td><td><kbd>Ctrl</kbd>+<kbd>F</kbd> / <kbd>Ctrl</kbd>+<kbd>H</kbd></td><td>Find / find and replace across the project</td></tr>
  <tr><td>Anywhere</td><td><kbd>Ctrl</kbd>+<kbd>B</kbd> (not while writing)</td><td>Build the book</td></tr>
  <tr><td>Anywhere</td><td><kbd>F1</kbd></td><td>This guide; <kbd>Esc</kbd> closes it</td></tr>
  <tr><td>Preview, Boxes on</td><td>Click / drag</td><td>Pick an item / make a section</td></tr>
  <tr><td>Preset tab</td><td>Drag a ring's side</td><td>Change border or padding</td></tr>
</table>

<h2 id="files">Where things are on disk</h2>
<p>A book and its rules are two folders side by side: the book (<code>domain-core-codex</code>) holds its text, theme and fonts, and the ruleset (<code>domain-ruleset</code>) holds <code>data/</code>, <code>schemas/</code> and <code>symbols/</code>. The book's <code>text/publication.yaml</code> names the ruleset folder on its <code>ruleset:</code> line. Open the book; the Records tab saves rules into the ruleset folder, so commit and push both.</p>
<table>
  <tr><th>Path</th><th>Holds</th></tr>
  <tr><td><code>text/publication.yaml</code></td><td>The title, the ruleset (<code>ruleset:</code>, and <code>ruleset_version:</code> to bake from a release), and the chapter order</td></tr>
  <tr><td><code>text/ch03-marshall/</code></td><td>One chapter: <code>chapter.yaml</code> (title, section order), <code>paragraphs.txt</code> (every block's text, each ending in its ID), <code>sections/</code> and <code>sidebars/</code> (which blocks each holds, and its properties)</td></tr>
  <tr><td><code>data/</code></td><td>The rules records, one YAML file each, in a folder per type</td></tr>
  <tr><td><code>data/features/</code></td><td>One file per feature: its name, value, description, and what it belongs to</td></tr>
  <tr><td><code>data/valuations/core.yaml</code></td><td>The scoring rates</td></tr>
  <tr><td><code>data/skills/</code>, <code>data/damage/</code>, <code>data/cooldowns/</code>, <code>data/properties/</code>, <code>data/difficulties/</code></td><td>The rules words a description links to, one file each</td></tr>
  <tr><td><code>schemas/</code></td><td>What each record type's fields are</td></tr>
  <tr><td><code>symbols/</code></td><td>The SVG symbols</td></tr>
  <tr><td><code>theme.yaml</code></td><td>Fonts, type roles, presets, contexts and reading themes</td></tr>
  <tr><td><code>fonts/</code></td><td>The font files, each with its license</td></tr>
  <tr><td><code>out/</code></td><td>What Build makes; safe to delete</td></tr>
</table>
<p>Every file can also be edited by hand in any text editor; the window picks the change up within a couple of seconds (the Records tab when you switch to it).</p>

<h2 id="trouble">If something goes wrong</h2>
<h3>The shortcut script fails with a file in use</h3>
<p>The editor (or another copy of it) is still open. Close it and run the script again; the script offers to close it for you.</p>
<h3>The preview doesn't show my change</h3>
<p>It redraws a moment after a file changes. If a block is still open for writing, click outside it to save it first. If the change has an error, the status line at the top says so, and <b class="ui">Build › Check the project</b> lists it.</p>
<h3>Something is in no section</h3>
<p>The tree shows a red note under the chapter. <b class="ui">Build › Check and tidy</b> puts each such block into the section of the block before it.</p>
<h3>Undoing a mistake</h3>
<p>There is no Undo menu yet. The project is a Git repository, so <code>git diff</code> shows what changed and <code>git checkout -- &lt;file&gt;</code> puts a file back as it was at the last commit.</p>
<h3>The window can't find the project</h3>
<p>It looks for the folder holding <code>theme.yaml</code> and <code>text/publication.yaml</code>: the book, not the ruleset. Start it with <code>--root "F:\path\to\domain-core-codex"</code>, or use <b class="ui">File › Open a project…</b> once it's running; it remembers the last one.</p>
<h3>It says the ruleset folder isn't there</h3>
<p>The book's <code>ruleset:</code> line names a folder beside it (<code>../domain-ruleset</code>). Clone the ruleset there, or fix the line.</p>
<div class="warn"><b>Before a long break:</b> commit and push your work in Git, in the book and the ruleset both. The files are the only copy the editor keeps.</div>
</main>
</div>
</body>
</html>
""";
}
