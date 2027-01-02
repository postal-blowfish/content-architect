# content-architect

Domain Source: the editor and tools for the Domain RPG's rules and books. See
[docs/SPEC.md](docs/SPEC.md) for the format. [docs/MILESTONE-1.md](docs/MILESTONE-1.md) (the bs3 test chapter) and
[docs/MILESTONE-2.md](docs/MILESTONE-2.md) (rules data) and [docs/MILESTONE-3.md](docs/MILESTONE-3.md)
(the content editor) are built. [docs/MILESTONE-4.md](docs/MILESTONE-4.md) (valuations and record
editors) is under way: its first slices (the species and feature editors, links, and the layout builder) are built. [docs/LATER.md](docs/LATER.md) holds work scheduled for
later, like margin references.

## Three repositories

The content lives apart from the editor (Matt, 2026-12-27), in two repositories of its own, cloned
side by side with this one:

```
content-architect/    this repository: the editor, the domainsrc tool, tests and docs
domain-ruleset/       the rules: data/ (records and aliases.yaml), schemas/, symbols/; versions are git tags
domain-core-codex/    the Core Codex: text/, theme.yaml, fonts/, and its product record
```

A book's `text/publication.yaml` names its ruleset (`ruleset: ../domain-ruleset`, relative to the
book) and, once there are releases, the version it bakes from (`ruleset_version: v0.1`). Open the
book's folder in the editor; it reads the rules from the ruleset folder as they are on disk, and the
Records tab saves rules records there. `domainsrc build` bakes from the named version, so the
numbers a book prints match the version it states, and says so if the ruleset folder has moved on
since. The helper app and the game read the ruleset directly. A project whose publication.yaml
names no ruleset keeps everything in its own folder, as a new project from File › New does.

The tests use their own sample, `tests/sample/` (a frozen copy of the Core Codex and its ruleset
from 2026-12-27, laid out the same way), so writing the book never breaks them.

## Layout

```
domain-ruleset/
  data/         one YAML record per file, a folder per type (data/domains/body.yaml)
  schemas/      one schema per record type (schemas/domain.yaml)
  symbols/      SVG symbols records point at (domains, attributes, outcomes, currencies)
domain-core-codex/
  text/         publication.yaml gives the title, the ruleset, and the order of the covers, front
                matter, chapters and back matter; each is a folder (below)
  theme.yaml    type roles (fonts, sizes) and the named style presets
  layouts/      record layouts: how each record type is drawn as an entry (species.layout), and a
                record's own markup once adjusted (species/stoneborn.layout); built-in ones until saved
  fonts/        the typefaces and their licenses
  data/products/, schemas/product.yaml   the book's own record (title, byline, code, copyright)
content-architect/
  src/          Domain.Source (library), Domain.Source.Cli (the domainsrc tool),
                Domain.Source.Server (the editor's pages and local server), Domain.Source.App (the editor window)
  tools/        install-editor-shortcut.ps1 (builds the editor window and puts a shortcut on the desktop)
  tests/        xUnit tests, and sample/ (their own copy of a book and its ruleset)
```

## Chapters, sections and sidebars

Each chapter is a folder under `text/`:

```
text/ch03-marshall/
  chapter.yaml          id, number, title, and the section order
  paragraphs.txt        every paragraph, list, heading and table, each ending in its ID (^p.k3f9)
  sections/
    powers.section      id, name, optional headline, and its blocks' IDs in reading order
  sidebars/
    powers-endnote.sidebar   id, name, its container preset, and the IDs it holds
```

The text lives once, in `paragraphs.txt`; a section is a list of IDs, so a paragraph moves to
another section of the chapter by moving its ID, and the text stays put. A sidebar (or an end
note) is drawn where a section lists the sidebar's ID. No section holds another section. A
paragraph typed into `paragraphs.txt` by hand gets an ID from `check` and joins the section of
the block before it. `domainsrc migrate` moved the old `.passage` files to this layout
(2026-12-23), keeping every ID; passage files still load, so older releases work for `notes`.

