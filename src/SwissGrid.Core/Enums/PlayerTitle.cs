namespace SwissGrid.Core.Enums;

/// <summary>
/// FIDE title of a player (shown before the name, e.g. "GM Carlsen").
/// The order is from the highest title to the lowest; None = no title.
/// </summary>
public enum PlayerTitle
{
    None,
    GM,
    IM,
    WGM,
    FM,
    WIM,
    CM,
    WFM,
    WCM
}
