# Pairing, scoring, bye and tie-break rules (SwissGrid 2.2)

This document describes the rules of the current version. Two modes exist:

| | Default | *Allow rematches* on (section 3.9) |
|---|---|---|
| Same opponent twice | Never | Only when no other pairing of the round exists; the fewest possible |
| Second bye | Never | Only when every active player already had a bye |
| Minimum players to start | Rounds + 1 (at least 2) | 2 |

> This is a **documented, simplified Swiss system**. It follows the main ideas of
> Swiss pairing, but it is **not** a complete or certified implementation of the FIDE
> Dutch system, and it does not claim to be.

Source code: `Core/Pairing/SwissPairingStrategy.cs`, `Core/Pairing/ColorAllocator.cs`,
`Core/Pairing/PairingStrategy.cs`, `Core/Standings/TieBreaks.cs`, `Core/Standings/StandingsCalculator.cs`.

## 1. What is the Swiss system?

In a Swiss tournament every player plays every round, but not every other player.
Each round pairs players who have the **same (or a similar) score**, and two players
never meet twice. After a few rounds the strongest players have met each other, so
there is a clear winner even with many players and few rounds.

## 2. Scoring

| Result | White | Black |
|---|---|---|
| White wins (1-0) | 1 | 0 |
| Draw (½-½) | 0.5 | 0.5 |
| Black wins (0-1) | 0 | 1 |
| **Bye** | 1 (the player with the bye) | none |
| Forfeit, White wins (+/-) | 1 | 0 |
| Forfeit, Black wins (-/+) | 0 | 1 |
| Double forfeit (-/-) | 0 | 0 |

- A **forfeit** is a game that was not played (a player did not come). It gives the
  points above, but it has no colour and counts as an *unplayed round* for the tie-breaks.
  The two players still count as having met, so they are never paired again.
- A **late entry** has no board in the rounds before they joined: 0 points for those rounds.
- A **withdrawn** player has no board in the rounds after the withdrawal.

- Points are **always calculated** from the recorded results (`Match.GetPointsFor`,
  `TournamentParticipant`). They are never stored, so correcting a result updates
  everything immediately.
- A game without a result yet gives 0 points and keeps the round incomplete.
- Points are stored as `decimal`, so halves are exact (no floating-point rounding).

## 3. Pairing algorithm

### 3.1 Ranking for pairing

Before each round the players are ranked by:

1. **points** (highest first),
2. **rating** (highest first),
3. **name** (alphabetical), then **ID**. These last two exist only to make the order
   deterministic.

In round 1 everyone has 0 points, so this is simply rating order.

### 3.2 Bye (odd number of players)

- Only the **active** players are paired: late entries from the round they joined,
  withdrawn players never again.
- The bye goes to the **lowest-ranked player who has not had a bye yet** and has not won
  a game by forfeit (FIDE C.04: such a player already received a "free" point). A forfeit
  winner is used only if nobody else can take the bye.
- If the other players then cannot all be paired (because every remaining option would
  be a rematch), the next-lowest eligible player is tried, and so on.
- By default a player **never** receives a second bye. If every player already had one,
  the round fails with a clear message. (With the start rule *players ≥ rounds + 1*, this
  cannot happen in practice, but it is still checked.) With *Allow rematches* on, a second
  bye is possible in that case (section 3.9).
- The bye is recorded explicitly as a board with no black player, result **BYE**, worth
  1 point. It is always the **last board**.

### 3.3 Pairing the players (backtracking search)

1. Take the **highest-ranked unpaired** player (call them *T*).
2. Build T's list of acceptable opponents, in order of preference:
   - **(a) T's own score group** (unpaired players with the same points). Inside a group of
     size *k* (T is at index 0), the "natural" opponent is the player at index *k/2*, so
     the top half meets the bottom half. Candidates are tried in the order *k/2, k/2+1, …,
     k−1*, then *k/2−1, …, 1*.
     **Example:** a group of 8 gives 1–5, 2–6, 3–7, 4–8.
   - **(b) Other score groups**, nearest score first (a "float"), then in ranking order.
   - Players whom T **has already met are removed**. Without the "Allow rematches" option
     (section 3.9) the no-rematch rule is never relaxed.
   - Inside (a), and as a secondary key in (b), opponents whose **colour wishes clash less**
     with T's come first (see 3.4). The sort is stable, so equal clashes keep the order above.
   - **Absolute colour clash (SwissGrid 2.2, FIDE C.04):** two players who both *absolutely*
     need the same colour are not paired together. The whole search is first run with this
     rule; only if it finds no pairing is it run again without it.
3. Pair T with the first candidate and **recursively** pair the remaining players.
   If that fails, undo the choice and try T's next candidate (**backtracking**).
4. If no candidate of T works, report failure upwards (or to the user).

