# Milestone 3 (planned 2026-12-22): the content editor

## Status (2026-12-23)
Slice 1 (symbols and the glossary) is built, on Matt's go-ahead ("Push and start it"):
- **Symbols:** any record with a `symbol` field. The 15 symbols Matt drew on 2026-12-22 are in
  `symbols/attributes`, `outcomes` and `currency`; attributes draw in their domain's color, and
  the six outcomes and three currencies are `outcome.` and `currency.` records with the
  placeholder colors. `term.` holds symbols that aren't rules records (none yet).
- **Colors:** `color` covers the whole symbol; `icon_color` or `text_color` marks out one part.
  `style` names the inline preset (default `domain`).
- **Glossary:** grouped under each schema's `label` (Domains, Outcomes, Currencies...).
- **Aliases:** `data/aliases.yaml` (body, mind, ego); `check` writes the full address.
- **Black and white:** `build --mono`, and a switch in the format editor's previews.
- **Glossary panel:** the format editor's Glossary tab, until the window exists (slice 3).

Slice 2 (project structure) is built, on Matt's go-ahead ("Start slice 2"):
- **Files:** `text/publication.yaml` (was book.yaml); each chapter folder holds
  `chapter.yaml` (section order), `paragraphs.txt`, `sections/*.section` and
  `sidebars/*.sidebar`, as P3 describes.
- **Migrate:** `domainsrc migrate` moved all three chapters (13 sections, 8 sidebars and end
  notes) with every ID kept; the page and bundle came out byte for byte the same. Tables stay
  boxes in the paragraph file.
- **Check:** reports bad, repeated or nested IDs in a section, unused section and sidebar
  files, and paragraphs no section lists; without --no-fix it places a hand-typed paragraph in
  the section of the block before it.
- **Not yet:** layout files (the hardcover pages) wait for the print renderer; section
  properties beyond name and headline wait for slice 5. Migrated sections keep their
  `passage.` IDs; new sections' codenames come with the drag box (P5).

Slice 3 (the window) is built, on Matt's go-ahead ("Push and start slice 3"):
- **The window:** `src/Domain.Source.App`, a Photino window (WebView2 on Windows) that starts
  the editor's server on a free local port and closes it with the window.
  `tools/install-editor-shortcut.ps1` builds it and makes the desktop shortcut.
- **Panels:** project tree, properties, text and live preview in a Write tab; the format
  editor as the Format tab. The text panel shows the saved markup and the properties are read
  only until slices 4 and 5.
- **Shared server:** the editor's server and pages moved to `src/Domain.Source.Server`, used by
  the window and by `domainsrc edit` (the same editor in a browser) and `domainsrc format`.
- **Not checked here:** the window itself was built but not opened, since this machine has no
  screen; the pages behind it were run against a copy of the repo.

Slice 4 (writing in the window) is built, on Matt's go-ahead ("push everything and go on to the
next slice"):
- **Blocks as objects:** `BlockEditor` saves, adds, deletes, duplicates and moves blocks in
  `paragraphs.txt` and the section and sidebar lists, giving new blocks new IDs. A block moved to
  another chapter takes its text with it; a sidebar moves only within its chapter, and deleting
  one deletes its file and its paragraphs.
- **The text panel:** formatted and markup modes, the hover outline with ID and kind, click to
  edit, the right-click menu (selection or whole object, P8), the `@` picker, Enter for a new
  paragraph. The server got routes for each block change; each change is checked and rebuilt
  like any other edit.
- **Not yet:** properties stay read only until slice 5. Table cells still show their own IDs in
  a table's markup, since a cell isn't drawn as an object of its own yet. Editing is one block
  at a time; a selection can't span two blocks.
- **Not checked here:** the panel was driven by a script against a copy of the repo (edit,
  new paragraph, `@` picker, duplicate, cut and paste after, mode switch), not on a screen.

Slice 5 (the inspector) is built, on Matt's go-ahead ("Start slice 5"):
- **Formatting that passes down (P6):** the publication, each chapter, section and sidebar can
  hold a `format:` map in its own file with only what it changes, using the theme's preset keys
  (role, size, font_style, text_align, line_height, color, background, border_width,
  border_color, border_radius, padding, columns). The page draws each as a style on that
  element; `check` reports a key it doesn't know and a value it can't use.
