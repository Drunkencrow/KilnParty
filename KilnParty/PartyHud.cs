using Kiln;

namespace KilnParty;

internal static class PartyHud
{
    internal const string LeaderIconPath = "icons.genericIcons.star5";

    internal static void Draw(RenderFrameEvent frame, PartyUpdate view, UiRect bounds, float scale, bool preview)
    {
        var draw = preview ? frame.Draw : frame.PlayHud;
        float x = bounds.X;
        float y = bounds.Y;
        float width = bounds.Width;
#pragma warning disable KILNX033 // Optional game art on the pinned Kiln runtime.
        var leaderIcon = view.Rows.Any(row => row.Leader) ? UiGameLook.ArtAt(LeaderIconPath)?.Image : null;
#pragma warning restore KILNX033
        float titleX = x;
        if (view.Icon != PartyIcon.None)
        {
            if (PartyIcons.Image(view.Icon) is { } picture)
                draw.Image(picture, x, y, x + 18 * scale, y + 18 * scale);
            else
                draw.Text(x, y, PartyIcons.Symbol(view.Icon), size: 17 * scale);
            titleX += 23 * scale;
        }
        draw.Text(titleX, y, view.Name, size: 17 * scale);
        y += 24 * scale;

        foreach (var row in view.Rows)
        {
            if (y + 46 * scale > frame.Height)
                break;
            Color foreground = row.Online ? new(245, 235, 210) : new(170, 170, 170);
            draw.FillRect(x, y, x + width, y + 44 * scale, new Color(22, 25, 29, 220), 4 * scale);
            if (PartyIcons.Image(row.PersonalIcon) is { } portrait)
                draw.Image(portrait, x + 6 * scale, y + 10 * scale, x + 26 * scale, y + 30 * scale, foreground);
            else if (row.PersonalIcon != PartyIcon.None)
                draw.Text(x + 16 * scale, y + 9 * scale, PartyIcons.Symbol(row.PersonalIcon), foreground,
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

            string label = row.Name;
            if (label.Length > 23)
                label = label[..22] + "…";
            draw.Text(nameX, y + 4 * scale, label, foreground, 14 * scale);
            string status = row.Online ? row.Level is int level ? $"Lv {level}" : "Online" : "Offline";
            draw.Text(x + width - 8 * scale, y + 4 * scale, status, foreground, 12 * scale, TextAlign.Right);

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
