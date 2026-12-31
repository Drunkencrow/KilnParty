using Kiln;

namespace KilnParty;

internal readonly record struct PartySettingsLayout(UiRect Navigation, UiRect Content, UiRect Profile,
    float TitleY, float DividerY, float FooterY, float Scale)
{
    internal const float WindowWidth = 1440;
    internal const float WindowHeight = 820;

    internal static PartySettingsLayout Create(float width, float height, float uiScale)
    {
        if (width < 1 || height < 1 || !float.IsFinite(uiScale) || uiScale <= 0)
            return default;

        // Kiln has already scaled the window. Cap the content scale when space is limited.
        float scale = Math.Min(uiScale, Math.Min(width / 1250, height / 690));
        float inset = 12 * scale;
        float gap = 8 * scale;
        float contentWidth = width - 2 * (inset + gap);
        float top = 52 * scale;
        float footer = height - 38 * scale;
        float panelHeight = footer - top - 8 * scale;
        float leftWidth = .19f * contentWidth;
        float centerWidth = .50f * contentWidth;
        float rightWidth = contentWidth - leftWidth - centerWidth;
        return new(new(inset, top, leftWidth, panelHeight),
            new(inset + leftWidth + gap, top, centerWidth, panelHeight),
            new(width - inset - rightWidth, top, rightWidth, panelHeight),
            4 * scale, 34 * scale, footer, scale);
    }
    internal static (int Columns, float Size) AvatarGrid(float width, float gap, float scale)
    {
        if (width < 1 || scale <= 0)
            return (1, 0);

        int columns = Math.Clamp((int)((width + gap) / (64 * scale + gap)), 1, 7);
        float size = MathF.Floor(Math.Min(108 * scale, (width - (columns - 1) * gap) / columns));
        return (columns, size);
    }
}