Two checks keep the search fast:

- **Pruning:** if some unpaired player has no possible opponent left, the branch is
  abandoned immediately.
- **Safety limit:** the search stops after 200,000 steps with a clear message, so the user
  interface can never freeze.

Because the top-ranked player is handled first, the best players are always paired as
closely to the ideal as the rules allow.

### 3.4 Colours

Each player's **colour preference** is calculated from their colour history (byes do not
count):

| Situation | Preference | Strength |
|---|---|---|
| No games yet | none | None |
| Two more Whites than Blacks (or more) | Black | Absolute |
| Two more Blacks than Whites (or more) | White | Absolute |
| Same colour in the last two games | the other colour | Absolute |
| One more White than Black | Black | Strong |
| One more Black than White | White | Strong |
| Balanced | the opposite of the last colour | Mild |

**Allocating colours to a pair** (`ColorAllocator.AssignColors`):

1. Nobody has a preference (for example round 1): colours **alternate by board**, so the
   higher-ranked player has White on boards 1, 3, 5, … and Black on 2, 4, 6, ….
2. Only one player has a preference: that player gets it.
3. The players want different colours: both are satisfied.
4. They want the same colour: the **stronger** preference wins. If both are equally
   strong, the **higher-ranked** player wins.

**Conflict level** (`ColorAllocator.GetConflictLevel`): 0 when two players' wishes are
compatible. Otherwise it is the strength of the wish that will be refused (1 = mild,
2 = strong, 3 = absolute). The pairing search tries low-conflict opponents first inside a
score group. In round 2, for example, it prefers 1–4 and 2–3 over 1–3 and 2–4 when that
gives everyone their preferred colour.

### 3.5 Board numbers

Boards are numbered **1, 2, 3, …** in pairing order, so the top players are on board 1.
The bye is the last board. `Round` rejects any gap or duplicate.

### 3.6 Safety net (rules checked twice)

Whatever a strategy produces, it is checked again before it is used:

- `PairingStrategy.GeneratePairings` (template method) verifies that every player appears
  exactly once, that there are no rematches, no second bye and the correct number of byes
  (rematches and a second bye are accepted only when the tournament allows rematches).
- `Tournament.AddRound` checks the same rules again, and also checks that the previous
  round is complete, that the round number is correct and that every player is registered.
- `Round`'s constructor rejects a player appearing twice and non-consecutive boards.

### 3.7 When a round can be generated

A round can be generated only when the tournament is **In progress**, the previous round
is **complete** (every game has a result; a bye is always complete), and fewer than
*NumberOfRounds* rounds exist. Otherwise a message explains why.

### 3.8 Example (from the sample file `Data/tournament.json`)

Seven players in rating order: Alice 2150, Bilal 2010, Carla 1890, Dani 1820, Elie 1700,
Farah 1650, Georges 0.

- **Round 1:** Georges (lowest) gets the bye. The other six form one group of 6:
  Alice–Dani, Elie–Bilal, Carla–Farah (1–4, 2–5, 3–6; colours alternate by board).
- **Round 2:** Alice, Farah and Georges have 1 point; Bilal and Elie have ½; Carla and
  Dani have 0. The bye goes to the lowest-ranked player without one, which is Dani.
  In the 1-point group, Alice meets Farah, and Georges *floats* down to the ½-point
  group, where he meets Bilal. Carla meets Elie.

### 3.9 Allow rematches (small tournaments, since 2.1)

SwissGrid is made for local events, where a tournament may have few players (for example
4 players and 5 rounds). The FIDE rule "never the same opponent twice" makes such a
tournament impossible, so the **Tournament Details** page has an option
**"Allow rematches when no other pairing is possible"** (off by default, saved in the file).
Since 2.2.3 the program also offers it during the tournament, when the next round has no
pairing without a rematch or a second bye; the question gives the reason. An option switched
on this way is valid for that tournament only: a duplicate of it starts with the option off.

With the option on:

- The minimum number of players is 2 (instead of *rounds + 1*).
- The normal search (3.2-3.3) always runs **first**. A rematch is used only when it finds
  nothing, so a tournament with enough players behaves exactly as without the option.
- If it fails, the search is repeated with a **rematch budget** of 1, 2, 3… games: the
  round gets the **fewest possible rematches**. Old opponents are tried after every new
  one, those met fewer times and longer ago first.
- In a rematch the colours of their last game are **reversed**, unless a player absolutely
  needs the other colour (3.4).
- If every player already had a bye, the bye goes to the player with the fewest byes,
  the one whose last bye is oldest first.
- The Pairings page marks such boards **"Rematch"** or **"2nd bye"** and shows how many
  rematches the round has.

**Example (unit test `FourPlayersFiveRounds_…`):** 4 players, 5 rounds. Rounds 1-3 are a
complete round robin (no rematch). Rounds 4 and 5 are made only of rematches, and nobody
meets the same opponent a third time.

