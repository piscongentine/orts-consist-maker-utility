# Changelog

All releases of **ORTS Consist Maker Utility**. Each version has its own download link.

| Version | Date | Download | Highlights |
|---|---|---|---|
| **1.0.1** | 2026-12-08 | [ORTS-Consist-Maker-Utility-Setup-1.0.1.exe](https://github.com/piscongentine/orts-consist-maker-utility/releases/download/v1.0.1/ORTS-Consist-Maker-Utility-Setup-1.0.1.exe) | Save fix, dark right-click menu, reliable error log. |
| **1.0.0 "First Rake"** | 2026-12-03 | [ORTS-Consist-Maker-Utility-Setup-1.0.0.exe](https://github.com/piscongentine/orts-consist-maker-utility/releases/download/v1.0.0/ORTS-Consist-Maker-Utility-Setup-1.0.0.exe) | First public release. |

## 1.0.1 - 2026-12-08

- Fixed: saving a consist showed an "already the logical child" error and no "Saved" message (so people saved again and got copies). The consist is saved and the message now shows.
- Fixed: the right-click menu on the strip was white text on white; it now uses the dark theme.
- Fixed: errors were sometimes not written to error.log; logging is now reliable (falls back to %TEMP% if needed).
- One page failing to refresh no longer stops the others.

## 1.0.0 "First Rake" - 2026-12-03

- Create automatically: real Indian Railways formations (Rajdhani, Shatabdi, Superfast, Express, Sleeper, General, SLR, pantry, EOG), LHB or ICF, one or two locos, any number of copies.
- Create custom and Create manually (classic unit-by-unit editor).
- Consist manager: strip with real side pictures of your stock and IR coach numbers, Ctrl+wheel zoom, multi-select, right-click menu, drag to reorder, undo / redo, 3D preview, favourites and recent, compare, coach chart PNG, export / import packs, delete warns which services use a consist.
- Bulk replacer (7 modes, before / after preview), Consist repair (missing locos and coaches), Activity statics editor (edit / add / repair, with backups), Platform planner (how long a train fits your route's platforms).
- How it works: animated step-by-step tutorials.
- Report a bug (GitHub issue with app details filled in) and Email a suggestion.
