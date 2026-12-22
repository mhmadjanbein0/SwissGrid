# Architecture (SwissGrid 2.2)

Version 1 was called *Chess Tournament Manager*. Since version 2.1 every project and
namespace uses the SwissGrid name (`SwissGrid.*`), like the window, the exe
(`SwissGrid.exe`) and the data folder.

## 1. Projects and layers

```mermaid
flowchart LR
    WPF["SwissGrid.WPF<br/>(net8.0-windows)<br/>Views + ViewModels<br/>SwissGrid.exe"]
    INF["SwissGrid.Infrastructure<br/>(net8.0)<br/>JSON persistence"]
    CORE["SwissGrid.Core<br/>(net8.0)<br/>Models, rules, pairing,<br/>tie-breaks, statistics"]
    TST["SwissGrid.Tests<br/>(net8.0, xUnit)"]
    WPF --> CORE
    WPF --> INF
    INF --> CORE
    TST --> CORE
    TST --> INF
```

| Layer | Project / folder | Responsibility | Must NOT |
|---|---|---|---|
| Models / Domain | `Core/Models`, `Core/Enums`, `Core/Exceptions` | Tournament, players, rounds, matches and results. Protects its own state and rules. | Know about WPF, files or JSON |
| Business logic | `Core/Pairing`, `Core/Standings`, `Core/Statistics`, `Core/Services` | Swiss pairing, colour allocation, scoring, the five tie-breaks (`TieBreaks`), tournament statistics, round generation | Know about WPF or storage |
| Storage contract | `Core/Interfaces/ITournamentLibrary`, `ITournamentRepository` | Contracts for the list of stored tournaments and for one tournament file | Depend on any implementation |
| Storage | `Infrastructure/Persistence` | Mapping to DTOs, JSON with `System.Text.Json`, one file per tournament (`JsonTournamentLibrary`), safe writes, validation on load | Contain tournament rules (it calls `Tournament.Restore`) |
| Export | `Infrastructure/Export` | PDF (`PdfExporter`), Excel (`ExcelExporter`), FIDE TRF (`TrfExporter`) files built from the tournament and its standings | Change the tournament |
| ViewModels | `WPF/ViewModels`, `WPF/Services` | Screen state, commands, navigation, confirmations, auto-save, printing (`PrintService`), name and logo (`AppBranding`) | Contain pairing or scoring algorithms |
| Views | `WPF/Views`, `WPF/Resources`, `WPF/Assets` | XAML layout, one shared style sheet (`Styles.xaml`), the logo | Contain business logic (code-behind is only `InitializeComponent`, plus the window-closing hook and the keyboard shortcuts of the results table) |

**Target framework.** The application targets `net8.0-windows`. The development machine had only the .NET 10 SDK, plus the .NET 8 runtime, and
that SDK builds .NET 8 projects. Core and Infrastructure target plain `net8.0`, so the
business logic and the tests do not depend on Windows.

**Packages.** Storage uses `System.Text.Json`, which is part of .NET. Since 2.2 the
exports use two packages in Infrastructure: `QuestPDF` (PDF, Community license) and
`ClosedXML` (Excel, MIT). The test project uses xUnit, `xunit.runner.visualstudio` and
`Microsoft.NET.Test.Sdk`.

## 2. Composition root

`App.OnStartup` (`WPF/App.xaml.cs`) is the only place that chooses the concrete classes:

```csharp
// One JSON file per tournament in %LOCALAPPDATA%\SwissGrid\Tournaments.
// "SwissGrid.exe --data <folder>" uses another folder; otherwise the tournament saved by
// 2.1 (and by version 1) is copied into the library on the first start.
var library = new JsonTournamentLibrary(libraryFolder, SendToRecycleBin);
library.ImportOldFiles(JsonTournamentRepository.DefaultFilePath, JsonTournamentRepository.LegacyFilePath);

PairingStrategy pairingStrategy = new SwissPairingStrategy();
var tournamentService = new TournamentService(pairingStrategy);
var session = new TournamentSession(library, path => new JsonTournamentRepository(path), settings,
                                    tournamentService, new StandingsCalculator());
session.OpenLast();
var mainViewModel = new MainViewModel(session, new DialogService());
```

