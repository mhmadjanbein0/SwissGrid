using SwissGrid.Core.Models;

namespace SwissGrid.Core.Ratings;

/// <summary>
/// Estimates each player's rating change (Elo) and performance rating from the games played
/// over the board, with the FIDE method:
/// <list type="bullet">
///   <item>Expected score of every game from the FIDE probability table; a rating difference
///         of more than 400 counts as 400.</item>
///   <item>Change = K × (points scored − expected points).</item>
///   <item>K = 40 for a player under 18 (at the end of the year) rated under 2300, 20 under 2400,
///         10 from 2400.</item>
///   <item>Byes, forfeits and games against unrated players (rating 0) are not rated.
///         An unrated player gets no change.</item>
/// </list>
/// This is an ESTIMATE: the official change is calculated by FIDE or the national federation
/// (they also know the number of games a new player has, which changes K).
/// </summary>
public static class RatingCalculator
{
    public const int MaxRatingDifference = 400;

    // FIDE rating regulations, table 8.1.2: highest difference for each expected score of the
    // higher-rated player, from 0.50 up to 0.92 (a difference of 400 gives 0.92).
    private static readonly int[] ExpectedScoreUpperBounds =
    {
        3, 10, 17, 25, 32, 39, 46, 53, 61, 68, 76, 83, 91, 98, 106, 113, 121, 129, 137, 145, 153,
        162, 170, 179, 188, 197, 206, 215, 225, 235, 245, 256, 267, 278, 290, 302, 315, 328, 344,
        357, 374, 391, 411
    };

    // FIDE table 8.1.1: rating difference dp for a score percentage p = 0.50 ... 1.00.
    private static readonly int[] PerformanceDp =
    {
        0, 7, 14, 21, 29, 36, 43, 50, 57, 65, 72, 80, 87, 95, 102, 110, 117, 125, 133, 141, 149,
        158, 166, 175, 184, 193, 202, 211, 220, 230, 240, 251, 262, 273, 284, 296, 309, 322, 336,
        351, 366, 383, 401, 422, 444, 470, 501, 538, 589, 677, 800
    };

    /// <summary>The rating result of every player, by player ID.</summary>
    public static IReadOnlyDictionary<int, RatingResult> Calculate(Tournament tournament)
    {
        Dictionary<int, Player> players = tournament.Players.ToDictionary(p => p.Id);
        var results = new Dictionary<int, RatingResult>();

        foreach (TournamentParticipant participant in tournament.GetParticipants())
        {
            Player player = participant.Player;
            var ratedGames = participant.PlayedGames
                .Select(g => (Opponent: players[g.OpponentId].Rating, g.Points))
                .Where(g => g.Opponent > 0)
                .ToList();

            if (ratedGames.Count == 0)
            {
                results[player.Id] = RatingResult.NoGames(player.Id);
                continue;
            }

            decimal score = ratedGames.Sum(g => g.Points);
            double averageOpponent = ratedGames.Average(g => g.Opponent);
            int performance = (int)Math.Round(averageOpponent) + PerformanceDifference((double)score / ratedGames.Count);

            if (player.Rating <= 0)
            {
                results[player.Id] = new RatingResult(player.Id, ratedGames.Count, score, null, null, null, performance);
                continue;
            }

            double expected = ratedGames.Sum(g => ExpectedScore(player.Rating, g.Opponent));
            int k = KFactor(player, tournament.StartDate);
            double change = Math.Round(k * ((double)score - expected), 1) + 0.0; // + 0.0 turns "-0" into "0"
            results[player.Id] = new RatingResult(player.Id, ratedGames.Count, score, Math.Round(expected, 2), k, change,
                performance);
        }

        return results;
    }

    /// <summary>Expected score of a player against an opponent (FIDE table, 400-point limit).</summary>
    public static double ExpectedScore(int rating, int opponentRating)
    {
        int difference = Math.Min(Math.Abs(rating - opponentRating), MaxRatingDifference);
        int step = Array.FindIndex(ExpectedScoreUpperBounds, bound => difference <= bound);
        double higher = 0.50 + 0.01 * (step < 0 ? ExpectedScoreUpperBounds.Length : step);
        return rating >= opponentRating ? higher : Math.Round(1 - higher, 2);
    }

    /// <summary>FIDE development coefficient K.</summary>
    public static int KFactor(Player player, DateTime tournamentDate)
    {
        if (player.DateOfBirth != null && player.Rating < 2300)
        {
            int ageAtEndOfYear = tournamentDate.Year - player.DateOfBirth.Value.Year;
            if (ageAtEndOfYear < 18)
            {
                return 40;
            }
        }

        return player.Rating < 2400 ? 20 : 10;
    }

    /// <summary>Rating difference dp for a score percentage (0 to 1), FIDE table.</summary>
    public static int PerformanceDifference(double percentage)
    {
        int hundredths = (int)Math.Round(Math.Clamp(percentage, 0, 1) * 100, MidpointRounding.AwayFromZero);
        return hundredths >= 50 ? PerformanceDp[hundredths - 50] : -PerformanceDp[50 - hundredths];
    }
}

/// <summary>
/// Rating result of one player. <see cref="Change"/> and <see cref="NewRating"/> are null for an
/// unrated player; <see cref="Performance"/> is null when no rated game was played.
/// </summary>
public record RatingResult(
    int PlayerId,
    int RatedGames,
    decimal Score,
    double? ExpectedScore,
    int? K,
    double? Change,
    int? Performance)
{
    public static RatingResult NoGames(int playerId) => new(playerId, 0, 0, null, null, null, null);
}
