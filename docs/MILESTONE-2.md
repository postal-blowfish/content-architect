# Milestone 2 (planned 2026-12-21, built 2026-12-22): rules data

Comes after Milestone 1 (the bs3 test chapter, built) and before Milestone 4
(valuations and record editors, docs/MILESTONE-4.md; it was Milestone 3 until the
content editor took that place on 2026-12-22). This is SPEC.md's
original first milestone, moved here when Milestone 1 was revised, plus the
species and feature records that Milestone 4 scores. Built 2026-12-22; see
Status below for what's in and what waits.

## Status (2026-12-22)
Built, with the "done when" checks below passing as tests:
- **Field types:** `ref` and `refs` (with `to:` naming the ID prefix), `choice`
  (with `values:`), `object` (with its own `fields:`), `roll` and `markup`. A ref can
  be marked `default_per_target`, which is how the check knows every species needs
  a default subspecies. Species size, vision type and movement are choices.
- **Attributes, dispositions, pools:** six `attr.` records from Matt's attribute
  grid (Body: Physique, Talent; Mind: Logic, Attention; Ego: Empathy, Cunning), two
  `disposition.` records (Grit: Physique, Logic, Empathy; Alacrity: the other three),
  and `pool.` records for Stamina, Mana and Faith. A subspecies' attribute points at
  an attribute or a disposition.
- **Derived foci:** the tool follows attribute focus → domain → `life_pool` and
  `energy_pool`. Those two domain fields are empty until Matt says which pool is
  which, so check notes them (as info) and the foci come out unset.
- **Features:** the schema, and `features` lists on species and subspecies. Check
  confirms owners agree and that a species with features keeps one in itself.
- **Classes, powers, creatures:** schemas and placeholder samples (Marshall, Psion,
  two powers each, the Ash Wolf with one power).
- **Cards and stat blocks:** `@@card` and `@@statblock` draw any record from its
  schema's field order. Chapter 3, "The Marshall", is the test chapter.
- **Bundle:** `build` writes `out/domain-source.json`.
- **Notes:** `domainsrc notes FROM [TO]` compares two git revisions.

Waiting:
- The feature budget's sum (small 2, mid 4, large 6) needs the rates in the
  valuation record, so it comes with Milestone 4.
- `@@table` needs table records; card format records (`cardformat.`) would replace
  the generic card layout.
- Skill records (skill lists are still counts) and condition records.
- The short roll names other than PHY and TAL are placeholders, and the check
  doesn't yet confirm a roll's names are attributes.

## Goal
Put real rules into the data layer: records for species, features, powers,
classes and creatures, checked against their schemas, with every reference and
roll resolved, and compiled into the JSON bundle the game and helper read.

## What the tool needs first
The schema loader takes flat fields only (id, string, text, color, int, list),
and the check doesn't follow IDs inside data fields. Species fit that as two flat
records (below). Creatures and the rest still need more:

- **References in data:** a `ref` type (and a list of refs) naming the prefix it
  must point at, like `ref: feature.`. The check reports any that don't resolve.
  A subspecies' `species` field is the first user.
- **Choices:** a `choice` type with its allowed values (size small, medium or
  large; vision type; movement mode), so a typo is an error rather than a new value.
- **Nested fields:** a field of type `object` with its own `fields`, if a
  creature's stat block needs it.
Each new type keeps the rule that a schema change, not a code change, adds a record type.

Dice are not part of this milestone. Matt isn't sure Domain Source needs to
involve dice at all (2026-12-22), so linking the game's dice engine (Domain.Dice)
isn't planned. Roll fields stay text, checked by the provisional roll pattern
already in Checker.cs.

## Species and subspecies records (stubs in place)
Matt's template (step review Doc, 2026-12-21) splits a species into an immutable
part and a replaceable part. The data keeps that split as two records (Matt,
2026-12-22), so no record needs sections inside it:

- **Species stub** (`species.`, `data/species/`, schema `schemas/species.yaml`):
  the immutable part. Name, summary, size, speed, skill points and the feature budget.
- **Subspecies stub** (`subspecies.`, `data/subspecies/`, schema
  `schemas/subspecies.yaml`): the replaceable part. Attribute focus, pools,
  vision range and type, movement mode and the skill list. Every species has a
  default subspecies holding its standard values, with the species' own slug
  (`subspecies.stoneborn` for `species.stoneborn`). Each subspecies stub holds its
  full set of values, so nothing is merged.
- **The subspecies list** (section C in the template) is every subspecies record
  that names the species.

Every subspecies, the default included, is scored on its species stub and its
subspecies stub together (Matt, 2026-12-22).

