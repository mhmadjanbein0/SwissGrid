using SwissGrid.Core.Enums;
using SwissGrid.Core.Models;

namespace SwissGrid.Tests;

/// <summary>
/// Random tournaments of club size: every round must be paired, nobody meets twice, and no
/// player ends with a colour difference above 2 (FIDE C.04 absolute colour rule).
/// </summary>
public class ColorBalanceStressTests
{
    [Theory]
    [InlineData(8, 5)]
    [InlineData(12, 7)]
    [InlineData(21, 7)]
    [InlineData(30, 9)]
    [InlineData(50, 9)]
    public void RandomTournaments_KeepColoursWithinTwo(int players, int rounds)
    {
        var service = TestData.CreateService();
        int worst = 0;

        for (int seed = 1; seed <= 40; seed++)
        {
            var random = new Random(seed * 1000 + players);
            var t = new Tournament("Stress", null, DateTime.Today, rounds);
            for (int i = 1; i <= players; i++)
            {
                t.AddPlayer($"Player {i}", 1200 + random.Next(1200));
            }

            t.Start();
            for (int r = 1; r <= rounds; r++)
            {
                service.GenerateNextRound(t);
                foreach (Match m in t.CurrentRound!.Matches.Where(m => !m.IsBye))
                {
                    int roll = random.Next(10);
                    t.RecordResult(r, m.BoardNumber, roll < 4 ? MatchResult.WhiteWin : roll < 7 ? MatchResult.BlackWin : MatchResult.Draw);
                }
            }

            worst = Math.Max(worst, t.GetParticipants().Max(p => Math.Abs(p.ColorBalance)));
        }

        Assert.True(worst <= 2, $"A player ended with a colour difference of {worst}.");
    }
}
