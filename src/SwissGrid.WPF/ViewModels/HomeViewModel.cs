using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Interfaces;
using SwissGrid.Core.Models;
using SwissGrid.WPF.Services;

namespace SwissGrid.WPF.ViewModels;

/// <summary>
/// Home screen: the list of every stored tournament. One of them is open at a time; from here
/// the user creates, opens, duplicates, imports, exports and deletes tournaments.
/// </summary>
public class HomeViewModel : PageViewModel
{
    private IReadOnlyList<TournamentRowViewModel> _allRows = Array.Empty<TournamentRowViewModel>();
    private TournamentRowViewModel? _selectedRow;
    private string _searchText = string.Empty;

    public HomeViewModel(TournamentSession session, IDialogService dialogs, Action<PageKind> navigate)
        : base(session, dialogs, navigate)
    {
        NewTournamentCommand = new RelayCommand(CreateNewTournament);
        OpenCommand = new RelayCommand(p => OpenTournament(RowFrom(p)), p => RowFrom(p) is { IsDamaged: false });
        DuplicateCommand = new RelayCommand(p => DuplicateTournament(RowFrom(p)), p => RowFrom(p) is { IsDamaged: false });
        ExportCommand = new RelayCommand(p => ExportTournament(RowFrom(p)), p => RowFrom(p) is { IsDamaged: false });
        DeleteCommand = new RelayCommand(p => DeleteTournament(RowFrom(p)), p => RowFrom(p) != null);
        ImportCommand = new RelayCommand(ImportTournament);
        OpenDataFolderCommand = new RelayCommand(OpenDataFolder);
    }

    public override string Title => "Tournaments";

    public override string Icon => "\uE80F";

    public override PageKind Kind => PageKind.Home;

    public override bool IsAvailable => true;

    public ICommand NewTournamentCommand { get; }

    /// <summary>Opens the row given as parameter (or the selected row).</summary>
    public ICommand OpenCommand { get; }

    public ICommand DuplicateCommand { get; }

    public ICommand ExportCommand { get; }

    public ICommand DeleteCommand { get; }

    public ICommand ImportCommand { get; }

    public ICommand OpenDataFolderCommand { get; }

    public ObservableCollection<TournamentRowViewModel> Rows { get; } = new();

