<p align="center"><img src="assets/logo.png" width="150" alt="ORTS Consist Maker Utility logo"></p>

<h1 align="center">ORTS CONSIST MAKER UTILITY</h1>

<p align="center"><b>Create, repair and manage MSTS / Open Rails consists for ORTS INDIA and Open Rails.</b><br>
Real Indian Railways rakes in seconds &middot; real pictures of your stock &middot; 3D preview &middot; activity statics &middot; platform planner<br>
<i>by Piscongentine &middot; Made in Bharat</i></p>

<p align="center">
  <a href="https://github.com/piscongentine/orts-consist-maker-utility/releases/latest/download/ORTS-Consist-Maker-Utility-Setup.exe"><img src="https://img.shields.io/badge/Download-Setup%20for%20Windows-0A8CFF?style=for-the-badge&logo=windows" alt="Download"></a>
  <a href="https://github.com/piscongentine/orts-consist-maker-utility/releases/latest"><img src="https://img.shields.io/github/v/release/piscongentine/orts-consist-maker-utility?style=for-the-badge&color=19D39A" alt="Latest release"></a>
  <a href="CHANGELOG.md"><img src="https://img.shields.io/badge/Changelog-all%20versions-7C4DFF?style=for-the-badge" alt="Changelog"></a>
</p>

![Home](docs/img/home.png)

## Download and install

1. Download **[ORTS-Consist-Maker-Utility-Setup.exe](https://github.com/piscongentine/orts-consist-maker-utility/releases/latest/download/ORTS-Consist-Maker-Utility-Setup.exe)** (latest version).
2. Run it. No admin rights needed. It checks your PC first (Windows 10/11, .NET Framework 4.8, memory, screen).
3. Start the app and choose your **TRAINS** folder (the one with `TRAINSET` and `CONSISTS`, e.g. `C:\OR\TRAINS`).

Older versions: see the [CHANGELOG](CHANGELOG.md).

## What it does

| | |
|---|---|
| **Create automatically** | Real IR formations: Rajdhani, Shatabdi, Superfast, Express (1A / 2A / 3A, Sleeper, General, SLR, pantry, EOG), LHB or ICF, one or two locos, any number of copies. |
| **Create custom / manually** | Single or double loco, coach groups in any order, or the classic unit-by-unit editor. |
| **Consist manager** | Every consist as a strip of real side pictures with IR coach numbers. Click a unit to see it in 3D and replace it. Right-click menu, drag to reorder, undo / redo, favourites, compare, coach chart PNG, export / import packs. |
| **Bulk replacer** | Swap a loco or coach across many consists at once, 7 modes, with before / after preview and backups. |
| **Consist repair** | Finds consists with missing stock and replaces each missing coach with one of the same class. |
| **Activity statics** | Edit, add and repair static consists in activities (`.act`), with backups. |
| **Platform planner** | Pick a route and path: see the shortest platforms and which consists fit. |
| **How it works** | Animated step-by-step tutorials inside the app. |

![Consist manager](docs/img/manager.png)

<table><tr>
<td><img src="docs/img/auto.png" alt="Create automatically"></td>
<td><img src="docs/img/replacer.png" alt="Bulk replacer"></td>
</tr><tr>
<td><img src="docs/img/statics.png" alt="Activity statics"></td>
<td><img src="docs/img/planner.png" alt="Platform planner"></td>
</tr></table>

![Create automatically](docs/img/auto.gif)

## Help, bugs and suggestions

- **Found a bug?** [Open an issue](https://github.com/piscongentine/orts-consist-maker-utility/issues) or press **Report a bug** in the app: it opens a GitHub issue with your app version, Windows version and the latest errors filled in.
- **Ideas and suggestions:** shwetpurwar0911@gmail.com (or **Email a suggestion** in the app).
- Settings, backups and `error.log` live in `%LOCALAPPDATA%\ORTS Consist Maker`.

## Build from source

Needs Windows 10/11 only (the .NET Framework 4.8 C# compiler is built in).

```powershell
.\build.ps1          # build\ORTS Consist Maker Utility.exe
.\build-setup.ps1    # dist\ORTS-Consist-Maker-Utility-Setup-<version>.exe (needs Inno Setup 6)
```

## Licence

See [LICENSE.txt](LICENSE.txt). &copy; 2026 Piscongentine.
