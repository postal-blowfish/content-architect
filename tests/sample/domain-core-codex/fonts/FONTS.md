# Domain type

The Domain design language uses three typefaces, the same ones in the app, the digital print and any
printed book, so every product reads as one suite.

| Role | Face | Used for |
|---|---|---|
| Body | Source Serif 4 (Regular, Italic, Bold) | Running text, descriptions, lore. |
| Title | Cinzel Bold | Big titles and drop caps. |
| Header | Cinzel Regular | Smaller headers and section names. |
| Rules | Source Sans 3 | Tables, power cards and anything that explains mechanics (dice results, movement costs). |

The files are the variable fonts from Google Fonts (github.com/google/fonts), renamed the way the
Google Fonts download names them. One file covers every weight. For print, the same files work in most
layout tools; if a printer asks for static fonts, fixed-weight versions come from the upstream projects
listed below.

## Credits

All three are licensed under the SIL Open Font License, Version 1.1. Each folder holds the font's own
`OFL.txt` with its copyright notice and the full license. The license allows embedding the fonts in
documents and PDFs, bundling them with the app or game, and selling either; it doesn't allow selling the
fonts on their own. "Source" is a Reserved Font Name: a modified version of Source Serif 4 or Source
Sans 3 can't be published under a name that uses it.

- **Source Serif 4** (`SourceSerif4/`): designed by Frank Grießhammer.
  Copyright 2014 The Source Serif 4 Project Authors (https://github.com/adobe-fonts/source-serif).
  Upstream: https://github.com/adobe-fonts/source-serif
- **Cinzel** (`Cinzel/`): designed by Natanael Gama.
  Copyright 2020 The Cinzel Project Authors (https://github.com/NDISCOVER/Cinzel).
  Upstream: https://github.com/googlefonts/Cinzel
- **Source Sans 3** (`SourceSans3/`): designed by Paul D. Hunt.
  Copyright 2010-2020 Adobe (http://www.adobe.com/), with Reserved Font Name 'Source'. All Rights Reserved.
  Source is a trademark of Adobe in the United States and/or other countries.
  Upstream: https://github.com/adobe-fonts/source-sans

When the app starts using these fonts, its exports need to carry this file and the three `OFL.txt` files
(add them to `include_filter` in `export_presets.cfg`).
A printed book or PDF that only uses the fonts doesn't have to credit them, but a line on the copyright
page is good practice, for example:
"Set in Source Serif 4, Cinzel and Source Sans 3, used under the SIL Open Font License 1.1."

## The editor's typing font

**Inconsolata** (`Inconsolata/`, Regular and Bold) is the monospaced font of the editor window's
text panel, the place where the typing goes (Matt's suggestion, 2026-12-23). It isn't part of the
book's design language and is never used in the products. Designed by Raph Levien.
Copyright 2006 The Inconsolata Project Authors (https://github.com/cyrealtype/Inconsolata), SIL Open
Font License 1.1 (`Inconsolata/OFL.txt`). The files are Google Fonts' static Regular and Bold.
