using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Interfaces;
using SwissGrid.Core.Models;

namespace SwissGrid.Infrastructure.Persistence;

/// <summary>
/// Keeps every tournament in its own JSON file, "{id}.json", in one folder
/// (by default %LOCALAPPDATA%\SwissGrid\Tournaments).
///
/// Each file is written by <see cref="JsonTournamentRepository"/>, so the safe save
/// (temporary file + ".bak" copy) still protects every tournament.
/// </summary>
public class JsonTournamentLibrary : ITournamentLibrary
{
    public const string DefaultFolderName = "Tournaments";

    /// <summary>Created after the 2.1 file was copied in, so it is copied only once.</summary>
    private const string MigrationMarker = ".imported-2.1";

    private readonly string _folder;
    private readonly Action<string> _deleteFile;

    /// <param name="folder">Folder of the tournament files (created when needed).</param>
    /// <param name="deleteFile">
    /// How a deleted tournament's file is removed. The program sends it to the Windows Recycle Bin;
    /// by default it is moved to a "Deleted" sub-folder, so it can always be recovered.
    /// </param>
    public JsonTournamentLibrary(string folder, Action<string>? deleteFile = null)
    {
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new ArgumentException("A folder is required.", nameof(folder));
        }

        _folder = Path.GetFullPath(folder);
        _deleteFile = deleteFile ?? MoveToDeletedFolder;
    }

    /// <summary>%LOCALAPPDATA%\SwissGrid\Tournaments</summary>
    public static string DefaultFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        JsonTournamentRepository.ApplicationName,
        DefaultFolderName);

    public string StorageLocation => _folder;

    public string GetFilePath(Guid id) => Path.Combine(_folder, id.ToString("D") + ".json");

    public IReadOnlyList<TournamentSummary> List()
    {
        if (!Directory.Exists(_folder))
        {
            return Array.Empty<TournamentSummary>();
        }

        var summaries = new List<TournamentSummary>();
        foreach (string path in Directory.EnumerateFiles(_folder, "*.json"))
        {
            if (!Guid.TryParse(Path.GetFileNameWithoutExtension(path), out Guid id))
            {
                continue; // not a tournament file of the library
            }

            try
            {
                TournamentFileDto file = new JsonTournamentRepository(path).ReadFile();
                Tournament tournament = TournamentMapper.FromDto(file.Tournament!);
                summaries.Add(TournamentSummary.From(tournament, file.SavedAt));
            }
            catch (TournamentStorageException ex)
            {
                summaries.Add(new TournamentSummary(id, Path.GetFileName(path), null, DateTime.MinValue,
                    TournamentStatus.Setup, 0, 0, 0, File.GetLastWriteTime(path), ex.Message));
            }
        }

        return summaries.OrderByDescending(s => s.LastSaved).ToList();
    }

    public bool Contains(Guid id) => File.Exists(GetFilePath(id));

    public Tournament Load(Guid id)
    {
        if (!Contains(id))
        {
            throw new TournamentStorageException("This tournament is no longer in the library.");
        }

        return new JsonTournamentRepository(GetFilePath(id)).Load();
    }

    public void Save(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);
        new JsonTournamentRepository(GetFilePath(tournament.Id)).Save(tournament);
    }

    public void Delete(Guid id)
    {
        string path = GetFilePath(id);
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            _deleteFile(path);
            string backup = path + ".bak";
            if (File.Exists(backup))
            {
                _deleteFile(backup);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException)
        {
            throw new TournamentStorageException($"The tournament could not be deleted. Details: {ex.Message}", ex);
        }
    }

    public Tournament ReadExternal(string filePath, bool asCopy)
    {
        TournamentFileDto file = new JsonTournamentRepository(filePath).ReadFile();
        TournamentDto dto = file.Tournament!;
        return asCopy
            ? TournamentMapper.FromDto(dto, Guid.NewGuid(), CopyName(dto.Name))
            : TournamentMapper.FromDto(dto);
    }

    /// <summary>
    /// First start of 2.2: copies the single tournament of 2.1 (and of version 1) into the
    /// library. The old files are left where they are. Runs only once per library.
    /// Returns the ID of the copied tournament, or null when nothing was copied.
    /// </summary>
    public Guid? ImportOldFiles(params string[] oldFiles)
    {
        string marker = Path.Combine(_folder, MigrationMarker);
        if (File.Exists(marker))
        {
            return null;
        }

        Guid? imported = null;
        foreach (string oldFile in oldFiles.Where(File.Exists))
        {
            try
            {
                Tournament tournament = new JsonTournamentRepository(oldFile).Load();
                if (!Contains(tournament.Id))
                {
                    Save(tournament);
                    imported ??= tournament.Id;
                }
            }
            catch (TournamentStorageException)
            {
                // A damaged old file is simply not copied; it is still in its old place.
            }
        }

        try
        {
            Directory.CreateDirectory(_folder);
            File.WriteAllText(marker, "The tournament of SwissGrid 2.1 was copied into this folder.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not fatal: the copy is skipped next time anyway, because the IDs are already in the library.
        }

        return imported;
    }

    private static string CopyName(string? name)
    {
        string clean = string.IsNullOrWhiteSpace(name) ? "Tournament" : name.Trim();
        const string suffix = " (copy)";
        if (clean.Length + suffix.Length > Tournament.MaxNameLength)
        {
            clean = clean[..(Tournament.MaxNameLength - suffix.Length)];
        }

        return clean + suffix;
    }

    private void MoveToDeletedFolder(string path)
    {
        string deletedFolder = Path.Combine(_folder, "Deleted");
        Directory.CreateDirectory(deletedFolder);
        string target = Path.Combine(deletedFolder,
            $"{Path.GetFileNameWithoutExtension(path)}-{DateTime.Now:yyyyMMdd-HHmmss}{Path.GetExtension(path)}");
        File.Move(path, target);
    }
}
