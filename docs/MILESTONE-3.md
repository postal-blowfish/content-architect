# Milestone 3 (planned 2026-12-20): valuations and record editors

Comes after Milestone 2, the rules data milestone (powers, classes, creatures,
rolls, patch notes). Planned only; nothing here is built yet.

## Goal
Score every species, feature, power and class against one set of rates kept in
data, and edit those records in forms that show the score live. Balancing a
species becomes a data edit like any other: change a rate and everything is
rescored at once, the same way changing a preset restyles every sidebar.

## The valuation file
One record, `valuation.core`, in `data/valuations/core.yaml`, holds every scoring
rate. Nothing about scoring lives in code.

- **Counting up from zero:** every score starts at 0 and only adds, so every
  total is positive and two species can be lined up side by side. There is no
  zero baseline with negative values.
- **One place:** a species, feature, power or class never stores its own score.
  The tool works it out from the record's fields and the rates.

Draft rates for species (provisional, from the 2026-12-20 scorecard):

| What | Rate |
|---|---|
| Speed | 1 point per 2 cells (speed 6 scores 3) |
| Skill points | 1 point per 3 (9 skill points score 3) |
| Pool total | 1 point per 6 (54 scores 9) |
| Attribute bonus | fixed +1 scores 1; a Grit or Alacrity pick scores 2 |
| Survivability +1 | 1 |
| Features | minor 1, moderate 2, major 3 |
| Size | scored by what it brings, so every size can come out equal |

A species with all defaults scores 17; the working target is about 21.

```yaml
# data/valuations/core.yaml (shape only; field names not final)
id: valuation.core
species:
  speed:          { points: 1, per: 2 }
  skill_points:   { points: 1, per: 3 }
  pool_total:     { points: 1, per: 6 }
  attribute_bonus:
    fixed: 1
    grit_or_alacrity: 2
  survivability:  { points: 1, per: 1 }
  size: by-what-it-brings
feature:
  minor: 1
  moderate: 2
  major: 3
```

Scores are a design-time balancing aid worked out by the tool, not a rules
formula the game rolls or calculates in play, so "1 per 2" here doesn't break
the additive-math rule for rules formulas.

## Records that get scored
- **Species** (`species.`): already in SPEC.md's record types.
- **Feature** (`feature.`): a new record type, with a weight of minor, moderate
  or major. A species or class lists its features by ID.
- **Power** (`power.`) and **Class** (`class.`): from Milestone 2. Their rates
  still need to be set (see open questions).

Each score shows how it was reached, line by line (speed 6 → 3, skill points 9 → 3, …),
so a total is never a mystery number.

## Editors
One editor each for species, features, powers and classes, built the way the
format editor is: a form generated from the record type's schema, saved back to
that record's YAML file, changing only the lines involved.

- **Live score:** the record's total and its line-by-line breakdown update as you
  type, next to the target where one is set.
- **Links:** fields that point at other records (a species' features, a class's
  powers) are dropdowns of existing IDs.
- **Checks as you type:** the same check the command line runs.
- **Rates editor:** the valuation file gets a form too. Changing a rate shows how
  every species' total moves before saving.

These forms are the start of the editor's data side in SPEC.md, so they should
be written to grow into it rather than be thrown away.

## Output
- A `score` command: lists every scored record with its total and breakdown, and
  flags any that miss their target.
- The editors above, as local web pages like the format editor.
- The check also confirms every scored record can be scored (no field the rates
  don't cover, no rate pointing at a missing field).

## Done when
Changing the speed rate in the valuation file (in its editor or by hand) changes
every species' total in the `score` listing, and editing a species' speed in its
editor updates its total live before saving.

## Open questions
- Rounding when a value doesn't divide evenly (speed 5 at 1 per 2).
- Rates for powers and classes.
- How size is scored: a fixed value per size, or the sum of what each size grants.
- Whether a class's score includes its powers' scores or is tracked beside them.
