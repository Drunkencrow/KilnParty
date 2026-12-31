using Kiln;

namespace KilnParty;

internal static class PartyUiVisibility
{
    internal static bool AllowsUi(GameScreen screen, ClientState clientState) =>
        clientState is ClientState.Hosting or ClientState.Remote
        && screen is { State: GameUiState.Play, Hud: not HudScreen.NoUi }
        && screen.Kind is not (ScreenKind.Loading or ScreenKind.MainMenu or ScreenKind.Title);

    // PlayHud draws underneath Kiln windows. Also yield to interactive mod
    // screens, including those that cover the scene with a custom overlay.
    // Our own placement screen captures input, so its preview is the exception.
    internal static bool AllowsHud(bool playHudShown, bool kilnMenuOpen, bool capturing, bool editing,
        bool manuallyHidden = false) =>
        playHudShown && !kilnMenuOpen && (editing || (!capturing && !manuallyHidden));
}
