using System.Globalization;
using SwissGrid.Core.Models;
using SwissGrid.Core.Standings;
using SwissGrid.Infrastructure.Export;

namespace SwissGrid.Tests;

/// <summary>
/// Checks the TRF file against the FIDE TRF-16 description: fixed columns, round fields that
/// agree for both players of a game, byes, absences, round dates, names and federations.
/// </summary>
public class TrfExporterTests
{
    private static (Tournament Tournament, string[] Lines) Exported(Action<Tournament, Core.Services.TournamentService>? play = null)
    {
        var t = new Tournament("Club Open", "Beirut", new DateTime(2026, 3, 1), 2);
        t.AddPlayer("Alice Smith", 2100, nationality: "lbn");
        t.AddPlayer("Bob Haddad", 1950, nationality: "Lebanon");
        t.AddPlayer("Carla Maria Azar", 1800);
        t.AddPlayer("Nasr, Dani", 1700);
        t.AddPlayer("Eva", 0);
        t.Start();
        var service = TestData.CreateService();
        if (play != null)
        {
            play(t, service);
        }
        else
        {
            service.GenerateNextRound(t);
            TestData.HigherRatedWins(t);
            service.GenerateNextRound(t);
            TestData.HigherRatedWins(t);
        }

        string trf = TrfExporter.Export(t, new StandingsCalculator().Calculate(t));
        return (t, trf.Split("\r\n", StringSplitOptions.RemoveEmptyEntries));
    }

    private static string Field(string line, int from, int to) =>
        line.Length < from ? string.Empty : line[(from - 1)..Math.Min(to, line.Length)];

    [Fact]
    public void RoundFields_AgreeForBothPlayers_AndByesUseU()
    {
        (Tournament t, string[] lines) = Exported();
        Dictionary<int, string> byRank = lines.Where(l => l.StartsWith("001"))
            .ToDictionary(l => int.Parse(Field(l, 5, 8), CultureInfo.InvariantCulture));

        int byes = 0;
        foreach ((int rank, string line) in byRank)
        {
            for (int round = 1; round <= t.Rounds.Count; round++)
            {
                int col = 92 + 10 * (round - 1);
                string opponent = Field(line, col, col + 3);
                string colour = Field(line, col + 5, col + 5);
                string result = Field(line, col + 7, col + 7);

                if (opponent == "0000")
                {
                    Assert.Equal("-", colour);
                    Assert.Equal("U", result); // pairing-allocated bye
                    byes++;
                    continue;
                }

                // The opponent's line names this player back, with the other colour and result.
                string other = byRank[int.Parse(opponent, CultureInfo.InvariantCulture)];
                Assert.Equal(rank.ToString("0000", CultureInfo.InvariantCulture), Field(other, col, col + 3));
                Assert.Equal(colour == "w" ? "b" : "w", Field(other, col + 5, col + 5));
                string expected = result switch { "1" => "0", "0" => "1", _ => "=" };
                Assert.Equal(expected, Field(other, col + 7, col + 7));
            }
        }

        Assert.Equal(t.Rounds.Count, byes); // 5 players: one bye per round
    }

    [Fact]
    public void Names_AreLastnameFirstname_AndFederationIsAThreeLetterCode()
    {
        (_, string[] lines) = Exported();
        string Line(string name) => lines.Single(l => l.StartsWith("001") && l.Contains(name));

        Assert.Equal("Smith, Alice", Field(Line("Smith"), 15, 47).TrimEnd());
        Assert.Equal("Azar, Carla Maria", Field(Line("Azar"), 15, 47).TrimEnd());
        Assert.Equal("Nasr, Dani", Field(Line("Nasr"), 15, 47).TrimEnd()); // already has a comma
        Assert.Equal("Eva", Field(Line("Eva"), 15, 47).TrimEnd());          // one word: unchanged

        Assert.Equal("LBN", Field(Line("Smith"), 54, 56));                 // "lbn" → upper case
        Assert.Equal(string.Empty, Field(Line("Haddad"), 54, 56).Trim());  // "Lebanon" is not a code
    }

    [Fact]
    public void RoundDates_AreInTheRoundColumns()
    {
        (Tournament t, string[] lines) = Exported();
        string dates = lines.Single(l => l.StartsWith("132"));

        foreach (Round round in t.Rounds)
        {
            int col = 92 + 10 * (round.Number - 1);
            Assert.Equal(round.CreatedAt.ToString("yy/MM/dd", CultureInfo.InvariantCulture), Field(dates, col, col + 7));
        }
    }

    [Fact]
    public void WithdrawnPlayer_IsAbsent_WithZ()
    {
        (Tournament t, string[] lines) = Exported((t, service) =>
        {
            service.GenerateNextRound(t);
            TestData.HigherRatedWins(t);
            t.WithdrawPlayer(t.Players.Single(p => p.FullName == "Eva").Id);
            service.GenerateNextRound(t);
            TestData.HigherRatedWins(t);
        });

        string eva = lines.Single(l => l.StartsWith("001") && l.Contains("Eva"));
        Assert.Equal("0000 - Z", Field(eva, 102, 109));
    }

    [Fact]
    public void IncompleteRound_IsRefused_BecauseABlankResultMeansAbsent()
    {
        var t = new Tournament("Club Open", "Beirut", new DateTime(2026, 3, 1), 2);
        t.AddPlayer("Alice", 2100);
        t.AddPlayer("Bob", 1950);
        t.AddPlayer("Carla", 1800);
        t.Start();
        TestData.CreateService().GenerateNextRound(t);

        Assert.Contains("Round 1 is not complete", TrfExporter.GetExportProblem(t));
        Assert.Throws<InvalidOperationException>(() => TrfExporter.Export(t, new StandingsCalculator().Calculate(t)));
    }
}
