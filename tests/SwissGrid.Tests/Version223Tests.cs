using ClosedXML.Excel;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Models;
using SwissGrid.Core.Pairing;
using SwissGrid.Core.Ratings;
using SwissGrid.Core.Standings;
using SwissGrid.Infrastructure.Export;
using SwissGrid.Infrastructure.Persistence;

namespace SwissGrid.Tests;

/// <summary>Tests of the 2.2.3 fixes: dead-end tournaments and exports with unusual names.</summary>
public class Version223Tests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SwissGridTests-" + Guid.NewGuid());

    public Version223Tests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>
    /// 6 players: after 3 rounds P1-P3 met only P4-P6, so the games left form two triangles
    /// and round 4 has no pairing without a rematch.
    /// </summary>
    private static Tournament BlockedTournament()
    {
        Tournament t = TestData.CreateTournament(6, 5);
        const MatchResult draw = MatchResult.Draw;
        TestData.AddManualRound(t, ("P1", "P4", draw), ("P2", "P5", draw), ("P3", "P6", draw));
        TestData.AddManualRound(t, ("P5", "P1", draw), ("P6", "P2", draw), ("P4", "P3", draw));
        TestData.AddManualRound(t, ("P1", "P6", draw), ("P2", "P4", draw), ("P3", "P5", draw));
        return t;
    }

    [Fact]
    public void EnableRematches_DuringTheTournament_UnblocksItAndItCanBeFinished()
    {
        Tournament t = BlockedTournament();
        var service = TestData.CreateService();
        Assert.Throws<PairingFailedException>(() => service.GenerateNextRound(t));

        t.EnableRematches();
        Round round = service.GenerateNextRound(t);
        Assert.Equal(1, round.Matches.Count(t.IsRematch)); // as few as possible
        TestData.AllDraws(t);
        service.GenerateNextRound(t);
        TestData.AllDraws(t);
        t.Complete();

        Tournament loaded = TournamentMapper.FromDto(TournamentMapper.ToDto(t));
        Assert.True(loaded.AllowRematches);
        Assert.Equal(TournamentStatus.Completed, loaded.Status);
        Assert.Throws<TournamentRuleException>(t.EnableRematches); // finished = read-only
    }

    [Fact]
    public void FewerThanTwoPlayersLeft_TheTournamentCanBeFinishedEarly()
    {
        Tournament t = TestData.CreateTournament(4, 3);
        TestData.CreateService().GenerateNextRound(t);
        foreach (Player p in t.Players.Skip(1).ToList())
        {
            t.WithdrawPlayer(p.Id);
        }

        Assert.False(t.CanComplete); // round 1 still has missing results
        TestData.AllDraws(t);
        Assert.True(t.IsStoppedEarly);
        t.Complete();

        Assert.Equal(TournamentStatus.Completed, TournamentMapper.FromDto(TournamentMapper.ToDto(t)).Status);
    }

    [Fact]
    public void TwoPlayersLeft_TheTournamentCannotBeFinishedEarly()
    {
        Tournament t = TestData.CreateTournament(4, 3);
        TestData.CreateService().GenerateNextRound(t);
        TestData.AllDraws(t);
        t.WithdrawPlayer(1);
        t.WithdrawPlayer(2);

        Assert.False(t.CanComplete);
    }

    private static (Tournament, IReadOnlyList<StandingEntry>) Played(params string[] names)
    {
        var t = new Tournament("Names", "2026", new DateTime(2026, 3, 1), 1);
        foreach (string name in names)
        {
            t.AddPlayer(name, 1500);
        }

        t.Start();
        TestData.CreateService().GenerateNextRound(t);
        TestData.AllDraws(t);
        return (t, new StandingsCalculator().Calculate(t));
    }

    [Fact]
    public void Excel_NamesThatLookLikeNumbers_StayText_AndHalfPointsAreNumbers()
    {
        (Tournament t, IReadOnlyList<StandingEntry> standings) = Played("Nan", "Infinity", "1E5", "007");
        string path = Path.Combine(_folder, "t.xlsx");

        ExcelExporter.Export(t, standings, path);

        using var workbook = new XLWorkbook(path);
        IXLWorksheet sheet = workbook.Worksheet("Standings");
        Assert.Single(sheet.CellsUsed(c => c.Value.IsText && c.GetText() == "Nan"));
        Assert.Single(sheet.CellsUsed(c => c.Value.IsText && c.GetText() == "007"));
        IXLCell header = sheet.CellsUsed(c => c.Value.IsText && c.GetText() == "Pts").Single();
        Assert.Equal(0.5, header.CellBelow().GetDouble());
    }

    [Fact]
    public void Pdf_NamesInAnyAlphabet_AreExported()
    {
        (Tournament t, IReadOnlyList<StandingEntry> standings) = Played("محمد علي", "李小龙", "Ana 😀", "Zoë \U0001FAE8 \uE000");

        PdfExporter.ExportStandings(t, standings, "Final", Path.Combine(_folder, "s.pdf"));
        PdfExporter.ExportPairings(t, t.Rounds[0], Path.Combine(_folder, "p.pdf"));
        PdfExporter.ExportCrosstable(t, standings, Path.Combine(_folder, "c.pdf"));

        Assert.Equal(3, Directory.GetFiles(_folder, "*.pdf").Length);
    }

    [Fact]
    public void RatingChange_IsNeverShownAsMinusZero()
    {
        // Many small tournaments, because the sign of zero depends on rounding inside the sum.
        for (int seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var t = new Tournament("Zero", null, new DateTime(2026, 3, 1), 5);
            for (int i = 0; i < 10; i++)
            {
                t.AddPlayer($"P{i}", random.Next(1400, 1700));
            }

            t.Start();
            for (int round = 1; round <= 5; round++)
            {
                if (!new SwissPairingStrategy().GeneratePairings(t).IsSuccess)
                {
                    break;
                }

                TestData.CreateService().GenerateNextRound(t);
                foreach (Match match in t.CurrentRound!.Matches)
                {
                    t.RecordResult(round, match.BoardNumber, Match.GameResults[random.Next(3)]);
                }

                Assert.DoesNotContain(RatingCalculator.Calculate(t).Values,
                    r => r.Change is { } change && change == 0 && double.IsNegative(change));
            }
        }
    }
}
