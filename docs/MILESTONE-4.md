# Milestone 4 (planned 2026-12-20, rates updated 2026-12-21): valuations and record editors

Was Milestone 3 until 2026-12-22, when Matt put the content editor first
(docs/MILESTONE-3.md). Comes after Milestone 2, the rules data milestone
(docs/MILESTONE-2.md), and the content editor. Slices 1 and 2 were built on 2026-12-24 and slices 3
and 4 on 2026-12-28 (see Slices and status); the rest is planned.

## Goal
Score every species, feature, power and class against one set of rates kept in
data, and edit those records in forms that show the score live. Balancing a
species becomes a data edit like any other: change a rate and everything is
rescored at once, the same way changing a preset restyles every sidebar.

Scores are a guideline for DMs, not a rule. Every core species scores 28. A
drift of 1 either way is fine; a drift of 2 needs testing.

## The valuation file
One record, `valuation.core`, in `data/valuations/core.yaml`, holds every scoring
rate. Nothing about scoring lives in code.

- **Counting up from zero:** every score starts at 0 and only adds, so every
  total is positive and two species can be lined up side by side. A value at or
  below its threshold scores 0, never less.
- **One place:** a species, feature, power or class never stores its own score.
  The tool works it out from the record's fields and the rates.
- **Rounding up:** a part-step is paid in full ("pay for the portion"). Vision 10
  scores 1, the same as vision 12.

