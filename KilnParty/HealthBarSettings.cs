using System.Globalization;
using System.Text.Json;
using Kiln;

namespace KilnParty;

internal sealed class HealthBarSettings
{
    private sealed record Preference(int Choice, string Custom);
    private static readonly string[] Choices = ["Default", "Green", "Blue", "Yellow", "Purple", "Custom Color"];
    private static readonly uint[] Presets = [0x9e342f, 0x46c77b, 0x58a6ff, 0xf0ce49, 0xb489ef];
    private Preference _preference = new(0, "#46C7C7");
    private string _input = "#46C7C7";
    private string? _error;
    private readonly string _path;

    internal HealthBarSettings(string dataDirectory)
    {
        _path = Path.Combine(dataDirectory, "health-bar.json");
        try
        {
            if (File.Exists(_path) && JsonSerializer.Deserialize<Preference>(File.ReadAllText(_path)) is { } saved
                && (uint)saved.Choice < Choices.Length && TryColor(saved.Custom, out _))
                _preference = saved;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _error = "Could not read the saved health bar color.";
        }
        _input = _preference.Custom;
    }

    internal readonly record struct BarColors(Color Fill, Color Missing, bool Default);

    internal BarColors Colors
    {
        get
        {
            var preference = _preference;
            uint rgb = preference.Choice < Presets.Length ? Presets[preference.Choice]
                : uint.Parse(preference.Custom.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            byte red = (byte)(rgb >> 16);
            byte green = (byte)(rgb >> 8);
            byte blue = (byte)rgb;
            Color missing = preference.Choice == 0 ? new(62, 35, 35)
                : Light(red) * .2126 + Light(green) * .7152 + Light(blue) * .0722 > .18
                    ? new(10, 11, 13) : new(239, 240, 245);
            return new(new(red, green, blue), missing, preference.Choice == 0);
        }
    }

    private static double Light(byte channel)
    {
        double value = channel / 255d;
        return value <= .04045 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
    }

    internal void Draw(UiDraw ui)
    {
        ui.TextWrapped("Health Bar Color");
        int choice = _preference.Choice;
        ui.NextItemWidth(-1);
        if (ui.Combo("##health-bar-color", ref choice, Choices))
            Save(_preference with { Choice = choice });

        if (_preference.Choice == Presets.Length)
        {
            ui.TextWrapped("Custom color in #RRGGBB format");
            ui.NextItemWidth(-1);
            if (ui.InputText("##health-bar-custom", ref _input, 8) && TryColor(_input, out _))
                Save(_preference with { Custom = _input });
            if (!TryColor(_input, out _))
                ui.TextWrapped("Enter six hexadecimal digits after #.");
        }

        ui.TextWrapped("Health bar preview");
        var cursor = ui.Cursor;
        float width = Math.Min(cursor.AvailWidth, 236 * ui.Scale);
        float height = Math.Max(cursor.LineHeight, 15 * ui.Scale) + 4 * ui.Scale;
        if (width > 0)
        {
            var colors = Colors;
            float left = cursor.ScreenX;
            float top = cursor.ScreenY;
            float right = left + width;
            ui.DrawRect(UiLayer.Window, left, top, right, top + height, colors.Missing);
            ui.DrawRect(UiLayer.Window, left, top, left + width * .65f, top + height, colors.Fill);
            string label = PartyText.Fit("65 / 100", width, text => ui.MeasureText(text).Width);
            var size = ui.MeasureText(label);
            float x = left + (width - size.Width) / 2;
            if (!colors.Default && label.Length > 0)
                ui.DrawRect(UiLayer.Window, Math.Max(left, x - 3 * ui.Scale), top,
                    Math.Min(right, x + size.Width + 3 * ui.Scale), top + height, new(10, 11, 13, 230));
            ui.DrawText(UiLayer.Window, x, top + (height - size.Height) / 2, label, new(255, 255, 255));
            ui.Space(width, height);
        }
        if (KilnPartyMod.SettingsButton(ui, "Reset to Default##health-bar"))
        {
            _input = "#46C7C7";
            Save(new(0, _input));
        }
        if (_error is not null)
            ui.TextWrapped(_error);
    }

    private static bool TryColor(string? input, out uint value)
    {
        value = 0;
        return input is { Length: 7 } && input[0] == '#'
            && input.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0
            && uint.TryParse(input.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
    }

    private void Save(Preference preference)
    {
        _preference = preference;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string temporary = _path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(preference));
            File.Move(temporary, _path, overwrite: true);
            _error = null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _error = "Could not save the health bar color.";
        }
    }
}
