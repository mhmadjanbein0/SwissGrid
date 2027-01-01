# Class diagram (SwissGrid 2.2)

The diagrams below match the code in `src/`. Diagram 1 shows the domain and business
logic (Core), diagram 2 the storage layer, and diagram 3 the WPF view models.
What was added in 2.0, 2.1 and 2.2 is listed in the tables at the end.
Constants, some helper methods and the XAML views are left out to keep the diagrams
readable.

Notation: `+` public, `-` private, `#` protected, `~` internal, `$` static, `*` abstract.

## 1. Core: domain, pairing, standings, services

```mermaid
classDiagram
    direction TB

    class TournamentStatus {
        <<enumeration>>
        Setup
        InProgress
        Completed
    }
    class RoundStatus {
        <<enumeration>>
        Pending
        InProgress
        Completed
    }
    class MatchResult {
        <<enumeration>>
        None
        WhiteWin
        Draw
        BlackWin
        Bye
        WhiteForfeitWin
        BlackForfeitWin
        DoubleForfeit
    }
    class PieceColor {
        <<enumeration>>
        White
        Black
    }

    class Tournament {
        -List~Player~ _players
        -List~Round~ _rounds
        +Guid Id
        +string Name
        +string? Location
        +DateTime StartDate
        +int NumberOfRounds
        +TournamentInfo Info
        +bool AllowRematches
        +bool RematchesEnabledDuringPlay
        +TournamentStatus Status
        +IReadOnlyList~Player~ Players
        +IReadOnlyList~Round~ Rounds
        +Round? CurrentRound
        +int MinimumPlayers
        +bool IsSetup
        +int? PlayoffWinnerId
        +bool CanAddLateEntry
        +bool CanAddPlayers
        +bool CanGenerateNextRound
        +bool CanComplete
        +int NextRoundNumber
        +Tournament(name, location, startDate, numberOfRounds, allowRematches)
        +UpdateDetails(name, location, startDate, numberOfRounds, allowRematches) void
        +UpdateInfo(info) void
        +CreateCopy(name) Tournament
        +AddPlayer(fullName, rating, nationality, dateOfBirth, fideId, title) Player
        +UpdatePlayer(playerId, fullName, rating, nationality, dateOfBirth, fideId, title) void
        +RemovePlayer(playerId) void
        +WithdrawPlayer(playerId) void
        +ReinstatePlayer(playerId) void
        +GetPlayer(playerId) Player
        +GetActivePlayers(roundNumber) IReadOnlyList~Player~
        +GetStartProblems() IReadOnlyList~string~
        +Start() void
        +GetNextRoundProblem() string?
        +AddRound(round) void
        +RecordResult(roundNumber, boardNumber, result) void
        +GetRound(roundNumber) Round
        +GetCompleteProblem() string?
        +Complete() void
        +SetPlayoffWinner(playerId) void
        +GetParticipants() IReadOnlyList~TournamentParticipant~
        +IsRematch(match) bool
        +IsSecondBye(match) bool
        +Restore(...)$ Tournament
        -EnsureSetup(what) void
        -EnsureNotCompleted(what) void
        -EnsureNameIsUnique(fullName, ignorePlayerId) void
        -EnsureFideIdIsUnique(fideId, ignorePlayerId) void
        -ValidateRoundAgainstHistory(round) void
    }

    class Player {
        +int Id
        +string FullName
        +int Rating
        +string? Nationality
        +DateTime? DateOfBirth
        +long? FideId
        +PlayerTitle Title
        +string DisplayName
        +int JoinedRound
        +int? WithdrawnAfterRound
        +bool IsWithdrawn
        +Player(id, fullName, rating, nationality, dateOfBirth, fideId, title)
        +Update(fullName, rating, nationality, dateOfBirth, fideId, title) void
        +IsActiveIn(roundNumber) bool
        +TryParseFideId(text, out fideId)$ bool
        +Restore(...)$ Player
        ~SetJoinedRound(roundNumber) void
        ~SetWithdrawnAfterRound(roundNumber) void
    }

    class Round {
        -List~Match~ _matches
        +int Number
        +DateTime CreatedAt
        +IReadOnlyList~Match~ Matches
        +RoundStatus Status
        +bool IsComplete
        +int MissingResultCount
        +Match? ByeMatch
        +Round(number, matches, createdAt)
        +GetMatch(boardNumber) Match
        +GetPlayerIds() IEnumerable~int~
    }

    class Match {
        +string Id
        +int RoundNumber
        +int BoardNumber
        +int WhitePlayerId
        +int? BlackPlayerId
        +MatchResult Result
        +bool IsBye
        +bool HasResult
        +bool IsPlayed
        +bool IsForfeit
        +string ResultText
        +IReadOnlyList~MatchResult~ GameResults$
        +CreateGame(round, board, whiteId, blackId)$ Match
        +CreateBye(round, board, playerId)$ Match
        +SetResult(result) void
        +Involves(playerId) bool
        +GetOpponentId(playerId) int?
        +GetPointsFor(playerId) decimal
        +IsForfeitWinFor(playerId) bool
        +IsPlayedWinFor(playerId) bool
        +ResultToText(result)$ string
    }

    class TournamentParticipant {
        -List~int~ _opponentIds
        -List~PieceColor~ _colorHistory
        +Player Player
        +int PlayerId
        +decimal Points
        +IReadOnlyList~int~ OpponentIds
        +IReadOnlyList~PieceColor~ ColorHistory
        +bool HasReceivedBye
        +bool HasForfeitWin
        +bool CanReceiveBye
        +IReadOnlyList~PlayedGame~ PlayedGames
        +int RoundsWithBoard
        +int PendingGames
        +decimal UnplayedPoints
        +int Wins
        +int ColorBalance
        +int ByeCount
        +HasPlayed(opponentId) bool
        +TimesPlayed(opponentId) int
        +LastColorAgainst(opponentId) PieceColor?
        ~AddMatch(match) void
    }

    class PlayedGame {
        <<record>>
        +int RoundNumber
        +int OpponentId
        +decimal Points
    }

    class PairingStrategy {
        <<abstract>>
        +string Name*
        +GeneratePairings(tournament) PairingResult
        #CreatePairings(participants, roundNumber, allowRematches)* PairingResult
        -FindRuleViolation(pairings, participants, allowRematches)$ string?
    }

    class SwissPairingStrategy {
        +int MaxSearchSteps$
        +string Name
        #CreatePairings(participants, roundNumber, allowRematches) PairingResult
        +RankForPairing(participants)$ List~TournamentParticipant~
        -BuildBoards(pairs, byePlayer)$ List~BoardPairing~
    }

    class PairingSearch {
        <<private nested>>
        -int _steps
        -int _rematchBudget
        -bool _avoidColorClash
        +PairingSearch(rematchBudget, avoidColorClash)
        +FindPairs(ranked) List?
        -TryPair(unpaired, result) bool
        -OrderCandidates(top, unpaired)$ IEnumerable
    }

    class ColorAllocator {
        <<static>>
        +GetPreference(participant)$ ColorPreference
        +GetConflictLevel(a, b)$ int
        +AssignColors(higher, lower, boardIndex)$ BoardPairing
    }

    class ColorPreference {
        <<record>>
        +PieceColor? Color
        +PreferenceStrength Strength
    }

    class PreferenceStrength {
        <<enumeration>>
        None
        Mild
        Strong
        Absolute
    }

    class BoardPairing {
        <<record>>
        +int WhitePlayerId
        +int? BlackPlayerId
        +bool IsBye
    }

    class PairingResult {
        +bool IsSuccess
        +IReadOnlyList~BoardPairing~ Pairings
        +string? ErrorMessage
        +Success(pairings)$ PairingResult
        +Failure(message)$ PairingResult
    }

    class TournamentService {
        +PairingStrategy PairingStrategy
        +TournamentService(pairingStrategy)
        +GenerateNextRound(tournament) Round
    }

    class StandingsCalculator {
        +Calculate(tournament) IReadOnlyList~StandingEntry~
        +GetWinners(tournament) IReadOnlyList~StandingEntry~
        +GetTiedForFirst(tournament) IReadOnlyList~int~
        -BuildRows(tournament)$ List~Row~
        -Compare(a, b)$ int
    }

    class TieBreaks {
        <<static>>
        +BuchholzContributions(participant, pointsById, roundsPlayed)$ IReadOnlyList~decimal~
        +Buchholz(participant, pointsById, roundsPlayed)$ decimal
        +BuchholzCut1(participant, pointsById, roundsPlayed)$ decimal
        +SonnebornBerger(participant, pointsById)$ decimal
        +DirectEncounter(group)$ IReadOnlyDictionary?
        +UnplayedRounds(participant, roundsPlayed)$ int
    }

    class StandingEntry {
        +int Rank
        +bool IsTied
        +string RankText
        +Player Player
        +decimal Points
        +decimal BuchholzCut1
        +decimal Buchholz
        +decimal SonnebornBerger
        +decimal? DirectEncounter
        +int Wins
        +int GamesPlayed
        +bool HadBye
        +bool IsWithdrawn
        +bool DecidedByArbiter
        +RatingResult Rating
        +string RatingChangeText
        +string PerformanceText
    }

    class TournamentStatistics {
        +int PlayerCount
        +int ActivePlayerCount
        +int WithdrawnCount
        +int LateEntryCount
        +int? AverageRating
        +int RoundsRemaining
        +int GamesFinished
        +int GamesWaiting
        +int GamesNotPairedYet
        +int WhiteWins
        +int Draws
        +int BlackWins
        +int Forfeits
        +int Byes
        +Calculate(tournament)$ TournamentStatistics
    }

    class ITournamentRepository {
        <<interface>>
        +string StorageLocation
        +HasSavedTournament() bool
        +Save(tournament) void
        +Load() Tournament
    }

    class ITournamentLibrary {
        <<interface>>
        +string StorageLocation
        +List() IReadOnlyList~TournamentSummary~
        +Contains(id) bool
        +Load(id) Tournament
        +Save(tournament) void
        +Delete(id) void
        +ReadExternal(filePath, asCopy) Tournament
    }
    class TournamentSummary {
        <<record>>
        +Guid Id
        +string Name
        +string? Location
        +DateTime StartDate
        +TournamentStatus Status
        +int PlayerCount
        +int RoundsPlayed
        +int NumberOfRounds
        +DateTime LastSaved
        +string? Problem
        +bool IsDamaged
    }
    class TournamentInfo {
        +string? Organizer
        +string? ChiefArbiter
        +string? DeputyArbiter
        +string? TimeControl
        +DateTime? EndDate
        +Create(...)$ TournamentInfo
    }
    class PlayerTitle {
        <<enumeration>>
        None
        GM
        IM
        WGM
        FM
        WIM
        CM
        WFM
        WCM
    }
    class RatingCalculator {
        <<static>>
        +Calculate(tournament)$ IReadOnlyDictionary
        +ExpectedScore(rating, opponentRating)$ double
        +KFactor(player, tournamentDate)$ int
        +PerformanceDifference(percentage)$ int
    }
    class RatingResult {
        <<record>>
        +int PlayerId
        +int RatedGames
        +decimal Score
        +double? ExpectedScore
        +int? K
        +double? Change
        +int? Performance
    }

    class TournamentRuleException
    class PairingFailedException
    class TournamentStorageException
    class Exception

    %% Composition: the tournament owns players and rounds, a round owns its matches
    Tournament "1" *-- "0..*" Player : players
    Tournament "1" *-- "0..*" Round : rounds
    Round "1" *-- "1..*" Match : matches
    Tournament --> TournamentStatus
    Round ..> RoundStatus
    Match --> MatchResult

    TournamentParticipant --> "1" Player
    TournamentParticipant --> PieceColor
    TournamentParticipant *-- PlayedGame
    Tournament ..> TournamentParticipant : builds

    %% Inheritance + polymorphism
    PairingStrategy <|-- SwissPairingStrategy
    SwissPairingStrategy *-- PairingSearch
    SwissPairingStrategy ..> ColorAllocator
    ColorAllocator ..> ColorPreference
    ColorPreference --> PreferenceStrength
    PairingStrategy ..> PairingResult
    PairingResult o-- BoardPairing

    TournamentService --> "1" PairingStrategy : uses (abstract)
    TournamentService ..> Tournament
    StandingsCalculator ..> StandingEntry : creates
    StandingsCalculator ..> TieBreaks : uses
    StandingsCalculator ..> Tournament
    TieBreaks ..> TournamentParticipant
    TournamentStatistics ..> Tournament
    ITournamentRepository ..> Tournament
    ITournamentLibrary ..> Tournament
    ITournamentLibrary ..> TournamentSummary : creates
    Tournament "1" *-- "1" TournamentInfo : info
    Player --> PlayerTitle
    StandingsCalculator ..> RatingCalculator : uses
    RatingCalculator ..> RatingResult : creates
    StandingEntry --> RatingResult

    Exception <|-- TournamentRuleException
    TournamentRuleException <|-- PairingFailedException
    Exception <|-- TournamentStorageException
```

