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