To replace JSON with SQL later, you would write `SqlTournamentLibrary : ITournamentLibrary`
and change one line here. The tournament rules would not change.

## 3. MVVM structure

- `MainWindow` shows a white sidebar (logo, menu with icons, Save button, Lebanese
  University credit, version), a header (tournament name, details with icons, status chip),
  a status bar and a `ContentControl` bound to `MainViewModel.CurrentPage`. Implicit `DataTemplate`s map each page view model to its
  `UserControl`.
- Every page view model derives from `PageViewModel`, which derives from `ViewModelBase`
  (`INotifyPropertyChanged`). Each page states its `Title`, its `Kind` and whether it
  `IsAvailable` in the current state. For example, Final Results is available only when
  the tournament is completed.
- Buttons bind to `RelayCommand` (`ICommand`), and each command's `CanExecute` follows the
  tournament state. For example, *Generate next round* is enabled only when
  `Tournament.CanGenerateNextRound` is true.
- `TournamentSession` holds the single open tournament. Every page shares it, and it raises
  `TournamentChanged`, which makes all pages refresh.
- `IDialogService` and `DialogService` wrap `MessageBox` and the file dialogs, so the view
  models never create windows.
- Subtitles under the page titles are lists of `MetaItem(Icon, Text)` drawn by one shared
  style (`MetaRow`), so every page looks the same. Round selectors are lists of `RoundTab`.
- All colours come from the logo (navy `#1C2C4C`, red `#D8242C`) and are defined once at the
  top of `Styles.xaml`.

| Screen | View | ViewModel |
|---|---|---|
| Home / Tournament Setup | `HomeView` | `HomeViewModel` |
| Tournament Details | `TournamentDetailsView` | `TournamentDetailsViewModel` |
| Player Registration | `PlayersView` | `PlayersViewModel` |
| Tournament Dashboard | `DashboardView` | `DashboardViewModel` |
| Pairings | `PairingsView` | `PairingsViewModel` (+ `MatchRowViewModel`) |
| Enter Results | `ResultsView` | `ResultsViewModel` (+ `ResultEntryRowViewModel`) |
| Standings | `StandingsView` | `StandingsViewModel` |
| Final Results | `FinalResultsView` | `FinalResultsViewModel` |

## 4. Data flow examples

### Generating a round

```mermaid
sequenceDiagram
    actor TD as Tournament director
    participant V as DashboardView
    participant VM as DashboardViewModel
    participant S as TournamentService
    participant P as PairingStrategy (Swiss)
    participant T as Tournament
    participant R as ITournamentRepository (JSON)
    TD->>V: click "Generate next round"
    V->>VM: GenerateNextRoundCommand
    VM->>S: GenerateNextRound(tournament)
    S->>T: GetNextRoundProblem()
    S->>P: GeneratePairings(tournament)
    P->>T: GetParticipants()
    P->>P: CreatePairings(...) (polymorphic) + rule check
    P-->>S: PairingResult
    S->>T: AddRound(round) (rules checked again)
    VM->>R: Save(tournament) (auto-save)
    VM-->>V: TournamentChanged → pages refresh, navigate to Pairings
```

### Entering results

`ResultsViewModel` shows one tab per round and keeps the user's choices in
`ResultEntryRowViewModel.SelectedResult` (chosen in the list or with a key: 1, 5, 0, +, -,
*). When the user clicks *Save results*, it checks every change first. It rejects attempts
to remove a saved result. For an earlier round, or when a saved result is changed, it lists
the corrections as "old → new" and asks for confirmation. Then it calls
`Tournament.RecordResult` for each board and saves. The standings are recalculated from the
results every time, so a correction immediately updates points and tie-breaks; the
pairings of later rounds are not changed.

### Calculating the standings

