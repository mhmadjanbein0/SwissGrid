using System.Globalization;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Models;
using SwissGrid.Core.Standings;

namespace SwissGrid.Infrastructure.Export;

/// <summary>
/// The texts shared by the PDF and Excel exports, so both files show the same header,
/// the same columns and the same round-by-round cells.
/// </summary>
public static class ExportContent
{
    /// <summary>The event information shown at the top: only the fields that are filled in.</summary>
    public static IReadOnlyList<(string Label, string Value)> InfoLines(Tournament t)
    {
        var lines = new List<(string, string)>();
        void Add(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                lines.Add((label, value));
            }
        }

        Add("Location", t.Location);
        Add("Dates", Dates(t));
        Add("Rounds", t.NumberOfRounds.ToString(CultureInfo.InvariantCulture));
        Add("Time control", t.Info.TimeControl);
        Add("Organizer", t.Info.Organizer);
        Add("Chief arbiter", t.Info.ChiefArbiter);
        Add("Deputy arbiter", t.Info.DeputyArbiter);
        return lines;
    }

    public static string Dates(Tournament t)
    {
        DateTime? end = t.Info.EndDate;
        return end == null || end == t.StartDate
            ? t.StartDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture)
            : $"{t.StartDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture)} – {end.Value.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}";
    }

    public static readonly string[] StandingsColumns =
        { "Rk.", "Title", "Name", "FIDE ID", "Rtg", "Pts", "TB1", "TB2", "TB3", "TB4", "TB5", "+/-", "Perf." };

    public const string TieBreakLegend =
        "TB1 Buchholz Cut-1 · TB2 Buchholz · TB3 Sonneborn-Berger · TB4 Direct encounter · TB5 Games won · " +
        "+/- estimated rating change · Perf. performance rating";

    public static string[] StandingsRow(StandingEntry s) => new[]
    {
        s.RankText,
        s.Player.HasTitle ? s.Player.Title.ToString() : string.Empty,
        s.Player.FullName + (s.Player.IsWithdrawn ? " (withdrawn)" : string.Empty) + (s.DecidedByArbiter ? " *" : string.Empty),
        s.Player.FideId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
        s.Player.Rating > 0 ? s.Player.Rating.ToString(CultureInfo.InvariantCulture) : "–",
        Points(s.Points),
        s.BuchholzCut1.ToString("0.#", CultureInfo.InvariantCulture),
        s.Buchholz.ToString("0.#", CultureInfo.InvariantCulture),
        s.SonnebornBerger.ToString("0.##", CultureInfo.InvariantCulture),
        s.DirectEncounter?.ToString("0.#", CultureInfo.InvariantCulture) ?? "–",
        s.Wins.ToString(CultureInfo.InvariantCulture),
        RatingChange(s),
        s.Rating.Performance?.ToString(CultureInfo.InvariantCulture) ?? string.Empty
    };

    public static readonly string[] PairingColumns = { "Bo.", "White", "Rtg", "Result", "Black", "Rtg" };

    public static string[] PairingRow(Match m, Tournament t)
    {
        Player white = t.GetPlayer(m.WhitePlayerId);
        if (m.IsBye)
        {
            return new[] { m.BoardNumber.ToString(CultureInfo.InvariantCulture), white.DisplayName, Rating(white), "1 (bye)", "Bye", string.Empty };
        }

        Player black = t.GetPlayer(m.BlackPlayerId!.Value);
        return new[]
        {
            m.BoardNumber.ToString(CultureInfo.InvariantCulture), white.DisplayName, Rating(white),
            m.HasResult ? m.ResultText : string.Empty, black.DisplayName, Rating(black)
        };
    }

    /// <summary>
    /// One cell of the crosstable: the opponent's final rank, the colour and the result, e.g. "5w1",
    /// "12b½", "–" for a round not played, "bye".
    /// </summary>
    public static string CrosstableCell(Tournament t, Round round, int playerId, IReadOnlyDictionary<int, int> rankById)
    {
        Match? m = round.Matches.FirstOrDefault(x => x.Involves(playerId));
        if (m == null)
        {
            return "–";
        }

        if (m.IsBye)
        {
            return "bye";
        }

        int opponent = m.GetOpponentId(playerId)!.Value;
        bool white = m.WhitePlayerId == playerId;
        string result = m.Result switch
        {
            MatchResult.Draw => "½",
            MatchResult.WhiteWin => white ? "1" : "0",
            MatchResult.BlackWin => white ? "0" : "1",
            MatchResult.WhiteForfeitWin => white ? "+" : "-",
            MatchResult.BlackForfeitWin => white ? "-" : "+",
            MatchResult.DoubleForfeit => "-",
            _ => string.Empty
        };

        return $"{rankById[opponent]}{(white ? "w" : "b")}{result}";
    }

    public static string Points(decimal points) =>
        points == decimal.Truncate(points)
            ? points.ToString("0", CultureInfo.InvariantCulture)
            : decimal.Truncate(points) == 0 ? "½" : decimal.Truncate(points).ToString(CultureInfo.InvariantCulture) + "½";

    public static string RatingChange(StandingEntry s) => s.Rating.Change switch
    {
        null => string.Empty,
        > 0 => "+" + s.Rating.Change.Value.ToString("0.#", CultureInfo.InvariantCulture),
        _ => s.Rating.Change.Value.ToString("0.#", CultureInfo.InvariantCulture)
    };

    private static string Rating(Player p) => p.Rating > 0 ? p.Rating.ToString(CultureInfo.InvariantCulture) : "–";
}
