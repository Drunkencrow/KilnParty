using Kiln;

namespace KilnParty;

internal static class PartyHud
{
    internal const string LeaderIconPath = "icons.genericIcons.star5";

    internal static void Draw(RenderFrameEvent frame, PartyUpdate view, UiRect bounds, float scale, bool preview,
        SurvivorPortraits portraits, HealthBarSettings.BarColors colors)
    {
        // Native background draw layer: beneath Kiln windows/screens and toasts.
        // The visibility policy additionally yields to input-capturing menus.
        var draw = preview ? frame.Draw : frame.PlayHud;
        float x = bounds.X;
        float y = bounds.Y;
        float width = bounds.Width;
        draw.Text(x, y, PartyText.Fit(view.Name, width, text => draw.MeasureText(text, 17 * scale).Width), size: 17 * scale);
        y += 24 * scale;

        foreach (var row in view.Rows)
        {
            if (y + 46 * scale > frame.Height)
                break;
            DrawRow(row, x, y, width, scale, portraits, colors,
                (x0, y0, x1, y1, color, radius) => draw.FillRect(x0, y0, x1, y1, color, radius),
                (image, x0, y0, x1, y1, tint) => draw.Image(image, x0, y0, x1, y1, tint),
                draw.MeasureText,
                (left, top, text, color, font) => draw.Text(left, top, text, color, font, style: TextStyle.Plain));
            y += 48 * scale;
        }
    }

    internal static void DrawRow(PartyRow row, float x, float y, float width, float scale,
        SurvivorPortraits portraits, HealthBarSettings.BarColors colors,
        Action<float, float, float, float, Color, float> rectangle,
        Action<UiImage, float, float, float, float, Color?> imageAt,
        Func<string, float, (float Width, float Height)> measure,
        Action<float, float, string, Color, float> text)
    {
#pragma warning disable KILNX033 // Optional native leader star.
        var leaderIcon = row.Leader ? UiGameLook.ArtAt(LeaderIconPath)?.Image : null;
#pragma warning restore KILNX033
        Color foreground = row.Online ? new(245, 235, 210) : new(170, 170, 170);
        rectangle(x, y, x + width, y + 44 * scale, new Color(22, 25, 29, 220), 4 * scale);
        const float avatarSize = 30;
        float size = avatarSize * scale;
        float centerX = x + 20 * scale;
        float centerY = y + 22 * scale;
        var icon = PartyIcons.Fallback(row.PersonalIcon, row.Portrait);
        var image = row.Portrait is null ? PartyIcons.Image(icon) : portraits.Image(row.Portrait);
        if (image is not null)
        {
            var bounds = SurvivorPortraits.FitAvatar(image.Width, image.Height, size);
            float left = centerX - size / 2 + bounds.X;
            float top = centerY - size / 2 + bounds.Y;
            imageAt(image, left, top, left + bounds.Width, top + bounds.Height,
                row.Portrait is null ? foreground : null);
        }
        else if (icon != PartyIcon.None)
        {
            string symbol = PartyIcons.Symbol(icon);
            float symbolHeight = measure(symbol, size).Height;
            text(centerX - measure(symbol, size).Width / 2, centerY - symbolHeight / 2, symbol, foreground, size);
        }
        else
        {
            rectangle(centerX - 6 * scale, centerY - 12 * scale, centerX + 6 * scale, centerY, foreground, 6 * scale);
            rectangle(centerX - 9 * scale, centerY + 2 * scale, centerX + 9 * scale,
                centerY + 12 * scale, foreground, 4 * scale);
        }

        float nameColumn = x + 42 * scale;
        float nameX = nameColumn;
        if (row.Leader)
        {
            if (leaderIcon is not null)
                imageAt(leaderIcon, nameX, y + 6 * scale, nameX + 11 * scale, y + 17 * scale, foreground);
            else
                text(nameX, y + 4 * scale, "★", foreground, 14 * scale);
            nameX += 15 * scale;
        }

        string status = !row.Online ? "Offline" : row.Health is <= 0 ? "Deceased"
            : row.Level is int level ? $"Lv {level}" : "Online";
        float statusX = x + width - 8 * scale;
        float nameWidth = statusX - measure(status, 12 * scale).Width - nameX - 6 * scale;
        string label = PartyText.Fit(row.Name, nameWidth, text => measure(text, 14 * scale).Width);
        text(nameX, y + 4 * scale, label, foreground, 14 * scale);
        text(statusX - measure(status, 12 * scale).Width, y + 4 * scale, status, foreground, 12 * scale);

        if (row.Online && row.Health is int health && row.HealthMax is > 0 and int max)
        {
            PartyHealthBar.Draw(health, max, nameColumn, y + 25 * scale, x + width - 8 * scale,
                y + 40 * scale, scale, colors,
                (left, top, right, bottom, color) => rectangle(left, top, right, bottom, color, 0), measure, text);
        }
    }
}
