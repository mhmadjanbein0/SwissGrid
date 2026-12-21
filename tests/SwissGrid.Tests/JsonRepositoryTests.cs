using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Models;
using SwissGrid.Core.Services;
using SwissGrid.Core.Standings;
using SwissGrid.Infrastructure.Persistence;

namespace SwissGrid.Tests;

/// <summary>
/// JSON save/load. Every test uses its own temporary folder, deleted afterwards.
/// </summary>
public class JsonRepositoryTests : IDisposable
{
    private readonly string _folder;
    private readonly string _filePath;
    private readonly TournamentService _service = TestData.CreateService();

    public JsonRepositoryTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "CtmTests_" + Guid.NewGuid().ToString("N"));
        _filePath = Path.Combine(_folder, "tournament.json");
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    private JsonTournamentRepository CreateRepository() => new(_filePath);

    private Tournament CreateTournamentInProgress()
    {
        // 5 players (so there is a bye), round 1 complete, round 2 partially entered.
        var t = new Tournament("Spring Open", "Beirut", new DateTime(2025, 3, 1), 4);
        t.AddPlayer("Alice", 2100, "LB", new DateTime(2000, 5, 17));
        t.AddPlayer("Bob", 1950);
        t.AddPlayer("Carla", 1800, "FR");
        t.AddPlayer("Dmitri", 1700);
        t.AddPlayer("Eva", 0);
        t.Start();
        _service.GenerateNextRound(t);
        TestData.HigherRatedWins(t);
        _service.GenerateNextRound(t);
        t.RecordResult(2, 1, MatchResult.Draw);
        return t;
    }

    [Fact]
    public void SaveThenLoad_RestoresTheTournamentExactly()
    {
        Tournament original = CreateTournamentInProgress();
        JsonTournamentRepository repository = CreateRepository();

        repository.Save(original);
        Tournament loaded = repository.Load();

        Assert.Equal(original.Id, loaded.Id);
        Assert.Equal(original.Name, loaded.Name);
        Assert.Equal(original.Location, loaded.Location);
        Assert.Equal(original.StartDate, loaded.StartDate);
        Assert.Equal(original.NumberOfRounds, loaded.NumberOfRounds);
        Assert.Equal(original.Status, loaded.Status);

        Assert.Equal(
            original.Players.Select(p => (p.Id, p.FullName, p.Rating, p.Nationality, p.DateOfBirth)),
            loaded.Players.Select(p => (p.Id, p.FullName, p.Rating, p.Nationality, p.DateOfBirth)));

        Assert.Equal(original.Rounds.Count, loaded.Rounds.Count);
        for (int i = 0; i < original.Rounds.Count; i++)
        {
            Assert.Equal(
                original.Rounds[i].Matches.Select(m => (m.BoardNumber, m.WhitePlayerId, m.BlackPlayerId, m.IsBye, m.Result)),
                loaded.Rounds[i].Matches.Select(m => (m.BoardNumber, m.WhitePlayerId, m.BlackPlayerId, m.IsBye, m.Result)));
        }

        // Calculated values are identical after loading (they are recalculated, not stored).
        var calculator = new StandingsCalculator();
        Assert.Equal(
            calculator.Calculate(original).Select(s => (s.Player.Id, s.Rank, s.Points, s.Buchholz)),
            calculator.Calculate(loaded).Select(s => (s.Player.Id, s.Rank, s.Points, s.Buchholz)));
    }

    [Fact]
    public void LoadedTournament_CanContinue()
    {
        CreateRepository().Save(CreateTournamentInProgress());
        Tournament loaded = CreateRepository().Load();

        TestData.HigherRatedWins(loaded);
        Round round3 = _service.GenerateNextRound(loaded);

        Assert.Equal(3, round3.Number);
    }

    [Fact]
    public void CompletedTournament_RoundTrips()
    {
        Tournament t = TestData.CreateTournament(4, 2);
        for (int r = 0; r < 2; r++)
        {
            _service.GenerateNextRound(t);
            TestData.HigherRatedWins(t);
        }

        t.Complete();
        CreateRepository().Save(t);

        Assert.Equal(TournamentStatus.Completed, CreateRepository().Load().Status);
    }

    [Fact]
    public void SavedFile_IsReadableJsonWithASchemaVersion_AndNoStoredStandings()
    {
        CreateRepository().Save(CreateTournamentInProgress());
        string json = File.ReadAllText(_filePath);

        Assert.Contains($"\"SchemaVersion\": {JsonTournamentRepository.CurrentSchemaVersion}", json);
        Assert.Contains("\"Status\": \"InProgress\"", json);
        Assert.Contains("\"Result\": \"Bye\"", json);
        Assert.DoesNotContain("Buchholz", json);
    }

    [Fact]
    public void SavingTwice_KeepsABackupAndLeavesNoTemporaryFile()
    {
        JsonTournamentRepository repository = CreateRepository();
        Tournament t = CreateTournamentInProgress();

        repository.Save(t);
        repository.Save(t);

        Assert.True(File.Exists(_filePath));
        Assert.True(File.Exists(_filePath + ".bak"));
        Assert.False(File.Exists(_filePath + ".tmp"));
    }

    [Fact]
    public void MissingFile_GivesAClearError()
    {
        JsonTournamentRepository repository = CreateRepository();

        Assert.False(repository.HasSavedTournament());
        var ex = Assert.Throws<TournamentStorageException>(() => repository.Load());
        Assert.Contains("No saved tournament", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("{ this is not json")]
    [InlineData("[1, 2, 3]")]
    [InlineData("{\"SchemaVersion\": \"one\"}")]
    public void MalformedJson_GivesAClearError(string content)
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_filePath, content);

        var ex = Assert.Throws<TournamentStorageException>(() => CreateRepository().Load());
        Assert.False(string.IsNullOrWhiteSpace(ex.Message));
    }

    [Fact]
    public void FileWithoutSchemaVersion_IsRejected()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_filePath, "{\"Tournament\": null}");

        var ex = Assert.Throws<TournamentStorageException>(() => CreateRepository().Load());
        Assert.Contains("SchemaVersion", ex.Message);
    }

    [Fact]
    public void FileFromANewerVersion_IsRejected()
    {
        CreateRepository().Save(CreateTournamentInProgress());
        string json = File.ReadAllText(_filePath).Replace($"\"SchemaVersion\": {JsonTournamentRepository.CurrentSchemaVersion}", "\"SchemaVersion\": 99");
        File.WriteAllText(_filePath, json);

        var ex = Assert.Throws<TournamentStorageException>(() => CreateRepository().Load());
        Assert.Contains("newer version", ex.Message);
    }

    [Fact]
    public void FileWithInvalidData_IsRejected()
    {
        // Hand-edited file: a negative rating.
        CreateRepository().Save(CreateTournamentInProgress());
        string json = File.ReadAllText(_filePath).Replace("\"Rating\": 1950", "\"Rating\": -1950");
        File.WriteAllText(_filePath, json);

        var ex = Assert.Throws<TournamentStorageException>(() => CreateRepository().Load());
        Assert.Contains("invalid data", ex.Message);
    }

    [Fact]
    public void FileWithAnUnknownPlayerInAMatch_IsRejected()
    {
        CreateRepository().Save(CreateTournamentInProgress());
        string json = File.ReadAllText(_filePath);
        int index = json.IndexOf("\"WhitePlayerId\": ", StringComparison.Ordinal);
        int end = json.IndexOf(',', index);
        json = json[..index] + "\"WhitePlayerId\": 777" + json[end..];
        File.WriteAllText(_filePath, json);

        Assert.Throws<TournamentStorageException>(() => CreateRepository().Load());
    }

    [Fact]
    public void FailedLoad_DoesNotChangeTheFile()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(_filePath, "{ broken");

        Assert.Throws<TournamentStorageException>(() => CreateRepository().Load());
        Assert.Equal("{ broken", File.ReadAllText(_filePath));
    }
}
