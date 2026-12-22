# Milestone 2 (planned 2026-12-21): rules data

Comes after Milestone 1 (the bs3 test chapter, built) and before Milestone 3
(valuations and record editors, docs/MILESTONE-3.md). This is SPEC.md's
original first milestone, moved here when Milestone 1 was revised, plus the
species and feature records that Milestone 3 scores. Planned only; nothing here
is built yet.

## Goal
Put real rules into the data layer: records for species, features, powers,
classes and creatures, checked against their schemas, with every reference and
roll resolved, and compiled into the JSON bundle the game and helper read.

## What the tool needs first
The schema loader takes flat fields only (id, string, text, color, int, list),
and the check doesn't follow IDs inside data fields. Species and creatures need more:

- **Nested fields:** a field of type `object` with its own `fields`, so a species
  can hold section A and section B as blocks, and a pool set or vision can be one field.
- **References in data:** a `ref` type (and a list of refs) naming the prefix it
  must point at, like `ref: feature.`. The check reports any that don't resolve.
- **Choices:** a `choice` type with its allowed values (size small, medium or
  large; vision type; movement mode), so a typo is an error rather than a new value.
- **Rolls:** the check calls Domain.Dice in place of the provisional roll pattern
  in Checker.cs. Domain.Dice lives in the game repo (postal-blowfish/domain-lib,
  `engine/Domain.Dice/`); how this repo references it is open (see below).

Each new type keeps the rule that a schema change, not a code change, adds a record type.

## Species records
One file per species in `data/species/`, following the template in the step
review Doc (Matt, 2026-12-21). Identity first, then three sections:

- **Identity:** name, headline and hype, description prose.
- **Section A, fixed for the species:** size, speed, skill points and the
  defining feature (one feature, of any size).
- **Section B, shaded; a subspecies replaces it:** attribute focus, resilience
  focus, pools, restoration focus, vision range and type, movement mode, skill
  list and two supporting features.
- **Section C:** the subspecies list, one line each. The species defaults count as
  the first subspecies.

Every species has three features, small, mid and large. Whichever size sits in A,
the other two fill B, so every subspecies of a species fills the same two slots.
Human is the exception: a large feature in A, a small one in B, and no mid feature.

```yaml
# data/species/drakeborn.yaml (shape only; field names not final)
id: species.drakeborn
name: Drakeborn
headline: ...
description: >
  ...
a:
  size: medium
  speed: 6
  skill_points: 9
  defining_feature: feature.drakeborn-breath      # large
b:
  attribute: attr.logic          # +1; Orsalin and Human name grit or alacrity instead
  pools: { stamina: 21, mana: 24, faith: 12 }
  vision: { range: 12, type: normal }
  movement: walk
  skills: [skill..., skill...]   # six skill IDs once skill records exist
  features: [feature.drakeborn-..., feature.drakeborn-...]   # small and mid
```

```yaml
# data/subspecies/drakeborn-winged.yaml (shape only)
id: subspecies.drakeborn-winged
name: Winged Drakeborn
species: species.drakeborn
summary: Trades the mid feature for full-speed limited flight.
b:
  movement: flight_limited
  features: [feature.drakeborn-...]   # the small feature only
```

Resilience and restoration focus are derived and unscored, so they aren't
stored. The step review Doc's roster ties each species' survivability +1 to its
attribute bonus's domain (Body: Vitality, Mind: Clarity, Ego: Sanity), and a Grit
or Alacrity pick follows the attribute the player picks; resilience focus likely
works the same way.

### The eight core species
These are the values the files start with. Milestone 3's scorer must total each at 28.

| Species | Size | Speed | Skill pts / skills | Vision | Stamina / Mana / Faith | Attribute | Features |
|---|---|---|---|---|---|---|---|
| Stoneborn | Medium | 5 | 9 / 6 | 9, darkvision | 24 / 12 / 18 | +1 Physique | 12 |
| Oculon | Small | 6 | 9 / 6 | 12 | 21 / 21 / 15 | +1 Talent | 12 |
| Drakeborn | Medium | 6 | 9 / 6 | 12 | 21 / 24 / 12 | +1 Logic | 12 |
| Spiritborn | Medium | 6 | 7 / 5 | 12, darkvision | 15 / 24 / 18 | +1 Attention | 12 |
| Sylvan | Medium | 5 | 8 / 5 | 12, scent | 18 / 15 / 24 | +1 Empathy | 12 |
| Furfoot | Small | 7 | 7 / 6 | 12 | 18 / 18 / 24 | +1 Cunning | 12 |
| Orsalin | Large | 6 | 8 / 5 | 9, scent | 24 / 12 / 18 | +1 Grit | 12 |
| Human | Medium | 6 | 10 / 7 | 12 | 21 / 18 / 21 | +1 Alacrity | 8 (large and small) |

Known subspecies so far:
- **Drakeborn, winged:** swaps the mid feature for full-speed limited flight.
  Drakeborn are wingless by default; breath is the large feature in A.
- **Oculon, swindler:** Mana 15 / Faith 21, a swindler rather than a trickster.

Names are placeholders, and so are all features. Skill lists stay counts until
skill records exist. Oculon is still a draft (Matt may give it native-spell
features that use Mana).

## Feature records
One file per feature in `data/features/`: name, size (small, mid or large), the
species or class it belongs to, and its rules text in the inline markup. Features
start as placeholders with a size and a one-line summary, enough for the
species files to point at and for Milestone 3 to score.

## Powers, classes and creatures
SPEC.md's original first milestone, unchanged in scope:
- **Schemas:** power, class, creature.
- **Sample data:** the Marshall and the Psion, two powers each, and one creature.
  A class record holds its domain, its role (leader, striker, controller or
  defender), bonuses and powers.
- **One chapter:** "The Marshall", using every markup form at least once,
  including `@@card[...]`, `@@statblock[...]` and `{roll:...}`.

## Output
- `check`: schemas (with the new field types), IDs, references in data and
  prose, and roll expressions through Domain.Dice.
- `build`: the HTML page with links, cards and roll buttons, plus the JSON bundle
  of every record and the prose tree.
- `notes`: patch notes between two releases, field by field, as SPEC.md shows.

## Done when
All eight species files and their placeholder features check clean; changing
Uppercut's cost in one YAML file and rebuilding updates the Marshall chapter; and
`notes` lists the change.

## Open questions
- Which feature size sits in section A for Stoneborn, Oculon, Spiritborn, Sylvan,
  Furfoot and Orsalin (Drakeborn and Human are settled: large).
- Whether a subspecies replaces section B whole or field by field. Both known
  subspecies change only part of it, so field by field is the likely answer.
- How restoration focus is derived, and whether resilience focus is the roster's survivability track.
- Whether a subspecies is its own record (as above) or a list inside its species.
- How this repo references Domain.Dice: a project reference to a sibling checkout
  of domain-lib, a git submodule, or a package. Ask Matt for the path rather than
  copying the code in.