- **The properties panel:** every property with the item's own value, or the inherited one faded
  with where it comes from; typing sets an override, the × resets it. Names, headlines, a
  sidebar's preset and a paragraph's preset are edited there too.
- **Boxes in the preview (P9):** a Boxes switch outlines and labels everything; hover shows the
  preset and the item's own format; click picks it in the tree, text and properties.
- **Sections by drag box (P5):** dragging over paragraphs snaps to whole blocks and offers
  Make section; the new section gets `sec.<chapter>.<n>` and the blocks leave their old section.
- **Not yet:** a paragraph has no overrides of its own (it changes through its preset); renaming
  a section's codename from its headline, with the old one kept as an alias; layouts as a level
  between chapter and section, which wait for the print renderer; the text panel's formatted
  view doesn't draw a section's overrides yet (the preview does).
- **Not checked here:** driven by a script against a copy of the repo (chapter and section
  overrides set and reset, headline and presets, boxes labelled, picking a sidebar paragraph and
  an end note, a two-paragraph drag made into a section); not on a screen.

Slice 6 (elements) is built, on Matt's go-ahead ("Start slice 6"):
- **The preset panel (P7):** a Preset tab beside Properties opens on the picked item's preset
  (or any other, from its list) and edits it in theme.yaml one property at a time, keeping the
  Format tab's unsaved edits.
- **The box diagram:** border thickness and corners, padding on all four sides, and a margin
  box's width, as in a browser's F12 view; typed, or dragged with the preview following the drag
  and the value saved on release.
- **Not yet:** margins and a border with different sides (the theme draws one border all round);
  new presets, renames and deletes stay in the Format tab.
- **Not checked here:** driven by a script against a copy of the repo (typed and dragged
  padding, dragged border, a property removed and one added, the panel following a picked
  paragraph's preset); not on a screen.

Slice 7 (preview contexts and reading themes) is built, on Matt's go-ahead ("Start slice 7"):
- **Contexts (P10):** theme.yaml's `contexts:` holds a hardcover page, a tablet, a phone and the
  helper app's rulebook, each with a width and its rules (height, type scale, sidebars in the
  margin or in the text). The preview's context switch draws the page at that width on a shaded
  backdrop, scaled to fit; the panel widens to it unless Lock width is on.
- **Reading themes:** theme.yaml's `schemes:` lists, for dark, each light color and the color that
  replaces it. The page carries the swapped colors as CSS: drawn under a class, and for dark also
  whenever the reader's device is set to dark. The preview's switch shows light, dark, or as the
  computer is set; the editor starts every preview in light. The JSON bundle carries contexts and
  schemes.
- **Not yet:** a section's or chapter's own format colors (set in the properties panel) don't swap
  in dark; a record's own color (the domains) doesn't either; the hardcover context is a page
  size, not the print renderer; the dark colors are placeholders to tune.
- **Not checked here:** driven by a script (contexts listed and picked, the lock, light, dark and
  device, a redraw keeping both) and the dark page drawn to a picture; not in the window itself.

Menus and a user guide (Matt's capstone request, 2026-12-23): a menu bar with File (new blank
project in a chosen folder, open, recent), Arrange (new chapter, section and sidebar, rename,
move up and down, move a section to another chapter, join a section to the one before, delete
an empty chapter; also on the project tree's right-click), Import (presets with their fonts,
symbols with their glossary entries, record types with their records and symbols, aliases; it
names the types imported records still need), Build (check, check and tidy, build, open the
built page) and Help (a user guide in the book's fonts, written for coming back after months
away). The window keeps the same local port when it can, so its panel sizes and preview
settings carry over between runs, and picks folders with the system's folder dialog. Calls: a
new project copies the current project's theme and fonts and the term schema, and nothing else;
deleting a chapter is refused unless nothing is written in it; there is no Undo menu yet (Git is
the undo, as the guide says).

