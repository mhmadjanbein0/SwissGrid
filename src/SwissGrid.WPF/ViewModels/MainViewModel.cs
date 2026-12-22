using System.ComponentModel;
using System.Windows.Input;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.WPF.Services;

namespace SwissGrid.WPF.ViewModels;

/// <summary>
/// View model of the main window: navigation between the pages, the explicit Save
/// action, the header (tournament name and status) and the status bar.
/// </summary>
public class MainViewModel : ViewModelBase
{
    private readonly IDialogService _dialogs;
    private PageViewModel _currentPage;

    public MainViewModel(TournamentSession session, IDialogService dialogs)
    {
        Session = session;
        _dialogs = dialogs;

        Action<PageKind> navigate = NavigateTo;
        Pages = new List<PageViewModel>
        {
            new HomeViewModel(session, dialogs, navigate),
            new TournamentDetailsViewModel(session, dialogs, navigate),
            new PlayersViewModel(session, dialogs, navigate),
            new DashboardViewModel(session, dialogs, navigate),
            new PairingsViewModel(session, dialogs, navigate),
            new ResultsViewModel(session, dialogs, navigate),
            new StandingsViewModel(session, dialogs, navigate),
            new FinalResultsViewModel(session, dialogs, navigate)
        };

        _currentPage = Pages[0];
        _currentPage.IsCurrent = true;

        NavigateCommand = new RelayCommand(
            parameter => NavigateTo(((PageViewModel)parameter!).Kind),
            parameter => parameter is PageViewModel page && page.IsAvailable);
        SaveCommand = new RelayCommand(Save, () => Session.Current != null);

        var export = new ExportService(session, dialogs);
        ExportStandingsPdfCommand = new RelayCommand(export.StandingsPdf, () => export.CanExport);
        ExportPairingsPdfCommand = new RelayCommand(export.PairingsPdf, () => export.CanExportPairings);
        ExportCrosstablePdfCommand = new RelayCommand(export.CrosstablePdf, () => export.CanExportResults);
        ExportExcelCommand = new RelayCommand(export.Excel, () => export.CanExport);
        ExportTrfCommand = new RelayCommand(export.Trf, () => export.CanExport);
        ExportJsonCommand = new RelayCommand(export.Json, () => export.CanExport);

        session.TournamentChanged += (_, _) => OnTournamentChanged();
        session.PropertyChanged += OnSessionPropertyChanged;

        OnTournamentChanged();
    }

    public TournamentSession Session { get; }

    /// <summary>All pages, in menu order. The menu buttons are generated from this list.</summary>
    public IReadOnlyList<PageViewModel> Pages { get; }

    public PageViewModel CurrentPage
    {
        get => _currentPage;
        private set
        {
            _currentPage.IsCurrent = false;
            SetProperty(ref _currentPage, value);
            _currentPage.IsCurrent = true;
        }
    }

    public ICommand NavigateCommand { get; }

    public ICommand SaveCommand { get; }

    public ICommand ExportStandingsPdfCommand { get; }

    public ICommand ExportPairingsPdfCommand { get; }

    public ICommand ExportCrosstablePdfCommand { get; }

    public ICommand ExportExcelCommand { get; }

    public ICommand ExportTrfCommand { get; }

    public ICommand ExportJsonCommand { get; }

    public string HeaderTimeControl => Session.Current?.Info.TimeControl ?? string.Empty;

    public bool HasHeaderTimeControl => !string.IsNullOrEmpty(HeaderTimeControl);

    public string HeaderTitle => Session.Current?.Name ?? AppBranding.Name;

    public bool HasTournament => Session.Current != null;

    public bool HasNoTournament => Session.Current == null;

    // Details under the tournament name, each shown with its own icon.
    public string HeaderLocation => Session.Current?.Location ?? string.Empty;

    public bool HasHeaderLocation => !string.IsNullOrEmpty(HeaderLocation);

    public string HeaderDate => Session.Current?.StartDate.ToString("d MMM yyyy") ?? string.Empty;

