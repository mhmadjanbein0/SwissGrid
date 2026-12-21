namespace SwissGrid.WPF.Services;

/// <summary>
/// Message boxes and file dialogs used by the view models.
/// The view models talk to this interface instead of calling MessageBox directly,
/// which keeps them independent of concrete windows.
/// </summary>
public interface IDialogService
{
    /// <summary>Asks a Yes/No question. Returns true for Yes.</summary>
    bool Confirm(string message, string title);

    /// <summary>Asks a Yes/No/Cancel question. Returns null for Cancel.</summary>
    bool? AskYesNoCancel(string message, string title);

    void ShowError(string message, string title = "Error");

    void ShowInfo(string message, string title);

    /// <summary>Asks where to save a file of the given format. Returns null when cancelled.</summary>
    string? AskSavePath(string title, ExportFormat format, string suggestedName);

    /// <summary>Asks which JSON file to import. Returns null when cancelled.</summary>
    string? AskOpenJsonPath();
}

/// <summary>A file type of the save dialog: filter text and extension.</summary>
public record ExportFormat(string Filter, string Extension);

public static class ExportFormats
{
    public static readonly ExportFormat Json = new("Tournament JSON file (*.json)|*.json", ".json");
    public static readonly ExportFormat Pdf = new("PDF document (*.pdf)|*.pdf", ".pdf");
    public static readonly ExportFormat Excel = new("Excel workbook (*.xlsx)|*.xlsx", ".xlsx");
    public static readonly ExportFormat Trf = new("FIDE tournament report (*.trf)|*.trf|Text file (*.txt)|*.txt", ".trf");
}

public static class FileNames
{
    /// <summary>The text with the characters Windows does not allow in file names replaced.</summary>
    public static string Safe(string name)
    {
        foreach (char invalid in System.IO.Path.GetInvalidFileNameChars())
        {
            name = name.Replace(invalid, '_');
        }

        return name.Trim();
    }
}
