# content-architect

Domain Source: the whole Domain RPG, rules data and prose, in one repository. See
[docs/SPEC.md](docs/SPEC.md) for the format. [docs/MILESTONE-1.md](docs/MILESTONE-1.md) (the bs3 test chapter) is built;
[docs/MILESTONE-2.md](docs/MILESTONE-2.md) (rules data) is next, then [docs/MILESTONE-3.md](docs/MILESTONE-3.md) (valuations and record editors).

## Layout

```
data/         one YAML record per file, a folder per type (data/domains/body.yaml)
schemas/      one schema per record type (schemas/domain.yaml)
text/         book.yaml gives chapter order; each chapter is a folder of .passage files
theme.yaml    type roles (fonts, sizes) and the named style presets
fonts/        the three typefaces and their licenses
src/          Domain.Source (library) and Domain.Source.Cli (the domainsrc tool)
tests/        xUnit tests
```

## The domainsrc tool

Needs the .NET 10 SDK. From the repository root:

```
dotnet run --project src/Domain.Source.Cli -- check     # check everything; adds missing paragraph IDs
dotnet run --project src/Domain.Source.Cli -- build     # check, then write out/index.html
dotnet run --project src/Domain.Source.Cli -- format    # format editor at http://localhost:5170/
dotnet test                                             # run the tests
```

`check --no-fix` reports missing IDs without writing them. `build --out DIR` writes elsewhere.
`format --port N --no-open` picks the port and skips opening a browser.

## The format editor

`domainsrc format` defines the whole theme. It has three tabs, and a preview of the selected preset
and of the real chapter that both update as you type.

- **Presets:** create one (from the defaults for its kind, or as a copy of another), rename it,
  delete it, change any property, add a property from the list the renderer supports, or remove one.
  A rename also changes every `[name]` and `::: name` in the text. A delete lists the places the text
  still uses the preset first. `dropword`, `domain` and `cell` are built in: you can restyle them,
  but not rename or delete them, because the renderer looks them up by name.
- **Roles:** the five roles from SPEC.md, with their font, weight and print/screen sizes.
- **Fonts:** font families and the files under `fonts/` that draw them. To use a new typeface, put
  its files (and license) in `fonts/`, add a family, then point a role or preset at it. No code changes.

Property edits are drafts until **Save**. Create, rename and delete are written straight away. Every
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

The drop word is automatic: the first word of each chapter's first body paragraph. A reference
to a record with a `glyph` (like `@[domain.body]`) draws as symbol + colored word, shows the
record's summary on hover, and links to its glossary entry at the end of the page.

Every style or container named in the text must be a preset in theme.yaml; `check` reports any that aren't.
