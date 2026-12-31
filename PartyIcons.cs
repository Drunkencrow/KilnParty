using Kiln;

namespace KilnParty;

public enum PartyIcon
{
    None,
    Star,
    Diamond,
    Circle,
    Triangle
}

internal static class PartyIcons
{
    internal static readonly PartyIcon[] Choices = Enum.GetValues<PartyIcon>();

    internal static PartyIcon Fallback(PartyIcon icon, string? portrait) =>
        portrait is null ? icon : PartyIcon.None;

    internal static string Symbol(PartyIcon icon) => icon switch
    {
        PartyIcon.Star => "★",
        PartyIcon.Diamond => "◆",
        PartyIcon.Circle => "●",
        PartyIcon.Triangle => "▲",
        _ => ""
    };

#pragma warning disable KILNX033 // Optional game art on the pinned Kiln runtime.
    internal static UiImage? Image(PartyIcon icon) => icon switch
    {
        PartyIcon.Star => UiGameLook.ArtAt(PartyHud.LeaderIconPath)?.Image,
        PartyIcon.Diamond => UiGameLook.Art(UiArt.Diamond)?.Image,
        PartyIcon.Circle => UiGameLook.Art(UiArt.Circle)?.Image,
        PartyIcon.Triangle => UiGameLook.Art(UiArt.Triangle)?.Image,
        _ => null
    };
#pragma warning restore KILNX033
}
