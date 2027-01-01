# Use cases (SwissGrid 2.2)

## Actors

| Actor | Description |
|---|---|
| **Organizer** | Prepares the event: creates or duplicates the tournament, enters its details and officials, registers the players and exports the reports. |
| **Arbiter** | Runs the event: starts it, generates the rounds, enters and corrects results, handles withdrawals and late entries, decides a tie for first place. In a small club the organizer and the arbiter are often the same person, so the program has no accounts or roles. |
| **File system** (secondary actor) | Stores one JSON file per tournament, and receives the exported JSON, PDF, Excel and TRF files. |
| **Printer** (secondary actor) | Receives the printed pairings and standings. |

## Use-case list

| ID | Use case | Actor | Short description | Since |
|---|---|---|---|---|
| UC-01 | Create tournament | Organizer | Create a new tournament, added to the tournament list | 1.0 (list: 2.2) |
| UC-02 | Open a stored tournament | Organizer, Arbiter | Pick a tournament in the list; the last one opens at start-up | 1.0 (list: 2.2) |
| UC-03 | Edit tournament details | Organizer | Name, place, dates, rounds, *Allow rematches*; organizer, arbiters, time control | 1.0 (officials: 2.2) |
| UC-04 | Manage players | Organizer | Add, edit or remove players, with FIDE ID and title | 1.0 (title: 2.2) |
| UC-05 | Start tournament | Arbiter | Close normal registration after validation and confirmation | 1.0 |
| UC-06 | Generate next round | Arbiter | Swiss pairing of the next round | 1.0 (rematch option: 2.1) |
| UC-07 | View pairings | Arbiter | See the boards of any round | 1.0 |
| UC-08 | Enter results | Arbiter | Results of the current round, including forfeits | 1.0 |
| UC-09 | Correct a result | Arbiter | Change a result of any earlier round while the tournament runs | 2.0 |
| UC-10 | Withdraw / reinstate a player | Arbiter | Stop pairing a player who leaves; undo before the next round | 2.0 |
| UC-11 | Add a late entry | Arbiter | Register a player after the start, who joins the next round | 2.0 |
| UC-12 | View standings | Arbiter | Live standings with five tie-breaks, rating change and performance | 1.0 (ratings: 2.2) |
| UC-13 | View dashboard statistics | Arbiter | Players, average rating, games played and left, rounds left | 2.0 |
| UC-14 | Complete tournament | Arbiter | Close the tournament after the last round | 1.0 |
| UC-15 | View final results | Arbiter | Winner, final standings and summary | 1.0 |
| UC-16 | Decide a tie for first place | Arbiter | Record the winner of a play-off when first place is still shared | 2.0 |
| UC-17 | Print pairings / standings | Arbiter | Print a round's pairings or the standings | 2.0 |
| UC-18 | Save tournament | (automatic) | Automatic save, plus an explicit Save | 1.0 |
| UC-19 | Export / import JSON | Organizer | Copy a tournament to a file, or add a file to the list | 1.0 |
| UC-20 | Duplicate tournament | Organizer | Copy a tournament's details and players into a new one | 2.2 |
| UC-21 | Delete tournament | Organizer | Remove a tournament from the list (to the Recycle Bin) | 2.2 |
| UC-22 | Export reports | Organizer | Standings, pairings and crosstable to PDF; Excel workbook; FIDE TRF | 2.2 |

## Detailed descriptions

