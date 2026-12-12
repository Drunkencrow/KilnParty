using Kiln;

namespace KilnParty;

internal static class PartyUiVisibility
{
    internal static bool AllowsUi(GameScreen screen, ClientState clientState) =>
        clientState is ClientState.Hosting or ClientState.Remote
        && screen is { State: GameUiState.Play, Hud: not HudScreen.NoUi }
        && screen.Kind is not (ScreenKind.Loading or ScreenKind.MainMenu or ScreenKind.Title);
}