Species rates (Matt, 2026-12-21; the step review Doc's scorecard is the written source):

| What | Rate |
|---|---|
| Speed | 1 per cell above 4 |
| Skill points | 1 per point above 6 |
| Skill list | 1 per skill above 4 |
| Vision range | 1 per 3 cells above 9 |
| Vision type | normal 0; darkvision or scent 3; ultravision or thermal 6 |
| Pools | each pool at least 12; 1 per 3 above a total of 36 |
| Attribute bonus | +1 to a set attribute 1; a Grit or Alacrity pick 2 |
| Movement | walking (with half-speed swim and climb) 0; full-speed swim or climb, or gliding 2; limited flight 3 at half speed, 4 at full; burrowing or full flight 6. Charged only for a mode the subspecies selects directly; a mode a feature grants costs nothing here, because the feature carries the cost |
| Features | each feature's own value, typed in by hand (Matt, 2026-12-24); the score adds them up |
| Size, resilience, restoration, keywords, subspecies | 0 (size is a neutral basket of tradeoffs; resilience and restoration are derived) |

"Each pool at least 12" is a check, not a score: a pool under 12 is reported as
an error, and scores nothing either way.

```yaml
# data/valuations/core.yaml, as built (schema in schemas/valuation.yaml)
id: valuation.core
name: Core rates
target: 28
tolerance: 1            # a drift of 1 is fine; 2 or more is flagged for testing
feature_warning: 6      # one feature worth more than this is a warning sign
species:
  speed: { points: 1, per: 1, above: 4 }
  skill_points: { points: 1, per: 1, above: 6 }
  skills: { points: 1, per: 1, above: 4 }
  vision_range: { points: 1, per: 3, above: 9 }
  vision_type: { normal: 0, darkvision: 3, scent: 3, ultravision: 6, thermal: 6 }
  pools: { points: 1, per: 3, above: 36, minimum_each: 12 }
  attribute: { attribute: 1, disposition: 2 }
  movement:
    walk: 0
    swim: 2           # full speed
    climb: 2          # full speed
    glide: 2
    flight_limited_half: 3
    flight_limited: 4
    burrow: 6
    flight: 6
```

Scores are a design-time balancing aid worked out by the tool, not a rules
formula the game rolls or calculates in play, so "1 per 3" here doesn't break
the additive-math rule for rules formulas.

## Test data: the eight core species
The scorer must reproduce these totals and breakdowns from each species stub in
`data/species/` plus its default subspecies in `data/subspecies/` (Milestone 2).
All eight use walking movement (0).

| Species | Speed | Skill pts | Skills | Vision | Pools (S/M/F) | Attribute | Features | Total |
|---|---|---|---|---|---|---|---|---|
| Stoneborn | 5 → 1 | 9 → 3 | 6 → 2 | 9 darkvision → 0 + 3 | 24/12/18 = 54 → 6 | +1 Physique → 1 | 12 | 28 |
| Oculon | 6 → 2 | 9 → 3 | 6 → 2 | 12 normal → 1 + 0 | 21/21/15 = 57 → 7 | +1 Talent → 1 | 12 | 28 |
| Drakeborn | 6 → 2 | 9 → 3 | 6 → 2 | 12 normal → 1 + 0 | 21/24/12 = 57 → 7 | +1 Logic → 1 | 12 | 28 |
| Spiritborn | 6 → 2 | 7 → 1 | 5 → 1 | 12 darkvision → 1 + 3 | 15/24/18 = 57 → 7 | +1 Attention → 1 | 12 | 28 |
| Sylvan | 5 → 1 | 8 → 2 | 5 → 1 | 12 scent → 1 + 3 | 18/15/24 = 57 → 7 | +1 Empathy → 1 | 12 | 28 |
| Furfoot | 7 → 3 | 7 → 1 | 6 → 2 | 12 normal → 1 + 0 | 18/18/24 = 60 → 8 | +1 Cunning → 1 | 12 | 28 |
| Orsalin | 6 → 2 | 8 → 2 | 5 → 1 | 9 scent → 0 + 3 | 24/12/18 = 54 → 6 | +1 Grit → 2 | 12 | 28 |
| Human | 6 → 2 | 10 → 4 | 7 → 3 | 12 normal → 1 + 0 | 21/18/21 = 60 → 8 | +1 Alacrity → 2 | 8 | 28 |

Features are scored from their own values once any are entered; until a species has a
feature, its budget (`feature_points`) stands in: 12 for every species but Human's 8. Size (Small, Medium, Large) scores 0.

Subspecies ideas the scorer should also total correctly once they're written
(both are on Milestone 2's to-do list):
- **Drakeborn, winged:** walking movement (0), with a feature granting full-speed
  limited flight (4) inside its 12 feature points. Still 28, and the same total
  as charging movement 4 directly.
- **Oculon, swindler:** Mana 15 / Faith 21 in place of Mana 21 / Faith 15. Still 28.

None of the eight lines exercises rounding (every pool total divides by 3 and
every vision range is 9 or 12), so the tests also need made-up cases: vision 10
scores 1, a pool total of 55 scores 7, and a pool of 11 is an error.

## Records that get scored
- **Species** (`species.`) and **subspecies** (`subspecies.`): from Milestone 2.
  Every subspecies, the default included, is scored on its species stub and
  its subspecies stub together, and the listing scores each one.
- **Feature** (`feature.`): from Milestone 2. Its value (`points`) is typed in by hand,
  with its name and description (Matt, 2026-12-24); the size it had before is gone.
  A species or class lists its features by ID.
- **Power** (`power.`) and **Class** (`class.`): from Milestone 2. Their rates
  still need to be set (see open questions).

Each score shows how it was reached, line by line (speed 6 → 2, skill points 9 → 3, …),
so a total is never a mystery number.

## Editors
One editor each for species, features, powers and classes, built the way the
format editor is: a form generated from the record type's schema, saved back to
that record's YAML file, changing only the lines involved.

- **Live score:** the record's total and its line-by-line breakdown update as you
  type, next to the target of 28.
- **Species layout:** the form follows the template: the species stub, then its
  default subspecies shaded (another subspecies replaces it), then the list of
  its subspecies.
- **Links:** fields that point at other records (a species' features, a class's
  powers) are dropdowns of existing IDs.
- **Checks as you type:** the same check the command line runs.
- **Rates editor:** the valuation file gets a form too. Changing a rate shows how
  every species' total moves before saving.

These forms are the start of the editor's data side in SPEC.md, so they should
be written to grow into it rather than be thrown away.

## Output
- A `score` command: lists every scored record with its total and breakdown, and
  flags any more than the tolerance away from the target.
- The editors above, as local web pages like the format editor.
- The check also confirms every scored record can be scored (no field the rates
  don't cover, no rate pointing at a missing field).

## Done when
`score` lists all eight core species at 28 with the breakdowns above. Changing the
speed rate in the valuation file (in its editor or by hand) changes every
species' total in the listing, and editing a species' speed in its editor
updates its total live before saving.

## Settled since 2026-12-20
- Rounding: always up.
- Size: unscored, a neutral basket of tradeoffs (for example a damage bonus against a dodge penalty).
- Feature weights: small 2, mid 4, large 6 (in place of minor 1, moderate 2, major 3).
  Replaced 2026-12-24: each feature's value is typed in by hand, usually 1, 2, 4 or 6, and the
  tool only adds them up ("maybe eventually I'll figure out how that can work reliably", Matt).
  Above 6 for one feature is a warning sign, not an error (Matt, 2026-12-23).
- Target: 28 (in place of about 21).

## Slices and status
1. **Built 2026-12-24: scores and the species, subspecies and feature editors.**
   - `data/valuations/core.yaml` with its schema; `Scorer` scores every subspecies on its species
     stub and its own stub, line by line, and can score values not yet saved. `domainsrc score`
     lists all eight core species at 28 with the breakdowns above.
   - The check: a pool under 12 is an error; a total off the target by more than 1, or a feature
     worth more than 6, is a warning; a feature total that doesn't match the budget is information.
   - The editor window's **Records** tab (/records): species stub, then the subspecies shaded,
     each with its features (name, value, description), saved field by field, changing only that
     line. Features can be added, reordered, moved between species and subspecies, and deleted;
     **New subspecies** starts from the default's values. The score panel follows the draft as
     you type and marks the lines that moved.
   - Test case: Spiritborn's five features from the craft notes (still 28). The other seven are
     Matt's to enter.
   - Not checked on a real screen yet (built where no window can open); the requests and the
     page's script were driven headless.
2. **Built 2026-12-24: links in feature descriptions.** Matt's Stonehide example (2026-12-24)
   links every rules word to a record, because he swaps words and a linked symbol keeps them
   consistent ("the symbol will force consistency"):
   > @{cooldown.encounter}, after damage has been decided against you, reduce that damage by
   > your @{domain.body}. If the attack was a melee attack, the reduced damage is reflected back
   > to the attacker as @{property.armor-piercing} @{damage.blunt} damage. Reflected damage can
   > be canceled with a successful @{difficulty.average} difficulty @{skill.endurance} check.
   - New record types, each a glossary entry that can carry a symbol later: `cooldown.`,
     `property.`, `damage.` (belongs to a domain and draws in its color), `difficulty.` and
     `skill.` (a domain and a category). Placeholder entries for Stonehide: once per encounter,
     armor-piercing, blunt (Body), average. Skills: Endurance (Body), Focus (Mind) and Poise
     (Ego), category resilience; they're skills with uses beyond defense, and Resilience is the
     set (Matt, 2026-12-24).
   - Names are kept as they read mid-sentence (lowercase unless a proper name); a link that
     starts a sentence is capitalized when drawn, and so is a glossary headword.
   - Links are written `@[...]`; one typed with curly braces, `@{...}`, is saved as `@[...]`,
     since `{...}` on its own inserts a value.
   - The Records tab's description box: typing @ opens a picker of records to link, and the
     description is drawn under the box with its symbols as you type, a link to nothing in red.
   - Stonehide itself is Matt's to enter; the tests use his example on a copy.
   - **Section links** (Matt, 2026-12-24): a link in his own words to an entry in a section, typed
     `@{advice.near-stone}near stone{}` and saved as `@[advice.near-stone|near stone]`. The first
     part is the section's own short ID (the last part of its full ID, wherever its chapter is),
     the second the entry's ID inside it (a block's ID without its kind, `h.near-stone`), so entry
     names only need to be unique within their section. It draws as plain linked words. Written
     before its target, it's a warning, not an error, and draws as a pending link (dashed orange
     underline and a small arrow). A glossary link to nothing is still an error, drawn red. Ties
     into the margin references planned in docs/LATER.md.
   - **The glossary is Matt's to build** (2026-12-24: "if there is a symbol editor/database then
     i could build a glossary myself"). The Records tab lists the glossary's branches (every
     record type that can carry a symbol) under the species. In a branch he adds an entry by
     name (plus whatever the branch requires, like a skill's domain), and edits each entry's
     name, domain, symbol (from symbols/, or a new SVG added there), colors, style and glossary
     text, with a link to it drawn as he goes. An entry can be deleted only when nothing links
     to it. **New branch** makes a new type himself: a schema with a name, an optional domain,
     a symbol, colors, a style and glossary text. Bonuses was made this way, with DNA for his
     Stoneblood text ("add +4 @{bonus.dna}"). After Matt's first run (2026-12-24: the two prompts for
     a branch's name and heading got mixed up, and "New branch…" showed an escape code), a new
     branch is made in a small form that shows how its links will read, a branch's heading can
     be retyped at its top, and a branch made in the tab can be deleted once it's empty. After his second run (2026-12-24): a feature's preview
     shows its name as a heading over the drawn description; features being written stay open
     (kept in the window's storage) when another one is added or the page redraws, where before
     adding one threw the others away; and a glossary entry with a domain draws in that domain's
     color even without a symbol, the swatch in its form showing the domain's color unless the
     entry has a color of its own.
3. **Built 2026-12-28: the layout builder, on species** (Matt, 2026-12-28: a builder for the whole
   entry instead of previews beside the settings, the prototype for every later record editor). One
   layout per record type (species, subspecies, feature to start), edited in the Records tab with the
   first record as its example; the record's fields moved to the side panel, with the score at its top;
   the middle draws the species' whole entry as it prints, over the markup it comes from, which can be
   adjusted for one record and reverted to the layout. Species and subspecies have a `description`
   field (markup) for their lead-in prose and blurb, empty until written. `@@entry[...]` draws an entry
   in the book. See Record layouts in docs/SPEC.md.
4. **Built 2026-12-28: the background editor.** Establishing a background, a player picks one Origin
   (where they come from) and one History (what they've lived through); any Origin fits any History
   (Matt, 2026-12-27). Both are record types in the ruleset (`schemas/origin.yaml`,
   `schemas/history.yaml`), built like species: a layout each, ending in "Questions for your DM",
   features of their own, and a score against their own budget (Origins 10, Histories 8, in
   `data/valuations/core.yaml` under `origin:` and `history:`), since only Origins balance against
   Origins and Histories against Histories.
   - Origin rates: Common and Ancestral at rank 1 free (a primal Origin drops Common for a point
     back); a granted language costs its rank (1); each language point 1; an exclusive language on
     the list (Silandra) 1; a list open to a kind of language 1, to any language 2; the +1 to one of
     two attributes 4; an important contact 1; features as priced.
   - History rates: four skill points and four skills on the list free, each point more 1 and every
     two skills more 1 (the languages known are always on the list, uncounted); an exclusive
     language on it 1; money 1d10 + 20 free, then 1 per step of dice (2d4, 2d6, 2d8, 2d10, × 10);
     a Brutal weapon or heavy armor 2, never both; features as priced.
   - A grant of skill points is points, a short list, and for languages only, whether it's open
     beyond the list (Matt's skill grant shape).
   - The Records tab's list has a selector at its top (Species, Origins, Histories); an Origin or
     History shows its entry over its markup and its fields, features and score in the side panel.
     A list field is a set of ticks. **New…** makes one from the values of the one open.
   - Entered: the ten Origins and the Sailor and Soldier drafts from the design notes; placeholder
     skills and languages for the ones they name that weren't written yet.
   - The editor reopens on the screen it was closed on: the tab, the picked item, the Format tab's
     pick and the Records tab's record and type.
5. **Rates editor:** a form for `data/valuations/core.yaml` that shows every species' total
   moving before the change is saved.
6. **New species:** making a species stub and its default subspecies from the tab (the eight
   exist, so this waits until a ninth is wanted).
7. **Powers and classes:** once their rates are set (open questions below).

## Open questions
- Rates for powers and classes.
- Whether a class's score includes its powers' scores or is tracked beside them.
- Feature costs may still change (Matt, 2026-12-21).