## 4. Limitations (honest list)

- This is not the FIDE Dutch system. There are no formal "upfloater/downfloater" history
  rules, no exchange limits, and so on. Score groups, rematches, byes and colours are
  handled as described above.
- Apart from the absolute-clash rule above, colour rules are **preferences**. Only when no
  other pairing exists can a player receive the same colour three times. A stress test
  (200 random tournaments of 8–50 players, 5–9 rounds) checks that the colour difference
  stays within ±2.
- Near the end of a tournament with few players, there may be **no valid pairing** without
  a rematch. For example, after three rounds in which {P1,P2,P3} met only {P4,P5,P6}, the
  remaining games form two triangles and cannot be paired. Without the "Allow rematches"
  option the program says why and asks whether to switch it on (2.2.3). With the option, it
  pairs the round with a single rematch (section 3.9).
- Ratings are used for seeding and ordering only. They are never recalculated.

## 5. Tie-breaks

Players with the same points are separated by these tie-breaks, **in this order**
(the order is fixed for every SwissGrid tournament):

| | Tie-break | Definition |
|---|---|---|
| TB1 | **Buchholz Cut-1** | Buchholz without the lowest contribution |
| TB2 | **Buchholz** | Sum of the contributions of every round (see below) |
| TB3 | **Sonneborn-Berger** | For each game: points scored × the opponent's score (a win counts the opponent's full score, a draw half of it) |
| TB4 | **Direct encounter** | Points scored in the games played between the tied players; used only when all of them met each other |
| TB5 | **Games won** | Number of games won over the board (forfeit wins and byes not counted) |
| — | **Arbiter's decision** | Only for first place, after the tournament is finished: the winner of a play-off game or of a drawing of lots, recorded on the Final Results screen |

**Contribution of a round to Buchholz:**

- a game played over the board → the opponent's **current (final) score**;
- an **unplayed round** (bye, forfeit for or against, round missed by a late entry or after
  a withdrawal) → the player's **own** score. This is FIDE C.07 (2023) Article 16.4: the
  round counts as a game against a "dummy" opponent who finished with the same score.
- A game still waiting for a result adds nothing yet.

For Sonneborn-Berger an unplayed round counts as *points obtained in that round × the
player's own score* (same rule). Simplification (documented): the opponents' scores are
their real scores; the adjustment of the opponents' own unplayed rounds (Art. 16.3) is not
applied.

Everything is recalculated every time the standings are shown, so it is never stale.

### Worked example (same games as the unit test `Buchholz_IsTheSumOfTheOpponentsPoints`)

| Round | Board 1 | Board 2 |
|---|---|---|
| 1 | P1 – P3 **1-0** | P2 – P4 **½-½** |
| 2 | P1 – P2 **½-½** | P3 – P4 **0-1** |

| Player | Points | Opponents' scores | TB1 BH-C1 | TB2 BH | TB3 SB | TB5 Won |
|---|---|---|---|---|---|---|
| P1 | **1.5** | P3 (0), P2 (1) | 1 | 1 | 1×0 + ½×1 = 0.5 | 1 |
| P4 | **1.5** | P2 (1), P3 (0) | 1 | 1 | ½×1 + 1×0 = 0.5 | 1 |
| P2 | **1** | P4 (1.5), P1 (1.5) | 1.5 | 3 | | |
| P3 | **0** | P1 (1.5), P4 (1.5) | 1.5 | 3 | | |

P1 and P4 are equal on every tie-break (they did not meet, so TB4 does not apply). If the
tournament ended like this, they share first place until the arbiter records the winner of
a play-off.

Example with a bye (unit test `Buchholz_CountsAByeAsADummyOpponentWithTheOwnScore`):
3 players; round 1 P1–P2 1-0, P3 bye; round 2 P3–P1 ½-½, P2 bye. P2 has 1 point; its
Buchholz is P1 (1.5) + its own score for the bye (1) = **2.5**.

## 6. Standings and ties

1. Sort by **points**, then TB1 … TB5 (all descending).
2. Players equal on **everything** share the same rank, using standard competition ranking:
   1, 2=, 2=, 4. The rank is displayed as `2=` and the row is highlighted.
3. Rating and name are used only as a *stable display order* among fully tied players.
4. For **first place only**, after the tournament is finished, the arbiter's decision
   makes one winner (rank 1); the other tied players get rank 2.

## 7. Correcting a result

While the tournament is in progress the arbiter can correct the result of **any** round
(Results screen, round tabs). Points and tie-breaks are recalculated at once. The pairings
of later rounds are **not** changed: they were correct with the information known when
they were made (Swiss-Manager works the same way). After "Finish tournament" results are
read-only.
