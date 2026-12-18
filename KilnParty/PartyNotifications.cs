using Kiln;

namespace KilnParty;

internal sealed class PartyNotifications
{
    private sealed record Notice(string Text, uint Session, long Expires, bool Invite);
    private readonly List<Notice> _notices = new();

    internal void Show(string text) => Add(text, Client.ClientWorldSession, Environment.TickCount64, false);
    internal void ShowInvite(string text) => Add(text, Client.ClientWorldSession, Environment.TickCount64, true);

    internal void DismissInvites()
    {
        lock (_notices)
            _notices.RemoveAll(n => n.Invite);
    }

    internal void Add(string text, uint session, long now, bool invite)
    {
        lock (_notices)
        {
            if (_notices.Count >= 8)
                _notices.RemoveAt(0);
            _notices.Add(new Notice(text, session, now + (invite ? 10000 : 5000), invite));
        }
    }

    internal string[] Visible(uint session, long now)
    {
        lock (_notices)
        {
            if (_notices.Count == 0) return [];
            _notices.RemoveAll(n => n.Expires <= now || n.Session != session);
            return _notices.Select(n => n.Text).ToArray();
        }
    }

    internal void Draw(RenderFrameEvent frame, uint session, UiRect? hud)
    {
        var visible = Visible(session, Environment.TickCount64);
        if (visible.Length == 0) return;

        var draw = frame.Draw;
        float scale = Math.Min(PartyUiScale.ForOverlay(frame), Math.Min(frame.Width / 200, frame.Height / 90));
        float margin = 16 * scale;
        float padding = 10 * scale;
        float font = 15 * scale;
        float lineHeight = 19 * scale;
        float width = Math.Min(360 * scale, frame.Width - 2 * margin);
        if (width <= 2 * padding)
            return;

        float right = frame.Width - margin;
        float left = right - width;
        float bottom = frame.Height - margin;
        float floor = margin;
        if (hud is { } occupied && occupied.X < right + margin && occupied.X + occupied.Width > left - margin)
        {
            if (width + 2 * margin <= occupied.X)
            {
                left = margin;
                right = left + width;
            }
            else
            {
                float above = occupied.Y - margin;
                float below = occupied.Y + occupied.Height + margin;
                if (above - floor >= bottom - below)
                    bottom = Math.Min(bottom, above);
                else
                    floor = Math.Max(floor, below);
            }
        }
        Func<string, float> measure = text => draw.MeasureText(text, font).Width;
        foreach (var notice in visible.Reverse())
        {
            float textWidth = width - 2 * padding;
            int maxLines = (int)((bottom - floor - 2 * padding) / lineHeight);
            if (maxLines < 1)
                break;
            var lines = PartyText.Wrap(notice, textWidth, measure).Take(maxLines + 1).ToArray();
            if (lines.Length > maxLines)
            {
                lines = lines[..maxLines];
                lines[^1] = PartyText.Fit(lines[^1] + "…", textWidth, measure);
            }
            float top = bottom - 2 * padding - lineHeight * lines.Length;
            if (top < floor || lines.Length == 0)
                break;

            draw.FillRect(left, top, right, bottom, new Color(22, 25, 29, 240), 4 * scale);
            for (int row = 0; row < lines.Length; row++)
                draw.Text(left + padding, top + padding + row * lineHeight, lines[row], size: font);
            bottom = top - 8 * scale;
        }
    }
}
