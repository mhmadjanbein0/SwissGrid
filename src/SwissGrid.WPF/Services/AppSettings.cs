using System.IO;
using System.Text.Json;

namespace SwissGrid.WPF.Services;

/// <summary>
/// Small user preferences kept between sessions in settings.json (for now: the tournament
/// that was open last). A missing or damaged file simply means "no preference".
/// </summary>
public class AppSettings
{
    private string _filePath = string.Empty;

    public Guid? LastTournamentId { get; set; }

    public static AppSettings Load(string filePath)
    {
        AppSettings settings;
        try
        {
            settings = File.Exists(filePath)
                ? JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(filePath)) ?? new AppSettings()
                : new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            settings = new AppSettings();
        }

        settings._filePath = filePath;
        return settings;
    }

    public void Save()
    {
        try
        {
            string? folder = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
            }

            File.WriteAllText(_filePath, JsonSerializer.Serialize(this));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Not important enough to bother the user: the preference is just not remembered.
        }
    }
}