## 2. Infrastructure: JSON persistence and export

```mermaid
classDiagram
    class ITournamentRepository {
        <<interface>>
        +string StorageLocation
        +HasSavedTournament() bool
        +Save(tournament) void
        +Load() Tournament
    }

    class JsonTournamentRepository {
        +int CurrentSchemaVersion$
        +string ApplicationName$
        +string DefaultFileName$
        -JsonSerializerOptions JsonOptions$
        -string _filePath
        +string DefaultFilePath$
        +string LegacyFilePath$
        +JsonTournamentRepository(filePath)
        +TryImportLegacyFile(newPath, legacyPath)$ bool
        +Save(tournament) void
        +Load() Tournament
    }

    class TournamentMapper {
        <<static>>
        +ToDto(tournament)$ TournamentDto
        +FromDto(dto)$ Tournament
    }

    class TournamentFileDto {
        +int SchemaVersion
        +string? Application
        +DateTime SavedAt
        +TournamentDto? Tournament
    }
    class TournamentDto {
        +Guid Id
        +string? Name
        +string? Location
        +DateTime StartDate
        +int NumberOfRounds
        +bool AllowRematches
        +bool RematchesEnabledDuringPlay
        +TournamentStatus Status
        +List~PlayerDto~? Players
        +List~RoundDto~? Rounds
        +string? Organizer
        +string? ChiefArbiter
        +string? DeputyArbiter
        +string? TimeControl
        +DateTime? EndDate
        +int? PlayoffWinnerId
    }
    class PlayerDto {
        +int Id
        +string? FullName
        +int Rating
        +string? Nationality
        +DateTime? DateOfBirth
        +long? FideId
        +PlayerTitle Title
        +int? JoinedRound
        +int? WithdrawnAfterRound
    }
    class RoundDto {
        +int Number
        +DateTime CreatedAt
        +List~MatchDto~? Matches
    }
    class MatchDto {
        +int BoardNumber
        +int WhitePlayerId
        +int? BlackPlayerId
        +bool IsBye
        +MatchResult Result
    }

    class ITournamentLibrary {
        <<interface>>
    }
    class JsonTournamentLibrary {
        -string _folder
        +string DefaultFolder$
        +JsonTournamentLibrary(folder, deleteFile)
        +GetFilePath(id) string
        +List() IReadOnlyList~TournamentSummary~
        +Load(id) Tournament
        +Save(tournament) void
        +Delete(id) void
        +ReadExternal(filePath, asCopy) Tournament
        +ImportOldFiles(oldFiles) Guid?
    }
    class PdfExporter {
        <<static>>
        +ExportStandings(t, standings, subtitle, filePath)$ void
        +ExportPairings(t, round, filePath)$ void
        +ExportCrosstable(t, standings, filePath)$ void
    }
    class ExcelExporter {
        <<static>>
        +Export(tournament, standings, filePath)$ void
    }
    class TrfExporter {
        <<static>>
        +Export(tournament, standings)$ string
        +StartingRanks(tournament)$ Dictionary
    }
    class ExportContent {
        <<static>>
        +InfoLines(t)$ IReadOnlyList
        +StandingsRow(s)$ string array
        +PairingRow(m, t)$ string array
        +CrosstableCell(t, round, playerId, rankById)$ string
    }

    ITournamentRepository <|.. JsonTournamentRepository : implements
    ITournamentLibrary <|.. JsonTournamentLibrary : implements
    JsonTournamentLibrary ..> JsonTournamentRepository : one per file
    PdfExporter ..> ExportContent
    ExcelExporter ..> ExportContent
    JsonTournamentRepository ..> TournamentMapper
    JsonTournamentRepository ..> TournamentFileDto
    TournamentFileDto *-- TournamentDto
    TournamentDto *-- PlayerDto
    TournamentDto *-- RoundDto
    RoundDto *-- MatchDto
    TournamentMapper ..> Tournament : Restore()
```