### Chapter openers

A chapter's first section can be its opener (`opener: true` in its section file, listed first in
chapter.yaml): drawn across the page above the chapter's columns, in place of the chapter's plain
title (Matt, 2026-12-27). It starts with `[title] {chapter.title}`, the chapter's title as a data
token (`{chapter.number}` is its number). New chapters get one, and Arrange > Add chapter openers
gives one to every chapter written in sections that lacks it. The contents leave it out, and the
chapter's opening word stays in its first paragraph of text.

## Book parts

A book part (Matt, 2027-01-01: "mostly an organizational tool") is a folder in the `chapters:`
list whose chapter.yaml has `kind: part`, a `number` and a `title`:

```
text/part1-players/chapter.yaml     id: part.players, kind: part, number: 1, title: Players and Characters
```

The chapters after it in `chapters:`, up to the next part, are in it; chapters before the first
part (an introduction) are in none, and neither are the covers, front or back matter. The project
tree folds a part's chapters under it, and the contents show its title above them, with the page
its first chapter starts on. A part draws no page of its own: the page that announces it is laid
out in a chapter, like any art page. Arrange > New part adds one. (The four lists of
publication.yaml below are called its parts in the code; a book part is the new level inside
`chapters:`.)

## Covers, front matter and back matter

publication.yaml lists four parts, each a list of folders under `text/`, in reading order:
`covers:` (front cover, spine), `front:` (inside cover, title page, contents), `chapters:`, and
`back:` (appendix, glossary, index, credits). Each folder is like a chapter, with a `kind:` in its
chapter.yaml saying what it draws:

| kind | Draws |
|---|---|
| `chapter` | Flowing text, like any chapter (the default). In the back matter: an appendix, with no number or drop word |
| `page` | One printed page; each section is a box on it, with a `height` (auto, fill, or a share like 67%) and a `vertical_align` in its format |
| `cover` | The front cover, laid out like a page, in the `cover` preset |
| `spine` | The spine, drawn lying flat and standing on a shelf; each section is a box along it, with a `height` (a share of its length) and a `vertical_align` (top is its top end) |
| `art` | A full page of art (a placeholder box for now) |
| `contents` | The table of contents, built from the chapters and their sections, with page number slots |
| `glossary` | Every glossary entry the text links to |
| `index` | A placeholder until the index is built (docs/LATER.md) |

The covers show only in the editor's preview, in a view of their own (Covers, beside Book in the preview's head). What they and the title page print comes from the
records `product.core-codex` (title, byline, code, copyright line) and `ruleset.domain` (system
name, revision, publish date), edited under Book details in the Properties tab. `domainsrc matter` (or Arrange > Add the standard front and back matter) adds whichever
standard pages a project lacks.

## The domainsrc tool

Needs the .NET 10 SDK. From this repository, with `--root` naming the book's folder (or run the
built tool from inside the book's folder, where it finds the book by itself):

```
dotnet run --project src/Domain.Source.Cli -- check --root ../domain-core-codex     # check everything; adds missing paragraph IDs, expands aliases
dotnet run --project src/Domain.Source.Cli -- build     # check, then write out/index.html and out/domain-source.json
dotnet run --project src/Domain.Source.Cli -- score     # every species and subspecies scored, line by line
dotnet run --project src/Domain.Source.Cli -- notes v0.7 # patch notes from a release (git tag) to now
dotnet run --project src/Domain.Source.Cli -- edit      # the editor in a browser, at http://localhost:5170/
dotnet run --project src/Domain.Source.Cli -- format    # the format editor alone, at http://localhost:5170/format
dotnet run --project src/Domain.Source.Cli -- migrate   # move .passage chapters to the section layout
dotnet run --project src/Domain.Source.Cli -- matter    # add the standard covers, front and back matter
dotnet test                                             # run the tests
```

