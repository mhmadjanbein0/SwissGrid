using SwissGrid.Core.Enums;
using SwissGrid.Core.Models;

namespace SwissGrid.Core.Interfaces;

/// <summary>
/// Storage of ALL the tournaments of the club. One tournament is open and played at a time;
/// the others are kept and can be opened again whenever needed.
///
/// SwissGrid 2.2 stores one JSON file per tournament (<c>JsonTournamentLibrary</c>); a later
/// version can store them in a database without changing the rest of the program.
///
/// Problems are reported with a <see cref="Exceptions.TournamentStorageException"/>.
/// </summary>
public interface ITournamentLibrary
{
    /// <summary>Where the tournaments are stored (for example a folder).</summary>
    string StorageLocation { get; }

    /// <summary>Every stored tournament, most recently saved first. Damaged entries are included and marked.</summary>
    IReadOnlyList<TournamentSummary> List();

    bool Contains(Guid id);

    /// <summary>Loads and validates one tournament.</summary>
    Tournament Load(Guid id);

    /// <summary>Saves a tournament, adding it to the library or replacing its earlier version.</summary>
    void Save(Tournament tournament);

    /// <summary>Removes a tournament from the library (implementations keep a way to recover it).</summary>
    void Delete(Guid id);

    /// <summary>
    /// Reads a tournament from an outside file. With <paramref name="asCopy"/> it gets a new ID and
    /// " (copy)" is added to the name, so it does not replace the stored tournament with the same ID.
    /// It is NOT added to the library: call <see cref="Save"/> for that.
    /// </summary>
    Tournament ReadExternal(string filePath, bool asCopy);
}

/// <summary>One line of the tournament list. <see cref="Problem"/> is set when the entry could not be read.</summary>
public record TournamentSummary(
    Guid Id,
    string Name,
    string? Location,
    DateTime StartDate,
    TournamentStatus Status,
    int PlayerCount,
    int RoundsPlayed,
    int NumberOfRounds,
    DateTime LastSaved,
    string? Problem = null)
{
    public bool IsDamaged => Problem != null;

    public static TournamentSummary From(Tournament t, DateTime lastSaved) => new(
        t.Id, t.Name, t.Location, t.StartDate, t.Status, t.Players.Count, t.Rounds.Count, t.NumberOfRounds, lastSaved);
}