## 3. WPF: view models (MVVM)

```mermaid
classDiagram
    class INotifyPropertyChanged {
        <<interface>>
    }
    class ICommand {
        <<interface>>
    }
    class ViewModelBase {
        <<abstract>>
        +event PropertyChanged
        #OnPropertyChanged(name) void
        #SetProperty(field, value, name) bool
    }
    class RelayCommand {
        +RelayCommand(execute, canExecute)
        +CanExecute(parameter) bool
        +Execute(parameter) void
    }
    class PageKind {
        <<enumeration>>
        Home
        Details
        Players
        Dashboard
        Pairings
        Results
        Standings
        FinalResults
    }
    class PageViewModel {
        <<abstract>>
        +string Title*
        +PageKind Kind*
        +bool IsAvailable*
        +string Icon
        +bool IsCurrent
        #TournamentSession Session
        #IDialogService Dialogs
        #Tournament? Tournament
        +Refresh()* void
        +RefreshAvailability() void
        #Navigate(page) void
        #ApplyChange(change, successMessage, errorTitle) bool
        #SaveAndReport(successMessage) void
    }
    class MainViewModel {
        +TournamentSession Session
        +IReadOnlyList~PageViewModel~ Pages
        +PageViewModel CurrentPage
        +ICommand NavigateCommand
        +ICommand SaveCommand
        +string HeaderTitle
        +string HeaderLocation
        +string HeaderDate
        +string HeaderPlayers
        +string HeaderRounds
        +bool HasTournament
        +string HeaderStatus
        +string StatusMessage
        +ICommand ExportStandingsPdfCommand
        +ICommand ExportPairingsPdfCommand
        +ICommand ExportCrosstablePdfCommand
        +ICommand ExportExcelCommand
        +ICommand ExportTrfCommand
        +ICommand ExportJsonCommand
        +NavigateTo(kind) void
        +ConfirmClose() bool
    }
    class ExportService {
        +bool CanExport
        +bool CanExportPairings
        +bool CanExportResults
        +StandingsPdf() void
        +PairingsPdf() void
        +CrosstablePdf() void
        +Excel() void
        +Trf() void
        +Json() void
    }
    class AppSettings {
        +Guid? LastTournamentId
        +Load(filePath)$ AppSettings
        +Save() void
    }
    class TournamentSession {
        +ITournamentLibrary Library
        +TournamentService Service
        +StandingsCalculator Standings
        +Tournament? Current
        +string StatusMessage
        +bool HasUnsavedChanges
        +event TournamentChanged
        +Open(tournament) void
        +OpenLast() void
        +MarkChanged() void
        +Save() void
        +ExportTo(path) void
        +ExportTo(id, path) void
    }
    class IDialogService {
        <<interface>>
        +Confirm(message, title) bool
        +AskYesNoCancel(message, title) bool?
        +ShowError(message, title) void
        +ShowInfo(message, title) void
        +AskSavePath(title, format, suggestedName) string?
        +AskOpenJsonPath() string?
    }
    class DialogService

    class HomeViewModel
    class TournamentDetailsViewModel
    class PlayersViewModel {
        +ObservableCollection~PlayerRow~ Players
        +string FideIdText
        +ICommand WithdrawCommand
        +ICommand ReinstateCommand
    }
    class DashboardViewModel {
        +TournamentStatistics? Stats
        +double ProgressPercent
    }
    class PairingsViewModel {
        +ObservableCollection~RoundTab~ Rounds
        +ICommand PrintCommand
    }
    class ResultsViewModel {
        +ObservableCollection~RoundTab~ Rounds
        +RoundTab? SelectedRound
        +bool IsOlderRound
    }
    class StandingsViewModel {
        +ICommand PrintCommand
    }
    class FinalResultsViewModel {
        +ObservableCollection~Player~ TiedForFirst
        +bool NeedsArbiterDecision
        +Player? SelectedPlayoffWinner
        +ICommand DecideWinnerCommand
        +ICommand CancelDecisionCommand
        +ICommand PrintCommand
    }
    class MatchRowViewModel
    class ResultEntryRowViewModel {
        +MatchResult SelectedResult
        +IReadOnlyList~ResultOption~ Options
        +bool IsModified
        +bool IsCorrection
        +TryApplyShortcut(key) bool
    }
    class RoundTab {
        <<record>>
        +int Number
        +string Text
        +bool IsComplete
    }
    class ResultOption {
        <<record>>
        +MatchResult Value
        +string Text
        +string Shortcut
    }
    class MetaItem {
        <<record>>
        +string Icon
        +string Text
    }
    class StatTag {
        <<record>>
        +string Label
        +string Value
    }
    class RoundHelpers {
        <<static>>
        +PointsBefore(tournament, roundNumber)$ Dictionary
        +FormatPoints(points)$ string
        +Count(count, word)$ string
    }
    class PrintService {
        <<static>>
        +PrintPairings(tournament, round)$ void
        +PrintStandings(tournament, standings, subtitle)$ void
    }
    class AppBranding {
        <<static>>
        +string Name$
        +string Version$
        +ImageSource? Logo$
        +ImageSource? WindowIcon$
    }

    INotifyPropertyChanged <|.. ViewModelBase
    ICommand <|.. RelayCommand
    ViewModelBase <|-- PageViewModel
    ViewModelBase <|-- MainViewModel
    ViewModelBase <|-- TournamentSession
    ViewModelBase <|-- ResultEntryRowViewModel
    PageViewModel <|-- HomeViewModel
    PageViewModel <|-- TournamentDetailsViewModel
    PageViewModel <|-- PlayersViewModel
    PageViewModel <|-- DashboardViewModel
    PageViewModel <|-- PairingsViewModel
    PageViewModel <|-- ResultsViewModel
    PageViewModel <|-- StandingsViewModel
    PageViewModel <|-- FinalResultsViewModel
    IDialogService <|.. DialogService

    MainViewModel *-- "8" PageViewModel : pages
    PageViewModel --> TournamentSession
    PageViewModel --> IDialogService
    PageViewModel ..> PageKind
    PairingsViewModel *-- MatchRowViewModel
    ResultsViewModel *-- ResultEntryRowViewModel
    ResultEntryRowViewModel ..> ResultOption
    PairingsViewModel ..> RoundTab
    ResultsViewModel ..> RoundTab
    PageViewModel ..> MetaItem : subtitles
    FinalResultsViewModel ..> StatTag
    PairingsViewModel ..> PrintService
    StandingsViewModel ..> PrintService
    FinalResultsViewModel ..> PrintService
    MainViewModel ..> AppBranding
    TournamentSession --> ITournamentLibrary
    TournamentSession --> AppSettings : last opened
    MainViewModel --> ExportService
    ExportService --> TournamentSession
    ExportService --> IDialogService
    TournamentSession --> TournamentService
    TournamentSession --> StandingsCalculator
```

