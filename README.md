<p align="center">
  <img src="src/SwissGrid.WPF/Assets/swissgrid.png" alt="SwissGrid logo" width="160">
</p>

<h1 align="center">SwissGrid</h1>

<p align="center">
  <strong>Swiss-system tournament manager for local chess events</strong><br>
  Run club, school, university and chess-shop tournaments from one Windows app: pair the rounds, enter results, publish the standings.
</p>

<p align="center">
  <a href="../../actions/workflows/ci.yml"><img src="https://github.com/mhmadjanbein0/SwissGrid/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="../../releases/latest"><img src="https://img.shields.io/github/v/release/mhmadjanbein0/SwissGrid?label=release" alt="Latest release"></a>
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-8.0-blue?logo=dotnet" alt=".NET 8.0"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-green" alt="License"></a>
  <img src="https://img.shields.io/badge/platform-Windows%2010%2F11-lightgrey" alt="Windows 10/11">
</p>

<p align="center">
  <a href="../../releases/latest"><b>Download SwissGrid.exe (latest release)</b></a>
</p>

<p align="center">
  By <b>Mohamad Janbein</b> and <b>Abess Haydar</b><br>
  Object-Oriented Programming project · Faculty of Engineering, Lebanese University
</p>

<p align="center">
  <img src="docs/images/standings.png" alt="SwissGrid standings with rating change and performance" width="760">
</p>

---

## Contents

