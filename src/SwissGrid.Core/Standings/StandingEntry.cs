using SwissGrid.Core.Models;
using SwissGrid.Core.Ratings;

namespace SwissGrid.Core.Standings;

/// <summary>
/// One line of the standings table. Created by <see cref="StandingsCalculator"/>.
/// </summary>
public class StandingEntry
{
    public StandingEntry(
        int rank,
        bool isTied,
        Player player,
        decimal points,
        decimal buchholzCut1,
        decimal buchholz,
        decimal sonnebornBerger,
        decimal? directEncounter,
        int wins,
        int gamesPlayed,
        bool hadBye,
        bool decidedByArbiter,
        RatingResult? rating = null)
    {
        Rating = rating ?? RatingResult.NoGames(player.Id);
        Rank = rank;
        IsTied = isTied;
        Player = player;
        Points = points;
        BuchholzCut1 = buchholzCut1;
        Buchholz = buchholz;
        SonnebornBerger = sonnebornBerger;
        DirectEncounter = directEncounter;
        Wins = wins;
        GamesPlayed = gamesPlayed;
        HadBye = hadBye;
        DecidedByArbiter = decidedByArbiter;
    }

    /// <summary>
    /// Shared ("1-2-2-4") ranking: players equal on points AND every tie-break share the same rank.
    /// </summary>
    public int Rank { get; }

    /// <summary>True when at least one other player is equal on points and on every tie-break.</summary>
    public bool IsTied { get; }

    /// <summary>Rank for display, e.g. "2=" when tied.</summary>
    public string RankText => IsTied ? $"{Rank}=" : Rank.ToString();

    public Player Player { get; }

    public decimal Points { get; }

    /// <summary>Tie-break 1: Buchholz without the weakest opponent.</summary>
    public decimal BuchholzCut1 { get; }

    /// <summary>Tie-break 2: sum of the opponents' scores.</summary>
    public decimal Buchholz { get; }

    /// <summary>Tie-break 3: Sonneborn-Berger.</summary>
    public decimal SonnebornBerger { get; }

    /// <summary>Tie-break 4: points in the games between the tied players; null when not applicable.</summary>
    public decimal? DirectEncounter { get; }

    public string DirectEncounterText => DirectEncounter?.ToString("0.#") ?? "–";

    /// <summary>Tie-break 5: games won over the board.</summary>
    public int Wins { get; }

    /// <summary>Games played over the board.</summary>
    public int GamesPlayed { get; }

    public bool HadBye { get; }

    public bool IsWithdrawn => Player.IsWithdrawn;

    /// <summary>True for the player the arbiter chose when first place stayed shared.</summary>
    public bool DecidedByArbiter { get; }

    /// <summary>Estimated rating change and performance (see <see cref="RatingCalculator"/>).</summary>
    public RatingResult Rating { get; }

    /// <summary>"+12.4", "-3", "0" or empty when there is no change to show.</summary>
    public string RatingChangeText => Rating.Change switch
    {
        null => string.Empty,
        > 0 => "+" + Rating.Change.Value.ToString("0.#"),
        _ => Rating.Change.Value.ToString("0.#")
    };

    public string PerformanceText => Rating.Performance?.ToString() ?? string.Empty;
}
