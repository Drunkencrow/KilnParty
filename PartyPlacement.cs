using System.Numerics;
using System.Text.Json;
using Kiln;

namespace KilnParty;

internal sealed class PartyPlacement : IDisposable
{
    private sealed record Saved(float? X, float? Y, float Size = 1);
    private static readonly string[] SizeLabels = ["Small (75%)", "Medium (100%)", "Large (125%)", "Extra Large (150%)", "Custom"];
    private static readonly float[] Presets = [.75f, 1, 1.25f, 1.5f];
    private bool _resizing;
    private bool _manuallyHidden;
    private float _baseScale;
    private float _logicalHeight;
    private Vector2 _resizeOrigin;
    internal float Size => _saved?.Size ?? 1;
    internal void ToggleHud() => Volatile.Write(ref _manuallyHidden, !Volatile.Read(ref _manuallyHidden));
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
                if (saved is not null && saved.Size is >= .75f and <= 1.5f && (saved is { X: null, Y: null } || (saved.X is >= 0 and <= 1 && saved.Y is >= 0 and <= 1)))
                    _saved = saved;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _status = "Saved HUD position could not be read.";
        }

    }

    public void Controls(UiDraw ui, UiScreen settings)
    {
        const string saveHint = "Drag the lower-right handle to resize. Esc saves.";
        bool hintFits = ui.MeasureText("Move Party HUD").Width + ui.MeasureText(saveHint).Width
            + 4 * MathF.Ceiling(8 * ui.Scale) <= ui.Cursor.AvailWidth;
        if (KilnPartyMod.SettingsButton(ui, "Move Party HUD"))
        {
            _draft = _saved;
            _offset = null;
            _wasHeld = false;
            _resizing = false;
            settings.Close();
            Ui.MenuOpen = false;
            _screen ??= CreatePlacementScreen();
            _screen.Open();
        }
        if (hintFits)
            ui.SameLine();
        ui.TextWrapped(saveHint);
        ui.TextWrapped("Party HUD Size");
        int choice = Array.IndexOf(Presets, Size);
        if (choice < 0)
            choice = Presets.Length;
        ui.NextItemWidth(-1);
        if (ui.Combo("##hud-size", ref choice, SizeLabels) && choice < Presets.Length)
            SetSize(Presets[choice]);
        if (KilnPartyMod.SettingsButton(ui, "Reset Size"))
            SetSize(1);
        if (KilnPartyMod.SettingsButton(ui, "Reset to Default Position"))
        {
            _draft = new Saved(null, null, Size);
            SavePosition();
        }
        if (_status is not null)
            ui.TextWrapped(_status);
    }

    private void SetSize(float size)
    {
        _draft = new Saved(_saved?.X, _saved?.Y, size);
        SavePosition();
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
        if (!PartyUiVisibility.AllowsHud(frame.PlayHudShown, frame.MenuOpen, frame.Capturing, editing,
                Volatile.Read(ref _manuallyHidden))
            || (!editing && party is null))
            return null;

        var view = party ?? Preview;
        _logicalHeight = 24 + view.Rows.Length * 48;
        _baseScale = PartyUiScale.ForOverlay(frame);
        var position = editing ? _draft : _saved;
        float scale = Math.Min(_baseScale * (position?.Size ?? 1),
            Math.Min(frame.Width / 236, frame.Height / _logicalHeight));
        if (scale <= 0)
            return null;
        float width = 236 * scale;
        float height = _logicalHeight * scale;
        float maxX = Math.Max(0, frame.Width - width);
        float maxY = Math.Max(0, frame.Height - height);
        _bounds = new UiRect(position?.X is float x ? x * maxX : Math.Min(24 * scale, maxX),
            position?.Y is float y ? y * maxY : Math.Min(145 * scale, maxY), width, height);
        PartyHud.Draw(frame, view, _bounds, scale, editing, _portraits, colors);
        if (editing)
        {
            float grip = GripSize();
            frame.Draw.FillRect(_bounds.X + width - grip, _bounds.Y + height - grip,
                _bounds.X + width, _bounds.Y + height, new Color(206, 174, 119), 3 * scale);
            float font = 16 * scale;
            float widthLimit = frame.Width - 16 * scale;
            string hint = PartyText.Fit("Drag to move or use the corner handle to resize. Esc saves.", widthLimit,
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
            float right = _bounds.X + _bounds.Width;
            float bottom = _bounds.Y + _bounds.Height;
            if (held && !_wasHeld && _bounds.Width > 0 && pointer.X >= _bounds.X && pointer.X <= right
                && pointer.Y >= _bounds.Y && pointer.Y <= bottom)
            {
                float grip = GripSize();
                _resizing = pointer.X >= right - grip && pointer.Y >= bottom - grip;
                _resizeOrigin = new Vector2(_bounds.X, _bounds.Y);
                _offset = _resizing ? pointer - new Vector2(right, bottom) : pointer - _resizeOrigin;
            }
            if (held && _offset is { } offset)
            {
                var target = pointer - offset;
                float size = _draft?.Size ?? 1;
                if (_resizing && _baseScale > 0)
                {
                    var diagonal = new Vector2(236, _logicalHeight);
                    var movement = target - _resizeOrigin;
                    float requested = Vector2.Dot(movement, diagonal) / diagonal.LengthSquared();
                    float limit = Math.Min(ui.Width / 236, ui.Height / _logicalHeight);
                    size = Math.Clamp(requested / _baseScale, .75f, Math.Clamp(limit / _baseScale, .75f, 1.5f));
                    float effectiveScale = Math.Min(_baseScale * size, limit);
                    _draft = Position(_resizeOrigin, 236 * effectiveScale, _logicalHeight * effectiveScale, size);
                }
                else
                    _draft = Position(target, _bounds.Width, _bounds.Height, size);
            }
        }
        if (!held && _offset is not null)
        {
            SavePosition();
            _offset = null;
            _resizing = false;
        }

        Saved Position(Vector2 point, float width, float height, float size) =>
            new(Math.Clamp(point.X / Math.Max(1, ui.Width - width), 0, 1),
                Math.Clamp(point.Y / Math.Max(1, ui.Height - height), 0, 1), size);
        _wasHeld = held;
    }

    private float GripSize() => Math.Min(18, _bounds.Width * .14f);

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