1. [Features](#1-features)
2. [Screenshots](#2-screenshots)
3. [Tournament workflow](#3-tournament-workflow)
4. [Scoring, tie-breaks and ratings](#4-scoring-tie-breaks-and-ratings)
5. [Getting started](#5-getting-started)
6. [Architecture](#6-architecture)
7. [Limitations](#7-limitations)
8. [Roadmap](#8-roadmap)
9. [Authors](#9-authors)
10. [Contributing](#10-contributing)
11. [License](#11-license)

---

## 1. Features

### Tournaments
- **Tournament list:** keep every event in one place, then search, open, duplicate, export or delete it. Deleted events go to the Recycle Bin.
- **Duplicate:** copy last month's event, with the same details and players, to start the next one in seconds.
- **Event details:**
  - name, place, start and end dates, time control (classical, rapid, blitz or your own)
  - organizer, chief arbiter and deputy arbiter
- **Rules:** set the number of rounds; the *Allow rematches* option (off by default) makes very small events possible.

### Players
- **FIDE title** (GM, IM, WGM, FM, WIM, CM, WFM, WCM), shown before the name everywhere.
- Rating, FIDE ID, nationality and date of birth, with checks: unique names, unique FIDE IDs and a realistic rating range.
- **Late entries** and **withdrawals**: right-click a player to withdraw them. Their games already played still count.

### Pairing and results
- **Swiss pairing** by score groups (top half against bottom half). By default nobody meets the same opponent twice and nobody gets a second bye. With *Allow rematches* on, a round that cannot be paired otherwise gets the fewest possible rematches, and a second bye only when every player already had one. If a small event runs out of new opponents, SwissGrid offers to switch this on for the next round.
- **Colour balance:** White and Black alternate. No player gets more than two games of one colour over the other, unless no other pairing of the round exists.
- **Keyboard result entry:** `1` for 1–0, `5` for ½–½, `0` for 0–1, `+` `-` `*` for forfeits.
- Any earlier result can be **corrected** without disturbing the pairings that follow.

### Standings and ratings
- **Live standings** after every result, with five tie-breaks (Buchholz Cut-1, Buchholz, Sonneborn-Berger, direct encounter, wins).
- **Rating change (+/-)** and **performance rating** for every player, calculated with the FIDE method.
- **Crosstable**, a **final results** page and a play-off winner if first place is still shared.
- **Dashboard:**
  - players and average rating
  - games played and games left
  - White, draw and Black percentages
  - byes, forfeits and late entries

### Export and printing
| Format | What you get |
|---|---|
| **PDF** | Standings, pairings of a round or the crosstable, on clean A4 pages with the event header |
| **Excel** | The whole tournament in one workbook: standings, crosstable, one sheet per round and the players |
| **TRF** | The FIDE tournament report file (TRF-16), for rating officers and federations |
| **JSON** | A full backup of the tournament, to move it to another computer |
| **Print** | Pairings and standings sent straight to a printer |

### Storage
- **Auto-save** after every change, with safe writes and a backup copy of the previous save.
- One readable JSON file per tournament. No database or server to install.

---

## 2. Screenshots

| Tournament list | Event details |
|:---:|:---:|
| <img src="docs/images/tournaments.png" alt="Tournament list" width="400"> | <img src="docs/images/details.png" alt="Event details" width="400"> |
| **Players** | **Pairings** |
| <img src="docs/images/players.png" alt="Players with titles" width="400"> | <img src="docs/images/pairings.png" alt="Pairings" width="400"> |
| **Results** | **Dashboard** |
| <img src="docs/images/results.png" alt="Result entry" width="400"> | <img src="docs/images/dashboard.png" alt="Dashboard" width="400"> |

<p align="center">
  <img src="docs/images/export-pdf.png" alt="Standings exported to PDF" width="640"><br>
  <em>Standings exported to PDF</em>
</p>

---

## 3. Tournament workflow

```mermaid
flowchart LR
    A["Create or duplicate<br/>a tournament"] --> B["Register players"]
    B --> C["Pair round"]
    C --> D["Enter results"]
    D --> E["Live standings"]
    E --> F{"More rounds?"}
    F -- Yes --> C
    F -- No --> G["Winner, PDF / Excel / TRF"]
```

---

## 4. Scoring, tie-breaks and ratings

A win is worth 1 point, a draw ½ and a loss 0. A bye or a forfeit win is worth 1 point. Players level on points are separated in this order:

```mermaid
flowchart LR
    A["Buchholz Cut-1"] --> B["Buchholz"] --> C["Sonneborn-Berger"] --> D["Direct encounter"] --> E["Wins"] --> F["Play-off<br/>(1st place only)"]
```

For a player whose opponents finished with final scores **s₁, s₂, …, sₙ**:

| Tie-break | Definition |
|---|---|
| **Buchholz** | Sum of all opponents' final scores: `s₁ + s₂ + … + sₙ` |
| **Buchholz Cut-1** | Buchholz without the lowest opponent score: `(s₁ + … + sₙ) − min(sᵢ)` |
| **Sonneborn-Berger** | Each opponent's score weighted by the result against them: `Σ (rᵢ × sᵢ)`, where `rᵢ` is 1, ½ or 0 |

**Rating change.** The calculation follows the FIDE rating regulations:
- **Formula:** `K × (score − expected score)`.
- **Expected score:** taken from the FIDE table, with rating differences capped at 400.
- **K factor:** 40 for players under 18 rated below 2300, 20 below 2400, and 10 from 2400.
- **Not rated:** byes, forfeits and games against unrated players.
- **Performance rating:** the average opponent rating plus the FIDE `dp` value of the score.

> [!NOTE]
> For the exact rules, including byes, forfeits and colours, see [Pairing and tie-break rules](docs/pairing-and-tie-break-rules.md). The rating change is an estimate: the official change is published by FIDE or the national federation.

---

## 5. Getting started

### Option A: Download the program

1. Download `SwissGrid.exe` from the [latest release](../../releases/latest).
2. Double-click it. Nothing else needs to be installed (Windows 10 or 11, 64-bit).

> [!WARNING]
> Windows SmartScreen may flag the file because it isn't code-signed. Select **More info → Run anyway**.

Tournaments are saved in `%LOCALAPPDATA%\SwissGrid\Tournaments`, one JSON file each. **Open folder**, at the bottom of the tournament list, opens that folder. If you used version 2.1, its tournament is added to the list automatically the first time 2.2 starts.

### Option B: Build from source

**Requirements:** Windows 10 or 11 (64-bit) and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) or later. Visual Studio 2022 is optional.

| Task | Command |
|---|---|
| Build | `dotnet build SwissGrid.sln` |
| Run | `dotnet run --project src/SwissGrid.WPF` |
| Run with another data folder | `dotnet run --project src/SwissGrid.WPF -- --data <folder>` |
| Test | `dotnet test SwissGrid.sln` |
| Publish (single file) | `dotnet publish src/SwissGrid.WPF -p:PublishProfile=SingleFileExe` |

### Release pipeline

```mermaid
flowchart LR
    A["Push tag<br/>e.g. v2.2.0"] --> B["GitHub Actions<br/>runs the tests"] --> C["Release with<br/>SwissGrid.exe"]
```

---

## 6. Architecture

```mermaid
flowchart TB
    UI["WPF (MVVM)<br/>views, view models, dialogs, printing"]
    CORE["Core<br/>Tournament, Player, Round, Match<br/>Swiss pairing, standings, tie-breaks, ratings<br/>ITournamentLibrary"]
    INFRA["Infrastructure<br/>JSON tournament library<br/>PDF, Excel and TRF export"]
    FILE[("Tournaments/*.json")]

    UI -- uses --> CORE
    UI -- uses --> INFRA
    INFRA -- "implements ITournamentLibrary" --> CORE
    INFRA -- "reads / writes" --> FILE
```

The tournament rules (pairing, scoring, tie-breaks, ratings) know nothing about the interface or the files. Storage sits behind `ITournamentLibrary`, so a database can replace the JSON files without touching any rule.

### Project structure

```text
src/
  SwissGrid.Core/            Domain models, Swiss pairing, tie-breaks, standings, ratings
  SwissGrid.Infrastructure/  JSON storage; PDF (QuestPDF), Excel (ClosedXML) and TRF export
  SwissGrid.WPF/             User interface (WPF, MVVM)
tests/
  SwissGrid.Tests/           xUnit tests (pairing, colours, tie-breaks, ratings, storage, export)
docs/                        Requirements, architecture, pairing and tie-break rules
Data/                        Sample tournament file
```

### Documentation

| Document | Description |
|---|---|
| [Architecture and design patterns](docs/architecture.md) | Layered design, MVVM, OOP concepts, design patterns |
| [Pairing and tie-break rules](docs/pairing-and-tie-break-rules.md) | Swiss pairing, colours and tie-break algorithms |
| [Requirements](docs/requirements.md) | Functional and non-functional requirements |
| [Use cases](docs/use-cases.md) | Tournament use cases |
| [Use-case diagram](docs/use-case-diagram.md) | Use-case diagram |
| [Class diagram](docs/class-diagram.md) | Class diagram |

---

## 7. Limitations

> [!IMPORTANT]
> The Swiss pairing is a documented, simplified algorithm. It is **not** a certified FIDE Dutch-system implementation.

- With few players and many rounds (for example 6 players and 5 rounds), a round may have no pairing without a rematch. SwissGrid then asks whether to allow rematches, uses as few as possible and marks them on the Pairings page.
- Correcting an earlier result does not change the pairings of later rounds.
- One tournament is open at a time; the others wait in the list.
- The interface is in English only.

---

## 8. Roadmap

| Version | Status | Work |
|:---:|:---:|---|
| **2.1** | Released | Optional rematches for small events, window fixes, UI polish |
| **2.2** | Released | Tournament list, event officials and time control, player titles, rating change and performance, PDF / Excel / TRF export, colour-balance fix, sharper icon |
| **2.2.1** | Released | FIDE TRF report closer to TRF-16 (federation, round dates, "Lastname, Firstname"); no TRF while results are missing; documentation aligned |
| **2.2.2** | Released | Fix: PDF export failed in the downloaded SwissGrid.exe (missing font file) |
| **2.2.3** | Released | Small events can no longer get stuck without a pairing; a question before leaving unsaved results or details; PDF and Excel export with any player name |
| **2.2.4** | Released | Fix: numbers in the tables are no longer cut off when the window is small |
| **3.0** | Planned | SQLite database and a reusable player list (club members) |

---

## 9. Authors

| | |
|---|---|
| **Mohamad Janbein** | Faculty of Engineering, Lebanese University |
| **Abess Haydar** | Faculty of Engineering, Lebanese University |

SwissGrid started as the project of the **Object-Oriented Programming** course at the Faculty of Engineering, Lebanese University. It applies the course's ideas (classes and encapsulation, inheritance, polymorphism, interfaces, design patterns) to a real program that local chess events can use. See [Architecture and design patterns](docs/architecture.md) for where each idea is used.

---

## 10. Contributing

Contributions are welcome: please open an issue or a pull request to discuss a change before submitting code.

```bash
git checkout -b feature/your-feature
git commit -m "Add your feature"
git push origin feature/your-feature
```

---

## 11. License

Distributed under the [MIT License](LICENSE). SwissGrid uses [QuestPDF](https://www.questpdf.com/) (Community license) and [ClosedXML](https://github.com/ClosedXML/ClosedXML) (MIT).

Copyright © 2026 Mohamad Janbein and Abess Haydar.