### UC-01 Create tournament
- **Precondition:** none.
- **Main flow:** 1. The organizer clicks *New tournament* on the Tournaments page. 2. The
  system creates "New Tournament" (5 rounds, today's date, Setup), adds it to the list,
  saves it and opens *Tournament Details*. The other stored tournaments are not changed.

### UC-02 Open a stored tournament
- **Precondition:** the tournament list is not empty.
- **Main flow:** 1. The user double-clicks a tournament (or selects it and clicks *Open*);
  the search box filters the list by name or place. 2. The system reads and validates the
  file. 3. The tournament becomes the open one, and the Dashboard opens. At start-up, the
  last opened tournament opens again.
- **Alternative:** the file was saved by an older version. It loads normally; the newer
  fields are simply empty. On the first start of 2.2, the single tournament file of 2.1
  (and of version 1) is copied into the list once.
- **Exceptions:** a file that is malformed, from a newer version or contains invalid data
  is shown in the list as a damaged file and cannot be opened; the other tournaments still
  work.

### UC-03 Edit tournament details
- **General and rules** (Setup only): name, place, start date, number of rounds (1–20) and
  *Allow rematches when no other pairing is possible*. After the start these fields are
  read-only.
- **Event information** (until the tournament is completed): end date, time control (a
  preset such as 90+30, 15+10 or 3+2, or free text), organizer, chief arbiter and deputy
  arbiter.
- **Main flow:** the organizer edits the fields and clicks *Save*. The system validates
  them and saves.
- **Exception:** the input is invalid (for example an end date before the start date), so
  the message names the problem.

### UC-04 Manage players
- **Precondition:** the tournament is not completed. Before the start every action is
  allowed; after the start see UC-10 and UC-11.
- **Main flow (add):** the organizer types a name and rating, and optionally a FIDE title,
  a FIDE ID, a federation and a date of birth, then clicks *Add*. The title is shown before
  the name everywhere ("GM Carlsen"). The system validates, assigns the next
  number, saves and updates the list.
- **Edit:** the arbiter selects a row, changes the fields and clicks *Update*. Editing is
  allowed until the tournament is completed (for example to fix a misspelt name).
- **Remove:** the arbiter selects a row, clicks *Remove* and confirms. After the start, only
  a late entry who has not been paired yet can be removed; anyone else must be withdrawn
  (UC-10), so their games stay in the history.
- **Exceptions:** an empty name, a rating that is not a whole number or is negative, a
  duplicate name, a FIDE ID that is not 1–10 digits or is already used by another player,
  a date of birth in the future, or a completed tournament.

### UC-05 Start tournament
- **Precondition:** Setup, and at least *rounds + 1* players (minimum 2), or 2 players when
  rematches are allowed.
- **Main flow:** 1. The arbiter clicks *Start tournament* on the Dashboard. 2. The system
  asks for confirmation. 3. The status becomes In progress. 4. The system offers to generate
  round 1 (UC-06).
- **Exception:** there are too few players, so the system says how many are needed.

### UC-06 Generate next round
- **Precondition:** In progress, the previous round is complete, rounds remain and at least
  2 players are active.
- **Main flow:** 1. The arbiter clicks *Generate next round*. 2. The Swiss strategy pairs the
  active players (withdrawn players are left out, late entries joining this round are
  included). 3. The round is added and saved, and the *Pairings* screen shows it.
- **Rules (default):** no rematch (also after a forfeit); with an odd number of players one
  bye worth 1 point, to the lowest-ranked player who has not had a bye (a player who won by
  forfeit only if nobody else can take it); never a second bye.
- **Rules with *Allow rematches* on:** if no pairing without a rematch exists, the round
  gets the fewest possible rematches; if every player already had a bye, the player with
  the fewest byes gets it. The Pairings page marks these boards "Rematch" or "2nd bye".
- **Exceptions:** the current round is incomplete (the card shows how many results are
  missing), or no valid pairing exists. The system then gives the reason (no new opponent, or
  no player left for the bye) and asks whether to allow rematches and second byes. With *No*,
  no round is created.

### UC-07 View pairings
- The arbiter picks a round tab. The system lists board, White, rating, points before the
  round, result, points, Black and rating. The bye is on the last board. *Print* sends the
  round to UC-17.

### UC-08 Enter results
- **Precondition:** In progress.
- **Main flow:** 1. For each board the arbiter chooses a result from the list or types a key:
  `1` = 1-0, `5` or `=` = ½-½, `0` = 0-1, `+` = +/- (White wins by forfeit), `-` = -/+ (Black
  wins by forfeit), `*` = -/- (neither came). The focus moves to the next board. 2. The
  arbiter clicks *Save results*. 3. The system saves and the standings update.
- **Exceptions:** removing a saved result is refused. The bye row has no result control.
  A completed tournament is read-only.

### UC-09 Correct a result
- **Precondition:** In progress. Any generated round can be selected.
- **Main flow:** 1. The arbiter opens an earlier round tab; a banner says it is an earlier
  round. 2. The arbiter changes the wrong result and clicks *Save results*. 3. The system
  lists every change as "old → new" and asks for confirmation. 4. Points and tie-breaks are
  recalculated; the pairings of later rounds stay as they are.
- **Alternative:** the arbiter switches tab with unsaved changes; the system asks before
  discarding them.

### UC-10 Withdraw / reinstate a player
- **Precondition:** In progress.
- **Withdraw:** the arbiter selects the player, clicks *Withdraw* and confirms. The player
  is no longer paired from the next round; games already played still count for everyone.
- **Reinstate:** while no new round has been generated since the withdrawal, *Cancel
  withdrawal* puts the player back.

### UC-11 Add a late entry
- **Precondition:** In progress, and the next round has not been generated yet.
- **Main flow:** the arbiter fills the player form and clicks *Add*. The system explains
  that the player joins round *n* with 0 points and asks for confirmation. Missed rounds
  count as unplayed rounds for the tie-breaks.

### UC-12 View standings
- The system shows rank, name, FIDE ID, rating, points, Buchholz Cut-1, Buchholz,
  Sonneborn-Berger, direct encounter, wins, estimated rating change (+/-), performance
  rating, games and bye. Players are ordered by points,
  then by the tie-breaks in that order. Players still equal on everything share a rank shown
  as "n=" and are highlighted. During a round the standings are marked as live.

### UC-13 View dashboard statistics
- The Dashboard shows the current round with a progress bar and the next possible action,
  then eight cards: players (withdrawn, with FIDE ID), average rating (range, rated
  players), rounds (left), start date and place, games played, games left (in play, still to
  pair), results split (White / draw / Black) and special cases (byes, forfeits, late
  entries).

### UC-14 Complete tournament
- **Precondition:** all rounds are generated and the last one is complete.
- **Main flow:** the arbiter clicks *Finish tournament* and confirms. The status becomes
  Completed, the tournament becomes read-only and *Final Results* opens.

### UC-15 View final results
- The system shows the winner (or the players still sharing first place) with their points
  and tie-breaks, a summary (date, place, players, rounds, games, average rating) and the
  final standings.

### UC-16 Decide a tie for first place
- **Precondition:** Completed, and two or more players are equal on points and on every
  tie-break.
- **Main flow:** 1. The arbiter organises a play-off game or a drawing of lots outside the
  program. 2. On *Final Results* the arbiter chooses the winner, clicks *Record winner* and
  confirms.
  3. The winner is ranked 1st, the other tied players 2nd, and the decision is saved.
- **Alternative:** *Cancel arbiter decision* removes the choice.
- **Exception:** a player who is not tied for first cannot be chosen.

### UC-17 Print pairings / standings
- The arbiter clicks *Print* on Pairings, Standings or Final Results. The system builds a
  printable table with the tournament name and opens the Windows print dialog. (For a PDF
  file, UC-22 gives a better result.)

### UC-18 Save tournament
- This happens automatically after every change. The *Save* button saves on demand. If a
  save fails, an error message is shown and the previous file stays intact.

### UC-19 Export / import JSON
- **Export:** the organizer chooses a tournament in the list (or *Export ▾ → JSON* for the
  open one) and a file name, and a copy is written there.
- **Import:** the organizer chooses a file. It is validated first and then added to the
  list. If the list already has the same tournament (same ID), the system asks: *Replace*
  the stored version, or *Keep both* (the file is added as a copy with a new ID and
  " (copy)" after its name).

### UC-20 Duplicate tournament
- **Main flow:** the organizer chooses *Duplicate* in a tournament's ⋯ menu. The system
  creates a new tournament with the same details, officials and players, a new ID, the
  state Setup and " (copy)" after the name, then opens *Tournament Details*. Useful for a
  monthly club tournament.
- **Rule:** *Allow rematches* is copied only when it was chosen before the start. When it was
  switched on during the tournament (UC-06), it is off in the copy.

### UC-21 Delete tournament
- **Main flow:** the organizer chooses *Delete* in a tournament's ⋯ menu and confirms. The
  file goes to the Windows Recycle Bin, where it can be restored, and the row leaves the
  list. A damaged file can be deleted the same way.

### UC-22 Export reports
- **Main flow:** the organizer opens *Export ▾* and chooses a format, then a file name:
  - **PDF:** the standings, the pairings of the current round, or the crosstable, with the
    event information (place, dates, time control, organizer, arbiters) at the top;
  - **Excel:** one workbook with the information, players, standings, one sheet per round
    and the crosstable;
  - **TRF:** the FIDE TRF-16 text report, for sending the tournament to a rating officer.
- **Exception:** the file cannot be written (for example it is open in another program),
  so an error message is shown and nothing else changes.
