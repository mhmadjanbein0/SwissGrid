using SwissGrid.Core.Models;
using SwissGrid.Core.Ratings;

namespace SwissGrid.Core.Standings;

/// <summary>
/// Calculates points, tie-breaks and the ranking from the recorded results.
///
/// Order (FIDE-style, fixed for every SwissGrid tournament):
/// <list type="number">
///   <item>Points (win 1, draw ½, loss 0, bye 1, forfeit win 1).</item>
///   <item>Buchholz Cut-1.</item>
///   <item>Buchholz.</item>
///   <item>Sonneborn-Berger.</item>
///   <item>Direct encounter (only when all tied players met each other).</item>
///   <item>Number of games won over the board.</item>
///   <item>If first place is STILL shared: the arbiter's decision (play-off or drawing of
///         lots), stored in <see cref="Tournament.PlayoffWinnerId"/>.</item>
/// </list>
/// Players equal on everything share the rank ("1, 2=, 2=, 4"). Rating and name only give
/// a stable display order among them. Nothing is stored: everything is recalculated.
/// </summary>
public class StandingsCalculator
{
    public IReadOnlyList<StandingEntry> Calculate(Tournament tournament)
    {
        List<Row> rows = BuildRows(tournament);
        IReadOnlyDictionary<int, RatingResult> ratings = RatingCalculator.Calculate(tournament);

        // Rank by the full tie-break key (before the arbiter decision).
        var standings = new List<StandingEntry>();
        int? playoffWinner = tournament.PlayoffWinnerId;
        List<Row> tiedFirst = rows.Where(r => CountBetter(rows, r) == 0).ToList();
        bool useDecision = playoffWinner != null && tiedFirst.Count > 1 && tiedFirst.Any(r => r.Id == playoffWinner);

        if (useDecision)
        {
            // The chosen player goes first; the others of the tied group follow with rank 2.
            Row winner = tiedFirst.Single(r => r.Id == playoffWinner);
            rows.Remove(winner);
            rows.Insert(0, winner);
        }

        foreach (Row row in rows)
        {
            int rank = 1 + CountBetter(rows, row);
            bool isTied = rows.Any(other => other != row && Compare(other, row) == 0);
            bool decided = false;

            if (useDecision && tiedFirst.Contains(row))
            {
                decided = row.Id == playoffWinner;
                rank = decided ? 1 : 2;
                isTied = !decided && tiedFirst.Count > 2;
            }

            standings.Add(new StandingEntry(
                rank, isTied, row.Participant.Player, row.Participant.Points,
                row.BuchholzCut1, row.Buchholz, row.SonnebornBerger, row.DirectEncounter,
                row.Participant.Wins, row.Participant.PlayedGames.Count, row.Participant.HasReceivedBye, decided,
                ratings[row.Id]));
        }

        return standings;
    }

    /// <summary>
    /// The winner. Several entries only when first place is shared on every tie-break and
    /// the arbiter has not decided yet.
    /// </summary>
    public IReadOnlyList<StandingEntry> GetWinners(Tournament tournament)
    {
        return Calculate(tournament).Where(s => s.Rank == 1).ToList();
    }

    /// <summary>IDs of the players equal on points and every tie-break for first place.</summary>
    public IReadOnlyList<int> GetTiedForFirst(Tournament tournament)
    {
        List<Row> rows = BuildRows(tournament);
        return rows.Where(r => CountBetter(rows, r) == 0).Select(r => r.Id).ToList();
    }

    private static List<Row> BuildRows(Tournament tournament)
    {
        IReadOnlyList<TournamentParticipant> participants = tournament.GetParticipants();
        Dictionary<int, decimal> pointsById = participants.ToDictionary(p => p.PlayerId, p => p.Points);
        int roundsPlayed = tournament.Rounds.Count;

        List<Row> rows = participants.Select(p => new Row(
            p,
            TieBreaks.BuchholzCut1(p, pointsById, roundsPlayed),
            TieBreaks.Buchholz(p, pointsById, roundsPlayed),
            TieBreaks.SonnebornBerger(p, pointsById))).ToList();

        // Direct encounter is computed inside each group still equal on the first four values.
        foreach (var group in rows.GroupBy(r => (r.Participant.Points, r.BuchholzCut1, r.Buchholz, r.SonnebornBerger)))
        {
            IReadOnlyDictionary<int, decimal>? scores = TieBreaks.DirectEncounter(group.Select(r => r.Participant).ToList());
            if (scores == null)
            {
                continue;
            }

            foreach (Row row in group)
            {
                row.DirectEncounter = scores[row.Id];
            }
        }

        return rows
            .OrderBy(r => r, Comparer<Row>.Create(Compare))
            .ThenByDescending(r => r.Participant.Player.Rating)                              // display order only
            .ThenBy(r => r.Participant.Player.FullName, StringComparer.OrdinalIgnoreCase)    // display order only
            .ToList();
    }

    private static int CountBetter(List<Row> rows, Row row) => rows.Count(other => Compare(other, row) < 0);

    /// <summary>Negative when <paramref name="a"/> is ranked above <paramref name="b"/>.</summary>
    private static int Compare(Row a, Row b)
    {
        int result = b.Participant.Points.CompareTo(a.Participant.Points);
        if (result != 0) return result;
        result = b.BuchholzCut1.CompareTo(a.BuchholzCut1);
        if (result != 0) return result;
        result = b.Buchholz.CompareTo(a.Buchholz);
        if (result != 0) return result;
        result = b.SonnebornBerger.CompareTo(a.SonnebornBerger);
        if (result != 0) return result;
        result = (b.DirectEncounter ?? 0m).CompareTo(a.DirectEncounter ?? 0m);
        if (result != 0) return result;
        return b.Participant.Wins.CompareTo(a.Participant.Wins);
    }

    private sealed class Row
    {
        public Row(TournamentParticipant participant, decimal buchholzCut1, decimal buchholz, decimal sonnebornBerger)
        {
            Participant = participant;
            BuchholzCut1 = buchholzCut1;
            Buchholz = buchholz;
            SonnebornBerger = sonnebornBerger;
        }

        public TournamentParticipant Participant { get; }

        public int Id => Participant.PlayerId;

        public decimal BuchholzCut1 { get; }

        public decimal Buchholz { get; }

        public decimal SonnebornBerger { get; }

        public decimal? DirectEncounter { get; set; }
    }
}