    public string HeaderPlayers => Session.Current == null ? string.Empty : RoundHelpers.Count(Session.Current.Players.Count, "player");

    public string HeaderRounds => Session.Current == null ? string.Empty : RoundHelpers.Count(Session.Current.NumberOfRounds, "round");

    public string HeaderStatus => Session.Current?.Status switch
    {
        TournamentStatus.Setup => "Setup",
        TournamentStatus.InProgress => $"Round {Session.Current.Rounds.Count} of {Session.Current.NumberOfRounds}",
        TournamentStatus.Completed => "Finished",
        _ => string.Empty
    };

    public string StatusMessage => Session.StatusMessage;

    public string DataFileText => Session.Library.StorageLocation;

    public string DataFileName => System.IO.Path.GetFileName(DataFileText);

    public void NavigateTo(PageKind kind)
    {
        PageViewModel page = Pages.First(p => p.Kind == kind);
        if (!page.IsAvailable || (page == CurrentPage && page.HasUnsavedInput) || !ConfirmLeavePage())
        {
            return;
        }

        CurrentPage = page;
        page.Refresh(); // after IsCurrent is set: the Home page then reads the tournament folder again
    }

    /// <summary>
    /// Results or details typed on the current page but not saved: ask whether to save them.
    /// Returns false to stay on the page (cancelled, or the values are not valid).
    /// </summary>
    private bool ConfirmLeavePage()
    {
        if (!CurrentPage.HasUnsavedInput)
        {
            return true;
        }

        return _dialogs.AskYesNoCancel($"Save the changes on the {CurrentPage.Title} page?", "Unsaved changes") switch
        {
            true => CurrentPage.SaveInput(),
            false => true, // the page is read again from the tournament when it is opened next time
            null => false
        };
    }

    /// <summary>
    /// Called by the window before closing. Returns false to keep the window open.
    /// Every saved change is already in the file; this matters for values typed but not saved,
    /// and if the last save failed.
    /// </summary>
    public bool ConfirmClose()
    {
        if (!ConfirmLeavePage())
        {
            return false;
        }

        if (!Session.HasUnsavedChanges)
        {
            return true;
        }

        return _dialogs.Confirm(
            "The last change could not be saved. Close the application anyway and lose it?",
            "Unsaved changes");
    }

    private void Save()
    {
        // The values typed on the page are part of what the user wants to save.
        if (CurrentPage.HasUnsavedInput)
        {
            CurrentPage.SaveInput();
            return;
        }

        try
        {
            Session.Save();
            Session.StatusMessage = $"Tournament saved at {DateTime.Now:HH:mm:ss}.";
        }
        catch (TournamentStorageException ex)
        {
            _dialogs.ShowError(ex.Message, "Save failed");
        }
    }

    private void OnTournamentChanged()
    {
        foreach (PageViewModel page in Pages)
        {
            page.Refresh();
            page.RefreshAvailability();
        }

        if (!CurrentPage.IsAvailable)
        {
            CurrentPage = Pages[0];
            CurrentPage.Refresh();
        }

        OnPropertyChanged(nameof(HeaderTitle));
        OnPropertyChanged(nameof(HeaderStatus));
        OnPropertyChanged(nameof(HeaderLocation));
        OnPropertyChanged(nameof(HasHeaderLocation));
        OnPropertyChanged(nameof(HeaderDate));
        OnPropertyChanged(nameof(HeaderPlayers));
        OnPropertyChanged(nameof(HeaderRounds));
        OnPropertyChanged(nameof(HeaderTimeControl));
        OnPropertyChanged(nameof(HasHeaderTimeControl));
        OnPropertyChanged(nameof(HasTournament));
        OnPropertyChanged(nameof(HasNoTournament));

        // Buttons re-check CanExecute only after keyboard/mouse input by default;
        // ask WPF to re-check now so menu and action buttons enable immediately.
        CommandManager.InvalidateRequerySuggested();
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(TournamentSession.StatusMessage))
        {
            OnPropertyChanged(nameof(StatusMessage));
        }
    }
}
