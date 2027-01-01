using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Models;
using SwissGrid.Core.Pairing;
using SwissGrid.Core.Services;
using SwissGrid.Infrastructure.Persistence;

namespace SwissGrid.Tests;

/// <summary>SwissGrid 2.1: the "Allow rematches" option for small tournaments.</summary>
public class RematchTests
{
    private readonly TournamentService _service = TestData.CreateService();

    private static Tournament CreateSmall(int players, int rounds)
    {
        var t = new Tournament("Club", null, new DateTime(2026, 1, 1), rounds, allowRematches: true);
        for (int i = 1; i <= players; i++)
        {
            t.AddPlayer($"P{i}", 2010 - i * 10);
        }

        t.Start();
        return t;
    }

    private static (int, int) Key(Match m) =>
        (Math.Min(m.WhitePlayerId, m.BlackPlayerId!.Value), Math.Max(m.WhitePlayerId, m.BlackPlayerId.Value));

    [Fact]
    public void WithoutTheOption_MorePlayersThanRoundsAreStillRequired()
    {
        var t = new Tournament("Club", null, new DateTime(2026, 1, 1), 5);
        for (int i = 1; i <= 4; i++)
        {
            t.AddPlayer($"P{i}", 1500);
        }

        Assert.Equal(6, t.MinimumPlayers);
        Assert.Throws<TournamentRuleException>(() => t.Start());
    }

    [Fact]
    public void WithTheOption_TwoPlayersAreEnough()
    {
        Tournament t = CreateSmall(2, 3);

        for (int r = 0; r < 3; r++)
        {
            _service.GenerateNextRound(t);
            TestData.AllDraws(t);
        }

        Assert.Equal(3, t.Rounds.Count);
    }

    [Fact]
    public void FourPlayersFiveRounds_RematchesOnlyAfterEveryNewOpponentIsUsed()
    {
        Tournament t = CreateSmall(4, 5);

        for (int r = 1; r <= 5; r++)
        {
            Round round = _service.GenerateNextRound(t);
            int rematches = round.Matches.Count(t.IsRematch);

            // Rounds 1-3: everyone meets everyone once (round robin), no rematch.
            Assert.Equal(r <= 3 ? 0 : 2, rematches);
            TestData.HigherRatedWins(t);
        }

        // Nobody plays the same opponent three times while a "twice" opponent is unused.
        var meetings = t.Rounds.SelectMany(r => r.Matches).GroupBy(Key).Select(g => g.Count()).ToList();
        Assert.All(meetings, count => Assert.InRange(count, 1, 2));
    }

    [Fact]
    public void Rematch_ReversesTheColoursOfTheirLastGame()
    {
        Tournament t = CreateSmall(2, 2);
        Round round1 = _service.GenerateNextRound(t);
        TestData.AllDraws(t);

        Round round2 = _service.GenerateNextRound(t);

        Assert.Equal(round1.Matches[0].WhitePlayerId, round2.Matches[0].BlackPlayerId);
        Assert.True(t.IsRematch(round2.Matches[0]));
    }

    [Fact]
    public void ThreePlayersFiveRounds_SecondByeGoesToThePlayerWhoseByeIsOldest()
    {
        Tournament t = CreateSmall(3, 5);
        var byes = new List<int>();

        for (int r = 0; r < 5; r++)
        {
            Round round = _service.GenerateNextRound(t);
            byes.Add(round.ByeMatch!.WhitePlayerId);
            TestData.HigherRatedWins(t);
        }

        // First three byes: three different players. Round 4 bye: the round-1 bye player.
        Assert.Equal(3, byes.Take(3).Distinct().Count());
        Assert.Equal(byes[0], byes[3]);
        Assert.True(t.IsSecondBye(t.GetRound(4).ByeMatch!));
    }

    [Fact]
    public void StuckPairing_UsesAsFewRematchesAsPossible()
    {
        // Same "two triangles" scenario that fails without the option: each triangle
        // leaves one player over, and those two can meet again: exactly 1 rematch.
        var t = new Tournament("Club", null, new DateTime(2026, 1, 1), 5, allowRematches: true);
        for (int i = 1; i <= 6; i++)
        {
            t.AddPlayer($"P{i}", 2010 - i * 10);
        }

        t.Start();
        TestData.AddManualRound(t, ("P1", "P4", MatchResult.Draw), ("P2", "P5", MatchResult.Draw), ("P3", "P6", MatchResult.Draw));
        TestData.AddManualRound(t, ("P5", "P1", MatchResult.Draw), ("P6", "P2", MatchResult.Draw), ("P4", "P3", MatchResult.Draw));
        TestData.AddManualRound(t, ("P1", "P6", MatchResult.Draw), ("P2", "P4", MatchResult.Draw), ("P3", "P5", MatchResult.Draw));

        Round round4 = _service.GenerateNextRound(t);

        Assert.Equal(1, round4.Matches.Count(t.IsRematch));
    }

