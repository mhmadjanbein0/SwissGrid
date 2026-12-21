using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Interfaces;
using SwissGrid.Core.Models;
using SwissGrid.Core.Ratings;
using SwissGrid.Core.Standings;
using SwissGrid.Infrastructure.Export;
using SwissGrid.Infrastructure.Persistence;

namespace SwissGrid.Tests;

/// <summary>
/// SwissGrid 2.2: tournament information, player titles, rating change, the tournament
/// library (several stored tournaments) and the TRF / Excel / PDF exports.
/// </summary>
public class Version22Tests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "SgTests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    // ---------------- Tournament information and titles ----------------

    [Fact]
    public void Info_CanBeChangedDuringTheTournament_ButNotAfterTheEnd()
    {
        Tournament t = TestData.CreateTournament(4, 1);
        t.UpdateInfo(TournamentInfo.Create(" Club ", "IA Smith", null, "15+10", null));
        Assert.Equal("Club", t.Info.Organizer);
        Assert.Equal("15+10", t.Info.TimeControl);

        TestData.CreateService().GenerateNextRound(t);
        TestData.HigherRatedWins(t);
        t.Complete();

        Assert.Throws<TournamentRuleException>(() => t.UpdateInfo(TournamentInfo.Empty));
    }

    [Fact]
    public void Info_EndDateBeforeStart_IsRejected()
    {
        var t = new Tournament("Open", null, new DateTime(2026, 5, 10), 3);
        Assert.Throws<TournamentRuleException>(() =>
            t.UpdateInfo(TournamentInfo.Create(null, null, null, null, new DateTime(2026, 5, 9))));
    }

    [Fact]
    public void Info_TooLong_IsRejected()
    {
        Assert.Throws<TournamentRuleException>(() => TournamentInfo.Create(new string('a', 101), null, null, null, null));
    }

    [Fact]
    public void Title_IsShownBeforeTheName()
    {
        var t = new Tournament("Open", null, DateTime.Today, 3);
        Player p = t.AddPlayer("Magnus Carlsen", 2830, title: PlayerTitle.GM);
        Assert.Equal("GM Magnus Carlsen", p.DisplayName);

        t.UpdatePlayer(p.Id, "Magnus Carlsen", 2830, null, null, null, PlayerTitle.None);
        Assert.Equal("Magnus Carlsen", p.DisplayName);
    }

    [Fact]
    public void Json_KeepsInfoAndTitles()
    {
        Tournament t = TestData.CreateTournament(4, 2, start: false);
        t.UpdatePlayer(1, t.GetPlayer(1).FullName, t.GetPlayer(1).Rating, null, null, null, PlayerTitle.IM);
        t.UpdateInfo(TournamentInfo.Create("Club", "Chief", "Deputy", "90+30", t.StartDate.AddDays(2)));
        string path = Path.Combine(_folder, "t.json");

        new JsonTournamentRepository(path).Save(t);
        Tournament loaded = new JsonTournamentRepository(path).Load();

        Assert.Equal(t.Info, loaded.Info);
        Assert.Equal(PlayerTitle.IM, loaded.GetPlayer(1).Title);
    }

    [Fact]
    public void Json_Format2File_StillLoads()
    {
        Directory.CreateDirectory(_folder);
        string path = Path.Combine(_folder, "old.json");
        File.WriteAllText(path, """
            { "SchemaVersion": 2, "Application": "SwissGrid", "Tournament": {
              "Id": "6f1c2b8e-5a43-4c55-9b0e-0e6b3c3a7d11", "Name": "Old", "StartDate": "2026-01-01T00:00:00",
              "NumberOfRounds": 3, "Status": "Setup",
              "Players": [ { "Id": 1, "FullName": "A", "Rating": 1500 }, { "Id": 2, "FullName": "B", "Rating": 1400 } ],
              "Rounds": [] } }
            """);

        Tournament loaded = new JsonTournamentRepository(path).Load();
        Assert.Equal(TournamentInfo.Empty, loaded.Info);
        Assert.All(loaded.Players, p => Assert.Equal(PlayerTitle.None, p.Title));
    }

    [Fact]
    public void CreateCopy_HasSamePlayersButNoResults()
    {
        Tournament t = TestData.CreateTournament(5, 2);
        TestData.CreateService().GenerateNextRound(t);
        Tournament copy = t.CreateCopy("Next month");

        Assert.NotEqual(t.Id, copy.Id);
        Assert.True(copy.IsSetup);
        Assert.Empty(copy.Rounds);
        Assert.Equal(t.Players.Select(p => p.FullName), copy.Players.Select(p => p.FullName));
    }

    // ---------------- Rating change ----------------

    [Theory]
    [InlineData(1500, 1500, 0.50)]
    [InlineData(1600, 1500, 0.64)]
    [InlineData(1500, 1600, 0.36)]
    [InlineData(2000, 1500, 0.92)] // difference above 400 counts as 400
    [InlineData(1500, 2100, 0.08)]
    public void ExpectedScore_FollowsTheFideTable(int rating, int opponent, double expected)
    {
        Assert.Equal(expected, RatingCalculator.ExpectedScore(rating, opponent), 2);
    }

    [Fact]
    public void KFactor_FollowsTheFideRules()
    {
        var date = new DateTime(2026, 6, 1);
        Assert.Equal(40, RatingCalculator.KFactor(new Player(1, "Junior", 1800, dateOfBirth: new DateTime(2012, 1, 1)), date));
        Assert.Equal(20, RatingCalculator.KFactor(new Player(2, "Adult", 1800, dateOfBirth: new DateTime(1990, 1, 1)), date));
        Assert.Equal(20, RatingCalculator.KFactor(new Player(3, "No birth date", 2399), date));
        Assert.Equal(10, RatingCalculator.KFactor(new Player(4, "Strong", 2400), date));
        Assert.Equal(20, RatingCalculator.KFactor(new Player(5, "Strong junior", 2350, dateOfBirth: new DateTime(2012, 1, 1)), date));
    }

    [Theory]
    [InlineData(1.0, 800)]
    [InlineData(0.75, 193)]
    [InlineData(0.5, 0)]
    [InlineData(0.25, -193)]
    [InlineData(0.0, -800)]
    public void PerformanceDifference_FollowsTheFideTable(double percentage, int dp)
    {
        Assert.Equal(dp, RatingCalculator.PerformanceDifference(percentage));
    }

    [Fact]
    public void RatingChange_WinAgainstEqualOpponent_IsHalfOfK()
    {
        var t = new Tournament("Open", null, new DateTime(2026, 1, 1), 1);
        t.AddPlayer("A", 1500);
        t.AddPlayer("B", 1500);
        t.Start();
        TestData.CreateService().GenerateNextRound(t);
        Match game = t.Rounds[0].Matches[0];
        t.RecordResult(1, 1, MatchResult.WhiteWin);

        IReadOnlyDictionary<int, RatingResult> results = RatingCalculator.Calculate(t);
        Assert.Equal(10, results[game.WhitePlayerId].Change);
        Assert.Equal(-10, results[game.BlackPlayerId!.Value].Change);
        Assert.Equal(1500 + 800, results[game.WhitePlayerId].Performance);
    }

    [Fact]
    public void RatingChange_UnratedPlayersAndByes_AreNotRated()
    {
        var t = new Tournament("Open", null, new DateTime(2026, 1, 1), 1);
        t.AddPlayer("Rated", 1500);
        t.AddPlayer("Unrated", 0);
        t.AddPlayer("Third", 1400);
        t.Start();
        TestData.CreateService().GenerateNextRound(t);
        foreach (Match m in t.Rounds[0].Matches.Where(m => !m.IsBye))
        {
            t.RecordResult(1, m.BoardNumber, MatchResult.Draw);
        }

        IReadOnlyDictionary<int, RatingResult> results = RatingCalculator.Calculate(t);
        Player unrated = t.Players.Single(p => p.Rating == 0);
        Assert.Null(results[unrated.Id].Change);
        Assert.All(results.Values.Where(r => t.GetPlayer(r.PlayerId).Rating > 0), r =>
            Assert.True(r.RatedGames == 0 ? r.Change == null : r.Change != null));
    }

    // ---------------- Tournament library ----------------

    private JsonTournamentLibrary CreateLibrary() => new(Path.Combine(_folder, "Tournaments"));

    [Fact]
    public void Library_StoresSeveralTournaments()
    {
        JsonTournamentLibrary library = CreateLibrary();
        Tournament a = TestData.CreateTournament(4, 2, start: false);
        Tournament b = TestData.CreateTournament(6, 3);
        Tournament c = new Tournament("Third", "Tripoli", DateTime.Today, 5);

        library.Save(a);
        library.Save(b);
        library.Save(c);

        IReadOnlyList<TournamentSummary> list = library.List();
        Assert.Equal(3, list.Count);
        Assert.Equal(b.Players.Count, library.Load(b.Id).Players.Count);
        Assert.Contains(list, s => s.Name == "Third" && s.Location == "Tripoli");
    }

    [Fact]
    public void Library_Delete_RemovesOnlyThatTournament_AndKeepsACopy()
    {
        JsonTournamentLibrary library = CreateLibrary();
        Tournament a = TestData.CreateTournament(4, 2, start: false);
        Tournament b = TestData.CreateTournament(4, 2, start: false);
        library.Save(a);
        library.Save(b);

        library.Delete(a.Id);

        Assert.False(library.Contains(a.Id));
        Assert.True(library.Contains(b.Id));
        Assert.NotEmpty(Directory.GetFiles(Path.Combine(library.StorageLocation, "Deleted")));
    }

    [Fact]
    public void Library_DamagedFile_IsListedWithItsProblem()
    {
        JsonTournamentLibrary library = CreateLibrary();
        library.Save(TestData.CreateTournament(4, 2, start: false));
        File.WriteAllText(Path.Combine(library.StorageLocation, Guid.NewGuid() + ".json"), "{ not json");

        IReadOnlyList<TournamentSummary> list = library.List();
        Assert.Equal(2, list.Count);
        Assert.Single(list, s => s.IsDamaged);
    }

    [Fact]
    public void Library_ImportOldFiles_CopiesOnlyOnce_AndKeepsTheOriginal()
    {
        Directory.CreateDirectory(_folder);
        string oldFile = Path.Combine(_folder, "tournament.json");
        Tournament old = TestData.CreateTournament(4, 2, start: false);
        new JsonTournamentRepository(oldFile).Save(old);
        JsonTournamentLibrary library = CreateLibrary();

        Assert.Equal(old.Id, library.ImportOldFiles(oldFile));
        library.Delete(old.Id);
        Assert.Null(library.ImportOldFiles(oldFile)); // not copied back after the user deleted it

        Assert.True(File.Exists(oldFile));
    }

    [Fact]
    public void Library_ReadExternalAsCopy_GetsANewIdAndName()
    {
        JsonTournamentLibrary library = CreateLibrary();
        Tournament t = TestData.CreateTournament(4, 2, start: false);
        library.Save(t);
        string exported = Path.Combine(_folder, "export.json");
        new JsonTournamentRepository(exported).Save(t);

        Tournament copy = library.ReadExternal(exported, asCopy: true);

        Assert.NotEqual(t.Id, copy.Id);
        Assert.EndsWith("(copy)", copy.Name);
        Assert.Equal(t.Id, library.ReadExternal(exported, asCopy: false).Id);
    }

    // ---------------- Exports ----------------

    private static (Tournament Tournament, IReadOnlyList<StandingEntry> Standings) PlayedTournament()
    {
        var t = new Tournament("Club Open", "Beirut", new DateTime(2026, 3, 1), 2);
        t.UpdateInfo(TournamentInfo.Create("Chess Club", "Chief Arbiter", null, "15+10", null));
        t.AddPlayer("Alice", 2100, fideId: 12345678, title: PlayerTitle.FM);
        t.AddPlayer("Bob", 1950);
        t.AddPlayer("Carla", 1800);
        t.AddPlayer("Dmitri", 1700);
        t.AddPlayer("Eva", 0);
        t.Start();
        var service = TestData.CreateService();
        service.GenerateNextRound(t);
        TestData.HigherRatedWins(t);
        service.GenerateNextRound(t);
        TestData.HigherRatedWins(t);
        return (t, new StandingsCalculator().Calculate(t));
    }

    [Fact]
    public void Trf_HasTheHeaderAndFixedColumns()
    {
        (Tournament t, IReadOnlyList<StandingEntry> standings) = PlayedTournament();
        string[] lines = TrfExporter.Export(t, standings).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Contains("012 Club Open", lines);
        Assert.Contains("102 Chief Arbiter", lines);
        Assert.Contains("122 15+10", lines);
        Assert.Contains("XXR 2", lines);

        string alice = lines.Single(l => l.StartsWith("001") && l.Contains("Alice"));
        Assert.Equal("   1", alice[4..8]);          // starting rank (highest rating)
        Assert.Equal(" FM", alice[10..13]);         // title
        Assert.Equal("2100", alice[48..52]);        // rating
        Assert.Equal("   12345678", alice[57..68]); // FIDE ID
        Assert.Equal(" 2.0", alice[80..84]);        // points
        Assert.Equal(5, lines.Count(l => l.StartsWith("001")));
        Assert.All(lines.Where(l => l.StartsWith("001")), l => Assert.True(l.Length >= 99));
    }

    [Fact]
    public void Excel_And_Pdf_FilesAreCreated()
    {
        (Tournament t, IReadOnlyList<StandingEntry> standings) = PlayedTournament();
        Directory.CreateDirectory(_folder);
        string xlsx = Path.Combine(_folder, "t.xlsx");
        string pdf = Path.Combine(_folder, "t.pdf");
        string pairings = Path.Combine(_folder, "p.pdf");
        string cross = Path.Combine(_folder, "c.pdf");

        ExcelExporter.Export(t, standings, xlsx);
        PdfExporter.ExportStandings(t, standings, "Final", pdf);
        PdfExporter.ExportPairings(t, t.Rounds[^1], pairings);
        PdfExporter.ExportCrosstable(t, standings, cross);

        Assert.True(new FileInfo(xlsx).Length > 1000);
        foreach (string file in new[] { pdf, pairings, cross })
        {
            byte[] start = File.ReadAllBytes(file)[..5];
            Assert.Equal("%PDF-", System.Text.Encoding.ASCII.GetString(start));
        }
    }
}