Every view model is shown by a XAML `UserControl` of the same name without "Model"
(`HomeView`, `PlayersView`, …), which `MainWindow` hosts. The code-behind of each view
contains only `InitializeComponent()`, except `ResultsView`, which turns a key press (1, 5,
0, +, -, *) into a result and moves the focus to the next board, and `MainWindow`, which
sets the window icon and asks before closing with unsaved changes.

## 4. What changed

### Version 2.0

| Class | Added in version 2 | Why |
|---|---|---|
| `MatchResult` | `WhiteForfeitWin`, `BlackForfeitWin`, `DoubleForfeit` | Forfeits (+/-, -/+, -/-) |
| `Match` | `IsPlayed`, `IsForfeit`, `GameResults`, `IsForfeitWinFor`, `IsPlayedWinFor` | Forfeits score points but are not played games |
| `Player` | `FideId`, `JoinedRound`, `WithdrawnAfterRound`, `IsActiveIn`, `TryParseFideId` | FIDE ID, late entries, withdrawals |
| `Tournament` | `WithdrawPlayer`, `ReinstatePlayer`, `CanAddLateEntry`, `GetActivePlayers`, `GetRound`, `SetPlayoffWinner`, `PlayoffWinnerId`; `RecordResult` now accepts any round | Withdrawals, late entries, corrections, arbiter decision |
| `TournamentParticipant` | `PlayedGames`, `HasForfeitWin`, `CanReceiveBye`, `UnplayedPoints`, `Wins` | Tie-breaks and the bye rule |
| `TieBreaks` (new) | Buchholz Cut-1, Buchholz, Sonneborn-Berger, Direct encounter | Five tie-breaks so that first place has one winner |
| `StandingsCalculator`, `StandingEntry` | Tie-break chain and the new columns, arbiter decision | Same |
| `TournamentStatistics` (new) | Counts and averages for the dashboard | Tournament information |
| `JsonTournamentRepository` and DTOs | Format 2, new fields, legacy-file import | Save the new data; keep version-1 files readable |
| `PrintService`, `AppBranding`, `RoundHelpers`, `MetaItem`, `StatTag`, `RoundTab`, `ResultOption` (new, WPF) | Printing, logo and name, round tabs, icon subtitles | New interface |