Matt's notes from running slice 7 (2026-12-23), fixed the same day: the preview filled only an
eighth of its panel (the rest showed the panel's color); contexts left dead space below the page
and sat against the right edge. Every context now runs the panel's full height and scrolls, sits
in the middle with only the leftover width shaded, and the hardcover context draws a dashed line
where each printed page would end (Page lines switches them). He'd like page headers, footers
and numbers later, for print only, and noted the hardcover page's proportions look wrong, to talk
over later. The shortcut script now offers to close a running editor before it rebuilds.

With slice 7, every slice of Milestone 3 is built. Outcomes and currencies have no glossary text yet.

Matt's format editor batch (2026-12-26), built in one go:
- **Fixes:** the properties panel opens at half the left column; the box diagram's border band
  no longer grows to the panel's height (its side markers shared the panel's .left class name);
  a table's outer border no longer adds to its cells' borders (the table draws the outside, each
  cell only the line between it and the one before); the picked tab keeps dark text in the dark
  window.
- **One color picker** for every color box (panels, Format tab, records): the palette, a color of
  its own, and opacity (saved as #rrggbbaa, or "name 85%" for a palette color). Symbol colors take
  no opacity, since records keep #rrggbb.
- **Shadows:** drop_shadow and inner_shadow ("across down blur color") on presets and in a
  section's format; the Preset tab shows them under the box diagram, blur starting at 0.
- **The palette:** theme.yaml's palette: names each color with its light and dark value; presets
  name it. The page draws each as a variable the dark theme changes, so named colors go dark in
  section formats too (the "Not yet" under slice 7). The Palette tab edits them, with Suggest
  buttons that fill one side from the other by the dark window's rule, and a one-click move of the
  colors written out by hand (the dark scheme's list) into the palette, names taken from its notes.
- **Drop words** are written into the text as {dropword:Word} by check, Check and tidy, or opening
  the section, so markup mode shows them.
- **Calls:** the move into the palette is a button rather than done to theme.yaml in the commit,
  so it runs on Matt's own theme with his latest edits in it. Grouping presets into themes is in
  docs/LATER.md.
- **Not checked here:** driven by a script against a copy of the repo (palette moved, a dark
  color suggested, a shadow added, a border color picked from the palette at 60%, a section's
  background picker, the drop word written on opening a section); not on a screen.

Matt put the content editor ahead of the data editors on 2026-12-22, so this
takes the Milestone 3 slot. Valuations and record editors, the old Milestone 3,
are now Milestone 4 (docs/MILESTONE-4.md). Slice 1 is built (Status above); "What
exists already" describes the state before it.

"Goals" and "Decisions" are Matt's, in his words. "Proposals" are Claude's,
reworked around his decisions; the calls Claude made on its own are listed at
the end for Matt to overrule.

## Notes from running the editor (Matt, 2026-12-23)

Matt ran the window on his PC. In his words:

> I like the layout but it needs some handles to adjust the panels, and for that matter it could use some feedback elements to delineate where one section ends and another begins.

> It might be nice to have a theme for the look, or maybe just change the look of the three main panels to set them off from each other.

> [Project directory] Would like to have a horizontal divider here as well, though, so it's clear where the scroll will be even when its not there. A handle would be nice, too, but I do like these proportions.

> Properties. [...] I've mentioned having an outline box with an id attached to it, and I still like that idea. But the context part for the properties looks like it would be easily handled in this panel, so I think we can step that back. The other context menus for copy/paste etc are still a good idea.

Asked to confirm, he described it:
> the vision right now is that you hover the object, and get the outline. if you click into it, it becomes the active object and the panel gets its properties. if you want to change something, you can then go to the corner and edit it there. otherwise you could write, select, cut/copy selected text, or if you right click in the object without a selection, you could cut/copy the entire object.

The manuscript window:
> Rather than having the ids listed in the window (i assume that's what i'm seeing with "^p.eba5") maybe it would be better to have a mouse over the section fade up an outline, which has that information as part of it. If you click in, then you're editing the text, or if you right click then you have some options to edit the properties of that object.

> The above behavior is definitely what I want for paragraphs. You could mouse over, see the outline and id, and right click gives you access to its properties but also the ability to copy, cut, paste, duplicate, etc. No selection required, just one click and cut/copy the whole object, and paste it somewhere else in complete.

> We should consider a different shading in this window. [...] Inconsolata, or something like that. [...] Could make this panel a little darker, even like a "dark mode" sort of scheme. Sort of set it off as "the place where the typing goes".

The rendering window:
> First thing to come to mind is options to simulate how it could be rendered on various devices and device themes. How about a toggle that resizes that panel into a specific context and then emulates rendering rules for the same context, so you could go back and forth between the various contexts with a slider or something.

> We could also consider a suite of presentation themes made to match native theme settings on devices, so we could decide what our dark theme looks like and save that as part of the data so our viewers can pick it up and render a consistent "dark version" whenever the device that's viewing it has dark mode as its default theme.

> Although I think the context toggle will always sieze control over this when a change is made, I still think the left edge should have a handle in case we want to resize the panel. We could include a lock on this so I can keep it in place through those changes. Thus, we would want a "background shade" to account for space inside that panel not covered by the toggled context.

Bugs he found: the symbols sat above or below the text's centerline and drifted
from their words by different amounts; he asked for a test page to check them.

**Done 2026-12-23:** the symbol fix and the symbol check page; handles between
all panels (the tree and properties too) with visible bars, kept between
sessions; each panel headed and shaded on its own; the text panel dark and in
Inconsolata. **Still to do:** the rest goes into slice 4 (P8, below) and a new
slice 7 (P10).

## Goals (Matt, 2026-12-22)

How he pictures it:
> i was picturing more of an app like indesign or word. i like the idea of having a panel with a live update of the content.

> one of the things I will want from this editor in the early phases is the ability to define symbols. I picture that being a symbol glossary of words or phrases. Maybe something like @[body] and you get "[icon] BODY" in the saved color. [...] I'd like to move it up so I can get started defining these and writing with them.

On symbol colors: he wants to be able to "control and tweak the shading", because "i dont know when i might wake up for the third week in a row annoyed by that shade of green or something."

His list of what he'd like to be able to do as he gets started in content:
1. Symbol definition, so defining the codename and then the content that replaces it.
2. Role and presets, which I think are already covered.
3. An editor which automatically puts paragraphs into numbered data objects when moving on to another element.
4. The ability to define a section (preferably something simple like a dragbox), and have it get a codename automatically.
5. Section properties. So I can give the sections names, headlines, and formatting properties. Inherit those properties from the document's, but allow them to be changed.
6. Element creation, a slightly more complicated preset maker. So maybe just more features for that. I'm thinking specifically of elements like sidebars, which would probably want to have background shading, borders, and inner padding.
7. Definition of a project: Publication <- Chapter <- Layouts <- Sections & Sidebars <- Paragraphs & Tables. Mostly as separate files in a folder structure, the editor would load the top desired level and render to editor from its referenced content. You might have a chapter folder, a layout inside that describes how to build the sections against art and sidebars, and sections describing how to build paragraphs against tables.
8. Text editor with hideable markups. Flip a switch and it goes from header and body in font and size down to straight text with the markup. The ability to mark out text and right click for a context menu would also be welcome.
9. Preview window updating in realtime, with toggled bounding boxes like you might get from an F12 view on a browser if you're looking at elements. This might be were you'd use the dragbox to define a section.

> This seems like a pretty hefty list, but there's probably plenty I'll have to add after I get into using it.

## Decisions (Matt, 2026-12-22)

**The app:** "I prefer the window." The editor is web tech in its own window (P1).

**Symbols are glossary entries:**
> Defining a symbol should allow me to create a situation like the domains with an icon and text in a colored and formatted way. The address for the symbol is probably what lets it be organized in the glossary, so if there's a @[body] then that should be an alias to make the task of writing @[domain.body] simpler. Another part of the symbol can be a description, which could be the actual text you'll find written in the glossary. That should mean that anything I create as a symbol becomes a reference to the glossary, and I can provide the content at the same time as when I create it.

**The full address is the main form; aliases are shorthand:**
> The full version should be the main version. We might have a separate list of aliases that could be defined, but if I type @[body] it should turn into @[domain.body].

**Color, and black and white:**
> A symbol's color and text can be different. A toggle to render it all in black and white might be needed but I feel like that's a renderer issue rather than an editor one. That would come into effect if we're looking to print black and white or if we're rendering to a monochrome display or if someone prefers not to have color (colorblind maybe).

**Paragraphs and sections:**
> I think it's probably best that each paragraph has an id and the sections essentially are a list of those ids in the order they appear. [...] I don't think it's a great idea to have each paragraph in its own file, and keeping them all in a master file might be too much. Maybe per chapter. That way they can move around within the a section, or jump between sections, as long as they stay in the same chapter. Could even be excerpted in other places, but that's of limited use.

> I know it's just text but that's a lot of files. If we did go that way, hopefully we can at least sort them into chapter folders.

Moving a paragraph to another chapter is fine as cut and paste:
> just copy out of one chapter, switch to another one, and paste it in. at the worst, there's a paste into notepad just to make sure i don't do something stupid with the clipboard and lose it.

**Layouts are the hardcover:**
> Layouts represent what the product should look like in a hardcover along the same lines as D&D books. Decisions about formatting for other contexts should be made locally to those contexts, but the layouts should be designed to facilitate that as easily as possible. So your inline art is likely not to be rendered that way on a mobile device unless it's a big tablet. Your digital rulebook in the helper app probably doesnt have pagebreaks (though i would imagine the links can still work). So this is our aspirational best-case scenario page design and our various contexts compromise in whatever ways are useful to them.

**One color, or a part colored on its own:**
> i feel like this symbol editor probably provides a color option to simplify things, which would color everything. but it should also let you mark out just a part of the symbol (like the icon) if you wanted to have two different colors. most of the time, i won't, but it's a good idea to leave it in as a slightly less easy option.

**No sections inside sections:** asked whether a section could hold sections:
"I'm trying to imagine why I'd do this and failing currently."

**Sidebars:** background, border, padding, width and placement "are the things I imagine using for these kinds of elements. Anything more is probably gonna have to arise from trying to use them and finding something I want to do but can't."

## What exists already

- **Roles and presets (goal 2):** `domainsrc format` edits the five roles, the
  fonts and every named preset in theme.yaml, with a live preview of the real
  chapter. It runs as a local web page in the browser.
- **Container presets (goal 6):** a container preset (sidebar, endnote, cell)
  already has background, border width, color and radius, padding, width and
  placement, which Matt says is enough for now. The format editor can create one
  from scratch or as a copy.
- **Paragraph IDs (goal 3, partly):** every block (heading, paragraph, list,
  container) is its own object with an ID. `check` gives each block without one
  a short random ID (`^p.k3f9`), which stays the same when text moves.
- **Symbols (goal 1, partly; built 2026-12-22):** a record can name an SVG
  symbol in `symbols/` (`symbol: body.svg`). BODY, MIND and EGO draw with Matt's
  blood drop, diamond and eye, each in its record's `color`, and link to their
  glossary entries, whose text is the record's `summary`. Written `@[domain.body]`.
- **Structure today:** `text/book.yaml` lists chapter folders; each chapter folder
  holds `chapter.yaml` and `.passage` files, and the paragraphs sit inside the
  passages in reading order. A section is implicit: it runs from a heading to the
  next heading of the same or a higher level. Print layouts are only described
  in SPEC.md; none exist.
- **Not there yet:** a way to edit the text other than a text editor on the
  files, the window, the bounding-box preview, explicit sections and section
  properties, aliases, and a black-and-white render.

## Proposals (Claude's)

### P1. The app (decided: its own window)
The UI is web tech, as SPEC.md already expected, run in its own window by a
small C# host (Photino.NET, which uses WebView2 on Windows), opened from a
shortcut like any program, with no browser tab or visible server. The library
stays C#, and the files stay the only storage. Early slices can run in the
browser while the window host is built.

### P2. Symbols and the glossary (first slice)
Following Matt's decision, a symbol is not a separate kind of thing: it's a
record whose address is its place in the glossary. Defining a symbol creates the
record and its glossary entry at the same time.

```yaml
# data/domains/body.yaml (today's fields, plus the new ones marked)
id: domain.body          # the address: where it sits in the glossary
name: BODY               # the text after the icon
symbol: body.svg         # the icon, an SVG in symbols/
color: "#b0442c"         # the whole symbol's color: icon and text
icon_color: "#8a2f1e"    # new, optional: only when the icon is marked out with a color of its own
style: domain            # new, optional: the preset that formats it (default: domain)
summary: The physical realm, encompassing strength, agility, and endurance.
                         # the glossary entry's text
```

- **Any record can be a symbol.** A record with a `symbol` field draws as icon +
  text and gets a glossary entry. For a symbol that isn't a rules record, a
  `term.` record (SPEC.md's glossary type) holds just these fields, so
  `term.critical` can be a symbol as easily as `domain.body`.
- **Aliases:** one file, `data/aliases.yaml`, lists the shorthand:
  ```yaml
  body: domain.body
  mind: domain.mind
  ego: domain.ego
  ```
  In the editor, typing `@[body]` turns into `@[domain.body]` as you type. In a
  file written by hand, `check` makes the same change when it adds missing IDs,
  so saved files always hold the full address. `check` reports an alias that
  points nowhere, and an alias that matches a record's own address.
- **Color:** one color option colors the whole symbol, icon and text, and is
  the usual way. As a slightly less easy option, the panel lets you mark out a
  part of the symbol (the icon, or the text) and give that part its own color.
  The preview recolors every use as you drag a picker, before you save.
- **Black and white:** a renderer option, not an editor feature. `build --mono`
  (and a matching switch in the preview) draws every symbol, word and colored
  element in plain text color, for black-and-white print, a monochrome display,
  or a reader who'd rather not have color.
- **Glossary panel:** lists every symbol by address, grouped by type. "New
  symbol" asks for the address, text, icon (pick from `symbols/` or drop in a
  new SVG), colors, preset and glossary text in one form, and writes the record.
  Aliases are edited in the same panel. Until the window exists, this is a new
  tab in the format editor.
- **Done when:** Matt creates `term.critical` in the panel with an icon, its
  text, a color and a glossary entry, adds the alias `crit`, types
  `@[crit]` in a section and sees it become `@[term.critical]`, the preview shows
  it formatted with its glossary entry at the end, and `build --mono` draws it in
  black.

### P3. Project structure (goal 7)
Matt's tiers as folders and files:

```
text/
  publication.yaml          # was book.yaml: title, chapter order, document-wide defaults
  ch03-marshall/
    chapter.yaml            # title, number, layout order, chapter defaults
    paragraphs.txt          # every paragraph and table in the chapter, each with its ID
    layouts/
      opening.layout        # the hardcover pages: which sections, sidebars and art go where
    sections/
      marshall.section      # name, headline, properties, and its paragraph IDs in order
      powers.section
    sidebars/
      bone-tired.sidebar    # same shape as a section
```

- **One paragraph file per chapter** (Matt's decision). Each paragraph or table
  is a block ending in its ID, as passages are today, so it still reads close
  to Markdown. A paragraph can move within a section or to another section of
  the same chapter by moving its ID in the lists; the text itself doesn't move.
- **Sections and sidebars are lists:** a name, a headline, properties that
  differ from the chapter's, and the IDs of their paragraphs and tables in
  order. No section holds another section.
- **Excerpts:** listing a paragraph ID from another chapter is possible later,
  but not part of this milestone (Matt: "of limited use").
- **Layouts are the hardcover:** a layout is the best-case printed page, in the
  style of the D&D books: which sections, sidebars and art go on which page and
  where. Every other product (the screen page, a phone, the helper app's
  rulebook without page breaks) takes the sections in the layout's order and
  makes its own local choices, such as moving art out of the text column on a
  small screen. Links work everywhere. Layouts should keep those choices easy:
  each placement says what it is (art beside a section, a sidebar next to a
  paragraph) rather than only where it sits on the page.
- **Opening any level:** the editor opens a publication, a chapter, a layout or a
  single section, and draws everything it references.
- **Moving over:** a one-time `domainsrc migrate` command turns today's
  passages into a chapter paragraph file and section files, keeping every ID.

### P4. Paragraphs as numbered objects (goal 3)
When the cursor leaves a paragraph (Enter, or a click elsewhere), the editor
saves it into the chapter's paragraph file with its ID right away, and adds the
ID to the section's list.

Claude's opinion on numbering, which Matt asked for: keep the stored ID a short
random code. It never changes when paragraphs are inserted, moved or deleted
around it, so links, excerpts and patch notes keep pointing at the right one. A
stored sequential number would have to change or go out of order the moment a
paragraph moves. The editor shows a running number (¶ 12) in the margin for
reading, worked out from the section lists.

On the paragraph file: one per chapter is the right size. It also stays readable
in a plain text editor if the editor keeps it in the chapter's reading order
(rewriting the order when sections change), so opening it still reads like the
chapter. Git shows each edit as a change to that one file.

### P5. Sections by drag box (goal 4)
In the preview's inspect mode (P9), drag a box over the paragraphs a section
should hold. The box snaps to whole paragraphs, and those paragraph IDs become a
new section with a codename made for it: `sec.marshall.3` at first, then from its
headline once it has one (`sec.marshall.special-abilities`). Renaming later keeps
the old codename as an alias, so links still work. The paragraphs leave the
section they were in, since sections don't nest.

### P6. Section properties (goal 5)
Properties pass down: theme, then publication, chapter, layout, section, and
the sidebar or paragraph inside it. A section's file holds only the properties
it changes. The properties panel lists every property with the inherited value
shown faded and where it comes from; changing it makes an override for that
section, and a reset button takes the override away. First properties: name,
headline, preset, and the formatting a preset has (font role, size, background,
border, padding, columns).

### P7. Elements (goal 6)
Sidebars and similar elements use the container presets that exist (background,
border, padding, width, placement), which Matt says is enough for now. The
format editor's Presets tab moves into the window as a panel and gains a box
diagram like the browser's F12 view (border, padding) to drag as well as type.
Anything more waits until Matt finds something he can't do.

### P8. The text editor (goal 8)
One editing surface with a switch:
- **Formatted:** headlines and body in their fonts and sizes, symbols drawn,
  IDs and markup hidden, like a word processor.
- **Markup:** the plain text exactly as it's saved, markup showing.

Reworked around Matt's notes of 2026-12-23:
- **No IDs in the text.** IDs (`^p.eba5`) don't show in either mode. Hovering a
  paragraph, list, heading or box fades up an outline with its ID and kind on it.
- **Click to make it active.** Clicking into an outlined object makes it the
  active object: the cursor goes into its text, and the properties panel shows
  its properties, where they're changed (Matt, 2026-12-23: "if you click into it,
  it becomes the active object and the panel gets its properties. if you want to
  change something, you can then go to the corner and edit it there").
- **Right-click with no selection acts on the whole object:** cut, copy, paste
  (after it), duplicate, delete. A whole object cut or copied pastes complete, ID
  and all for a move, a new ID for a copy. The menu has no properties item: the
  panel already shows them.
- **Right-click on selected text** works on the selection: cut, copy, paste,
  bold or italic, link to a record or section, insert a symbol.
- Typing `@` offers the glossary, aliases included, and every record and
  section. Files are always saved in the source format, never as HTML.
- The panel stays dark and monospaced in markup mode. Formatted mode shows the
  page as it prints, on paper; the block being edited opens as a dark markup box
  (a call, below).

### P9. Preview with bounding boxes (goal 9)
A preview panel beside the editor redraws a moment after each keystroke, using
the same renderer as `build`. A toggle outlines every element (layout, section,
sidebar, paragraph, table) with a small label (kind and codename), like the F12
view. Hovering highlights an element and shows its preset and properties;
clicking selects it in the text and the properties panel. Inspect mode is where
the drag box from P5 lives. The black-and-white switch sits beside the boxes
toggle. Screen rendering first; a hardcover page preview waits for the print
renderer.

### P10. Preview contexts and reading themes (Matt's notes, 2026-12-23)
- **Contexts:** a toggle or slider in the preview's head that resizes the page to
  a context (hardcover page, tablet, phone, the helper app's rulebook) and applies
  that context's rendering rules, so Matt can flip between them.
- **Reading themes:** themes that match a device's own setting (light, dark),
  defined once and saved with the data, so every viewer draws the same "dark
  version" when the device prefers dark.
- **The panel:** its left handle stays, with a lock that keeps the width while
  contexts change; the space a context doesn't fill shows a background shade.

## Slices, in order
1. **Symbols and the glossary** (P2), in the format editor for now, plus the
   black-and-white render option. Lets Matt start defining symbols and writing
   with them straight away.
2. **Project structure** (P3): the new folders and files, loader, check, and the
   `migrate` command. Comes before the editor because everything after it writes
   these files.
3. **The window** (P1): the window, with panels for the project tree, text,
   preview and properties; the format editor moves in as a panel.
4. **Text editor** (P4, P8): formatted and markup modes, paragraphs saved as
   objects, the right-click menu.
5. **Inspector** (P5, P6, P9): bounding boxes, select by click, drag-box
   sections, the properties panel with inheritance.
6. **Elements** (P7): the preset panel's box diagram; more only as use asks.
7. **Preview contexts and reading themes** (P10): device contexts, light and
   dark themes saved with the data, and the lockable preview width.

## Done when (whole milestone)
Matt opens the Domain project in the editor window, writes a new section in
formatted mode using his own symbols (typed by alias), flips to markup and back,
drags a box in the preview to make part of it a section, renames it and changes
its background in the properties panel, and every change is plain files that
`check` and `build` accept.

## Not in this milestone
Placing and flowing text on hardcover pages, excerpting paragraphs across
chapters, record forms (Milestone 4), the change set and publish buttons,
spelling checks, and editing with other people.

## Calls Claude made (say if you'd rather otherwise)
- Symbols that aren't rules records are `term.` records. The outcomes and currencies got types of
  their own (`outcome.messy`, `currency.inspiration`) rather than `term.`, so the glossary groups
  them by their address, as Matt described.
- A new symbol in the Glossary tab can be a term, an outcome, a currency or a domain; attributes
  need a domain and a short name, so they're edited there but not created.
- Inline presets still can't be created, so for now `style` can only name `domain`.
- Slice 2: the section order lives in chapter.yaml (`sections:`) until layouts exist, and
  migrate turned sidebars and end notes into sidebar files but left tables in the paragraph
  file. The paragraph file keeps a comment line naming each section, for reading it by hand.
- Slice 3: the window runs the pages from a server on this computer only, rather than serving
  them to the web view directly, so the browser version and the window are the same pages.
  The preview checks for changed files every 1.5 seconds.
- Slice 4: formatted mode draws the page on paper rather than on the dark ground the plan
  first said, so what Matt sees there matches the preview; clicking a block opens its markup in
  a dark box, so the typing still happens where the codes are visible. Enter at the very end of a
  block starts a new paragraph; Enter anywhere else is a line break.
- Slice 7: a reading theme is a list of color swaps rather than a second copy of every preset,
  so a new preset or a color change in the light theme reaches dark too, as long as its colors are
  in the list (one the list doesn't name stays as it is in dark). The editor's previews start in
  light whatever the computer's setting, so the page doesn't change under Matt while he works;
  the built page follows the device.
- Slice 6: a change in the preset panel saves straight to theme.yaml, like the properties panel,
  rather than waiting for a Save button as the Format tab does; a drag shows in the preview as it
  moves and saves once on release. The Format tab stays for creating, renaming and deleting.
- Slice 5: box properties (background, border, padding, columns) don't pass down, because on
  the page they don't: a chapter's background is behind its sections, not copied onto each. The
  panel shows them as "none" below the level that sets them. A drag box that would leave the
  text out of order (a run from the middle of a section) or empty a section is turned down
  rather than splitting the section in three. A new section is named "Section N" until renamed.
- Aliases live in one file, `data/aliases.yaml`, and `check` rewrites a
  hand-typed alias to the full address.
- A part marked out with its own color is stored as its own optional field
  (`icon_color`, or `text_color` for the text); without one, `color` covers the whole symbol.
- The chapter's paragraph file is named `paragraphs.txt` and kept in reading order.
- The black-and-white option is `build --mono` plus a preview switch.
