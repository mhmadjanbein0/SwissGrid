# Requirements: SwissGrid 2.2

This file describes the requirements of the version that is actually implemented.

## 1. Scope

SwissGrid manages **local chess tournaments** (club, school or university events of about
20–30 players) with the **Swiss system only**. Any number of tournaments is **stored** in a
tournament list; **one is open** and played at a time. Players are entered for each
tournament. Standings use a FIDE-style tie-break chain and, if needed, the arbiter's
decision, so there is always one winner. Each tournament is stored in its own **JSON file**.

Out of scope: SQL or any database (planned for 3.0), several tournaments running at the
same time, a global player database (planned for 3.0), accounts and networking, the
official rating calculation (SwissGrid only estimates it), clocks, move entry and engines,
other tournament formats (round-robin, knockout, teams).

## 2. Functional requirements

### Tournaments

| ID | Requirement | Where it is implemented |
|---|---|---|
| FR-01 | Create a new tournament; it is added to the tournament list (nothing is replaced). | `HomeViewModel.CreateNewTournament`, `ITournamentLibrary.Save` |
| FR-02 | Tournament list: every stored tournament with name, date, place, status, players, rounds played and last saved; search by name or place; open with a double-click. The last opened tournament opens again at start-up. | `HomeViewModel`, `JsonTournamentLibrary.List/Load`, `AppSettings` |
| FR-02b | Duplicate a tournament: same details and players, new ID, Setup state. *Allow rematches* is copied only when it was chosen before the start. | `Tournament.CreateCopy`, `HomeViewModel.DuplicateTournament` |
| FR-02c | Delete a tournament after a confirmation; its file goes to the Windows Recycle Bin. | `JsonTournamentLibrary.Delete`, `HomeViewModel.DeleteTournament` |
| FR-03 | Show the open tournament's status in the window header. | `MainViewModel.HeaderStatus` |
| FR-04 | Edit the name, location, start date, number of rounds and *Allow rematches*, only in the Setup state. | `Tournament.UpdateDetails`, `TournamentDetailsViewModel` |
| FR-04b | Edit the event information (organizer, chief arbiter, deputy arbiter, time control, end date) until the tournament is completed. | `Tournament.UpdateInfo`, `TournamentInfo` |

### Players

| ID | Requirement | Where it is implemented |
|---|---|---|
| FR-05 | Add, edit and remove players in the Setup state. After the start: correct a player's information, add a late entry, delete a late entry not yet paired. Nothing after completion. | `Tournament.AddPlayer/UpdatePlayer/RemovePlayer`, `PlayersViewModel` |
| FR-05b | Late entry: a player added after the start joins the next round and scores 0 for the rounds missed. | `Player.JoinedRound`, `Tournament.AddPlayer` |
| FR-05c | Withdraw a player during the tournament (not paired anymore, games kept); cancel the withdrawal before the next round. Also from the right-click menu. | `Tournament.WithdrawPlayer/ReinstatePlayer` |
| FR-06 | Validate players: name required (at most 100 characters), rating a whole number from 0 to 4000, unique names (case-insensitive), optional FIDE ID (digits only, at most 10, unique), date of birth not in the future, optional FIDE title (GM, IM, WGM, FM, WIM, CM, WFM, WCM) shown before the name. | `Player`, `PlayerTitle`, `Tournament.EnsureNameIsUnique/EnsureFideIdIsUnique` |
| FR-07 | Show the registered players in a table, with the player count and the minimum needed. | `PlayersView`, `PlayersViewModel` |
| FR-08 | Start the tournament after a confirmation, only with at least *rounds + 1* players (minimum 2), or 2 players when rematches are allowed. Registration and the rules are then locked. | `Tournament.MinimumPlayers/GetStartProblems/Start` |

### Pairing and results

| ID | Requirement | Where it is implemented |
|---|---|---|
| FR-09 | Generate the next round with the Swiss system, only when the previous round is complete and rounds remain. | `TournamentService.GenerateNextRound`, `SwissPairingStrategy` |
| FR-10 | Pairing rules: rating order in round 1, score groups later, colour balancing, boards numbered from 1, one bye for an odd number of players, never a player twice in a round. By default: no rematch and at most one bye per player. | `SwissPairingStrategy`, `ColorAllocator`, `PairingStrategy`, `Tournament.AddRound`, `Round` |
| FR-10b | With *Allow rematches* on: when no pairing without a rematch exists, the round gets the fewest possible rematches; when every player already had a bye, the bye goes to the player with the fewest byes. Such boards are marked "Rematch" or "2nd bye". | `SwissPairingStrategy`, `Tournament.IsRematch/IsSecondBye`, `PairingsViewModel` |
| FR-11 | If no valid pairing exists, add no round and explain why (no new opponent, or no player left for the bye); offer to allow rematches and second byes, so the tournament can always be finished. | `PairingResult.Failure`, `PairingFailedException`, `Tournament.EnableRematches` |
| FR-12 | Show the pairings of any round (round tabs): board, White, Black, result, marked bye. | `PairingsView`, `PairingsViewModel` |
| FR-13 | Enter results (1-0, ½-½, 0-1, +/-, -/+, -/-) for any round, with quick keyboard entry. A bye needs no result. Results cannot be removed, and invalid results are rejected. | `ResultsViewModel`, `Tournament.RecordResult`, `Match.SetResult` |
| FR-14 | Ask for confirmation when a saved result is changed (showing old → new), then recalculate the standings. | `ResultsViewModel` |
| FR-15 | Results of earlier rounds can be corrected while the tournament is in progress; later pairings are not changed. | `Tournament.RecordResult` |