    [Fact]
    public void Option_IsSavedAndLoaded_AndOldFilesLoadWithoutIt()
    {
        Tournament t = CreateSmall(4, 5);
        TournamentDto dto = TournamentMapper.ToDto(t);
        Assert.True(TournamentMapper.FromDto(dto).AllowRematches);

        dto.AllowRematches = false; // what an older file (no such field) gives
        dto.NumberOfRounds = 3;     // 4 players need rounds <= 3 without the option
        dto.Status = TournamentStatus.Setup;
        Assert.False(TournamentMapper.FromDto(dto).AllowRematches);
    }

    /// <summary>
    /// 5 players: P3, P4 and P5 each had a bye and never met each other, then P1 and P2 withdraw.
    /// Round 4 has new opponents for everybody, but nobody is left for the bye.
    /// </summary>
    private static Tournament NobodyLeftForTheBye()
    {
        Tournament t = TestData.CreateTournament(5, 4);
        const MatchResult draw = MatchResult.Draw;
        TestData.AddManualRound(t, ("P1", "P3", draw), ("P4", "P2", draw), ("P5", null, MatchResult.Bye));
        TestData.AddManualRound(t, ("P5", "P1", draw), ("P2", "P3", draw), ("P4", null, MatchResult.Bye));
        TestData.AddManualRound(t, ("P1", "P4", draw), ("P5", "P2", draw), ("P3", null, MatchResult.Bye));
        t.WithdrawPlayer(TestData.Id(t, "P1"));
        t.WithdrawPlayer(TestData.Id(t, "P2"));
        return t;
    }

    [Fact]
    public void NobodyLeftForTheBye_TheReasonIsTheBye_NotARematch()
    {
        Tournament t = NobodyLeftForTheBye();

        PairingResult result = new SwissPairingStrategy().GeneratePairings(t);

        // The Dashboard shows this message when it asks whether to allow rematches.
        Assert.False(result.IsSuccess);
        Assert.Contains("needs a bye", result.ErrorMessage);
        Assert.DoesNotContain("second time", result.ErrorMessage);

        t.EnableRematches();
        Round round = TestData.CreateService().GenerateNextRound(t);
        Assert.True(t.IsSecondBye(round.ByeMatch!));
        Assert.DoesNotContain(round.Matches, t.IsRematch);
    }

    [Fact]
    public void CreateCopy_RematchesEnabledDuringPlay_AreOffInTheCopy_AlsoAfterLoading()
    {
        Tournament t = NobodyLeftForTheBye();
        t.EnableRematches();
        TestData.CreateService().GenerateNextRound(t);

        Tournament loaded = TournamentMapper.FromDto(TournamentMapper.ToDto(t));

        Assert.True(loaded.AllowRematches);
        Assert.True(loaded.RematchesEnabledDuringPlay);
        Assert.False(t.CreateCopy("Next month").AllowRematches);
        Assert.False(loaded.CreateCopy("Next month").AllowRematches);
    }

    [Fact]
    public void RematchesEnabledDuringPlay_WithPlayersRemovedAfterTheStart_CanStillBeLoaded()
    {
        // 2 of 4 players are removed before round 1: fewer than "rounds + 1" are left.
        Tournament t = TestData.CreateTournament(4, 3);
        t.RemovePlayer(TestData.Id(t, "P3"));
        t.RemovePlayer(TestData.Id(t, "P4"));
        TestData.CreateService().GenerateNextRound(t);
        TestData.AllDraws(t);
        t.EnableRematches();
        TestData.CreateService().GenerateNextRound(t);

        Tournament loaded = TournamentMapper.FromDto(TournamentMapper.ToDto(t));

        Assert.Equal(2, loaded.Rounds.Count);
        Assert.True(loaded.AllowRematches);
        Assert.True(loaded.RematchesEnabledDuringPlay);
    }

    [Fact]
    public void CreateCopy_RematchesChosenBeforeTheStart_AreKept()
    {
        var t = new Tournament("Small", null, new DateTime(2025, 1, 10), 5, allowRematches: true);
        t.AddPlayer("P1", 2000);
        t.AddPlayer("P2", 1900);
        t.Start();
        t.EnableRematches(); // already on: still the choice made before the start

        Tournament loaded = TournamentMapper.FromDto(TournamentMapper.ToDto(t));

        Assert.False(loaded.RematchesEnabledDuringPlay);
        Assert.True(loaded.CreateCopy("Next month").AllowRematches);
    }

    [Fact]
    public void EnableRematches_DuringSetup_CountsAsChosenBeforeTheStart()
    {
        Tournament t = TestData.CreateTournament(4, 3, start: false);
        t.EnableRematches();

        Assert.False(t.RematchesEnabledDuringPlay);
        Assert.True(t.CreateCopy("Next month").AllowRematches);
    }
}
