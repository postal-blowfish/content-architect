# Milestone 1 (revised 2026-12-20): the bs3 test chapter

This replaces the Milestone 1 in SPEC.md as the first thing to build. The earlier
milestone (powers, classes, creatures, rolls, patch notes) becomes Milestone 2.

## Goal
Render Matt's old intro text, docs/samples/bs3-source.md, as a styled page built
from the source format in SPEC.md. The text is a test case only; its wording and
old rules (d12) don't matter. Its old formatting can be ignored; what matters is
that every kind of element in it can be written in the source format and drawn.

## Elements the test needs
- **Title:** chapter titles, numbered ("1: Branching Into New Domains"). Fit-to-width as in SPEC.md.
- **Headline / Header:** the ## headings ("What is roleplaying?"); lower levels as Header.
- **Body:** standard paragraphs, indent rules from SPEC.md.
- **Drop word:** only the first word of a chapter's first paragraph gets a styled opening word. (Matt's old drafts styled the first word of every section; he wants only the chapter opener.)
- **Lists:** numbered and bulleted.
- **Bold lead-ins:** like "Fortune adds extra dice to your roll." (first character formatting: bold, and italic while we're at it).
- **Key rule callout:** a standalone emphasized line, like "Roll a d12, add your ability modifier, and compare it to a target."
- **Sidebar / margin note:** boxed flavor text in a different font. A container style.
- **End-of-chapter note:** a boxed note placed in the space at the end of a chapter. A container style (can share most of the sidebar's look).
- **Table:** the "How to use this book" overview (a grid of chapter groups with bulleted entries in cells).
- **Domain symbols:** BODY, MIND and EGO are records (domain.body etc.) with a glyph, a color and a short glossary summary. A reference draws as symbol + styled word everywhere; on screen, hover shows the summary and click goes to a glossary entry. Placeholder glyphs are fine.

## Style presets and a format editor
Container and text styles (sidebar, end note, callout, table, drop word) are named presets in theme.yaml: background color, border (width, color, radius), padding, font role, text color.
A simple format editor: pick a preset, change its properties, see a sample render update live, save back to theme.yaml. A local web page is fine for this; it can become part of the main editor later.

## Output
- HTML page of the test chapter (screen rendering), with the domain symbols' tooltips and links working.
- The check command: every reference resolves, every style named in text exists in theme.yaml.
- Print/PDF is not part of this milestone.

## Done when
The test chapter renders with every element above, and changing the sidebar
preset's background in the format editor (or in theme.yaml) changes every margin
note in the page, and changing domain.body's glyph or color changes every BODY in the page.
