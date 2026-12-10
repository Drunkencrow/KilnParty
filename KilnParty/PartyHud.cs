using Kiln;

namespace KilnParty;

internal static class PartyHud
{
    internal const string LeaderIconPath = "icons.genericIcons.star5";

    internal static void Draw(RenderFrameEvent frame, PartyUpdate view, UiRect bounds, float scale, bool preview,
        SurvivorPortraits portraits)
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
            var icon = row.Portrait is null ? row.PersonalIcon : PartyIcon.None;
            if (portraits.Image(row.Portrait) is { } survivor)
            {
                var (imageWidth, imageHeight) = SurvivorPortraits.Fit(survivor, 20 * scale);
                float centerX = x + 16 * scale;
                float centerY = y + 20 * scale;
                draw.Image(survivor, centerX - imageWidth / 2, centerY - imageHeight / 2,
                    centerX + imageWidth / 2, centerY + imageHeight / 2);
            }
            else if (PartyIcons.Image(icon) is { } picture)
                draw.Image(picture, x + 6 * scale, y + 10 * scale, x + 26 * scale, y + 30 * scale, foreground);
            else if (icon != PartyIcon.None)
                draw.Text(x + 16 * scale, y + 9 * scale, PartyIcons.Symbol(icon), foreground,
                    18 * scale, TextAlign.Center);
            else
            {
                draw.FillCircle(x + 16 * scale, y + 14 * scale, 4 * scale, foreground);
                draw.FillRect(x + 10 * scale, y + 21 * scale, x + 22 * scale, y + 29 * scale, foreground, 3 * scale);
            }

            float nameX = x + 33 * scale;
            if (row.Leader)
            {
                if (leaderIcon is not null)
                    draw.Image(leaderIcon, nameX, y + 6 * scale, nameX + 11 * scale, y + 17 * scale, foreground);
                else
                    draw.Text(nameX, y + 4 * scale, "★", foreground, 14 * scale);
                nameX += 15 * scale;
            }

            string status = row.Online ? row.Level is int level ? $"Lv {level}" : "Online" : "Offline";
            float statusX = x + width - 8 * scale;
            float nameWidth = statusX - draw.MeasureText(status, 12 * scale).Width - nameX - 6 * scale;
            string label = PartyText.Fit(row.Name, nameWidth, text => draw.MeasureText(text, 14 * scale).Width);
            draw.Text(nameX, y + 4 * scale, label, foreground, 14 * scale);
            draw.Text(statusX, y + 4 * scale, status, foreground, 12 * scale, TextAlign.Right);

            if (row.Online && row.Health is int health && row.HealthMax is > 0 and int max)
            {
                float left = x + 33 * scale;
                float right = x + width - 8 * scale;
                float fraction = Math.Clamp((float)health / max, 0, 1);
                draw.FillRect(left, y + 25 * scale, right, y + 40 * scale, new Color(62, 35, 35));
                if (fraction > 0)
                    draw.FillRect(left, y + 25 * scale, left + (right - left) * fraction, y + 40 * scale, new Color(158, 52, 47));
                draw.Text((left + right) / 2, y + 25 * scale, $"{health} / {max}", size: 12 * scale, align: TextAlign.Center);
            }
            y += 48 * scale;
        }
    }
}