### Standings and ratings

| ID | Requirement | Where it is implemented |
|---|---|---|
| FR-16 | Calculate points (win 1, draw ½, loss 0, bye 1, forfeit win 1, forfeit loss 0) from the recorded results. | `Match.GetPointsFor`, `TournamentParticipant` |
| FR-17 | Tie-breaks: Buchholz Cut-1, Buchholz, Sonneborn-Berger, Direct encounter, Games won. Unplayed rounds count as a game against an opponent with the player's own score (FIDE C.07 2023, Art. 16.4). | `TieBreaks`, `StandingsCalculator` |
| FR-17b | Estimated rating change (FIDE expected-score table, K = 40/20/10) and performance rating of every player, updated after every result. Unrated opponents, byes and forfeits are not rated. | `RatingCalculator`, `StandingEntry.Rating` |
| FR-18 | Standings sorted by points, then the tie-breaks in order. Players equal on everything share a rank, displayed with "=" and highlighted. | `StandingsCalculator`, `StandingEntry`, `StandingsView` |
| FR-18b | If first place is still shared after the tournament is finished, the arbiter records the winner (play-off or drawing of lots). | `Tournament.SetPlayoffWinner`, `FinalResultsViewModel` |
| FR-18c | Dashboard statistics: players, average and range of ratings, games played/left, rounds left, result split, byes, forfeits, late entries. | `TournamentStatistics`, `DashboardViewModel` |
| FR-19 | Complete the tournament after the last round (or earlier, when fewer than 2 players are left), with a confirmation. It is then read-only. | `Tournament.Complete`, `DashboardViewModel` |
| FR-20 | Final results: the winner, final standings with every tie-break, and a summary. | `FinalResultsViewModel`, `FinalResultsView` |

### Storage and export

| ID | Requirement | Where it is implemented |
|---|---|---|
| FR-21 | Save automatically after every change. An explicit Save button is also provided. Ask before leaving a page or closing with typed values not saved. | `PageViewModel.ApplyChange/HasUnsavedInput`, `TournamentSession.Save` |
| FR-22 | Export a tournament to a chosen JSON file, and import a JSON file into the list. If the list already has the same tournament, the user chooses *Replace* or *Keep both* (the copy gets a new ID). | `HomeViewModel.ExportTournament/ImportTournament`, `JsonTournamentLibrary.ReadExternal` |
| FR-22b | Export the standings, the pairings of the current round and the crosstable to PDF, the whole tournament to Excel, and the FIDE TRF-16 report. | `ExportService`, `PdfExporter`, `ExcelExporter`, `TrfExporter` |
| FR-22c | Print the pairings of a round and the standings. | `PrintService` |
| FR-23 | Show clear messages for missing, malformed, incompatible or invalid files and for save errors. A damaged file is shown in the list instead of stopping the program. | `JsonTournamentRepository`, `TournamentMapper`, `TournamentStorageException`, `JsonTournamentLibrary.List` |

## 3. Non-functional requirements

| ID | Requirement | How it is met |
|---|---|---|
| NFR-01 | Windows desktop application built with C#, WPF and MVVM. | WPF project targeting `net8.0-windows`, ViewModels with commands and bindings |
| NFR-02 | Separation of concerns: the domain does not depend on WPF or storage. | Core targets plain `net8.0` and has no file or UI code |
| NFR-03 | Storage can be replaced (for example by SQLite in 3.0). | `ITournamentLibrary` and `ITournamentRepository` interfaces |
| NFR-04 | Human-readable, versioned data. | Indented JSON, enums as text, `SchemaVersion` field (3); files of 2.0 and 2.1 still open |
| NFR-05 | A failed save never destroys the last valid file. | Write to `.tmp`, then `File.Replace` with a `.bak` backup |
| NFR-06 | Loaded data is validated before it is used. | `Tournament.Restore` replays the data through every domain rule |
| NFR-07 | Derived values are not stored. | Points, Buchholz, ratings, standings and round status are always calculated |
| NFR-08 | Deterministic and testable logic. | Deterministic ordering; 155 automated xUnit tests, run by GitHub Actions on every push |
| NFR-09 | Responsive user interface. | Pairing search capped at 200,000 steps; small data sets |
| NFR-10 | Understandable code for students. | Small classes, comments that explain the reasons; only two packages, QuestPDF and ClosedXML, both for export |
| NFR-11 | Opens and builds in Visual Studio. | Standard SDK-style `.sln` and `.csproj` files |
