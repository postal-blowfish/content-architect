# Symbols

SVG symbols that records point at with a `symbol` field (`symbol: body.svg` in
`data/domains/body.yaml`). The domain symbols are Matt's, 2026-12-22: BODY a blood drop,
MIND a plain diamond, EGO an almond eye.

Every shape uses `fill="currentColor"`, so a symbol has no color of its own: it draws in the
color of the text around it. The renderer sets that from the record's `color` field, so to
recolor BODY everywhere (word and symbol together), change one line in its record:

```yaml
color: "#b0442c"
```

To add a symbol, drop an `.svg` file in this folder (shapes filled with `currentColor`, and a
`viewBox`), then name it in a record. `check` confirms the file exists and can be drawn.

Every symbol draws in a square box the height of the capitals, centred on them. So make the
`viewBox` square and centred on the drawing, with the drawing filling most of it: the domains
were squared that way on 2026-12-23 (only their viewBox changed). `build` writes
`out/symbol-check.html`, and the editor shows the same page, with every symbol beside its word
at three sizes and guide lines, to check that they line up.

## Folders

Symbols in a subfolder are named with their folder: `symbol: attributes/physique.svg`.

- **Top level:** the domains (Matt, 2026-12-22). Colors on each domain record.
- **`attributes/`** (Matt, 2026-12-22): Physique a mountain, Talent a hand, Logic the
  therefore sign (∴), Attention a bullseye, Empathy a vesica piscis, Cunning a chess knight.
  Attribute records name these, and they have no color of their own: each attribute draws in
  its domain's color, so recoloring BODY recolors Physique and Talent too. First drafts; the
  hand and the knight are rough freehand.
- **`outcomes/`** (Matt, 2026-12-22): the six result tiers, named by the `outcome.` records in
  `data/outcomes/`. Every shape has to read in black and white.
- **`currency/`** (Matt, 2026-12-22): Inspiration a coin with a slot, Skill point a square token
  with a keyhole, Feature a fir tree, named by the `currency.` records in `data/currencies/`.
  Cut-outs are real holes, so they show the page color. All three share one color.

Placeholder colors, set on the outcome and currency records (exact shades are Matt's to set
later, in the editor):

| Symbol | File | Color |
|---|---|---|
| Failure | `outcomes/failure.svg` | `#b0442c` (red) |
| Messy | `outcomes/messy.svg` | `#cf6420` (amber) |
| Success | `outcomes/success.svg` | `#3a8a4c` (green) |
| Expert | `outcomes/expert.svg` | `#3a8a4c` (green) |
| Super | `outcomes/super.svg` | `#a97c12` (gold) |
| Epic Super | `outcomes/epic-super.svg` | `#a97c12` (gold) |
| Inspiration, Skill point, Feature | `currency/*.svg` | `#2a9fc9` (sky blue) |

`check` confirms every file here can be drawn, named by a record or not, and the JSON bundle
carries all of them.

## Symbols and the glossary

Any record with a `symbol` field is a symbol: references to it (`@[outcome.messy]`) draw the icon
and the name in its color, and it gets a glossary entry, whose text is its `summary`. Its address
is its place in the glossary: entries are grouped by type, under each schema's `label`. A symbol
that isn't a rules record is a `term.` record (`data/terms/`).

- `color` colors the whole symbol, icon and text. To mark out one part with a color of its own,
  add `icon_color` or `text_color`; `color` still covers the rest.
- `style` names the inline preset that formats it (default `domain`).
- Shorthand names live in `data/aliases.yaml` (`body: domain.body`). Typing `@[body]` works
  anywhere an address does, and `check` rewrites it to `@[domain.body]`.
