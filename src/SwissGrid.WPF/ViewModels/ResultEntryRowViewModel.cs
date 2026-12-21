using SwissGrid.Core.Enums;
using SwissGrid.Core.Models;

namespace SwissGrid.WPF.ViewModels;

/// <summary>A choice in the result drop-down list.</summary>
public record ResultOption(MatchResult Value, string Text, string Shortcut);

/// <summary>
/// One editable row of the Results screen. The user's choice is kept in
/// <see cref="SelectedResult"/> until "Save results" applies it to the tournament.
/// </summary>
public class ResultEntryRowViewModel : ViewModelBase
{
    /// <summary>The choices offered for a game (a bye has no choices), with their keyboard key.</summary>
    public static IReadOnlyList<ResultOption> GameOptions { get; } = new[]
    {
        new ResultOption(MatchResult.None, "Not played yet", ""),
        new ResultOption(MatchResult.WhiteWin, "1 - 0", "1"),
        new ResultOption(MatchResult.Draw, "½ - ½", "5"),
        new ResultOption(MatchResult.BlackWin, "0 - 1", "0"),
        new ResultOption(MatchResult.WhiteForfeitWin, "+ / -  (forfeit, White wins)", "+"),
        new ResultOption(MatchResult.BlackForfeitWin, "- / +  (forfeit, Black wins)", "-"),
        new ResultOption(MatchResult.DoubleForfeit, "- / -  (neither came)", "*")
    };

    private MatchResult _selectedResult;

    public ResultEntryRowViewModel(Match match, Tournament tournament, IReadOnlyDictionary<int, decimal> pointsBefore)
    {
        Match = match;
        _selectedResult = match.Result;

        Player white = tournament.GetPlayer(match.WhitePlayerId);
        WhiteText = white.DisplayName;
        WhiteRating = RoundHelpers.FormatRating(white.Rating);
        WhitePoints = RoundHelpers.FormatPoints(pointsBefore[white.Id]);

        if (match.BlackPlayerId != null)
        {
            Player black = tournament.GetPlayer(match.BlackPlayerId.Value);
            BlackText = black.DisplayName;
            BlackRating = RoundHelpers.FormatRating(black.Rating);
            BlackPoints = RoundHelpers.FormatPoints(pointsBefore[black.Id]);
        }
        else
        {
            BlackText = "BYE";
        }
    }

    public Match Match { get; }

    public int BoardNumber => Match.BoardNumber;

    public bool IsBye => Match.IsBye;

    public bool IsGame => !Match.IsBye;

    public string WhiteText { get; }

    public string WhiteRating { get; }

    public string WhitePoints { get; }

    public string BlackText { get; }

    public string BlackRating { get; } = string.Empty;

    public string BlackPoints { get; } = string.Empty;

    public IReadOnlyList<ResultOption> Options => GameOptions;

    public MatchResult SelectedResult
    {
        get => _selectedResult;
        set
        {
            if (SetProperty(ref _selectedResult, value))
            {
                OnPropertyChanged(nameof(IsModified));
            }
        }
    }

    /// <summary>The user changed this row but did not save yet.</summary>
    public bool IsModified => !IsBye && SelectedResult != Match.Result;

    /// <summary>The row already had a saved result that is being changed (a correction).</summary>
    public bool IsCorrection => IsModified && Match.HasResult;

    /// <summary>The user tried to remove a saved result (not allowed).</summary>
    public bool IsClearingSavedResult => IsModified && Match.HasResult && SelectedResult == MatchResult.None;

    /// <summary>
    /// Quick keyboard entry like Swiss-Manager: 1 = 1-0, 5 or = = ½-½, 0 = 0-1,
    /// + = +/-, - = -/+, * = -/-. Returns true when the key was a result key.
    /// </summary>
    public bool TryApplyShortcut(string key)
    {
        if (IsBye)
        {
            return false;
        }

        if (key == "=")
        {
            key = "5";
        }

        ResultOption? option = GameOptions.FirstOrDefault(o => o.Shortcut.Length > 0 && o.Shortcut == key);
        if (option == null)
        {
            return false;
        }

        SelectedResult = option.Value;
        return true;
    }
}
