using SwissGrid.Core.Models;

namespace SwissGrid.WPF.ViewModels;

/// <summary>
/// One read-only row of the Pairings table, laid out like a Swiss-Manager pairing list:
/// Bo. | White | Rtg | Pts | Result | Pts | Black | Rtg (points before the round).
/// </summary>
public class MatchRowViewModel
{
    public MatchRowViewModel(Match match, Tournament tournament, IReadOnlyDictionary<int, decimal> pointsBefore)
    {
        Match = match;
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

        // Only possible when the tournament allows rematches.
        Note = tournament.IsRematch(match) ? "Rematch"
            : tournament.IsSecondBye(match) ? "2nd bye"
            : string.Empty;
    }

    public Match Match { get; }

    public int BoardNumber => Match.BoardNumber;

    public bool IsBye => Match.IsBye;

    public string WhiteText { get; }

    public string WhiteRating { get; }

    public string WhitePoints { get; }

    public string BlackText { get; }

    public string BlackRating { get; } = string.Empty;

    public string BlackPoints { get; } = string.Empty;

    /// <summary>"Rematch" or "2nd bye" when the small-tournament option was needed, else empty.</summary>
    public string Note { get; }

    public string ResultText => Match.IsBye ? "+1" : Match.ResultText;
}
