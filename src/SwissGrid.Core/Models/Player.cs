using SwissGrid.Core.Enums;
using SwissGrid.Core.Exceptions;

namespace SwissGrid.Core.Models;

/// <summary>
/// A person registered in the current tournament.
/// A player belongs to one tournament only: there is no global player database.
///
/// Encapsulation: every property has a private setter. The only way to change a
/// player is the <see cref="Update"/> method, which validates the new values first,
/// so a Player object can never hold an empty name or a negative rating.
/// </summary>
public class Player
{
    public const int MaxNameLength = 100;
    public const int MaxNationalityLength = 50;
    public const int MaxRating = 4000;

    /// <summary>FIDE IDs are positive numbers of at most 10 digits.</summary>
    public const long MaxFideId = 9_999_999_999;

    public Player(int id, string fullName, int rating, string? nationality = null, DateTime? dateOfBirth = null,
                  long? fideId = null, PlayerTitle title = PlayerTitle.None)
    {
        if (id <= 0)
        {
            throw new TournamentRuleException("A player ID must be a positive number.");
        }

        Id = id;
        Update(fullName, rating, nationality, dateOfBirth, fideId, title);
    }

    /// <summary>Unique number of the player inside the tournament (1, 2, 3, ...).</summary>
    public int Id { get; }

    public string FullName { get; private set; } = string.Empty;

    /// <summary>Rating used for the first-round seeding. 0 means "unrated".</summary>
    public int Rating { get; private set; }

    public string? Nationality { get; private set; }

    public DateTime? DateOfBirth { get; private set; }

    /// <summary>The player's FIDE ID, or null when the player has none (optional).</summary>
    public long? FideId { get; private set; }

    /// <summary>FIDE title (GM, IM, FM...). None for most club players.</summary>
    public PlayerTitle Title { get; private set; }

    public bool HasTitle => Title != PlayerTitle.None;

    /// <summary>The name with the title in front, e.g. "GM Magnus Carlsen".</summary>
    public string DisplayName => HasTitle ? $"{Title} {FullName}" : FullName;

    /// <summary>
    /// First round the player takes part in. 1 for normal entries; a late entry joins
    /// the next round to be generated and scores 0 for the rounds before it.
    /// </summary>
    public int JoinedRound { get; private set; } = 1;

    /// <summary>
    /// Null while the player is in the tournament. When the player withdraws, the number of
    /// the last round they were paired in (0 = withdrew before round 1). They are never
    /// paired again, but their games already played still count.
    /// </summary>
    public int? WithdrawnAfterRound { get; private set; }

    public bool IsWithdrawn => WithdrawnAfterRound != null;

    /// <summary>True when the player must be paired in the given round.</summary>
    public bool IsActiveIn(int roundNumber) =>
        roundNumber >= JoinedRound && (WithdrawnAfterRound == null || roundNumber <= WithdrawnAfterRound);

    /// <summary>Sets the round a late entry joins. Called by <see cref="Tournament"/> only.</summary>
    internal void SetJoinedRound(int roundNumber)
    {
        if (roundNumber < 1)
        {
            throw new TournamentRuleException("The joined round must be 1 or more.");
        }

        JoinedRound = roundNumber;
    }

    /// <summary>Marks the player as withdrawn, or back in (null). Called by <see cref="Tournament"/> only.</summary>
    internal void SetWithdrawnAfterRound(int? roundNumber)
    {
        if (roundNumber < 0)
        {
            throw new TournamentRuleException("The withdrawal round cannot be negative.");
        }

        WithdrawnAfterRound = roundNumber;
    }

    /// <summary>
    /// Changes the player's information after validating every value.
    /// </summary>
    public void Update(string fullName, int rating, string? nationality, DateTime? dateOfBirth, long? fideId = null,
                       PlayerTitle title = PlayerTitle.None)
    {
        string cleanName = (fullName ?? string.Empty).Trim();
        string? cleanNationality = string.IsNullOrWhiteSpace(nationality) ? null : nationality.Trim();

        ValidateName(cleanName);
        ValidateRating(rating);
        ValidateNationality(cleanNationality);
        ValidateDateOfBirth(dateOfBirth);
        ValidateFideId(fideId);
        if (!Enum.IsDefined(title))
        {
            throw new TournamentRuleException("The title is not valid.");
        }

        Title = title;
        FideId = fideId;
        FullName = cleanName;
        Rating = rating;
        Nationality = cleanNationality;
        DateOfBirth = dateOfBirth?.Date;
    }

    /// <summary>
    /// Rebuilds a saved player, including the tournament-specific late-entry and withdrawal
    /// information. Used by the storage layer; <see cref="Tournament.Restore"/> checks it again.
    /// </summary>
    public static Player Restore(int id, string fullName, int rating, string? nationality, DateTime? dateOfBirth,
                                 long? fideId, int joinedRound, int? withdrawnAfterRound,
                                 PlayerTitle title = PlayerTitle.None)
    {
        var player = new Player(id, fullName, rating, nationality, dateOfBirth, fideId, title);
        player.SetJoinedRound(joinedRound);
        player.SetWithdrawnAfterRound(withdrawnAfterRound);
        return player;
    }

    public override string ToString() => $"{DisplayName} ({Rating})";

    private static void ValidateName(string name)
    {
        if (name.Length == 0)
        {
            throw new TournamentRuleException("The player's full name is required.");
        }

        if (name.Length > MaxNameLength)
        {
            throw new TournamentRuleException($"The player's full name cannot be longer than {MaxNameLength} characters.");
        }
    }

    private static void ValidateRating(int rating)
    {
        if (rating < 0)
        {
            throw new TournamentRuleException("The rating cannot be negative. Use 0 for an unrated player.");
        }

        if (rating > MaxRating)
        {
            throw new TournamentRuleException($"The rating cannot be higher than {MaxRating}.");
        }
    }

    private static void ValidateNationality(string? nationality)
    {
        if (nationality != null && nationality.Length > MaxNationalityLength)
        {
            throw new TournamentRuleException($"The nationality cannot be longer than {MaxNationalityLength} characters.");
        }
    }

    private static void ValidateFideId(long? fideId)
    {
        if (fideId != null && (fideId <= 0 || fideId > MaxFideId))
        {
            throw new TournamentRuleException("The FIDE ID must be a positive number of at most 10 digits.");
        }
    }

    /// <summary>
    /// Reads a FIDE ID typed by the user. Empty text = no FIDE ID.
    /// Returns false when the text is not a valid FIDE ID.
    /// </summary>
    public static bool TryParseFideId(string? text, out long? fideId)
    {
        fideId = null;
        string clean = (text ?? string.Empty).Trim();
        if (clean.Length == 0)
        {
            return true;
        }

        if (clean.Length > 10 || !clean.All(char.IsAsciiDigit) || !long.TryParse(clean, out long value) || value <= 0)
        {
            return false;
        }

        fideId = value;
        return true;
    }

    private static void ValidateDateOfBirth(DateTime? dateOfBirth)
    {
        if (dateOfBirth == null)
        {
            return;
        }

        if (dateOfBirth.Value.Date > DateTime.Today)
        {
            throw new TournamentRuleException("The date of birth cannot be in the future.");
        }

        if (dateOfBirth.Value.Year < 1900)
        {
            throw new TournamentRuleException("The date of birth must be after the year 1900.");
        }
    }
}
