using System.Windows.Input;
using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;
using SwissGrid.Core.Models;
using SwissGrid.WPF.Services;

namespace SwissGrid.WPF.ViewModels;

/// <summary>
/// Tournament Details screen.
/// Name, location, start date, rounds and rematches can be changed only during setup.
/// Organizer, arbiters, time control and end date are information only: they can be changed
/// until the tournament is finished.
/// </summary>
public class TournamentDetailsViewModel : PageViewModel
{
    private string _name = string.Empty;
    private string _location = string.Empty;
    private DateTime? _startDate;
    private DateTime? _endDate;
    private string _numberOfRoundsText = string.Empty;
    private bool _allowRematches;
    private string _organizer = string.Empty;
    private string _chiefArbiter = string.Empty;
    private string _deputyArbiter = string.Empty;
    private string _timeControl = string.Empty;

    public TournamentDetailsViewModel(TournamentSession session, IDialogService dialogs, Action<PageKind> navigate)
        : base(session, dialogs, navigate)
    {
        SaveCommand = new RelayCommand(SaveDetails, () => CanSave);
        UndoCommand = new RelayCommand(Refresh, () => CanSave);
    }

    public override string Title => "Tournament Details";

    public override string Icon => "\uE946";

    public override PageKind Kind => PageKind.Details;

    public override bool IsAvailable => Tournament != null;

    public ICommand SaveCommand { get; }

    public ICommand UndoCommand { get; }

    /// <summary>Name, place, start date and rules: only during setup.</summary>
    public bool IsEditable => Tournament?.IsSetup == true;

    /// <summary>Officials, time control, end date: until the tournament is finished.</summary>
    public bool IsInfoEditable => Tournament != null && Tournament.Status != TournamentStatus.Completed;

    public bool CanSave => IsInfoEditable;

    public bool IsLocked => Tournament != null && !Tournament.IsSetup;

    public string LockText => Tournament?.Status == TournamentStatus.Completed ? "Finished – read-only" : "Started";

    public string LockToolTip => Tournament?.Status == TournamentStatus.Completed
        ? "The tournament is finished: nothing can be changed."
        : "The tournament has started: name, place, start date and rules are locked. Officials, time control and end date can still be changed.";

    public IReadOnlyList<string> TimeControlOptions => TournamentInfo.CommonTimeControls;

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public string Location
    {
        get => _location;
        set => SetProperty(ref _location, value);
    }

    public DateTime? StartDate
    {
        get => _startDate;
        set => SetProperty(ref _startDate, value);
    }

    public DateTime? EndDate
    {
        get => _endDate;
        set => SetProperty(ref _endDate, value);
    }

    public string Organizer
    {
        get => _organizer;
        set => SetProperty(ref _organizer, value);
    }

    public string ChiefArbiter
    {
        get => _chiefArbiter;
        set => SetProperty(ref _chiefArbiter, value);
    }

    public string DeputyArbiter
    {
        get => _deputyArbiter;
        set => SetProperty(ref _deputyArbiter, value);
    }

    public string TimeControl
    {
        get => _timeControl;
        set => SetProperty(ref _timeControl, value);
    }

    public string NumberOfRoundsText
    {
        get => _numberOfRoundsText;
        set
        {
            if (SetProperty(ref _numberOfRoundsText, value))
            {
                OnPropertyChanged(nameof(RoundsToolTip));
            }
        }
    }

    /// <summary>Small-tournament option: rematches only when no other pairing exists.</summary>
    public bool AllowRematches
    {
        get => _allowRematches;
        set
        {
            if (SetProperty(ref _allowRematches, value))
            {
                OnPropertyChanged(nameof(RoundsToolTip));
            }
        }
    }

    public string RoundsToolTip
    {
        get
        {
            string range = $"Between {Tournament.MinRounds} and {Tournament.MaxRounds} rounds.";
            return int.TryParse(NumberOfRoundsText, out int rounds) && rounds > 0
                ? $"{range} At least {(AllowRematches ? 2 : Math.Max(2, rounds + 1))} players are needed."
                : range;
        }
    }

    public override bool HasUnsavedInput
    {
        get
        {
            Tournament? t = Tournament;
            if (t == null || !IsInfoEditable)
            {
                return false;
            }

            bool detailsChanged = t.IsSetup &&
                (Differs(Name, t.Name) || Differs(Location, t.Location) || StartDate?.Date != t.StartDate ||
                 Differs(NumberOfRoundsText, t.NumberOfRounds.ToString()) || AllowRematches != t.AllowRematches);

            return detailsChanged || EndDate?.Date != t.Info.EndDate ||
                Differs(Organizer, t.Info.Organizer) || Differs(ChiefArbiter, t.Info.ChiefArbiter) ||
                Differs(DeputyArbiter, t.Info.DeputyArbiter) || Differs(TimeControl, t.Info.TimeControl);
        }
    }

    public override bool SaveInput()
    {
        SaveDetails();
        return !HasUnsavedInput;
    }

    private static bool Differs(string? typed, string? saved) => (typed ?? string.Empty).Trim() != (saved ?? string.Empty);

    public override void Refresh()
    {
        if (Tournament != null)
        {
            Name = Tournament.Name;
            Location = Tournament.Location ?? string.Empty;
            StartDate = Tournament.StartDate;
            EndDate = Tournament.Info.EndDate;
            NumberOfRoundsText = Tournament.NumberOfRounds.ToString();
            AllowRematches = Tournament.AllowRematches;
            Organizer = Tournament.Info.Organizer ?? string.Empty;
            ChiefArbiter = Tournament.Info.ChiefArbiter ?? string.Empty;
            DeputyArbiter = Tournament.Info.DeputyArbiter ?? string.Empty;
            TimeControl = Tournament.Info.TimeControl ?? string.Empty;
        }

        OnPropertyChanged(nameof(IsEditable));
        OnPropertyChanged(nameof(IsInfoEditable));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(IsLocked));
        OnPropertyChanged(nameof(LockText));
        OnPropertyChanged(nameof(LockToolTip));
    }

    private void SaveDetails()
    {
        Tournament? tournament = Tournament;
        if (tournament == null)
        {
            return;
        }

        int rounds = tournament.NumberOfRounds;
        if (tournament.IsSetup)
        {
            if (!TryParseNumber(NumberOfRoundsText, "The number of rounds", out rounds, out string? error))
            {
                Dialogs.ShowError(error!, "Invalid details");
                return;
            }

            if (StartDate == null)
            {
                Dialogs.ShowError("Please choose a start date.", "Invalid details");
                return;
            }
        }

        TournamentInfo info;
        try
        {
            info = TournamentInfo.Create(Organizer, ChiefArbiter, DeputyArbiter, TimeControl, EndDate);
            DateTime start = tournament.IsSetup ? StartDate!.Value.Date : tournament.StartDate;
            if (info.EndDate != null && info.EndDate < start)
            {
                throw new TournamentRuleException("The end date cannot be before the start date.");
            }
        }
        catch (TournamentRuleException ex)
        {
            Dialogs.ShowError(ex.Message, "Invalid details");
            return;
        }

        ApplyChange(() =>
        {
            if (tournament.IsSetup)
            {
                tournament.UpdateDetails(Name, Location, StartDate!.Value, rounds, AllowRematches);
            }

            tournament.UpdateInfo(info);
        }, "Tournament details updated.");
    }
}
