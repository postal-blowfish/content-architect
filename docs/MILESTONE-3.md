# Milestone 3 (planned 2026-12-22): the content editor

Matt put the content editor ahead of the data editors on 2026-12-22, so this
takes the Milestone 3 slot. Valuations and record editors, the old Milestone 3,
are now Milestone 4 (docs/MILESTONE-4.md). Planned only, except the symbol
groundwork listed under "What exists already".

Everything under "Goals" is Matt's, in his words. Everything under "Proposals"
is Claude's, for Matt to accept, change or drop; the open questions at the end
are the decisions that wait on him.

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

## What exists already

- **Roles and presets (goal 2):** `domainsrc format` edits the five roles, the
  fonts and every named preset in theme.yaml, with a live preview of the real
  chapter. It runs as a local web page in the browser.
- **Container presets (goal 6, partly):** a container preset (sidebar, endnote,
  cell) already has background, border width, color and radius, padding, width
  and placement, and the format editor can create one from scratch or as a copy.
- **Paragraph IDs (goal 3, partly):** every block (heading, paragraph, list,
  container) is its own object with an ID. `check` gives each block without one
  a short random ID (`^p.k3f9`), which stays the same when text moves.
- **Symbols (goal 1, partly; built 2026-12-22):** a record can name an SVG
  symbol in `symbols/` (`symbol: body.svg`). BODY, MIND and EGO draw with Matt's
  blood drop, diamond and eye. The symbol files have no color of their own; each
  draws in its record's `color`, so one line recolors the word and the symbol
  everywhere. Today they're written `@[domain.body]`, not `@[body]`.
- **Structure today:** `text/book.yaml` lists chapter folders; each chapter folder
  holds `chapter.yaml` and `.passage` files. A section is implicit: it runs from
  a heading to the next heading of the same or a higher level. Print layouts are
  only described in SPEC.md (a top-level `layouts/` folder); none exist.
- **Not there yet:** any way to edit the text itself other than a text editor on
  the files, a desktop window, the bounding-box preview, explicit sections and
  section properties.

## Proposals (Claude's)

### P1. What kind of app
Matt pictured an app like InDesign or Word. Three ways to get there:

