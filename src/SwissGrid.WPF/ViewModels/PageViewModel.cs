using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Models;
using SwissGrid.WPF.Services;

namespace SwissGrid.WPF.ViewModels;

/// <summary>
/// Base class of every screen (page) of the application.
/// It gives each page access to the shared session, the dialogs and navigation, and
/// provides <see cref="ApplyChange"/>, the common "change -> save -> refresh" routine.
/// </summary>
public abstract class PageViewModel : ViewModelBase
{
    private readonly Action<PageKind> _navigate;
    private bool _isCurrent;

    protected PageViewModel(TournamentSession session, IDialogService dialogs, Action<PageKind> navigate)
    {
        Session = session;
        Dialogs = dialogs;
        _navigate = navigate;
    }

    /// <summary>Title shown in the navigation menu and in the page header.</summary>
    public abstract string Title { get; }

    /// <summary>Icon of the menu button: a glyph of the "Segoe MDL2 Assets" font.</summary>
    public virtual string Icon => "\uE8A5";

    public abstract PageKind Kind { get; }

    /// <summary>Whether the page can be opened in the current tournament state.</summary>
    public abstract bool IsAvailable { get; }

    /// <summary>True for the page currently displayed (used to highlight the menu button).</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        set => SetProperty(ref _isCurrent, value);
    }

    protected TournamentSession Session { get; }

    protected IDialogService Dialogs { get; }

    protected Tournament? Tournament => Session.Current;

    /// <summary>Reloads the page's data from the tournament. Called after every change.</summary>
    public abstract void Refresh();

    /// <summary>
    /// True when the page holds something typed by the user that is not saved yet. The main
    /// window then asks before leaving the page, so it is never lost silently.
    /// </summary>
    public virtual bool HasUnsavedInput => false;

    /// <summary>Saves what the user typed. Returns false when it is not valid (the user was told why).</summary>
    public virtual bool SaveInput() => true;

    /// <summary>Raises the change notification of <see cref="IsAvailable"/>.</summary>
    public void RefreshAvailability() => OnPropertyChanged(nameof(IsAvailable));

    protected void Navigate(PageKind page) => _navigate(page);

    /// <summary>
    /// Runs a change of the tournament. A broken rule is shown to the user and nothing
    /// is saved. A successful change is saved immediately (auto-save) and all pages refresh.
    /// Returns true when the change was applied.
    /// </summary>
    protected bool ApplyChange(Action change, string successMessage, string errorTitle = "Not allowed")
    {
        try
        {
            change();
        }
        catch (TournamentRuleException ex)
        {
            Dialogs.ShowError(ex.Message, errorTitle);
            return false;
        }

        Session.MarkChanged();
        SaveAndReport(successMessage);
        Session.NotifyTournamentChanged();
        return true;
    }

    /// <summary>Saves the tournament and reports the outcome in the status bar.</summary>
    protected void SaveAndReport(string successMessage)
    {
        try
        {
            Session.Save();
            Session.StatusMessage = $"{successMessage} Saved at {DateTime.Now:HH:mm}.";
        }
        catch (TournamentStorageException ex)
        {
            Session.StatusMessage = "WARNING: the last change is NOT saved.";
            Dialogs.ShowError("The change was applied but could not be saved.\n\n" + ex.Message, "Save failed");
        }
    }

    /// <summary>Parses a whole number typed by the user, with a clear error message.</summary>
    protected static bool TryParseNumber(string? text, string fieldName, out int value, out string? error)
    {
        error = null;
        if (int.TryParse((text ?? string.Empty).Trim(), out value))
        {
            return true;
        }

        error = $"{fieldName} must be a whole number.";
        return false;
    }
}
