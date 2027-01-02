# Domain Source — Format and Editor Spec

Source: Matt's Claude Doc "Domain Source — Format and Editor Spec" (2026-12-19). Copied here so local sessions can read it.

## Start here

Milestone 1 is now the bs3 test chapter (docs/MILESTONE-1.md), and it's built. The "Milestone 1" near the end of this file became Milestone 2, rules data (docs/MILESTONE-2.md), which also adds species and feature records; it's built too (2026-12-22). Milestone 3 is the content editor (docs/MILESTONE-3.md), which Matt put ahead of the data editors on 2026-12-22; it starts with the symbol glossary. Milestone 4 is valuations and record editors (docs/MILESTONE-4.md).

Notes decided after the Doc was written:
- **Platform:** core library and CLI in C#/.NET, so the game and helper can reference it. The editor UI will likely be web tech later (TipTap, hosted by Blazor or similar), not Godot. Not needed for Milestone 1. (2026-12-22: Matt chose its own window over a browser tab.)
- **Domain.Dice** is the game's dice engine and lives in the Godot game repo (postal-blowfish/domain-lib, under F:\godot_projects). Ask Matt for the path rather than copying the code in blind.
- **Dice (2026-12-22):** Matt isn't sure Domain Source needs to involve dice. Linking Domain.Dice isn't planned for now; the check keeps its provisional roll pattern. The Domain.Dice lines below are the original Doc's plan.
- **Pushing:** when Matt asks for a "manifest", list each unpushed commit and what it holds, then ask yes or no to push them all. Don't push before that.
- Another Claude session works in the Godot game folder, so leave that folder's files alone.
- **Content editor decisions (Matt, 2026-12-22; details and his words in docs/MILESTONE-3.md):**
  - The editor is web tech in its own window, not a browser tab.
  - Structure: publication, chapters, layouts, sections and sidebars, paragraphs and tables. Paragraphs and tables live in one file per chapter, each with its ID; sections and sidebars are ordered lists of those IDs, and never hold other sections. This replaces passages below.
  - Layouts are the hardcover page design, in the style of the D&D books: the best case. Every other product (screen, phone, the helper app's rulebook without page breaks) makes its own local compromises from it. This replaces "only print and PDF use layouts" below.
  - Symbols: any record can be a symbol (icon, text, colors, formatting), and its address is its place in the glossary; its description is the glossary entry. `@[domain.body]` is the main form; aliases such as `@[body]` are a separate list and turn into the full form when typed.
  - Black and white (for print, monochrome displays or readers who'd rather not have color) is a renderer option, not an editor feature.

## Goals
Domain Source holds the whole Domain RPG, rules data and prose, and four products are built from it. None of the four keeps its own copy of a rule.

*Changed 2026-12-27 (Matt): the content moved out of this repository into two of its own. domain-ruleset holds the rules (data/, schemas/, symbols/), with versions as git tags; the helper app and the game read it directly. domain-core-codex holds the book (text/, theme.yaml, fonts/, its product record); its publication.yaml names the ruleset folder and the version the book bakes from, so the print and digital books carry the numbers of the version they state. This repository keeps the editor, the tool, the tests (with their own sample) and the docs.*
- **Print book:** laid out for paper, with page references in place of links.
- **Digital rulebook:** the same text as hypertext, with clickable cross-references and rolls.
- **Video game:** the Godot 4.8 (C#) game reads the rules data and uses the prose as context text.
- **Helper app:** a table companion that reads the same data and prose.

Four principles:
- **Each fact lives in one place.** A number is typed once, in a data record. Prose shows it by reference, never by retyping it.
- **Errata and balance are data edits.** Change a record and publish, and every product, including existing prose, shows the new value.
- **Data defines, prose explains.** The data layer is the system; the prose layer gives it voice and context.
- **Plain text files.** Everything is readable text in git, so it can be written in any text editor before the editor app exists.

Out of scope for the first version: spelling and grammar checks, free font choice, and live multi-person editing.

## How the two layers fit
The data layer holds every rule as a record with a permanent ID, and the prose layer points at those IDs instead of copying values. A build step reads both, checks that every reference resolves, and produces each output.
- **Data layer:** one record per power, skill, class, creature, table and so on. The game and helper read these directly.
- **Prose layer:** chapters made of paragraph objects. Inline references pull in links, values and rolls from records.
- **References run one way.** Prose points at data and at other prose. Data never contains layout, though a record may carry short rules text (a power card's effect) written in the same inline markup.
- **IDs are the glue.** An ID like `power.uppercut` never changes once published.

Prose depends on data, never the reverse, and only checked data reaches any product.

## Data layer
Records are YAML files, one record per file, in a folder per type. YAML reads like notes, allows comments, and shows clean line-by-line changes in git. The build compiles them into one JSON bundle for the game and helper, which fits how the game already loads its rules pack.

```yaml
# data/powers/uppercut.yaml
id: power.uppercut
name: Uppercut
class: class.marshall
domain: body
pool: pool.stamina
cost: 3
roll: 2d20 + PHY | DEF
tags: [melee, strike]
text: >
  Strike one adjacent foe. Roll {roll:power.uppercut}.
  On a strong result, the foe is @[condition.prone].
```

### IDs
- **Shape:** `type.slug`, lowercase, like `power.uppercut`, `class.psion`, `creature.ash-wolf`.
- **Fields:** a dot path reaches inside a record, like `power.uppercut.cost`.
- **Permanent:** an ID is never reused. Renaming the display name is free; changing the ID itself leaves the old one as an alias so old references keep working.
- **Readable on purpose:** unlike the game's internal ids, these are typed by a writer, so they stay short and human.

### Rolls and formulas
Roll fields use the same expression syntax as the game's dice engine, Domain.Dice, so a roll that passes the check in the source is guaranteed to roll in the game. Formulas stay additive, with no division, matching the current rules pack.

### Record types
Each type has a schema file listing its fields. The validator checks records against it, and the editor builds its forms from it.

| Type | ID prefix | Holds |
|---|---|---|
| Domain | `domain.` | Body, Mind, Ego: attributes, pool, track, resilience skill |
| Pool | `pool.` | Stamina, Mana, Faith: what they pay for, how they recharge |
| Attribute | `attr.` | Physique, Talent, Logic and the rest, with their short roll names |
| Skill | `skill.` | Domain, ranks, what each rank unlocks |
| Species | `species.` | The immutable part: size, speed, skill points, feature budget |
| Subspecies | `subspecies.` | The replaceable part: attribute, pools, vision, movement, skills; every species has a default one |
| Feature | `feature.` | A species or class feature, sized small, mid or large |
| Valuation | `valuation.` | The scoring rates that species, features, powers and classes are scored against |
| Class | `class.` | Domain, role (leader, striker, controller, defender), bonuses, powers |
| Power | `power.` | Cost, pool, roll, tags, and all of its card text |
| Card format | `cardformat.` | A card layout: which fields go where, in which type role |
| Creature | `creature.` | A full stat block: values, powers, rolls |
| Condition | `condition.` | Prone, stunned and similar statuses, with their effects |
| Rule | `rule.` | A core rule's numbers, like result tiers or the natural 20 rescue |
| Table | `table.` | Rows of values, like the difficulty ladder or odds |
| Term | `term.` | Glossary entries the app and game can show as tooltips |

The list will grow (items, perks, rewards); adding a type means adding a schema, not changing the tools.

### Cards
A card lives entirely in data: its title, effect text and every other line are fields of its record. A card format record says how those fields are laid out, so the print book, digital rulebook, game and helper all draw a card from the same definition. Card text follows the type roles: Cinzel for the card's title, Source Serif 4 for prose such as effect text, and Source Sans 3 for everything mechanical.

## Prose layer
*Superseded in part (2026-12-22): passages give way to chapter paragraph files plus section lists; see the content editor decisions in Start here and docs/MILESTONE-3.md.*

The book is a data tree: a document holds chapters, a chapter holds passages, and a passage holds paragraphs. Every paragraph is its own object with a stable ID and a style, and it points at rules records by ID. The helper app and the game can pull text straight from a paragraph or passage ID.

On disk, each chapter is a folder and each passage is one text file. That keeps files small, keeps a git diff inside the passage that changed, and matches the unit that flows into print pages. A short index file gives the order of chapters and passages.

```
text/
  book.yaml               # the document: chapter order
  classes/
    chapter.yaml          # chapter.classes: title, passage order
    intro.passage         # passage.classes.intro
    sentinel.passage      # passage.classes.sentinel
    marshall.passage      # passage.classes.marshall
```

A passage file reads close to Markdown, so it works in any text editor, with a few additions for IDs, styles and references.

```
---
id: passage.classes.marshall
layout_start: layout.classes.p14    # print only: first layout page
---
# Marshall ^h.marshall

[dropcap] Marshalls fight from the front, and they want the enemy to
know it. Their signature move is @[power.uppercut]. ^p.k3f9

## Special Abilities ^sec.marshall.abilities

It costs {power.uppercut.cost} @[pool.stamina] and lands with
{roll:power.uppercut}. ^p.k3fa

@@card[power.uppercut]
```

### Blocks and paragraph IDs
- **Trailing ^id:** each block ends with its ID. The editor hides these; in a plain text editor they sit out of the way at the end.
- Paragraph IDs are short random codes (`^p.k3f9`), so they stay the same when text moves or is reworded. A writer can leave them off and the check adds them.
- **Headings:** `#` is a Headline and `##` a Header. A chapter's Title comes from its chapter.yaml. Section IDs are readable (`^sec.marshall.abilities`), because writers link to them by name.
- **Passages:** a passage usually starts at a Headline, but an author can split or join passages by hand. A passage breaks the overall flow, which is what lets print layout hold its place.
- **Style** is a leading tag, only when it isn't the standard one: `[dropcap]`.

### Quoting by ID
Every node in the tree has a stable ID: chapter, section, passage and paragraph. The helper app and the game can quote a whole section or passage by one ID, like `sec.sentinel.special-abilities`, and get its paragraphs in order. Adding or reordering paragraphs inside it doesn't change the reference. A section runs from its heading to the next heading of the same or a higher level.

### Inline references
*Added 2026-12-22: aliases. `data/aliases.yaml` maps shorthand to full addresses (`body: domain.body`); typing `@[body]` becomes `@[domain.body]`, and files keep the full form.*


| Write | Means | Digital and app | Print |
|---|---|---|---|
| `@[power.uppercut]` | Link to a record | Name as a link; tap shows the card | Name, optionally with a page number |
| `@[power.uppercut\|the uppercut]` | Link with your own words | Your words as the link | Your words |
| `@[sec.marshall.moves]` | Link to a section | Section title as a link | "see Signature Moves, p. 41" |
| `{power.uppercut.cost}` | A record's current value | The value | The value |
| `{roll:power.uppercut}` | The record's roll field | A roll button | Plain dice text, like 2d20 + PHY |
| `{roll:2d20 + TAL}` | A one-off roll written in place | A roll button | Plain dice text |
| `{dropword:Marshalls}` | A chapter's opening word | Drawn large with the dropword preset | The same |

Every chapter's first paragraph opens with a drop word. `check` writes it in as `{dropword:Word}` (so does opening the section in the editor), so the markup shows it; text it hasn't seen yet is drawn the same way.

A backslash escapes the markers, so `\@` and `\{` print as themselves.

*Planned 2026-12-23: margin references. Sidebars and margin notes in every edition name where a linked rule is written, generated from these links: chapter and section first, page numbers once the print renderer exists. See docs/LATER.md.*

### Block embeds
A line that starts with `@@` drops a whole record into the text, drawn the way that output draws it:
- `@@card[power.uppercut]` for a power card
- `@@statblock[creature.ash-wolf]` for a creature's stat block
- `@@table[table.difficulty]` for a rules table
- `@@entry[species.stoneborn]` for a record's whole entry, drawn from its type's layout (or its own markup); see Record layouts below

### Record layouts
*Added 2026-12-28 (Matt).* One layout per record type says how every record of that type is drawn as an entry: ordinary markup with the record's values as data tokens (`{species.name}`, like `{chapter.title}`), and `@@entries[species.features]` (a field listing records) or `@@entries[subspecies]` (the records that point at this one, the default first) for the entries under it, each from its own layout. A token for a record draws as a link; a line that's only a prose field brings in its paragraphs, and is left out while the field is empty. A line whose every token is empty (a grant the record doesn't give) is left out too (2026-12-28). A `:::` box whose values all drop out (every field in it empty, no entries under it) is left out whole, its heading and other fixed lines with it; a box with no values in it at all stays as written (Matt, 2026-12-28). A list field marked `pick_one: true` in its schema (an Origin's attributes, of which the player picks one) reads with "or": one name alone, "A or B", "A, B or C"; other lists keep commas. Built-in layouts: species, subspecies, feature, and the backgrounds' Origin and History, which close with "Questions for your DM" (Matt, 2026-12-27). The layout is `layouts/<type>.layout` in the book (a built-in one until it's saved). A record follows it until its markup is adjusted in the Records tab; then it keeps its own copy, `layouts/<type>/<slug>.layout`, tokens and all, until it's reverted. The prose an entry prints (a species' lead-in, a subspecies' blurb) lives in the record as fields, so the helper app and the game have it too. *Not the print layout pages planned under Page layouts; the hardcover pages are laid out by the renderer (docs/LATER.md).*

### Paragraph styles
- **Standard:** indented first line. The first paragraph after a heading is not indented; the renderer handles that, so the writer never thinks about it.
- **Drop cap:** a large opening letter in the headline font, for chapter openings.

The list of styles stays open. Container styles come later: they wrap other elements, like a sidebar or flavor text in a shaded box, many tables, and anything else that isn't rules text. Character formatting (bold, italic, underline) is still to be decided.

Art is not part of the prose. For print and PDF it lives in page layouts, and on screens it is placed near its passage.

### Covers, front matter and back matter
*Added 2026-12-26 (Matt's notes).* publication.yaml lists the publication in four parts, each a
list of folders: `covers:` (front cover, spine), `front:` (inside cover, title page, contents),
`chapters:`, and `back:` (appendices, glossary, index, credits). Each folder is laid out like a
chapter, and its chapter.yaml's `kind:` says what it draws: `chapter` (flowing text; the default),
`page` (one printed page whose sections are boxes with a height and a vertical alignment),
`cover`, `spine` (its sections are boxes along it, laid out the same way, top being its top end
on a shelf), `art`, `contents`, `glossary` or `index`. The last three are drawn from the
project and have no text of their own. Front and back matter have no chapter numbers, and only
the main chapters open with a drop word. The covers are previewed in the editor and left out of
the built book. What the covers and title page print (book title, byline, product code, system
name, revision, publish date, copyright line) lives in records (`product.`, `ruleset.`),
so one value reaches every page that prints it and the data carries the version.

### Book parts
*Added 2027-01-01 (Matt).* Inside `chapters:`, a folder whose chapter.yaml says `kind: part`
(with an `id` like `part.players`, a `number` and a `title`) is a book part: it heads the chapters
after it, up to the next part. Chapters before the first part are in none, and so are the covers,
front and back matter. A part has no text and draws no page; the contents show it above its
chapters, the project tree folds them under it, the JSON bundle names each chapter's
`book_part`, and a link to a part goes to its first chapter. Later, bleed tabs count their slots
from the top again at each part.

## Type roles
Text never names a font; it names one of five roles, and one theme file maps each role to a font. Every role but Title also has a fixed size. Changing a role changes it everywhere, which is the point.

| Role | Font | Size | Used for |
|---|---|---|---|
| Title | Cinzel | Varies: fitted so the line spans about two-thirds of the page width, never past the margins | Chapter titles, alone on the page apart from art, like "Classes" |
| Headline | Cinzel | Fixed, the largest heading (heading 1) | Main entries like "Sentinel", usually under half-page art and followed by descriptive prose |
| Header | Cinzel | Fixed | Section headings like "Special Abilities", "Class Skills" or "Progression", followed by mechanics prose |
| Body | Source Serif 4 | Fixed | Paragraphs |
| Table | Source Sans 3 | Fixed | Tables, cards, stat blocks and other mechanics text |

One theme file (`theme.yaml`) holds the mapping, with separate fixed sizes for print and screen. Title has no size there, only its target width. Drop caps use Cinzel. The editor shows roles, not fonts.

## Page layouts
*Changed 2026-12-22: layouts are the hardcover page design and every product starts from them, compromising locally; see Start here and docs/MILESTONE-3.md.*

Print layout lives apart from the prose: a layout page holds the art and the space around it, and the renderer pours a passage's text into a run of layout pages. Only print and PDF use layouts.

### What a layout page holds
- **Art:** each image, its anchor point on the page and its size.
- **Wrap boundary:** a polygon around each image that text flows around. It can be traced automatically from the image's transparent edges and padded, then adjusted by hand.
- **Text order:** optional properties that set which parts of the page text fills first.

Layouts are records too (`layout.classes.p14`), kept under `layouts/` with images under `art/`. A chapter can be a run of layout pages that hold no text at all.

### How text flows
- **Start point:** each passage names the layout page it starts on. That is the sync point, so an edit can only shift text within its own passage.
- **Flow:** the renderer pours the passage's paragraphs through its layout pages in order, page by page, wrapping around each boundary.
- **Open space:** a passage can end with deliberate open space, which leaves room for later additions without pushing the next passage.
- **Overflow and underflow:** text that runs past the passage's pages gets extra pages from a plain continuation layout. Text that falls short leaves the space visible.
- **No splits:** stat blocks, cards and tables never break across pages.

After each publish, the editor lists every passage that ran over its pages or used up its open space.

### Screens
The digital rulebook, helper app and game ignore print layouts. They reflow the text and place each image near its passage, stacked above or below the text on narrow screens.

## Editor app
The editor is a friendly face on the same files, with two sides that link to each other: a light word processor for prose and a form-based workshop for data. It keeps no hidden database, so anything it does can also be done by hand in a text editor.

### Prose side
- **Plain writing first:** as close as possible to a simple text editor. Straight writing, with a little hyperlinking.
- **Index cards:** each paragraph has a faint outline and a small gray ID tag at its top. A quiet mode hides them.
- Enter starts a new card. IDs are made automatically.
- **Links:** type @ and pick from an autocomplete list of records and sections. The link shows as an underlined word. Clicking it opens that record on the data side.
- **Live values:** a borrowed value shows as the number itself, with a subtle mark that it comes from data.
- **Roles, not fonts:** a heading is a Headline or a Header; the chapter's Title is set on the chapter.
- No checks for spelling or grammar.

### Data side
- Browse by type, with search.
- Forms built from each type's schema, with dropdowns for links to other records.
- **Used in:** each record lists every paragraph that references it. Clicking one jumps back to the prose side.
- Checks as you type: broken reference, bad roll expression, missing field.
- Edited fields show their old value since the last release.

## Versioning and patch notes
Work happens in change sets that can be saved, left and resumed, and nothing reaches the products until a change set is published. Git does this underneath; the editor shows three buttons.
- **New change set:** starts a git branch with a name, like "Marshall balance pass".
- **Save:** a commit on that branch.
- **Publish:** merges the change set, raises the version and tags it. A change set can also be dropped.

- One version number covers both layers. The book and the helper app both show it.
- Prose takes the data's version. A release that changes prose but no data adds a letter: 1.4a, then 1.4b. The next data release moves to 1.5.
- The first number is the edition. Versions before the first print edition run 0.x.

### Patch notes
Every publish writes patch notes by comparing each record field by field against the last release.

```
Domain Rules 0.8 (2026-12-19)

Changed
- Uppercut (power.uppercut) cost: 3 -> 4
- Uppercut (power.uppercut) tags: melee, strike -> melee, strike, stun

Added
- Ash Wolf (creature.ash-wolf)

Removed
- Second Wind (power.second-wind)

Text
- The Marshall: 3 paragraphs edited
```

### Stale wording check
When a record changes, any paragraph that references it is flagged for a reread. The flag clears when the paragraph is marked reviewed, and publish warns about any still open.

## Outputs and renderers
One build step checks the source and then hands it to a renderer per output.

| Output | Built as | A reference becomes | A roll becomes |
|---|---|---|---|
| Print book | PDF from a typesetting tool | The name, with a page number where useful | Dice text, like 2d20 + PHY |
| Digital rulebook | HTML pages | A link, with a card on hover or tap | A roll button |
| Video game | JSON bundle of records, plus prose keyed by ID | Whatever the game's UI chooses | A call to Domain.Dice |
| Helper app | The same JSON bundle | A link to the record's screen | A roll button |

- The check runs first, every time: every ID resolves, every record fits its schema, and every roll parses.
- The bundle replaces the game's current core.rules.json.
- The bundle carries the prose tree too, so the game and helper can pull a paragraph or passage for context text.
- Games and apps check for a newer bundle each time they start. Each game is pinned to an edition; the helper app lets you pick one.
- Titles are fitted per renderer: print at build time against the text width; screens refit when the window changes size.

## Tech recommendation and first milestone
C# on .NET 10, starting with a command-line tool, not the editor.
- **Shared dice engine:** the checker calls Domain.Dice directly, so source rolls and game rolls can never disagree.
- **One language:** the source library can be referenced by the game and the helper app unchanged.
- **Print:** Typst is a good first try. The fallback is HTML with print CSS.

### Milestone 1: format plus a command-line tool
- Repo skeleton: `data/`, `text/`, `schemas/`, `theme.yaml`.
- Three schemas: power, class, creature.
- Sample data: the Marshall and the Psion, two powers each, and one creature.
- One chapter: "The Marshall", using every markup form at least once.
- `check` command: schemas, IDs, references and roll expressions.
- `build` command: an HTML page with links, cards and roll buttons, plus the JSON bundle.
- `notes` command: patch notes between two releases.

Done when changing Uppercut's cost in one YAML file and rebuilding updates the chapter, and `notes` lists the change.

After that, in order: the print PDF, the editor's data side, then its prose side.

Planned for after the rules data milestone: first the content editor (docs/MILESTONE-3.md), which replaces the order above (the editor's prose side now comes before its data side), then valuations and record editors (docs/MILESTONE-4.md). One data file holds the scoring rates, every species, feature, power and class is scored against it, and editors generated from each record's schema show the score live.

## Open questions
- Character formatting: how bold, italic and underline are written, and where each is allowed.
- Container styles: the first set (sidebar, flavor text, shaded table box) and how each looks in every product.
