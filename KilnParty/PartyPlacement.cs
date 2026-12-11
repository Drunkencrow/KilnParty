using System.Numerics;
using System.Text.Json;
using Kiln;

namespace KilnParty;

internal sealed class PartyPlacement : IDisposable
{
    private sealed record Saved(float X, float Y);
    private static readonly PartyUpdate Preview = new(Guid.Empty, "Party preview", true,
        [new PartyRow(0, "Party leader", 12, 212, 250, true, true),
         new PartyRow(1, "Party member", 10, 126, 200, false, true)]);

    private readonly string _path;
    private readonly SurvivorPortraits _portraits;
    private UiScreen? _screen;
    private Saved? _saved;
    private Saved? _draft;
    private UiRect _bounds;
    private Vector2? _offset;
    private bool _wasHeld;
    private string? _status;

    public PartyPlacement(string dataDirectory, SurvivorPortraits portraits)
    {
        _portraits = portraits;
        _path = Path.Combine(dataDirectory, "hud-placement.json");
        try
        {
            if (File.Exists(_path))
            {
                var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(_path));
                if (saved is not null && saved.X is >= 0 and <= 1 && saved.Y is >= 0 and <= 1)
                    _saved = saved;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _status = "Saved HUD position could not be read.";
        }

    }

    public void Controls(UiDraw ui, UiWindow settings)
    {
        KilnPartyMod.DrawSection(ui, "UI Placement");
        const string saveHint = "Press Esc to save position.";
        bool hintFits = ui.MeasureText("Move Party HUD").Width + ui.MeasureText(saveHint).Width
            + 4 * MathF.Ceiling(8 * ui.Scale) <= ui.Cursor.AvailWidth;
        if (KilnPartyMod.SettingsButton(ui, "Move Party HUD"))
        {
            _draft = _saved;
            _offset = null;
            _wasHeld = false;
            settings.Hide();
            Ui.MenuOpen = false;
            _screen ??= CreatePlacementScreen();
            _screen.Open();
        }
        if (hintFits)
            ui.SameLine();
        ui.TextWrapped(saveHint);
        if (KilnPartyMod.SettingsButton(ui, "Reset to Default Position"))
        {
            _draft = null;
            SavePosition();
        }
        if (_status is not null)
            ui.TextWrapped(_status);
    }

    private UiScreen CreatePlacementScreen()
    {
        var transparent = Ui.Themes.Define("party-placement", new UiThemeSpec
        {
            Base = UiStyle.Kiln,
            Background = 0,
            Colors = new()
            {
                [UiColorSlot.WindowBg] = new Color(0, 0, 0, 0),
                [UiColorSlot.Border] = new Color(0, 0, 0, 0)
            }
        });
        var screen = Ui.Screen(UiText.Of(("en", "Move Party HUD")), CapturePointer,
            new UiScreenOptions
            {
                FullScreen = true,
                DimBackground = false,
                CloseOnEscape = true,
                Style = UiStyle.Kiln,
                Theme = transparent
            });
        screen.Closed += SavePosition;
        return screen;
    }

    public UiRect? Draw(RenderFrameEvent frame, PartyUpdate? party, HealthBarSettings.BarColors colors)
    {
        bool editing = _screen?.IsOpen == true;
        if (!editing && (!frame.PlayHudShown || party is null))
            return null;

        var view = party ?? Preview;
        float unscaledHeight = 24 + view.Rows.Length * 48;
        float scale = Math.Min(PartyUiScale.ForOverlay(frame),
            Math.Min(frame.Width / 236, frame.Height / unscaledHeight));
        if (scale <= 0)
            return null;
        float width = 236 * scale;
        float height = unscaledHeight * scale;
        float maxX = Math.Max(0, frame.Width - width);
        float maxY = Math.Max(0, frame.Height - height);
        var position = editing ? _draft : _saved;
        _bounds = new UiRect(position is null ? Math.Min(24 * scale, maxX) : position.X * maxX,
            position is null ? Math.Min(145 * scale, maxY) : position.Y * maxY, width, height);
        PartyHud.Draw(frame, view, _bounds, scale, editing, _portraits, colors);
        if (editing)
        {
            float font = 16 * scale;
            float widthLimit = frame.Width - 16 * scale;
            string hint = PartyText.Fit("Click and drag to move. Press Esc to finish.", widthLimit,
                text => frame.Draw.MeasureText(text, font).Width);
            float hintHeight = frame.Draw.MeasureText(hint, font).Height;
            float gap = 8 * scale;
            if (_bounds.Y >= hintHeight + gap)
                frame.Draw.Text(frame.Width / 2, gap, hint, size: font, align: TextAlign.Center);
            else if (_bounds.Y + _bounds.Height + hintHeight + gap <= frame.Height)
                frame.Draw.Text(frame.Width / 2, frame.Height - hintHeight - gap, hint,
                    size: font, align: TextAlign.Center);
        }
        return _bounds;
    }

    private void CapturePointer(UiDraw ui)
    {
        bool held = ui.ButtonHeld();
        if (ui.Pointer is { } pointer)
        {
            if (held && !_wasHeld && pointer.X >= _bounds.X && pointer.X <= _bounds.X + _bounds.Width
                && pointer.Y >= _bounds.Y && pointer.Y <= _bounds.Y + _bounds.Height)
                _offset = pointer - new Vector2(_bounds.X, _bounds.Y);
            if (held && _offset is { } offset)
            {
                _draft = new Saved(
                    Math.Clamp((pointer.X - offset.X) / Math.Max(1, ui.Width - _bounds.Width), 0, 1),
                    Math.Clamp((pointer.Y - offset.Y) / Math.Max(1, ui.Height - _bounds.Height), 0, 1));
            }
        }
        if (!held && _offset is not null)
        {
            SavePosition();
            _offset = null;
        }
        _wasHeld = held;
    }

    private void SavePosition()
    {
        if (_saved == _draft && _status is null)
            return;

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(_draft));
            File.Move(temporary, _path, overwrite: true);
            _saved = _draft;
            _status = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status = "HUD position could not be saved.";
        }
    }

    public void Finish()
    {
        if (_screen?.IsOpen == true)
            _screen.Close();
    }

    public void Dispose()
    {
        Finish();
        _screen?.Dispose();
    }
}
