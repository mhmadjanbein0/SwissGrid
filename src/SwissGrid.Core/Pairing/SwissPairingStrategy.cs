using SwissGrid.Core.Models;

namespace SwissGrid.Core.Pairing;

/// <summary>
/// A documented, simplified Swiss-system pairing (NOT a full FIDE Dutch implementation).
///
/// Algorithm (see docs/pairing-and-tie-break-rules.md for the full explanation):
/// <list type="number">
///   <item>Rank the players: points (desc), rating (desc), name, ID. Round 1 = rating order.</item>
///   <item>Odd number of players: give the bye to the lowest-ranked player who has not had
///         a bye (or a forfeit win) yet. If the others then cannot be paired, try the next lowest, and so on.</item>
///   <item>Pair with backtracking. Take the highest-ranked unpaired player and try opponents
///         in order of preference:
///         (a) players of the same score group, starting with the player half a group below
///             (top half vs bottom half: 1-5, 2-6, 3-7, 4-8 in a group of 8);
///         (b) then players from the nearest other score groups (a "float").
///         Opponents already met are never tried. Inside each part, opponents whose colour
///         wishes clash less are tried first (<see cref="ColorAllocator.GetConflictLevel"/>).
///         If the rest of the players cannot be paired after a choice, the choice is undone
///         and the next opponent is tried.</item>
///   <item>Assign colours with <see cref="ColorAllocator"/>; boards are numbered in pairing order.</item>
/// </list>
/// If no valid pairing exists, a clear failure is returned.
///
/// Rematches (only when the tournament allows them, for small local events): the normal
/// search above runs first, so a rematch is used only when it finds nothing. Then the search
/// is repeated with a "rematch budget" of 1, 2, 3... games, so the round has the FEWEST
/// possible rematches. Among old opponents, those met fewer times and longer ago are tried
/// first. If every player already had a bye, the bye goes to the player with the fewest
/// byes, the oldest one first.
/// </summary>
public class SwissPairingStrategy : PairingStrategy
{
    /// <summary>
    /// Safety limit for one backtracking search. Normal tournaments need only a few
    /// hundred steps; the limit protects the UI from freezing in pathological cases.
    /// </summary>
    public const int MaxSearchSteps = 200_000;

    public override string Name => "Swiss System";

    protected override PairingResult CreatePairings(IReadOnlyList<TournamentParticipant> participants, int roundNumber,
                                                    bool allowRematches = false)
    {
        List<TournamentParticipant> ranked = RankForPairing(participants);
        bool needsBye = ranked.Count % 2 == 1;

        // Odd number of players: lowest-ranked eligible player first.
        // FIDE C.04: a player who already won by forfeit should not get the bye either;
        // such players are tried only if nobody else can take it.
        List<TournamentParticipant> byeCandidates = ranked.Where(p => p.CanReceiveBye).Reverse()
            .Concat(ranked.Where(p => !p.HasReceivedBye && p.HasForfeitWin).Reverse())
            .ToList();

        // 1. The normal search: no rematch, no second bye.
        string failure;
        try
        {
            if (needsBye && byeCandidates.Count == 0)
            {
                failure = $"Round {roundNumber} needs a bye, but every player has already received one. " +
                          "A player cannot receive a second bye.";
            }
            else
            {
                // FIDE C.04: two players who both absolutely need the same colour should not
                // meet. Try without such games first; allow them only if nothing else works.
                List<BoardPairing>? boards =
                    TryPairingWithinLimit(ranked, needsBye ? byeCandidates : null, avoidColorClash: true) ??
                    TryPairing(ranked, needsBye ? byeCandidates : null, rematchBudget: 0, avoidColorClash: false);
                if (boards != null)
                {
                    return PairingResult.Success(boards);
                }

                failure = NoPairingMessage(roundNumber) + (needsBye ? " (Every eligible player was tried for the bye.)" : "");
            }
        }
        catch (SearchLimitReachedException)
        {
            failure = $"Round {roundNumber}: the pairing search was stopped because it took too long " +
                      "without finding a valid pairing.";
        }

        if (!allowRematches)
        {
            return PairingResult.Failure(failure);
        }

        // 2. Last resort: allow as few rematches as possible (and a second bye only if
        //    every player already had one).
        if (needsBye && byeCandidates.Count == 0)
        {
            byeCandidates = ranked
                .Select((p, index) => (Player: p, Index: index))
                .OrderBy(x => x.Player.ByeCount)
                .ThenBy(x => x.Player.LastByeRound)
                .ThenByDescending(x => x.Index) // lowest-ranked first
                .Select(x => x.Player)
                .ToList();
        }

        for (int budget = 0; budget <= ranked.Count / 2; budget++)
        {
            try
            {
                List<BoardPairing>? boards = TryPairing(ranked, needsBye ? byeCandidates : null, budget, avoidColorClash: false);
                if (boards != null)
                {
                    return PairingResult.Success(boards);
                }
            }
            catch (SearchLimitReachedException)
            {
                // Too long with this budget: a bigger budget is easier to satisfy.
            }
        }

        return PairingResult.Failure(failure);
    }

