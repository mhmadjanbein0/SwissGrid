using System.IO;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Models;
using SwissGrid.Core.Standings;
using SwissGrid.Infrastructure.Export;

namespace SwissGrid.WPF.Services;

/// <summary>
/// The "Export" menu of the header: asks for the file name, writes the file (PDF, Excel, TRF
/// or JSON) and reports the result in the status bar.
/// </summary>
public class ExportService
{
    private readonly TournamentSession _session;
    private readonly IDialogService _dialogs;

    public ExportService(TournamentSession session, IDialogService dialogs)
    {
        _session = session;
        _dialogs = dialogs;
    }

    private Tournament? Tournament => _session.Current;

    public bool CanExport => Tournament != null;

    public bool CanExportPairings => Tournament?.CurrentRound != null;

    public bool CanExportResults => Tournament?.Rounds.Count > 0;

    public void StandingsPdf()
    {
        if (Tournament is not { } t) return;
        string subtitle = t.Status == TournamentStatus.Completed
            ? "Final"
            : t.Rounds.Count == 0 ? "Before round 1" : $"After round {t.Rounds.Count(r => r.IsComplete)}";
        Write(ExportFormats.Pdf, $"{t.Name} - standings",
            path => PdfExporter.ExportStandings(t, Standings(t), subtitle, path));
    }

    public void PairingsPdf()
    {
        if (Tournament?.CurrentRound is not { } round) return;
        Tournament t = Tournament;
        Write(ExportFormats.Pdf, $"{t.Name} - round {round.Number}", path => PdfExporter.ExportPairings(t, round, path));
    }

    public void CrosstablePdf()
    {
        if (Tournament is not { } t) return;
        Write(ExportFormats.Pdf, $"{t.Name} - crosstable", path => PdfExporter.ExportCrosstable(t, Standings(t), path));
    }

    public void Excel()
    {
        if (Tournament is not { } t) return;
        Write(ExportFormats.Excel, t.Name, path => ExcelExporter.Export(t, Standings(t), path));
    }

    public void Trf()
    {
        if (Tournament is not { } t) return;
        if (TrfExporter.GetExportProblem(t) is { } problem)
        {
            _dialogs.ShowInfo(problem, "FIDE report (TRF)");
            return;
        }

        Write(ExportFormats.Trf, t.Name, path => File.WriteAllText(path, TrfExporter.Export(t, Standings(t))));
    }

    public void Json()
    {
        if (Tournament is not { } t) return;
        Write(ExportFormats.Json, t.Name, _session.ExportTo);
    }

    private IReadOnlyList<StandingEntry> Standings(Tournament t) => _session.Standings.Calculate(t);

    private void Write(ExportFormat format, string suggestedName, Action<string> write)
    {
        string? path = _dialogs.AskSavePath("Export", format, FileNames.Safe(suggestedName));
        if (path == null)
        {
            return;
        }

        try
        {
            write(path);
            _session.StatusMessage = $"Exported to {Path.GetFileName(path)}.";
        }
        // The PDF and Excel libraries have their own exception types (layout, file format...):
        // any failure of writing the file is shown to the user instead of closing the program.
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _dialogs.ShowError($"The file could not be written.\n\n{ex.Message}", "Export failed");
        }
    }
}
