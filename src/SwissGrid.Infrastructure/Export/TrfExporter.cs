using System.Globalization;
using System.Text;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Models;
using SwissGrid.Core.Standings;

namespace SwissGrid.Infrastructure.Export;

/// <summary>
/// Writes the tournament in the FIDE Tournament Report File format (TRF-16), the text
/// format used to send a tournament for rating and read by other pairing programs.
///
/// Every line has fixed columns. Header lines start with a code (012 = name, 022 = city...);
/// each player has one "001" line with the starting rank, title, name, rating, FIDE ID,
/// birth date, points, rank and, for every round, opponent / colour / result.
/// </summary>
public static class TrfExporter
{
    private const int FirstRoundColumn = 92;
    private const int RoundWidth = 10;

    public static string Export(Tournament tournament, IReadOnlyList<StandingEntry> standings)
    {
        var text = new StringBuilder();
        void Header(string code, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                text.Append(code).Append(' ').Append(value).Append("\r\n");
            }
        }

        Header("012", tournament.Name);
        Header("022", tournament.Location);
        Header("042", Date(tournament.StartDate));
        Header("052", Date(tournament.Info.EndDate ?? tournament.StartDate));
        Header("062", tournament.Players.Count.ToString(CultureInfo.InvariantCulture));
        Header("072", tournament.Players.Count(p => p.Rating > 0).ToString(CultureInfo.InvariantCulture));
        Header("092", "Individual: Swiss-System");
        Header("102", tournament.Info.ChiefArbiter);
        Header("112", tournament.Info.DeputyArbiter);
        Header("122", tournament.Info.TimeControl);

        Dictionary<int, int> startingRank = StartingRanks(tournament);
        Dictionary<int, StandingEntry> standingById = standings.ToDictionary(s => s.Player.Id);

        foreach (Player player in tournament.Players.OrderBy(p => startingRank[p.Id]))
        {
            text.Append(PlayerLine(tournament, player, startingRank, standingById[player.Id])).Append("\r\n");
        }

        text.Append("XXR ").Append(tournament.NumberOfRounds.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
        return text.ToString();
    }

    /// <summary>
    /// Starting rank (pairing number): highest rating first, then name, the same order the
    /// pairing engine uses for seeding.
    /// </summary>
    public static Dictionary<int, int> StartingRanks(Tournament tournament)
    {
        return tournament.Players
            .OrderByDescending(p => p.Rating)
            .ThenBy(p => p.FullName, StringComparer.OrdinalIgnoreCase)
            .Select((p, index) => (p.Id, Rank: index + 1))
            .ToDictionary(x => x.Id, x => x.Rank);
    }

    private static string PlayerLine(Tournament tournament, Player player, Dictionary<int, int> startingRank,
                                     StandingEntry standing)
    {
        int width = FirstRoundColumn - 1 + RoundWidth * tournament.Rounds.Count;
        var line = new char[Math.Max(width, 89)];
        Array.Fill(line, ' ');

        Put(line, 1, "001");
        Put(line, 5, Right(startingRank[player.Id].ToString(CultureInfo.InvariantCulture), 4));
        Put(line, 11, Right(player.HasTitle ? player.Title.ToString() : string.Empty, 3));
        Put(line, 15, Left(player.FullName, 33));
        Put(line, 49, Right(player.Rating > 0 ? player.Rating.ToString(CultureInfo.InvariantCulture) : string.Empty, 4));
        Put(line, 58, Right(player.FideId?.ToString(CultureInfo.InvariantCulture) ?? string.Empty, 11));
        Put(line, 70, player.DateOfBirth == null ? string.Empty : Date(player.DateOfBirth.Value));
        Put(line, 81, Right(standing.Points.ToString("0.0", CultureInfo.InvariantCulture), 4));
        Put(line, 86, Right(standing.Rank.ToString(CultureInfo.InvariantCulture), 4));

        foreach (Round round in tournament.Rounds)
        {
            int column = FirstRoundColumn + RoundWidth * (round.Number - 1);
            Match? match = round.Matches.FirstOrDefault(m => m.Involves(player.Id));
            (string opponent, char colour, char result) = RoundCell(match, player.Id, startingRank);
            Put(line, column, opponent);
            Put(line, column + 5, colour.ToString());
            Put(line, column + 7, result.ToString());
        }

        return new string(line).TrimEnd();
    }

    private static (string Opponent, char Colour, char Result) RoundCell(Match? match, int playerId,
                                                                        Dictionary<int, int> startingRank)
    {
        if (match == null)
        {
            return ("0000", '-', 'Z'); // not paired (late entry or withdrawn): zero-point bye
        }

        if (match.IsBye)
        {
            return ("0000", '-', 'U'); // pairing-allocated bye: 1 point
        }

        int opponentId = match.GetOpponentId(playerId)!.Value;
        string opponent = startingRank[opponentId].ToString("0000", CultureInfo.InvariantCulture);
        char colour = match.WhitePlayerId == playerId ? 'w' : 'b';
        bool isWhite = colour == 'w';

        char result = match.Result switch
        {
            MatchResult.WhiteWin => isWhite ? '1' : '0',
            MatchResult.BlackWin => isWhite ? '0' : '1',
            MatchResult.Draw => '=',
            MatchResult.WhiteForfeitWin => isWhite ? '+' : '-',
            MatchResult.BlackForfeitWin => isWhite ? '-' : '+',
            MatchResult.DoubleForfeit => '-',
            _ => ' ' // result not entered yet
        };

        return (opponent, colour, result);
    }

    private static string Date(DateTime date) => date.ToString("yyyy/MM/dd", CultureInfo.InvariantCulture);

    private static string Right(string value, int width) =>
        value.Length >= width ? value[..width] : value.PadLeft(width);

    private static string Left(string value, int width) =>
        value.Length >= width ? value[..width] : value.PadRight(width);

    /// <summary>Writes the text starting at a 1-based column.</summary>
    private static void Put(char[] line, int column, string value)
    {
        for (int i = 0; i < value.Length && column - 1 + i < line.Length; i++)
        {
            line[column - 1 + i] = value[i];
        }
    }
}