Features follow a budget, not a placement rule: a species has so many points for
features (small 2, mid 4, large 6), and at least one feature sits in the species
stub. The rest go in the subspecies. Every species' budget is 12 but Human's,
which is 8 (large and small, no mid). Features will be designed with this in
mind; until then the species stub carries only `feature_points`.

Resilience and restoration focus are derived and unscored, so they aren't
stored. Both point at resource pools of one domain (Matt, 2026-12-22): take the
parent domain of the subspecies' attribute focus; resilience focus is that
domain's life resource pool, and restoration focus is its energy resource pool.
A Grit or Alacrity pick follows the attribute the player picks.

Attribute records (`attr.`) name their domain, and each domain record has a
`life_pool` and an `energy_pool` field, so the tool can follow attribute focus →
domain → pools. The pool fields stay empty until Matt decides (open questions).

```yaml
# data/species/drakeborn.yaml
id: species.drakeborn
name: Drakeborn
summary: Dragon-blooded folk, wingless by default, with a breath attack. Placeholder summary.
size: medium
speed: 6
skill_points: 9
feature_points: 12
```

```yaml
# data/subspecies/drakeborn.yaml (the default subspecies)
id: subspecies.drakeborn
name: Drakeborn
species: species.drakeborn
summary: The standard Drakeborn.
attribute: attr.logic
stamina: 21
mana: 24
faith: 12
vision_range: 12
vision_type: normal
movement: walk
skills: 6
```

### The eight core species
All eight species stubs and their default subspecies are in the repo with these
values. Milestone 4's scorer must total each pair at 28.

| Species | Size | Speed | Skill pts / skills | Vision | Stamina / Mana / Faith | Attribute | Feature budget |
|---|---|---|---|---|---|---|---|
| Stoneborn | Medium | 5 | 9 / 6 | 9, darkvision | 24 / 12 / 18 | +1 Physique | 12 |
| Oculon | Small | 6 | 9 / 6 | 12 | 21 / 21 / 15 | +1 Talent | 12 |
| Drakeborn | Medium | 6 | 9 / 6 | 12 | 21 / 24 / 12 | +1 Logic | 12 |
| Spiritborn | Medium | 6 | 7 / 5 | 12, darkvision | 15 / 24 / 18 | +1 Attention | 12 |
| Sylvan | Medium | 5 | 8 / 5 | 12, scent | 18 / 15 / 24 | +1 Empathy | 12 |
| Furfoot | Small | 7 | 7 / 6 | 12 | 18 / 18 / 24 | +1 Cunning | 12 |
| Orsalin | Large | 6 | 8 / 5 | 9, scent | 24 / 12 / 18 | +1 Grit | 12 |
| Human | Medium | 6 | 10 / 7 | 12 | 21 / 18 / 21 | +1 Alacrity | 8 |

Subspecies ideas (a to-do list, not stubs yet):
- [ ] **Drakeborn, winged:** keeps walking movement and gets full-speed limited
  flight from one of its features, worth 4 (see movement below).
- [ ] **Oculon, swindler:** Mana 15 / Faith 21, a swindler rather than a trickster.

A movement mode can come two ways (Matt, 2026-12-22). A subspecies that selects
a mode directly pays the movement rate for it. A mode a feature grants costs
nothing as movement; the feature carries the cost. Winged Drakeborn is walk (0)
plus a feature granting full-speed limited flight (4), the same total as
charging movement 4 with no feature.

Names and summaries are placeholders, and so are all features. Skill lists stay
counts until skill records exist. Oculon is still a draft (Matt may give it
native-spell features that use Mana).

## Feature records
One file per feature in `data/features/`: name, size (small, mid or large), the
species, subspecies or class it belongs to, and its rules text in the inline
markup. When they exist, the species and subspecies stubs list their features by
ID, and the check confirms each species spends its budget with at least one
feature in the species stub.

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
  prose, roll expressions against the provisional pattern, and every species
  having a default subspecies.
- `build`: the HTML page with links, cards and roll buttons, plus the JSON bundle
  of every record and the prose tree.
- `notes`: patch notes between two releases, field by field, as SPEC.md shows.

## Done when
The species and subspecies stubs check clean, with every subspecies' species resolving; changing
Uppercut's cost in one YAML file and rebuilding updates the Marshall chapter; and
`notes` lists the change.

## Open questions
- Which pool is each domain's life pool and which its energy pool (the domain
  records don't say yet). Matt's December notes call effects on Vitality, Clarity
  and Sanity "healing" and effects on Stamina, Mana and Faith "restoration", which
  points to Stamina, Mana and Faith as the energy pools and Vitality, Clarity and
  Sanity as the life pools. If that's right, those three become pool records too.
- Whether the attribute short names (LOG, ATT, EMP, CUN) are the ones to use.