`check --no-fix` reports missing IDs and aliases without writing them. An alias is shorthand
from `data/aliases.yaml`: `@[body]` means `@[domain.body]`, and check rewrites it to the full
address, so saved files always hold the full form. `build --out DIR` writes elsewhere, and `build --mono` draws the page in black and white
(every symbol, word and colored element in the text color, backgrounds in grays) for
black-and-white print, a monochrome display, or a reader who'd rather not have color.
`edit` and `format` take `--port N --no-open` to pick the port and skip opening a browser.
`notes FROM TO` compares two releases; `--title "Domain Rules 0.8"` sets the heading. For a book
with a ruleset of its own, FROM and TO are ruleset versions (tags in domain-ruleset), and the
notes list the rule changes between them.

## Schema field types

Each schema under `schemas/` lists its fields. A new record type is a new schema, not new code.

| Type | Holds |
|---|---|
| `id`, `string`, `text`, `color`, `int` | As named; `color` is `"#rrggbb"` |
| `markup` | Rules text in the inline markup; its references are checked like prose |
| `roll` | A roll expression, checked against the provisional roll pattern |
| `list` | A list of plain values, like tags |
| `ref`, `refs` | One record ID, or a list; `to:` gives the prefix (or prefixes) it must point at |
| `choice` | One of `values:` |
| `symbol` | An SVG file in `symbols/` or a subfolder, like `body.svg` or `attributes/physique.svg`; check confirms it exists and can be drawn |
| `preset` | The name of an inline preset in theme.yaml, like `domain` (a symbol's `style`) |
| `object` | Fields of its own, under `fields:` |

A schema's `label:` is the heading over its entries in the glossary ("Outcomes").

`required: true` makes a field required. A `ref` with `default_per_target: true` means every
record it can point at needs one record of this type with the same slug pointing back
(every species has a default subspecies). A `ref` with `opens: true` means a link to a record
with that field set opens the record it names instead: a skill's rank perk (`perk.athletics-2`,
`rank_of: skill.athletics`) opens the skill's own entry and draws in its color, keeping its own
words ("Athletics rank 2"), so the ranks need no glossary entries of their own.
`default: 0` gives a field the value a new entry made in the Records tab starts with when none is
typed (an action's `movement_cost` starts at 0, its `action_type` at `actiontype.free`).

## The editor window

The Domain Source editor runs in a window of its own, opened from a desktop shortcut like any
program, with no browser tab or server to start. To build it and make the shortcut (Windows,
.NET 10 SDK), run once from the repository, and again after pulling changes:

```
powershell -ExecutionPolicy Bypass -File tools\install-editor-shortcut.ps1
```

The shortcut opens the book beside this repository (`..\domain-core-codex`); `-Book "F:\path"`
names another.

**Help › User guide** (F1) explains every part of the editor, step by step; start there after
time away. The menus along the top hold the everyday jobs:

- **File:** a new, blank project in a folder of your choice (with this project's theme and fonts
  and one chapter to write in), opening another project, and recent projects. Everything saves as
  you go, so there's no Save.
- **Edit:** find (Ctrl+F), and find and replace (Ctrl+H), across the whole project as it's saved,
  markup included: the book's text, its titles and names, and the rules records. IDs and field
  names are never touched, and a replace that would leave an error is undone.
- **Arrange:** new chapters, sections and sidebars; renaming (F2); moving sections and chapters up
  and down (Alt+arrows for sections), moving a section to another chapter with its text, joining
  a section to the one before, and deleting an empty chapter. Right-click a chapter or section in
  the project tree for the same choices.
- **Import:** presets (with their fonts), symbols (with their glossary entries), rules (record
  types with their records and the symbols they use) and aliases from another project, keeping
  what this project already has unless told to replace it.
- **Build:** check, check and tidy (IDs, unplaced blocks, aliases), build the page and the JSON
  bundle, and open the built page.

The window has three tabs:

- **Write:** the project tree (the publication, its chapters, their sections in reading order,
  and their sidebars and end notes) with the picked item's properties under it, the item's text
  in the middle, and the live preview on the right, scrolled to it. The preview redraws whenever
  a file changes, from the editor or any text editor.
- **Format:** the format editor below, with all four of its tabs.
- **Records:** species, subspecies and features in forms, with each subspecies' score against
  the target of 28 worked out as you type (Milestone 4; see below).

The window is dark by default (Matt, 2026-12-24); **Dark window** in the header switches every tab
to light and back. The dark colors are made from each page's light ones as it's served
(`UiTheme`), so there's no second stylesheet to keep in step; the book's previews keep their own
reading theme.

Drag the handles between the panels to resize them (the tree and properties have one too); the
sizes are kept for next time.

The text panel is where the writing goes. **Formatted** draws the picked section on the page, in
its fonts with symbols drawn; **Markup** shows the saved text, dark and in Inconsolata. IDs don't
show in either: hover a block (paragraph, heading, list, table, card, sidebar) to see its outline
with its ID and kind, and click it to edit its text, in markup, in a dark box. Leaving the box
saves it. Enter at the end of the text starts a new paragraph after it, a blank line splits it
into two, emptying it deletes it, and Escape drops the change. Ctrl+B and Ctrl+I wrap the
selection in bold or italic, and typing `@` offers every symbol, alias, record, section and
heading to link. Right-click with text selected for cut, copy, paste, bold, italic and a link or
symbol; right-click with nothing selected to cut, copy, duplicate or delete the whole block, or
paste a cut or copied one after it (a cut block moves with its ID, a copy gets new IDs). Every
change is saved straight into `paragraphs.txt` and the section or sidebar file, then checked and
built.

The properties panel shows the picked item: the publication or a chapter (click its name in the
tree), a section or sidebar, or the block being written. Its name, headline or preset can be
changed there, and under **Format** every formatting property (font role, size, slant, alignment,
line height, text color, background, border, corners, padding, columns) shows the item's own value
in bold, or, faded, the value it takes from above and where that comes from ("from chapter 3: The
Marshall", "from preset sidebar", "from theme"). Typing a value sets it for that item only, in a
`format:` map in its file; the × takes it away so it inherits again. Text properties pass down
(a chapter's font role reaches its paragraphs); box properties (background, border, padding,
columns) stay on the box they're set on, as on a web page. A paragraph shows what it inherits and
changes it through its preset.

The **Preset** tab beside Properties shows the preset the picked item draws with (a sidebar's,
a callout paragraph's, a table's), or any other picked from its list, with how many places use
it. Boxes, paragraphs and tables get a box diagram like a browser's F12 view: the border's
thickness and corner rounding, the padding on each of its four sides, and a margin box's width.
Type a value, or drag a side of the border or the padding outward or inward; the preview follows
the drag and theme.yaml is saved when you let go. The preset's other properties are listed under
it, each with a × to take it off, and **+ Add a property** adds one with a starting value. A
change here reaches everything that uses the preset. New presets, renames, deletes, roles and
fonts stay in the Format tab.

**Boxes**, over the preview, outlines every chapter, section, sidebar and block with its kind and
name or ID. Hovering one shows its preset and its own format; clicking one picks it: the tree,
the text panel and the properties panel all go to it. Dragging over paragraphs picks whole
blocks, and **Make section** turns them into a new section (`sec.marshall.4`, named "Section 4"
until renamed). The run has to start or end a section, or run from the end of one into the start
of the next, so the reading order stays the same; anything else is turned down with the reason.

The preview's head also picks a **context**, a place the publication is read: a hardcover page, a
tablet, a phone or the helper app's rulebook. The page is drawn at that width, with that
context's rules (a phone's smaller type, sidebars in the text), centered in the panel and running
its full height, with the width left over shaded on either side; it shrinks to fit when the panel
is narrower. Picking one widens the panel to fit unless **Lock width** is on. **Fit the panel**
goes back to the panel's own width. The hardcover context draws the print version as real pages
(below). The theme switch beside it shows the page
**Light**, **Dark**, or as the computer is set. Contexts and reading themes live in theme.yaml
(`contexts:` and `schemes:`); a scheme lists each light color and the color that replaces it, and
the built page draws the dark one whenever the reader's device is set to dark. The JSON bundle
carries both, for the helper app and the game.

### The printed pages

A context with a page height (the hardcover page) is drawn as real pages, laid out in the page by
a script (src/Domain.Source/Rendering/PrintLayout.cs), since only the browser knows how tall each
paragraph is. Each page has margins (top, bottom, inside toward the spine, outside), a header and a
footer, and a page number; the settings live with the context in theme.yaml (`margin_top`,
`margin_bottom`, `margin_inside`, `margin_outside`, `column_gap`, `header`, `footer`,
`page_numbers`) and are edited under Print page in the publication's properties. The type takes
each role's `print:` size. Columns are print only: the `columns` format property is set on the
publication and changed per chapter or section (a section with 1 runs across the page), and the
page carries it as `data-columns` for the layout. Text flows column to column; paragraphs and lists
split at a column's or page's end, boxes, cards and tables stay whole, headings stay with what
follows. `break_before` (Starts on: column, page, left, right) on a chapter, section or sidebar,
and `@@break[page]` / `@@break[column]` in the text, start a new page or column. A box with
`span: all` (a sidebar's own setting, or its preset's) runs across the columns. A margin box flows
in its column in print at its preset's `print_width` against its `box_side`; `margin` sets the
space round any box. Chapters start a new page, with no header on it; the contents fill in their
page numbers. The page prints page for page.

**Symbol check** swaps the preview for the symbol check page, and a **Black and
white** switch shows the preview as `build --mono` draws it. The window finds the
files from `--root DIR` (the shortcut passes it), the folder it starts in, the folder it sits in,
or the folder it used last time. `domainsrc edit` shows the same editor in a browser.

## The format editor

`domainsrc format` defines the whole theme and the symbols. It has four tabs, and a preview of the
selected preset (or of every symbol) and of the real chapter that both update as you type.

- **Presets:** create one (from the defaults for its kind, or as a copy of another), rename it,
  delete it, change any property, add a property from the list the renderer supports, or remove one.
  A rename also changes every `[name]` and `::: name` in the text. A delete lists the places the text
  still uses the preset first. `dropword`, `dropcap`, `domain` and `cell` are built in: you can restyle them,
  but not rename or delete them, because the renderer looks them up by name.
- **Roles:** the five roles from SPEC.md, with their font, weight and print/screen sizes.
- **Fonts:** font families and the files under `fonts/` that draw them. To use a new typeface, put
  its files (and license) in `fonts/`, add a family, then point a role or preset at it. No code changes.
- **Glossary:** every symbol, grouped as the glossary groups them. Pick one to change its text,
  icon, color and glossary text; marking out the icon or the text with a color of its own, and the
  style preset, sit under "Mark out a part". Colors recolor every use in both previews as you drag
  the picker, before you save. **New symbol** asks for the address (`term.critical`, or an outcome,
  currency or domain), text, icon, color and glossary text, and writes the record. An icon can be
  picked from `symbols/` or added as a new SVG (scripts, images and links are refused). Attributes
  show their domain's color, which is changed on the domain. Aliases (`crit` for `term.critical`)
  are added and removed in the same tab.

The **Black and white preview** switch under the buttons shows both previews the way
`build --mono` draws them.

Property edits are drafts until **Save**; in the Glossary tab, **Save symbol** writes the symbol's
record, changing only its own lines. Create, rename and delete are written straight away. Every
write changes only the lines involved in theme.yaml (comments stay), reruns the check, and rebuilds `out/`.

## Markup added for Milestone 1

SPEC.md left these open; this is what the test chapter uses. Easy to change while nothing else depends on it.

| Write | Means |
|---|---|
| `**bold**`, `*italic*` | Character formatting (`\*` for a literal asterisk) |
| `- item` / `1. item` | Bulleted / numbered list; the list's `^id` trails its last item |
| `[callout] text` | A paragraph in the `callout` preset (any `paragraph` preset works) |
| `::: sidebar` ... `:::` | A container in the `sidebar` preset; its `^id` goes on the opening line |
| `::: endnote` ... `:::` | Placed at the end of its chapter, because the preset's placement is `chapter-end` |
| `:::: table` with `::: cell` blocks inside | A grid, one column per cell; more colons nest |
| `<!-- note -->` | A comment no renderer shows (used for art notes) |
| chapter.yaml `number: 1` | Numbered title, "1: Branching Into New Domains" |

The chapter opening is automatic: the first word of each chapter's first body paragraph, written
in as `{dropword:Word}` when its section opens in the editor (`domainsrc check` only reports it).
How it's drawn is the **Chapter opening** format property, set on the publication for every chapter
and on a chapter to differ: `none`, `drop-word` (the word in the `dropword` preset, the default),
`drop-cap` (its first letter in the `dropcap` preset, beside the lines it drops into), `letter-art`
(the letter drawn as its picture from the book's `art/letters/` folder, `i.png` or `i.svg`, then the
rest of the word as text) or `word-art` (the chapter's own picture of its whole word, `dropword.png`
in the chapter's folder). Art takes the drop cap's size, and a picture that isn't there yet draws a
missing-art picture; check names the file to add. The Opening art panel, under the publication's and
each chapter's properties, adds and replaces the pictures. The bake draws them into the page itself,
so the built book shows what the preview does. **Opening on small screens** gives phones and the helper app a plainer one of their own,
drawn at and below 700 pixels wide; it follows the chapter opening unless set. The word stays the
text either way, so switching the opening off is one change. A reference
to a record with a `symbol` or `glyph` (like `@[domain.body]`) draws as symbol + colored word,
shows the record's summary on hover, and links to its glossary entry at the end of the page.

## Domain symbols and colors

BODY, MIND and EGO draw with the SVG symbols in `symbols/` (a blood drop, a diamond, an eye).
The symbol files have no color of their own; each draws in its domain's color, so one line in
the record recolors the word and the symbol everywhere:

```yaml
# data/domains/ego.yaml
color: "#3a8a4c"
```

A record with no `symbol` falls back to its text `glyph`. The build's JSON bundle carries the
SVG files too (under `symbols`), for the game and helper.

Every style or container named in the text must be a preset in theme.yaml; `check` reports any that aren't.

## Records and scores (Milestone 4)

The scoring rates live in `data/valuations/core.yaml`: speed, skill points, the skill list,
vision, pools, the attribute focus and movement each score from zero up, and a part-step is paid
in full. Every subspecies, the default included, is scored on its species stub and its own stub
together. A feature's value is typed in by hand on the feature (`points`), and the score adds the
features' values; a species with no features yet is scored with its feature budget
(`feature_points`), so every core species shows 28 until its features go in.

`domainsrc score` lists every subspecies with its breakdown. The check reports a pool under 12 as
an error, and a total more than 1 off the target, or a single feature worth more than 6, as a
warning.

The editor's **Records** tab edits the same files. Pick a species or subspecies on the left; the
middle shows the species stub, then the subspecies (shaded), each with its features (name, value
and description). Each field saves when you leave it, changing only its own line in the file. The
score panel on the right follows what you type before it's saved, and marks the lines that moved.
A feature can be moved between the species and its subspecies, reordered or deleted, and **New
subspecies** starts a variant from the default's values.

A link in your own words to an entry in a section, `@[advice.near-stone|near stone]` (typed
`@{advice.near-stone}near stone{}`), names the section by its short ID and the entry by its ID
inside it; written before the entry exists, it's a warning and draws as a pending link.

Descriptions link their rules words to records (`@[cooldown.encounter]`, `@[damage.blunt]`,
`@[skill.endurance]`): typing @ in the description box offers them, and the box's drawn copy
underneath shows the symbols, with a link to nothing in red. The linkable types so far are
skills, damage types, cooldowns, properties and difficulties, besides domains, attributes and
the rest; their entries are placeholders until the rules are written. The Records tab's **Glossary** lists every
branch (each record type that can carry a symbol): add entries by name, edit each one's name,
symbol, colors and text, add an SVG, or make a new branch, which writes its schema.
