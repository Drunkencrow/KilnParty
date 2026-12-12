using Kiln;

namespace KilnParty;

internal static class PartyHealthBar
{
    internal static void Draw(int health, int max, float left, float top, float right, float bottom,
        float scale, HealthBarSettings.BarColors colors,
        Action<float, float, float, float, Color> rectangle,
        Func<string, float, (float Width, float Height)> measure,
        Action<float, float, string, Color, float> text)
    {
        if (max <= 0 || right <= left)
            return;

        float fraction = Math.Clamp((float)health / max, 0, 1);
        rectangle(left, top, right, bottom, colors.Missing);
        if (fraction > 0)
            rectangle(left, top, left + (right - left) * fraction, bottom, colors.Fill);

        float font = 12 * scale;
        float edge = scale;
        string value = PartyText.Fit($"{health} / {max}", right - left - 2 * edge,
            value => measure(value, font).Width);
        if (value.Length == 0)
            return;

        var size = measure(value, font);
        float x = (left + right - size.Width) / 2;
        float y = (top + bottom - size.Height) / 2;
        Color shadow = new(14, 12, 14, 220);
        text(x - edge, y, value, shadow, font);
        text(x + edge, y, value, shadow, font);
        text(x, y - edge, value, shadow, font);
        text(x, y + edge, value, shadow, font);
        text(x, y, value, new(255, 255, 255), font);
    }
}
