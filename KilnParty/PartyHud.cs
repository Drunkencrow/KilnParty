using Kiln;

namespace KilnParty;

internal static class PartyHud
{
    internal const string LeaderIconPath = "icons.genericIcons.star5";

    internal static void Draw(RenderFrameEvent frame, PartyUpdate view, UiRect bounds, float scale, bool preview,
        SurvivorPortraits portraits, HealthBarSettings.BarColors colors)
    {
        var draw = preview ? frame.Draw : frame.PlayHud;
        float x = bounds.X;
        float y = bounds.Y;
        float width = bounds.Width;
#pragma warning disable KILNX033 // Optional game art on the pinned Kiln runtime.
        var leaderIcon = view.Rows.Any(row => row.Leader) ? UiGameLook.ArtAt(LeaderIconPath)?.Image : null;
#pragma warning restore KILNX033
        draw.Text(x, y, PartyText.Fit(view.Name, width, text => draw.MeasureText(text, 17 * scale).Width), size: 17 * scale);
        y += 24 * scale;

        foreach (var row in view.Rows)
        {
            if (y + 46 * scale > frame.Height)
                break;
            Color foreground = row.Online ? new(245, 235, 210) : new(170, 170, 170);
            draw.FillRect(x, y, x + width, y + 44 * scale, new Color(22, 25, 29, 220), 4 * scale);
            const float avatarSize = 30;
            float size = avatarSize * scale;
            float centerX = x + 20 * scale;
            float centerY = y + 22 * scale;
            var icon = PartyIcons.Fallback(row.PersonalIcon, row.Portrait);
            var image = row.Portrait is null ? PartyIcons.Image(icon) : portraits.Image(row.Portrait);
            if (image is not null)
            {
                var (imageWidth, imageHeight) = SurvivorPortraits.Fit(image, size);
                draw.Image(image, centerX - imageWidth / 2, centerY - imageHeight / 2,
                    centerX + imageWidth / 2, centerY + imageHeight / 2,
                    row.Portrait is null ? foreground : null);
            }
            else if (icon != PartyIcon.None)
            {
                string symbol = PartyIcons.Symbol(icon);
                float symbolHeight = draw.MeasureText(symbol, size).Height;
                draw.Text(centerX, centerY - symbolHeight / 2, symbol, foreground, size, TextAlign.Center);
            }
            else
            {
                draw.FillCircle(centerX, centerY - 6 * scale, 6 * scale, foreground);
                draw.FillRect(centerX - 9 * scale, centerY + 2 * scale, centerX + 9 * scale,
                    centerY + 12 * scale, foreground, 4 * scale);
            }

            float nameColumn = x + 42 * scale;
            float nameX = nameColumn;
            if (row.Leader)
            {
                if (leaderIcon is not null)
                    draw.Image(leaderIcon, nameX, y + 6 * scale, nameX + 11 * scale, y + 17 * scale, foreground);
                else
                    draw.Text(nameX, y + 4 * scale, "★", foreground, 14 * scale);
                nameX += 15 * scale;
            }

            string status = !row.Online ? "Offline" : row.Health is <= 0 ? "Deceased"
                : row.Level is int level ? $"Lv {level}" : "Online";
            float statusX = x + width - 8 * scale;
            float nameWidth = statusX - draw.MeasureText(status, 12 * scale).Width - nameX - 6 * scale;
            string label = PartyText.Fit(row.Name, nameWidth, text => draw.MeasureText(text, 14 * scale).Width);
            draw.Text(nameX, y + 4 * scale, label, foreground, 14 * scale);
            draw.Text(statusX, y + 4 * scale, status, foreground, 12 * scale, TextAlign.Right);

            if (row.Online && row.Health is int health && row.HealthMax is > 0 and int max)
            {
                float left = nameColumn;
                float right = x + width - 8 * scale;
                float fraction = Math.Clamp((float)health / max, 0, 1);
                draw.FillRect(left, y + 25 * scale, right, y + 40 * scale, colors.Missing);
                if (fraction > 0)
                    draw.FillRect(left, y + 25 * scale, left + (right - left) * fraction, y + 40 * scale, colors.Fill);
                float font = 12 * scale;
                float middle = (left + right) / 2;
                string value = PartyText.Fit($"{health} / {max}", right - left,
                    text => draw.MeasureText(text, font).Width);
                if (!colors.Default)
                {
                    float half = draw.MeasureText(value, font).Width / 2 + 3 * scale;
                    draw.FillRect(Math.Max(left, middle - half), y + 25 * scale,
                        Math.Min(right, middle + half), y + 40 * scale, new Color(10, 11, 13, 230));
                }
                draw.Text(middle, y + 25 * scale, value, size: font, align: TextAlign.Center);
            }
            y += 48 * scale;
        }
    }
}