### Versions 2.1 and 2.2

| Class | Added | Version | Why |
|---|---|---|---|
| `Tournament` | `AllowRematches`, `MinimumPlayers` depends on it, `IsRematch`, `IsSecondBye` | 2.1 | Very small events (for example 4 players, 5 rounds) |
| `SwissPairingStrategy`, `PairingSearch` | Rematch budget (fewest rematches), second bye to the player with the fewest byes | 2.1 | Same |
| `SwissPairingStrategy`, `PairingSearch` | First pass that avoids an absolute colour clash | 2.2 | Colour balance (no player more than 2 games of one colour over the other) |
| `TournamentInfo` (new), `Tournament.Info`, `UpdateInfo` | Organizer, chief and deputy arbiter, time control, end date | 2.2 | Event information for the reports and TRF |
| `PlayerTitle` (new), `Player.Title`, `DisplayName` | FIDE titles shown before the name | 2.2 | Player information |
| `RatingCalculator`, `RatingResult` (new), `StandingEntry.Rating` | Estimated rating change and performance | 2.2 | Ratings |
| `ITournamentLibrary`, `TournamentSummary`, `JsonTournamentLibrary` (new) | One JSON file per tournament, list, delete to the Recycle Bin, import as a copy | 2.2 | Several tournaments stored |
| `Tournament.CreateCopy` | Duplicate a tournament | 2.2 | Monthly club events |
| `PdfExporter`, `ExcelExporter`, `TrfExporter`, `ExportContent` (new, Infrastructure) | PDF (QuestPDF), Excel (ClosedXML), FIDE TRF-16 | 2.2 | Official reports |
| `ExportService`, `AppSettings` (new, WPF); `TournamentSession` uses the library | Export menu, last opened tournament | 2.2 | Same |
| DTOs, `JsonTournamentRepository` | Format 3: new fields; formats 1 and 2 still load | 2.2 | Save the new data |
| `Tournament.EnableRematches`, `IsStoppedEarly`; `PageViewModel.HasUnsavedInput`, `SaveInput` | Allow rematches during the tournament, finish early when fewer than 2 players are left, ask before losing typed values | 2.2.3 | Small events never get stuck; no lost input |
