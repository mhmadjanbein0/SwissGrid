using SwissGrid.Core.Exceptions;

namespace SwissGrid.Core.Models;

/// <summary>
/// Information about the event that does not change how it is paired: who organises it,
/// who the arbiters are, the time control and the last day. Every field is optional.
///
/// It is a value object: it is never changed, a new one replaces it
/// (see <see cref="Tournament.UpdateInfo"/>). <see cref="Create"/> cleans and checks the values.
/// </summary>
public sealed record TournamentInfo
{
    public const int MaxPersonLength = 100;
    public const int MaxTimeControlLength = 50;

    public static TournamentInfo Empty { get; } = new();

    private TournamentInfo()
    {
    }

    public string? Organizer { get; private init; }

    public string? ChiefArbiter { get; private init; }

    public string? DeputyArbiter { get; private init; }

    /// <summary>Free text, e.g. "90+30" (minutes + seconds per move) or "15+10".</summary>
    public string? TimeControl { get; private init; }

    /// <summary>Last day of the tournament; null for a one-day event or when unknown.</summary>
    public DateTime? EndDate { get; private init; }

    /// <summary>Common time controls offered in the user interface (any other text is allowed).</summary>
    public static IReadOnlyList<string> CommonTimeControls { get; } = new[]
    {
        "90+30", "60+30", "25+10", "15+10", "10+5", "5+3", "3+2", "5+0"
    };

    /// <summary>Builds a checked TournamentInfo. Empty text becomes null.</summary>
    /// <exception cref="TournamentRuleException">A value is too long or the end date is not valid.</exception>
    public static TournamentInfo Create(string? organizer, string? chiefArbiter, string? deputyArbiter,
                                        string? timeControl, DateTime? endDate)
    {
        var info = new TournamentInfo
        {
            Organizer = Clean(organizer, "organizer", MaxPersonLength),
            ChiefArbiter = Clean(chiefArbiter, "chief arbiter", MaxPersonLength),
            DeputyArbiter = Clean(deputyArbiter, "deputy arbiter", MaxPersonLength),
            TimeControl = Clean(timeControl, "time control", MaxTimeControlLength),
            EndDate = endDate?.Date
        };

        if (info.EndDate != null && (info.EndDate.Value.Year < 1900 || info.EndDate.Value.Year > 2100))
        {
            throw new TournamentRuleException("Please enter a realistic end date.");
        }

        return info;
    }

    private static string? Clean(string? value, string what, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string clean = value.Trim();
        if (clean.Length > maxLength)
        {
            throw new TournamentRuleException($"The {what} cannot be longer than {maxLength} characters.");
        }

        return clean;
    }
}