| Option | What it's like | Cost |
|---|---|---|
| Browser page (today's format editor) | A tab in the browser, served by `domainsrc` | Cheapest; doesn't feel like an app |
| Web editor in its own window | Opens from a shortcut like any program, its own window and menus, no browser tab or visible server | A small C# host around the same web UI (Photino.NET, which uses WebView2 on Windows) |
| Native desktop app (Avalonia or WPF) | Native controls | The preview is HTML already, and a good word-processor editing surface (ProseMirror or TipTap) only exists on the web, so this rebuilds both |

**Proposal:** the web editor in its own window. The UI is web tech (as SPEC.md
already expected), the library stays C#, and the files stay the only storage.
Early slices can run in the browser while the window host is built.

### P2. The symbol glossary (first slice)
A glossary of symbols, each one a record in `data/symbols/`:

```yaml
# data/symbols/body.yaml (shape only; field names not final)
id: symbol.body
code: body            # what you type: @[body]
word: BODY            # the text after the icon
icon: body.svg        # an SVG in symbols/; optional, so a symbol can be words only
color: "#b0442c"
record: domain.body   # optional: hover text and glossary entry come from this record
```

- **Writing:** `@[body]` draws the icon and the word in the symbol's color. A
  code never has a dot and an ID always does, so `@[domain.body]` keeps working
  beside it. `check` reports an unknown code and two symbols sharing a code.
- **One place for the look:** BODY, MIND and EGO's icon, word and color move
  from the domain records into their symbol records, and each domain record
  points at its symbol (`symbol: symbol.body`). The domain record keeps the rules
  (summary, pools). See open question 2.
- **Color:** each symbol's color is one field, changed any time. In the editor it
  gets a color picker, and the preview recolors every use as you drag, before
  you save. A theme-wide switch could also draw every symbol in the plain text
  color instead (white on a dark box, for example); see open question 4.
- **Glossary panel:** list, add and edit symbols (code, word, icon, color, linked
  record), pick an icon from `symbols/` or drop in a new SVG, with a sample line
  and the real chapter previewed live. Until the app shell exists, this is a new
  tab in the format editor.
- **Done when:** Matt adds a symbol in the panel (say `stamina`), types
  `@[stamina]` in a passage, the preview shows its icon and word in its color,
  and dragging the color picker recolors every use before saving.

### P3. Project structure (goal 7)
Matt's tiers as folders and files:

```
text/
  publication.yaml          # was book.yaml: title, chapter order, document-wide defaults
  ch03-marshall/
    chapter.yaml            # title, number, layout order, chapter defaults
    layouts/
      opening.layout        # which sections, sidebars and art, in which order and where
    sections/
      marshall.section      # paragraphs and tables, plus the section's own properties
      powers.section
    sidebars/
      bone-tired.sidebar
```

- **Paragraphs and tables stay inside section files** as blocks with IDs, rather
  than one file each. The editor still treats each one as its own object. One
  file per paragraph would mean hundreds of tiny files, and a moved paragraph
  would show up in git as a delete plus a new file (open question 6). Rules
  tables can also be records, drawn with `@@table[...]`.
- **Opening any level:** the editor opens a publication, a chapter, a layout or a
  single section, and draws everything it references.
- **Changes from SPEC.md:** a passage becomes a section file; layouts move from a
  print-only top-level `layouts/` folder into each chapter and become the middle
  tier for every output. On screen a layout gives order and grouping; in print it
  also places things on the page (open question 7). `book.yaml` becomes
  `publication.yaml`. A one-time `domainsrc migrate` command moves today's text
  over, keeping every ID.

### P4. Paragraphs as numbered objects (goal 3)
When the cursor leaves a paragraph (Enter, or a click elsewhere), the editor
saves it as its own object and gives it an ID right away. The stored ID stays a
short random code, so it never changes when paragraphs are inserted, moved or
deleted around it, and the editor shows a running number (¶ 12) in the margin
for reading. Open question 5 asks whether Matt wants the number stored instead.

### P5. Sections by drag box (goal 4)
In the preview's inspect mode (P9), drag a box over the paragraphs a section
should hold. The box snaps to whole blocks, and those blocks become a new
section with a codename made for it: `sec.marshall.3` at first, then from its
headline once it has one (`sec.marshall.special-abilities`). Renaming later keeps
the old codename as an alias, so links still work. Sections become explicit
(they start and end where you say), rather than heading-to-heading only.

### P6. Section properties (goal 5)
Properties pass down: theme, then publication, chapter, layout, section, and
the sidebar or paragraph inside it. A section's file holds only the properties
it changes. The properties panel lists every property with the inherited value
shown faded and where it comes from; changing it makes an override for that
section, and a reset button takes the override away. First properties: name,
headline, preset, and the formatting a preset has (font role, size, background,
border, padding, columns).

### P7. Element maker (goal 6)
Builds on the format editor's Presets tab. An element is a container preset
plus its parts: an optional title bar with its own role and background, inner
padding, columns, an optional symbol in a corner, and what it may hold. The tab
gets a box diagram like the browser's F12 view (margin, border, padding) that
you can drag as well as type into. Open question 9 asks what sidebars lack today.

### P8. The text editor (goal 8)
One editing surface with a switch:
- **Formatted:** headlines and body in their fonts and sizes, symbols drawn,
  IDs and markup hidden, like a word processor.
- **Markup:** the plain text exactly as it's saved, markup and IDs showing.

Flipping keeps your place. Right-click on selected text: bold or italic, a
paragraph preset, link to a record or section, insert a symbol, wrap in a
sidebar, make a section, copy the paragraph's ID. Typing `@` offers the symbol
glossary and every record and section. Files are always saved in the source
format, never as HTML.

### P9. Preview with bounding boxes (goal 9)
A preview panel beside the editor redraws a moment after each keystroke, using
the same renderer as `build`. A toggle outlines every element (layout, section,
sidebar, paragraph, table) with a small label (kind and codename), like the F12
view. Hovering highlights an element and shows its preset and properties;
clicking selects it in the text and the properties panel. Inspect mode is where
the drag box from P5 lives. Screen rendering first; a print-page preview waits
for the print renderer.

## Slices, in order (proposed)
1. **Symbol glossary** (P2), in the format editor for now. Lets Matt start
   defining symbols and writing with them straight away.
2. **Project structure** (P3): the new folders and files, loader, check, and the
   `migrate` command. Comes before the editor because everything after it writes
   these files.
3. **App shell** (P1): the window, with panels for the project tree, text,
   preview and properties; the format editor moves in as a panel.
4. **Text editor** (P4, P8): formatted and markup modes, paragraphs saved as
   objects, the right-click menu.
5. **Inspector** (P5, P6, P9): bounding boxes, select by click, drag-box
   sections, the properties panel with inheritance.
6. **Element maker** (P7).

## Done when (whole milestone)
Matt opens the Domain project in the editor window, writes a new section in
formatted mode using `@[body]` and his own symbols, flips to markup and back,
drags a box in the preview to make part of it a section, renames it and changes
its background in the properties panel, and every change is plain files that
`check` and `build` accept.

## Not in this milestone
Placing and flowing text on print pages, record forms (Milestone 4), the
change set and publish buttons, spelling checks, and editing with other people.

## Open questions for Matt
1. **App:** its own window built on web tech (proposed), a native desktop app,
   or keep it in the browser?
2. **Symbols:** should BODY, MIND and EGO's icon, word and color move into the
   glossary, with each domain record pointing at its symbol (proposed)?
3. **Codes:** is `@[body]` the form you want, with full IDs like
   `@[domain.body]` still allowed?
4. **Symbol color:** is a color per symbol with a picker enough, or do you also
   want a switch that draws every symbol in the plain text color?
5. **Paragraph numbers:** a stable random ID with a running number shown
   (proposed), or a stored sequential number that changes when paragraphs move?
6. **Paragraph files:** paragraphs inside section files (proposed), or one file each?
7. **Layouts on screen:** should layouts shape the screen and app versions too
   (order and grouping), or stay print-only as SPEC.md had it?
8. **Sections:** can a section hold other sections?
9. **Sidebars:** what do they need beyond today's background, border, padding,
   width and placement?
