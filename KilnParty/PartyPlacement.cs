using System.Numerics;
using System.Text.Json;
using Kiln;

namespace KilnParty;

internal sealed class PartyPlacement : IDisposable
{
    private sealed record Saved(float X, float Y);
    private static readonly KeyChord SaveChord = KeyChord.Parse("Shift+Enter");
    private static readonly PartyUpdate Preview = new(Guid.Empty, "Party preview", true,
        [new PartyRow(0, "Party leader", 12, 212, 250, true, true),
         new PartyRow(1, "Party member", 10, 126, 200, false, true)]);

    private readonly string _path;
    private UiScreen? _screen;
    private KeyListener? _keys;
    private Saved? _saved;
    private Saved? _draft;
    private UiRect _bounds;
    private Vector2? _offset;
    private bool _wasHeld;
    private int _confirm;
    private string? _status;

    public PartyPlacement(string dataDirectory)
    {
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
        ui.Separator("UI Placement");
        if (ui.Button("Move Party HUD"))
        {
            _draft = _saved;
            _offset = null;
            _wasHeld = false;
            Interlocked.Exchange(ref _confirm, 0);
            settings.Hide();
            Ui.MenuOpen = false;
            _screen ??= CreatePlacementScreen();
            _keys ??= KeyInput.Listen(HandleKey, KeyListenFlags.Own);
            _screen.Open();
            if (!_screen.IsOpen)
                ReleaseKeys();
        }
        if (ui.Button("Reset to Default Position"))
        {
            _saved = null;
            Client.Post(() => Save(null));
        }
        if (_status is not null)
            ui.Text(_status);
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
        screen.Closed += ReleaseKeys;
        return screen;
    }

    public void Draw(RenderFrameEvent frame, PartyUpdate? party)
    {
        bool editing = _screen?.IsOpen == true;
        if (editing && frame.Screen.Kind is ScreenKind.MainMenu or ScreenKind.Loading or ScreenKind.Title)
        {
            _screen?.Close();
            return;
        }
        if (!editing && (!frame.PlayHudShown || party is null))
            return;

        var view = party ?? Preview;
        float unscaledHeight = 24 + view.Rows.Length * 48;
        float scale = Math.Min(Math.Clamp(frame.Scale, 0.75f, 1.75f),
            Math.Min(frame.Width / 236, frame.Height / unscaledHeight));
        if (scale <= 0)
            return;
        float width = 236 * scale;
        float height = unscaledHeight * scale;
        float maxX = Math.Max(0, frame.Width - width);
        float maxY = Math.Max(0, frame.Height - height);
        var position = editing ? _draft : _saved;
        _bounds = new UiRect(position is null ? Math.Min(24 * scale, maxX) : position.X * maxX,
            position is null ? Math.Min(145 * scale, maxY) : position.Y * maxY, width, height);
        PartyHud.Draw(frame, view, _bounds, scale, editing);
        if (editing)
        {
            frame.Draw.Text(frame.Width / 2, 28 * scale, "Click and drag to move  •  Shift + Enter to save  •  Escape to cancel",
                size: 16 * scale, align: TextAlign.Center);
        }
    }

    private bool HandleKey(KeyPress key)
    {
        if (_screen?.IsOpen != true || key.Chord != SaveChord)
            return false;
        if (key.Down && !key.Repeat)
            Interlocked.Exchange(ref _confirm, 1);
        return true;
    }

    private void ReleaseKeys()
    {
        _keys?.Dispose();
        _keys = null;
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
        if (!held)
            _offset = null;
        _wasHeld = held;

        if (Interlocked.Exchange(ref _confirm, 0) != 0)
        {
            var saved = _draft;
            _saved = saved;
            _screen?.Close();
            Client.Post(() => Save(saved));
        }
    }

    private void Save(Saved? saved)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(saved));
            File.Move(temporary, _path, overwrite: true);
            _status = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _status = "HUD position could not be saved.";
        }
    }

    public void Dispose()
    {
        ReleaseKeys();
        _screen?.Dispose();
    }
}

