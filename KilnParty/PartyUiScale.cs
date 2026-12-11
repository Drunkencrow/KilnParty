using Kiln;

namespace KilnParty;

internal static class PartyUiScale
{
    internal static float ForOverlay(RenderFrameEvent frame)
    {
#pragma warning disable KILNX033 // Game-look UI scaling is optional for this runtime.
        float scale = UiGameLook.Scale.Scale;
#pragma warning restore KILNX033
        return float.IsFinite(scale) && scale > 0 ? scale : frame.Scale;
    }
}