`StandingsCalculator` rebuilds every player's history (`TournamentParticipant`) from the
matches, computes the tie-breaks with the static `TieBreaks` class (Buchholz Cut-1,
Buchholz, Sonneborn-Berger; an unplayed round counts as a game against an opponent with
the player's own score, FIDE 2023), then sorts by points and the tie-break chain. Direct
encounter is computed only inside a group of players still equal, and only if all of them
met each other. If first place is still shared after the tournament is completed, the
arbiter's play-off winner (`Tournament.PlayoffWinnerId`) is ranked first. The full rules
are in [pairing-and-tie-break-rules.md](pairing-and-tie-break-rules.md).

### Saving and loading

- **Save:** `TournamentMapper.ToDto` builds DTOs, which are serialised with
  `System.Text.Json` (indented, enums as text, `SchemaVersion = 3`). The JSON is written
  to `{id}.json.tmp`, and then `File.Replace` swaps it in, keeping the previous file
  as `{id}.json.bak`.
- **Load:** the file is read and deserialised (`JsonException` becomes a friendly message),
  and its `SchemaVersion` is checked. `TournamentMapper.FromDto` then calls
  `Tournament.Restore`, which replays the data through the normal domain methods: adding
  players, starting, adding rounds and completing. This means a corrupted or hand-edited
  file is rejected with a clear `TournamentStorageException`.
- **Format 1 files** (version 1) still load: the new fields (`FideId`, `JoinedRound`,
  `WithdrawnAfterRound`, `PlayoffWinnerId`) are missing, so they take their default
  values. The same goes for format 2 (2.0 and 2.1). The next save writes format 3.

## 5. Where the OOP concepts appear

| Concept | Where | Why it is useful here |
|---|---|---|
| **Encapsulation** | `Tournament` (private lists exposed as `IReadOnlyList`, private setters, state checks in every method), `Player.Update` (validation), `Match.SetResult`, `Round` (validated in its constructor) | Code outside these classes cannot put the tournament into an invalid state, for example by adding a player after the start, repeating a pairing or giving a bye a result. |
| **Inheritance** | `SwissPairingStrategy : PairingStrategy`; `PairingFailedException : TournamentRuleException : Exception`; `PageViewModel : ViewModelBase`, and each page `: PageViewModel` | Each is a real "is-a" relationship: Swiss *is a* pairing strategy, a pairing failure *is a* rule violation, and each screen *is a* page. Domain entities (Player, Match, …) have **no** artificial subclasses. |
| **Polymorphism** | `TournamentService` holds a `PairingStrategy` and calls `GeneratePairings`, which calls the **abstract** `CreatePairings` that Swiss overrides. The pages are also used through `PageViewModel` (`Refresh`, `IsAvailable`, `Icon`). | The workflow does not know which pairing system it uses. SwissGrid deliberately registers only `SwissPairingStrategy`: it is a Swiss-only program, but the design would still allow another system. |
| **Abstraction / interfaces** | `ITournamentRepository` (implemented by `JsonTournamentRepository`), `IDialogService`, the abstract `PairingStrategy` | Storage can change (for example to SQL), and the view models do not depend on concrete windows. |
| **Composition** | `Tournament` owns `Player`s and `Round`s; `Round` owns `Match`es; `TournamentSession` holds the services | This mirrors the real world: a round cannot exist outside its tournament. |
| **Template method** (design pattern) | `PairingStrategy.GeneratePairings` checks the state, calls `CreatePairings` and verifies the answer | Every future strategy is automatically protected against invalid pairings. |

## 6. Design patterns

| Pattern | Where | What it gives us |
|---|---|---|
| **Strategy** | `PairingStrategy` (abstract) and `SwissPairingStrategy`; `TournamentService` receives a `PairingStrategy` in its constructor | The workflow does not depend on the pairing system. |
| **Template Method** | `PairingStrategy.GeneratePairings` checks the tournament, calls the abstract `CreatePairings`, then checks the result | Every strategy gets the same safety checks: every player once, no rematch and no second bye (both accepted only when the tournament allows rematches). |
| **Repository** | `ITournamentLibrary` (all stored tournaments), implemented by `JsonTournamentLibrary`; `ITournamentRepository` (one file), implemented by `JsonTournamentRepository` | The rules never see files; a database can replace JSON (version 3). |
| **Data Transfer Object + Mapper** | `TournamentDto`, `PlayerDto`, … and `TournamentMapper` | The JSON format is separate from the domain classes, and loading goes through `Tournament.Restore`, which re-checks every rule. |
| **Factory Method** | `Match.CreateGame` / `Match.CreateBye`, `PairingResult.Success` / `Failure`, `Player.Restore`, `Tournament.Restore` | Objects can only be created in a valid state. |
| **Model-View-ViewModel (MVVM)** | `Views/*.xaml` + `ViewModels/*ViewModel` | The interface contains no rules, and the view models can be read and changed without touching XAML. |
| **Command** | `RelayCommand : ICommand`, used by every button | A button's action and whether it is enabled live in the view model. |
| **Observer** | `INotifyPropertyChanged` in `ViewModelBase`; the `TournamentSession.TournamentChanged` event | When the tournament changes, every page refreshes itself. |
| **Dependency Injection** (by hand) | `App.OnStartup` creates the repository, strategy and services and passes them to the constructors | One place decides the concrete classes; tests can use other ones. |

## 7. Design decisions

Version 2 changed decisions 1, 5 and 8 of version 1 and added decisions 9 to 14.

1. **Any earlier result can be corrected while the tournament runs** (changed in v2). The
   points and tie-breaks are recalculated; the later pairings are kept, as in
   Swiss-Manager, because they were correct with the information known at the time.
   Regenerating later rounds would undo games that were already played.
2. **Completing the tournament is an explicit action.** The arbiter can still correct
   results before closing the tournament, after which everything is read-only (except the
   play-off decision, decision 12).
3. **Round status is calculated** from the matches (Pending, InProgress or Completed), not stored.
4. **`TournamentParticipant` is rebuilt** from the matches whenever it is needed and is
   never saved, so it cannot disagree with the results.
5. **Duplicate policy.** Player IDs are generated (highest ID + 1) and are unique. Full names
   must be unique, ignoring case and surrounding spaces. A FIDE ID is optional, but when
   given it must be unique too.
6. **Minimum players = rounds + 1** (at least 2). Without this, the default rules (no
   rematch, one bye per player) could not hold for every round. With *Allow rematches* on,
   2 players are enough: the round gets the fewest possible rematches instead. The option can
   also be switched on during the tournament, when a round has no other pairing (2.2.3).
7. **Auto-save after each change**, plus an explicit Save button. Results or details typed but
   not saved yet are never lost silently: the program asks before leaving the page or closing.
   If a save fails, the window also asks for confirmation before closing.
8. **Data location:** `%LOCALAPPDATA%\SwissGrid\Tournaments`, one `{id}.json` file per
   tournament, in a folder of the current user that is always writable. The file of 2.1 (and
   of version 1) is copied in once; `--data <folder>` uses another folder. One tournament is
   open at a time; a deleted tournament goes to the Windows Recycle Bin.
9. **Swiss only, local tournaments.** SwissGrid targets club, school and university events
   of about 20–30 players. Other pairing systems are out of scope on purpose.
10. **Fixed tie-break chain:** Buchholz Cut-1 → Buchholz → Sonneborn-Berger → Direct
    encounter → Wins. It is not configurable, so every tournament is ranked the same way
    and the arbiter has nothing to set up.
11. **Unplayed rounds** (bye, forfeit, absence) count, for the tie-breaks, as a game against
    an opponent with the player's own score (FIDE tie-break regulations 2023).
12. **One winner.** If first place is still shared after every tie-break, the arbiter
    records the winner of a play-off; this is the only change allowed after completion.
13. **Withdrawal instead of deletion after the start.** A player who leaves keeps their
    games (their opponents' tie-breaks depend on them); only a late entry who was never
    paired can be deleted.
14. **No database yet.** JSON is kept for version 2; SQL can replace it later behind
    `ITournamentLibrary` without changing the rules.
15. **Rating change is an estimate** (`Core/Ratings/RatingCalculator`): FIDE expected-score
    table with the 400-point limit, K = 40/20/10; unrated players and unplayed games are
    not rated.
16. **Colour rule:** two players who both absolutely need the same colour are not paired
    together unless no other pairing of the round exists.
