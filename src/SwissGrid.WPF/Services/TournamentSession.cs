using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Interfaces;
using SwissGrid.Core.Models;
using SwissGrid.Core.Services;
using SwissGrid.Core.Standings;
using SwissGrid.WPF.ViewModels;

namespace SwissGrid.WPF.Services;

/// <summary>
/// Holds the tournament that is currently open (one at a time) and the library where every
/// tournament of the club is stored, together with the services that work on it. Every page
/// view model receives the same session object, so all screens always show the same tournament.
///
/// It raises <see cref="TournamentChanged"/> after every change so the screens refresh.
/// </summary>
public class TournamentSession : ViewModelBase
{
    private readonly Func<string, ITournamentRepository> _fileFactory;
    private readonly AppSettings _settings;
    private Tournament? _current;
    private string _statusMessage = "Welcome.";
    private bool _hasUnsavedChanges;

    public TournamentSession(
        ITournamentLibrary library,
        Func<string, ITournamentRepository> fileFactory,
        AppSettings settings,
        TournamentService service,
        StandingsCalculator standings)
    {
        Library = library;
        _fileFactory = fileFactory;
        _settings = settings;
        Service = service;
        Standings = standings;
    }

    /// <summary>Every stored tournament (one JSON file each).</summary>
    public ITournamentLibrary Library { get; }

    public TournamentService Service { get; }

    public StandingsCalculator Standings { get; }

    /// <summary>The open tournament, or null when none is open.</summary>
    public Tournament? Current
    {
        get => _current;
        private set => SetProperty(ref _current, value);
    }

    /// <summary>Short message shown in the status bar ("Saved.", "Round 2 generated."...).</summary>
    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    /// <summary>True when the last change could not be saved.</summary>
    public bool HasUnsavedChanges
    {
        get => _hasUnsavedChanges;
        private set => SetProperty(ref _hasUnsavedChanges, value);
    }

    public event EventHandler? TournamentChanged;

    /// <summary>Opens another tournament (or none) and refreshes every screen.</summary>
    public void Open(Tournament? tournament)
    {
        Current = tournament;
        HasUnsavedChanges = false;
        _settings.LastTournamentId = tournament?.Id;
        _settings.Save();
        NotifyTournamentChanged();
    }

    /// <summary>Opens the tournament used last time, if it is still in the library.</summary>
    public void OpenLast()
    {
        Guid? id = _settings.LastTournamentId;
        if (id == null || !Library.Contains(id.Value))
        {
            return;
        }

        try
        {
            Open(Library.Load(id.Value));
        }
        catch (TournamentStorageException)
        {
            // Damaged: it is shown in the list with its problem; nothing is opened.
        }
    }

    public void MarkChanged()
    {
        HasUnsavedChanges = true;
    }

    public void NotifyTournamentChanged()
    {
        TournamentChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Saves the open tournament in the library.</summary>
    /// <exception cref="TournamentStorageException">Saving failed.</exception>
    public void Save()
    {
        if (Current == null)
        {
            throw new TournamentStorageException("There is no tournament to save.");
        }

        Library.Save(Current);
        HasUnsavedChanges = false;
    }

    /// <summary>Writes a copy of the open tournament to a JSON file chosen by the user.</summary>
    public void ExportTo(string filePath)
    {
        if (Current == null)
        {
            throw new TournamentStorageException("There is no tournament to export.");
        }

        _fileFactory(filePath).Save(Current);
    }

    /// <summary>Writes a stored tournament (not necessarily the open one) to a JSON file.</summary>
    public void ExportTo(Guid id, string filePath) => _fileFactory(filePath).Save(Library.Load(id));
}