    /// <summary>The colour-strict first try: taking too long only means "use the normal search".</summary>
    private static List<BoardPairing>? TryPairingWithinLimit(
        List<TournamentParticipant> ranked, List<TournamentParticipant>? byeCandidates, bool avoidColorClash)
    {
        try
        {
            return TryPairing(ranked, byeCandidates, rematchBudget: 0, avoidColorClash);
        }
        catch (SearchLimitReachedException)
        {
            return null;
        }
    }

    /// <summary>
    /// Pairs the players with at most <paramref name="rematchBudget"/> rematches. With
    /// <paramref name="avoidColorClash"/>, two players who both absolutely need the same colour
    /// are never paired (one of them would reach a colour difference of 3, or a third game in a row
    /// with the same colour).
    /// With <paramref name="byeCandidates"/>, each candidate is tried for the bye in order.
    /// Returns null when impossible.
    /// </summary>
    private static List<BoardPairing>? TryPairing(
        List<TournamentParticipant> ranked,
        List<TournamentParticipant>? byeCandidates,
        int rematchBudget,
        bool avoidColorClash)
    {
        var search = new PairingSearch(rematchBudget, avoidColorClash);

        if (byeCandidates == null)
        {
            var pairs = search.FindPairs(ranked);
            return pairs == null ? null : BuildBoards(pairs, byePlayer: null);
        }

        foreach (TournamentParticipant candidate in byeCandidates)
        {
            List<TournamentParticipant> others = ranked.Where(p => p != candidate).ToList();
            var pairs = search.FindPairs(others);
            if (pairs != null)
            {
                return BuildBoards(pairs, candidate);
            }
        }

        return null;
    }

    /// <summary>
    /// Ranking used for pairing: points, then rating, then name and ID only to make
    /// the order deterministic. (This is NOT the standings order, which uses Buchholz.)
    /// </summary>
    public static List<TournamentParticipant> RankForPairing(IEnumerable<TournamentParticipant> participants)
    {
        return participants
            .OrderByDescending(p => p.Points)
            .ThenByDescending(p => p.Player.Rating)
            .ThenBy(p => p.Player.FullName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.PlayerId)
            .ToList();
    }

    private static List<BoardPairing> BuildBoards(
        List<(TournamentParticipant Higher, TournamentParticipant Lower)> pairs,
        TournamentParticipant? byePlayer)
    {
        var boards = new List<BoardPairing>();
        for (int i = 0; i < pairs.Count; i++)
        {
            boards.Add(ColorAllocator.AssignColors(pairs[i].Higher, pairs[i].Lower, i));
        }

        if (byePlayer != null)
        {
            boards.Add(new BoardPairing(byePlayer.PlayerId, null)); // the bye is always the last board
        }

        return boards;
    }

    private static string NoPairingMessage(int roundNumber) =>
        $"No valid pairing exists for round {roundNumber}: the remaining players cannot all be paired " +
        "without someone meeting an opponent for the second time.";

    /// <summary>
    /// The recursive backtracking search. A separate small class keeps the step counter
    /// and the rematch budget of one search away from the strategy object.
    /// </summary>
    private sealed class PairingSearch
    {
        private readonly int _rematchBudget;
        private readonly bool _avoidColorClash;
        private int _steps;

        public PairingSearch(int rematchBudget, bool avoidColorClash)
        {
            _rematchBudget = rematchBudget;
            _avoidColorClash = avoidColorClash;
        }

        /// <summary>
        /// Pairs all players of the ranked list, or returns null if impossible.
        /// </summary>
        public List<(TournamentParticipant Higher, TournamentParticipant Lower)>? FindPairs(
            List<TournamentParticipant> ranked)
        {
            var result = new List<(TournamentParticipant, TournamentParticipant)>();
            return TryPair(ranked, result, _rematchBudget) ? result : null;
        }

