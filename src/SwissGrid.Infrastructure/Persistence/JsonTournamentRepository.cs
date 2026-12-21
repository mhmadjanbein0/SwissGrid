using System.Text.Json;
using System.Text.Json.Serialization;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Interfaces;
using SwissGrid.Core.Models;

namespace SwissGrid.Infrastructure.Persistence;

/// <summary>
/// Stores the tournament in one human-readable JSON text file using System.Text.Json.
///
/// Safe save: the JSON is first written to "file.tmp"; only when that succeeded is the
/// real file replaced (the previous version is kept as "file.bak"). A crash or a full
/// disk during saving therefore never destroys the last valid file.
/// </summary>
public class JsonTournamentRepository : ITournamentRepository
{
    /// <summary>
    /// Version of the JSON format written by this program.
    /// 1 = version 1 of the program. 2 = SwissGrid: FIDE ID, late entries, withdrawals,
    /// forfeit results and the arbiter's play-off decision. 3 = SwissGrid 2.2: organizer,
    /// arbiters, time control, end date and player titles. Older files are still read.
    /// </summary>
    public const int CurrentSchemaVersion = 3;

    public const string ApplicationName = "SwissGrid";

    public const string DefaultFileName = "tournament.json";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() } // enums are saved as readable text
    };

    private readonly string _filePath;

    public JsonTournamentRepository(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException("A file path is required.", nameof(filePath));
        }

        _filePath = Path.GetFullPath(filePath);
    }

    /// <summary>
    /// Default location: %LOCALAPPDATA%\SwissGrid\tournament.json
    /// (a folder of the current Windows user that is always writable).
    /// </summary>
    public static string DefaultFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ApplicationName,
        DefaultFileName);

    /// <summary>Where version 1 ("Chess Tournament Manager") saved the tournament.</summary>
    public static string LegacyFilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChessTournamentManager",
        DefaultFileName);

    /// <summary>
    /// First start of SwissGrid: if there is no SwissGrid file yet but version 1 left one,
    /// copy it (the old file is kept untouched). Returns true when a file was copied.
    /// </summary>
    public static bool TryImportLegacyFile(string newFilePath, string legacyFilePath)
    {
        try
        {
            if (File.Exists(newFilePath) || !File.Exists(legacyFilePath))
            {
                return false;
            }

            string? directory = Path.GetDirectoryName(newFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.Copy(legacyFilePath, newFilePath);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false; // not important: the user can still create a new tournament
        }
    }

    public string StorageLocation => _filePath;

    public bool HasSavedTournament() => File.Exists(_filePath);

    public void Save(Tournament tournament)
    {
        ArgumentNullException.ThrowIfNull(tournament);

        var file = new TournamentFileDto
        {
            SchemaVersion = CurrentSchemaVersion,
            Application = ApplicationName,
            SavedAt = DateTime.Now,
            Tournament = TournamentMapper.ToDto(tournament)
        };

        string json = JsonSerializer.Serialize(file, JsonOptions);
        string tempPath = _filePath + ".tmp";

        try
        {
            string? directory = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(tempPath, json);

            if (File.Exists(_filePath))
            {
                File.Replace(tempPath, _filePath, _filePath + ".bak");
            }
            else
            {
                File.Move(tempPath, _filePath);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            TryDelete(tempPath);
            throw new TournamentStorageException(
                $"The tournament could not be saved to \"{_filePath}\". The previously saved file was not changed. " +
                $"Details: {ex.Message}", ex);
        }
    }

    public Tournament Load() => TournamentMapper.FromDto(ReadFile().Tournament!);

    /// <summary>
    /// Reads and checks the file without building the tournament (the library uses it to get
    /// the save time, and to import a file as a copy).
    /// </summary>
    /// <exception cref="TournamentStorageException">The file is missing, damaged or too new.</exception>
    public TournamentFileDto ReadFile()
    {
        if (!File.Exists(_filePath))
        {
            throw new TournamentStorageException($"No saved tournament was found at \"{_filePath}\".");
        }

        string json;
        try
        {
            json = File.ReadAllText(_filePath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new TournamentStorageException($"The file \"{_filePath}\" could not be read. Details: {ex.Message}", ex);
        }

        TournamentFileDto? file;
        try
        {
            file = JsonSerializer.Deserialize<TournamentFileDto>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new TournamentStorageException(
                $"The file \"{_filePath}\" is damaged or is not a valid tournament file (invalid JSON). Details: {ex.Message}", ex);
        }

        if (file == null)
        {
            throw new TournamentStorageException($"The file \"{_filePath}\" is empty.");
        }

        if (file.SchemaVersion <= 0)
        {
            throw new TournamentStorageException(
                $"The file \"{_filePath}\" is not a SwissGrid tournament file (no SchemaVersion).");
        }

        if (file.SchemaVersion > CurrentSchemaVersion)
        {
            throw new TournamentStorageException(
                $"The file was created by a newer version of the program (format {file.SchemaVersion}). " +
                $"This version can only read format {CurrentSchemaVersion}.");
        }

        if (file.Tournament == null)
        {
            throw new TournamentStorageException($"The file \"{_filePath}\" does not contain a tournament.");
        }

        return file;
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Ignore: a left-over temporary file is harmless.
        }
        catch (UnauthorizedAccessException)
        {
            // Ignore for the same reason.
        }
    }
}
