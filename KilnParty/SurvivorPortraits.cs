using System.Text.Json;
using Kiln;

namespace KilnParty;

internal sealed class SurvivorPortraits
{
    internal sealed record Entry(string Id, string Name, string? GameArt = null, string? Folder = null);

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly Dictionary<string, UiImage?> _images = new(StringComparer.Ordinal);
    private readonly string _directory;
    private readonly Action<string> _report;
    internal CustomAvatars? Custom { get; set; }

    internal SurvivorPortraits(string modDirectory, Action<string> report)
    {
        _directory = Path.Combine(modDirectory, "assets", "avatars", "survivors");
        _report = report;
        string catalog = Path.Combine(_directory, "catalog.json");
        if (!File.Exists(catalog))
            return;

        try
        {
            var entries = JsonSerializer.Deserialize<Entry[]>(File.ReadAllText(catalog), JsonSerializerOptions.Web);
            foreach (var entry in entries ?? [])
            {
                if (entry is not null && IsSurvivorId(entry.Id) && !string.IsNullOrWhiteSpace(entry.Name)
                    && !entry.Name.Any(char.IsControl))
                    _entries.TryAdd(entry.Id, entry);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            report($"Could not read Survivor portrait catalog: {ex.Message}");
        }
    }

    internal sealed class AvatarFolder(string name)
    {
        internal string Name { get; } = name;
        internal SortedDictionary<string, AvatarFolder> Children { get; } = new(StringComparer.OrdinalIgnoreCase);
        internal List<Entry> Entries { get; } = [];
        internal bool Open { get; set; }

        internal void Add(Entry entry)
        {
            var folder = this;
            foreach (string name in (entry.Folder ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!folder.Children.TryGetValue(name, out var child))
                    folder.Children.Add(name, child = new AvatarFolder(name));
                folder = child;
            }
            folder.Entries.Add(entry);
        }

        internal bool OpenSelection(string? portrait)
        {
            bool selected = Entries.Any(entry => entry.Id == portrait);
            foreach (var child in Children.Values)
                selected |= child.OpenSelection(portrait);
            return Open = selected;
        }
    }

    internal AvatarFolder CreateFolders()
    {
        var root = new AvatarFolder("Survivors");
        foreach (var entry in _entries.Values)
            root.Add(entry);
        return root;
    }

    internal bool Contains(string? id) => id is not null
        && (CustomAvatars.IsId(id) ? Custom?.Contains(id) == true : _entries.ContainsKey(id));

    internal static bool IsValidId(string? id) => CustomAvatars.IsId(id) || IsSurvivorId(id);

    private static bool IsSurvivorId(string? id) =>
        id is { Length: > 0 and <= 64 } && !id.StartsWith("custom-", StringComparison.Ordinal) &&
        id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');

    // Called from client rendering. Native art can become available after the first lookup.
    internal UiImage? Image(string? id)
    {
        if (id is not null && CustomAvatars.IsId(id))
            return Custom?.Image(id);
        if (id is null || !_entries.TryGetValue(id, out var entry))
            return null;

#pragma warning disable KILNX033 // Optional native game art on the pinned runtime.
        if (!string.IsNullOrWhiteSpace(entry.GameArt) && UiGameLook.ArtAt(entry.GameArt)?.Image is { } native)
            return native;
#pragma warning restore KILNX033

        if (!_images.TryGetValue(id, out var image))
        {
            string path = Path.Combine(_directory, id + ".png");
            try
            {
                if (File.Exists(path))
                    image = Ui.LoadImage(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                _report($"Could not load Survivor portrait {id}: {ex.Message}");
            }
            _images.Add(id, image);
        }
        return image;
    }

    internal static (float Width, float Height) Fit(UiImage image, float size)
    {
        float scale = size / Math.Max(1, Math.Max(image.Width, image.Height));
        return (image.Width * scale, image.Height * scale);
    }
}