        private bool TryPair(
            List<TournamentParticipant> unpaired,
            List<(TournamentParticipant Higher, TournamentParticipant Lower)> result,
            int rematchesLeft)
        {
            if (unpaired.Count == 0)
            {
                return true; // everybody is paired
            }

            if (++_steps > MaxSearchSteps)
            {
                throw new SearchLimitReachedException();
            }

            // Quick check: players with no new opponent left each need a rematch, and one
            // rematch serves at most two of them. Stop if the budget cannot cover them.
            int stuck = CountPlayersWithoutNewOpponent(unpaired);
            if ((stuck + 1) / 2 > rematchesLeft)
            {
                return false;
            }

            TournamentParticipant top = unpaired[0];

            foreach (TournamentParticipant opponent in OrderCandidates(top, unpaired, rematchesLeft > 0))
            {
                if (_avoidColorClash && ColorAllocator.GetConflictLevel(top, opponent) == (int)PreferenceStrength.Absolute)
                {
                    continue;
                }

                bool isRematch = top.HasPlayed(opponent.PlayerId);
                result.Add((top, opponent));

                List<TournamentParticipant> rest = unpaired.Where(p => p != top && p != opponent).ToList();
                if (TryPair(rest, result, isRematch ? rematchesLeft - 1 : rematchesLeft))
                {
                    return true;
                }

                result.RemoveAt(result.Count - 1); // undo and try the next opponent
            }

            return false;
        }

        private static int CountPlayersWithoutNewOpponent(List<TournamentParticipant> unpaired) =>
            unpaired.Count(player => !unpaired.Any(other => other != player && !player.HasPlayed(other.PlayerId)));

        /// <summary>
        /// Opponents for <paramref name="top"/> in order of preference (see class summary).
        /// Old opponents come last, and only when <paramref name="includeRematches"/> is true.
        /// </summary>
        private static IEnumerable<TournamentParticipant> OrderCandidates(
            TournamentParticipant top,
            List<TournamentParticipant> unpaired,
            bool includeRematches)
        {
            // The score group of the top player, in ranking order (top is at index 0).
            List<TournamentParticipant> group = unpaired.Where(p => p.Points == top.Points).ToList();
            int half = group.Count / 2;

            // (a) Same score group: first the bottom half from its top (index half, half+1, ...),
            //     then the top half from the bottom (index half-1, half-2, ..., 1).
            var sameGroupOrder = new List<TournamentParticipant>();
            for (int i = Math.Max(half, 1); i < group.Count; i++)
            {
                sameGroupOrder.Add(group[i]);
            }

            for (int i = half - 1; i >= 1; i--)
            {
                sameGroupOrder.Add(group[i]);
            }

            // No rematch here. Inside the score group, opponents whose colour wishes clash
            // less come first; OrderBy is stable, so equal clash levels keep the
            // "top half vs bottom half" order above.
            IEnumerable<TournamentParticipant> allowedSameGroup = sameGroupOrder
                .Where(p => !top.HasPlayed(p.PlayerId))
                .OrderBy(p => ColorAllocator.GetConflictLevel(top, p));

            // (b) Other score groups: nearest score first, then smaller colour clash,
            //     then ranking order.
            IEnumerable<TournamentParticipant> allowedOthers = unpaired
                .Where(p => p.Points != top.Points && !top.HasPlayed(p.PlayerId))
                .Select((p, index) => (Player: p, Index: index))
                .OrderBy(x => Math.Abs(x.Player.Points - top.Points))
                .ThenBy(x => ColorAllocator.GetConflictLevel(top, x.Player))
                .ThenBy(x => x.Index)
                .Select(x => x.Player);

            List<TournamentParticipant> candidates = allowedSameGroup.Concat(allowedOthers).ToList();

            // (c) Only when rematches are allowed: old opponents, met fewer times and
            //     longer ago first, then nearest score.
            if (includeRematches)
            {
                candidates.AddRange(unpaired
                    .Skip(1)
                    .Where(p => top.HasPlayed(p.PlayerId))
                    .Select((p, index) => (Player: p, Index: index))
                    .OrderBy(x => top.TimesPlayed(x.Player.PlayerId))
                    .ThenBy(x => top.LastRoundAgainst(x.Player.PlayerId))
                    .ThenBy(x => Math.Abs(x.Player.Points - top.Points))
                    .ThenBy(x => x.Index)
                    .Select(x => x.Player));
            }

            return candidates;
        }
    }

    private sealed class SearchLimitReachedException : Exception
    {
    }
}