    public TournamentRowViewModel? SelectedRow
    {
        get => _selectedRow;
        set => SetProperty(ref _selectedRow, value);
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (SetProperty(ref _searchText, value))
            {
                ApplyFilter();
            }
        }
    }

    public bool HasTournaments => _allRows.Count > 0;

    public bool HasNoTournaments => _allRows.Count == 0;

    public string CountText => RoundHelpers.Count(_allRows.Count, "tournament");

    public string OpenFolderToolTip => $"Open the folder of the tournament files:\n{Session.Library.StorageLocation}";

    /// <summary>
    /// Reads the folder again only when this page is shown. While another page is shown (for
    /// example after every result entered), only the open tournament's line is updated from
    /// memory, so the files are not all read again after each change.
    /// </summary>
    public override void Refresh()
    {
        Guid? selected = SelectedRow?.Id ?? Tournament?.Id;
        IEnumerable<TournamentSummary> summaries = IsCurrent || !_loaded
            ? Session.Library.List()
            : _allRows.Select(r => r.Summary).Where(s => Session.Library.Contains(s.Id) || s.Id == Tournament?.Id);
        _loaded = true;

        if (Tournament != null && Session.Library.Contains(Tournament.Id))
        {
            summaries = summaries.Where(s => s.Id != Tournament.Id)
                .Append(TournamentSummary.From(Tournament, LastSaved(Tournament.Id, summaries)))
                .OrderByDescending(s => s.LastSaved);
        }

        _allRows = summaries.Select(s => new TournamentRowViewModel(s, s.Id == Tournament?.Id)).ToList();
        ApplyFilter();
        SelectedRow = Rows.FirstOrDefault(r => r.Id == selected);
        OnPropertyChanged(nameof(HasTournaments));
        OnPropertyChanged(nameof(HasNoTournaments));
        OnPropertyChanged(nameof(CountText));
    }

    private bool _loaded;

    /// <summary>The time of the file on disk; "now" only for a tournament not saved yet.</summary>
    private static DateTime LastSaved(Guid id, IEnumerable<TournamentSummary> summaries) =>
        summaries.FirstOrDefault(s => s.Id == id)?.LastSaved ?? DateTime.Now;

    private void ApplyFilter()
    {
        string search = SearchText.Trim();
        Rows.Clear();
        foreach (TournamentRowViewModel row in _allRows.Where(r => search.Length == 0 ||
                     r.Name.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                     (r.Location?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)))
        {
            Rows.Add(row);
        }
    }

    private TournamentRowViewModel? RowFrom(object? parameter) => parameter as TournamentRowViewModel ?? SelectedRow;

    private void CreateNewTournament()
    {
        var tournament = new Tournament("New Tournament", null, DateTime.Today, 5);
        AddAndOpen(tournament, "New tournament created.", PageKind.Details);
    }

    private void OpenTournament(TournamentRowViewModel? row)
    {
        if (row == null)
        {
            return;
        }

        if (row.Id == Tournament?.Id)
        {
            Navigate(PageKind.Dashboard);
            return;
        }

        try
        {
            Session.Open(Session.Library.Load(row.Id));
            Session.StatusMessage = $"\"{row.Name}\" opened.";
            Navigate(PageKind.Dashboard);
        }
        catch (TournamentStorageException ex)
        {
            Dialogs.ShowError(ex.Message, "Open failed");
        }
    }

    private void DuplicateTournament(TournamentRowViewModel? row)
    {
        if (row == null)
        {
            return;
        }

        try
        {
            Tournament source = row.Id == Tournament?.Id ? Tournament : Session.Library.Load(row.Id);
            string name = source.Name.Length > Tournament.MaxNameLength - 7 ? source.Name[..(Tournament.MaxNameLength - 7)] : source.Name;
            AddAndOpen(source.CreateCopy(name + " (copy)"), $"Copy of \"{source.Name}\" created.", PageKind.Details);
        }
        catch (TournamentStorageException ex)
        {
            Dialogs.ShowError(ex.Message, "Duplicate failed");
        }
    }

    private void ImportTournament()
    {
        string? path = Dialogs.AskOpenJsonPath();
        if (path == null)
        {
            return;
        }

        try
        {
            Tournament imported = Session.Library.ReadExternal(path, asCopy: false); // validated first
            if (Session.Library.Contains(imported.Id))
            {
                bool? replace = Dialogs.AskYesNoCancel(
                    $"\"{imported.Name}\" is already in the list.\n\n" +
                    "Yes: replace the stored version with the file.\nNo: keep both (the file is added as a copy).",
                    "Import tournament");
                if (replace == null)
                {
                    return;
                }

                if (replace == false)
                {
                    imported = Session.Library.ReadExternal(path, asCopy: true);
                }
            }

            AddAndOpen(imported, $"\"{imported.Name}\" imported from {Path.GetFileName(path)}.", PageKind.Dashboard);
        }
        catch (TournamentStorageException ex)
        {
            Dialogs.ShowError(ex.Message, "Import failed");
        }
    }

    private void ExportTournament(TournamentRowViewModel? row)
    {
        if (row == null)
        {
            return;
        }

        string? path = Dialogs.AskSavePath("Export tournament", ExportFormats.Json, FileNames.Safe(row.Name));
        if (path == null)
        {
            return;
        }

        try
        {
            Session.ExportTo(row.Id, path);
            Session.StatusMessage = $"\"{row.Name}\" exported to {Path.GetFileName(path)}.";
        }
        catch (TournamentStorageException ex)
        {
            Dialogs.ShowError(ex.Message, "Export failed");
        }
    }

    private void DeleteTournament(TournamentRowViewModel? row)
    {
        if (row == null || !Dialogs.Confirm(
                $"Delete \"{row.Name}\"?\n\nThe file goes to the Windows Recycle Bin, where it can be restored.",
                "Delete tournament"))
        {
            return;
        }

        try
        {
            Session.Library.Delete(row.Id);
            if (row.Id == Tournament?.Id)
            {
                Session.Open(null);
            }

            Session.StatusMessage = $"\"{row.Name}\" deleted.";
            Refresh();
        }
        catch (TournamentStorageException ex)
        {
            Dialogs.ShowError(ex.Message, "Delete failed");
        }
    }

    private void AddAndOpen(Tournament tournament, string message, PageKind page)
    {
        Session.Open(tournament);
        SaveAndReport(message);
        Session.NotifyTournamentChanged();
        Navigate(page);
    }

    private void OpenDataFolder()
    {
        string folder = Session.Library.StorageLocation;
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            Dialogs.ShowError($"The folder could not be opened: {ex.Message}\n\n{folder}");
        }
    }
}

/// <summary>One line of the tournament list on the Home screen.</summary>
public class TournamentRowViewModel
{
    public TournamentRowViewModel(TournamentSummary summary, bool isOpen)
    {
        Summary = summary;
        IsOpen = isOpen;
    }

    public TournamentSummary Summary { get; }

    public Guid Id => Summary.Id;

    public string Name => Summary.Name;

    public string? Location => Summary.Location;

    public bool IsOpen { get; }

    public bool IsDamaged => Summary.IsDamaged;

    public string DateText => IsDamaged ? string.Empty : Summary.StartDate.ToString("d MMM yyyy");

    public string PlayersText => IsDamaged ? string.Empty : Summary.PlayerCount.ToString();

    public string RoundsText => IsDamaged ? string.Empty : $"{Summary.RoundsPlayed} / {Summary.NumberOfRounds}";

    public string StatusText => IsDamaged ? "Damaged" : Summary.Status switch
    {
        TournamentStatus.Setup => "Setup",
        TournamentStatus.InProgress => "In progress",
        _ => "Finished"
    };

    public string LastSavedText => Summary.LastSaved.Date == DateTime.Today
        ? $"Today {Summary.LastSaved:HH:mm}"
        : Summary.LastSaved.ToString("d MMM yyyy");

    public string? ToolTip => Summary.Problem;
}
