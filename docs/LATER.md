# Planned later (started 2026-12-23)

Work Matt has asked to schedule that isn't part of a numbered milestone yet. Each item here is
planned only; nothing is built. Items move into a milestone when one picks them up.

## Margin references (Matt, 2026-12-23)
Sidebars and margin notes carry references to the parts of the book where a linked rule is
written, in every edition. The digital rulebook also shows the rule in a tooltip, but the
reference is there too, so the print book is as helpful as it can be. Matt expects this to be one
of the main things the sidebars are used for.

His words:
> One of the things we can use the margin notes for is references. The digital version of book
> would have tool tips, but all versions should contain references to sections of the books
> where the linked rules can be found.

> If we need a less precise version in the meantime we could simply provide a chapter and section.
> Who knows that might already be good enough.

### How it works
- **The links already know their target.** Every `@[...]` link in the prose points at a record or
  a section by its full address (`@[power.uppercut]`, `@[sec.marshall.moves]`), and `check`
  already resolves each one. The build can look up where that target is written and print the
  reference itself, so the writer never types one by hand and no reference goes stale when text
  moves.
- **Generated, not written:** the margin beside a section gets its references from the links in
  that section. The only new thing stored is each record's reference home (see Decided).
- **Every edition:** print, PDF and the digital rulebook all show the reference. The digital
  rulebook adds the tooltip (the card it already shows on hover) and can make the reference a link.

### Two steps
1. **Chapter and section (first):** the reference names the chapter and section, like
   "The Marshall, Signature Moves". This needs no page layout, so it can be built from the
   source alone, at any time, and works the same in every edition. It may turn out to be enough.
2. **Page numbers (later, decided later):** "Signature Moves, p. 41". A page number only exists
   once the print renderer has laid out the pages, so this is the renderer's job and comes with
   it, beside the page headers, footers and numbers Matt asked for on 2026-12-23. Whether print
   uses page numbers, chapter and section, or both is Matt's call when the renderer exists.

### Done when (step 1)
A section that links to a rule written in another section shows, in its sidebar or margin note,
the chapter and section where that rule is found, in the built page and in the editor's preview.
Moving the target section to another chapter and rebuilding updates the reference with no edit to
the linking text.

### Decided (Matt, 2026-12-23)
- **Links use stable IDs, with no location in them:** every entry, chapter and section has a
  short ID that never changes, the way `@[power.uppercut]` and `sec.marshall.moves` already work.
  The writer links by that ID. The build works out the full chapter, section and heading from
  where the entry sits, so the tooltip reads the entry and the margin prints its place, like
  "Chapter 3, Area effects". Moving or renaming a section breaks no links. (Matt first suggested
  a chapter.section.heading ID; he agreed to this instead, since that address would change every
  time the book is rearranged.)
- **A record's reference home:** a record like a power lives in the data, but it has to be
  presented somewhere for the reader. Each record carries a reference home: the place the book
  presents it. For powers that is the collector chapter that gathers every power, even when a
  class chapter also prints some of them. References point at the reference home.
- **How many:** one reference per section for each thing linked, however often the section links
  it. When several references from a section point into the same chapter, they fold into one
  reference to that chapter.
- **Where references go:** every page keeps its margin, even when nothing is in it (art may fill
  it some day). In print the margin sits on the outer edge, so it changes sides between left and
  right pages. Only where a layout has no margin, like a narrow phone screen, the references move
  to the bottom of the page.
- **Wording:** close to "Chapter 3, Area effects"; the exact form is Matt's to set.

### Still open
- The exact wording, and which preset draws a reference.
- The name and shape of the reference home field on each record type.

## Find and fix broken links (Matt, 2026-12-24)
A button in the editor that hunts down every broken or still-to-come link in the project (glossary
links to nothing, section links whose entry isn't written yet, values and rolls that don't
resolve) and walks through them one by one, asking for a fix for each: pick the right target,
make the missing entry, or leave it for later. His words: "maybe later there can be a button i can
press that will hunt down all the broken stuff and ask for fixes." The check already finds them all;
this is the walk-through on top of it.

## Rename an address everywhere (2026-12-24)
Renaming a glossary entry (damage.blunt to damage.bludgeoning) or a whole branch (vision. to
sense.) rewrites every link to it in one step, across the text, the records and the aliases, so
reorganizing the addressing scheme is never a manual find-and-replace. The editor would show what
it's about to change (how many links in which files) before it writes anything.

## An addressing reorganization pass (Matt, 2026-12-24)
The glossary's branches and entries are being made as the species are filled out, so the scheme
will drift while it grows. Once it has gathered enough intent, go through it as a whole: settle
the branches, merge near-duplicates, rename what reads wrong, and use the rename above to carry
every link along. His words: "we should definitely gather as much intent into the whole scheme as
we can before we start trying to structure it. i mean, obviously im gonna try to structure it as i
go but i expect i'll have some trouble keeping it stable."

## Themes as sets of presets (Matt, 2026-12-26)
The palette is built (one place to pick colors, each with a light and a dark value, assigned to
presets by name). The next step he floated is grouping further: "maybe the presets themselves into
themes", so a whole look (palette and presets together) could be swapped as one. Planned only; how
a theme would be picked (per publication, per edition, per reader) is his to settle first.

## Page numbers, headers and footers (Matt, 2026-12-23)
Page headers, footers and page numbers, for print only (docs/MILESTONE-3.md). They need the print
renderer to lay out pages, since a page number exists only once the pages do. Page breaks belong
with them.

### Slices that wait on it
- **The table of contents' page numbers (Matt, 2026-12-26):** the contents page is built (front
  matter) and each line already ends in a dotted leader and an empty slot for its page number,
  drawn as a faint 00. Once the renderer knows where each chapter and section starts, it fills the
  slots. Until then they stay placeholders; a button to fill them later would do as well.
- **Margin references with page numbers:** step 2 of the margin references above.

## The index (Matt, 2026-12-23 and 2026-12-26)
The index is a back matter page (built as a placeholder, 2026-12-26). In print it's part of the
bake; the digital book might use it as a clickable table of terms that leads to the references.
Earlier idea: build it at build time from what the project already knows (each term's reference
home as its main entry, the sections that link to it as its see-also), with hand entries only for
extras, so nothing is stored that can go stale.

### Slice: the pre-bake button (Matt, 2026-12-26)
His words: "Press a button, get an index full of suggested words in alpha order and delete any you
don't want, hit GO and it searches the text for references and fills it out." So: a button lists
suggested index words alphabetically; he deletes the ones he doesn't want; GO searches the text
for each word and fills in where it's found. Page numbers wait on the print renderer, so until
then a reference can name the chapter and section, as the margin references' step 1 does.

## Publishing (Matt, 2026-12-23)
One process bakes every form at once, in four steps: bake to print, bake to digital (with its own
digital index), bake the data, and version handling, which comes first: one version is stamped on
every edition, in each edition's front matter and in a version field in the data. The version
field exists now (the `ruleset.domain` record's revision and publish date, printed on the title
page, 2026-12-26); the bake steps are planned only.
- The hardcover page's proportions look wrong; to talk over (Matt, 2026-12-23; docs/MILESTONE-3.md).
