using System.Text.Json;
using Kiln;

namespace KilnParty;

internal sealed class SurvivorPortraits
{
    internal sealed record Entry(string Id, string Name, string? Folder = null, string? File = null);

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly SortedSet<string> _categories = new(StringComparer.OrdinalIgnoreCase) { "Survivors" };
    private readonly Dictionary<string, UiImage?> _images = new(StringComparer.Ordinal);
    private sealed record ArtworkEntry(string Id, string Name, string File);
    private const string AssetDirectory = "assets/party-art/";
    private readonly Func<string, byte[]> _read;

    private readonly Action<string> _report;
    internal CustomAvatars? Custom { get; set; }

    internal SurvivorPortraits(Func<string, byte[]> read, Func<string, IReadOnlyList<string>> enumerate,
        Action<string> report)
    {
        _report = report;
        _read = read;
        const string avatars = AssetDirectory + "Avatars/";
        try
        {
            var entries = JsonSerializer.Deserialize<ArtworkEntry[]>(read(AssetDirectory + "avatar-catalog.json"),
                JsonSerializerOptions.Web) ?? [];
            var labels = entries.Where(entry => entry?.File is not null && !string.IsNullOrWhiteSpace(entry.Name))
                .ToLookup(entry => entry.File, StringComparer.OrdinalIgnoreCase);
            foreach (string path in enumerate(avatars.TrimEnd('/')))
            {
                if (!path.StartsWith(avatars, StringComparison.Ordinal))
                    continue;
                string[] parts = path[avatars.Length..].Split('/');
                if (parts is not [string category, string filename] || category is "Custom Avatars" or "Default Icons"
                    || !filename.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    continue;

                _categories.Add(category);
                string stem = Path.GetFileNameWithoutExtension(filename);
                string id = stem.ToLowerInvariant().Replace('_', '-').Replace(' ', '-');
                string name = labels[$"Assets/Avatars/{category}/{filename}"].FirstOrDefault()?.Name ?? stem.Replace('_', ' ');
                if (IsSurvivorId(id) && !name.Any(char.IsControl))
                    _entries.TryAdd(id, new(id, name, category, path));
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

        internal int Count => Entries.Count + Children.Values.Sum(child => child.Count);

        internal Entry? Find(string id)
        {
            var entry = Entries.Find(candidate => candidate.Id == id);
            if (entry is not null)
                return entry;
            foreach (var child in Children.Values)
                if (child.Find(id) is { } result)
                    return result;
            return null;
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
        var root = new AvatarFolder("Avatars");
        foreach (string category in _categories)
            root.Children.Add(category, new AvatarFolder(category));
        var defaults = new AvatarFolder("Default Icons");
        defaults.Entries.AddRange(Defaults);
        root.Children.Add(defaults.Name, defaults);
        foreach (var entry in _entries.Values)
            root.Add(entry);
        return root;
    }

    internal static readonly Entry[] Defaults =
    [
        new("icon-flame", "Flame"), new("icon-feather", "Feather"),
        new("icon-pickaxe", "Pickaxe"), new("icon-anvil", "Anvil"),
        new("icon-potion", "Potion"), new("icon-book", "Book"),
        new("icon-tower", "Castle tower"), new("icon-tent", "Tent"),
        new("icon-tree", "Tree"), new("icon-stag", "Stag"),
        new("icon-wolf", "Wolf"), new("icon-crow", "Crow"),
        new("icon-snake", "Snake"), new("icon-crystal", "Crystal")
    ];

    internal bool Contains(string? id) => id is not null
        && (CustomAvatars.IsId(id) ? Custom?.Contains(id) == true : Defaults.Any(entry => entry.Id == id) || _entries.ContainsKey(id));

    internal bool IsDefault(string? id) => Defaults.Any(entry => entry.Id == id);

    internal Entry? Find(string? id) => id is null ? null : CustomAvatars.IsId(id)
        ? Custom?.Folder.Find(id)
        : Defaults.FirstOrDefault(entry => entry.Id == id) ?? _entries.GetValueOrDefault(id);
    internal static bool IsValidId(string? id) => CustomAvatars.IsId(id) || IsSurvivorId(id);

    private static bool IsSurvivorId(string? id) =>
        id is { Length: > 0 and <= 64 } && !id.StartsWith("custom-", StringComparison.Ordinal) &&
        id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '-');

    internal UiImage? Image(string? id)
    {
        if (id is not null && CustomAvatars.IsId(id))
            return Custom?.Image(id);
        if (id is null)
            return null;
        bool builtIn = Defaults.Any(entry => entry.Id == id);
        if (!builtIn && !_entries.ContainsKey(id))
            return null;

        if (!_images.TryGetValue(id, out var image))
        {
            string path = builtIn ? AssetDirectory + "Avatars/Default Icons/" + id[5..] + ".png"
                : _entries[id].File!;
            try
            {
                image = Ui.LoadImage(_read(path));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                _report($"Could not load Survivor portrait {id}: {ex.Message}");
            }
            _images.Add(id, image);
        }
        return image;
    }

    internal UiImage? Chrome(string name)
    {
        string key = "chrome:" + name;
        if (!_images.TryGetValue(key, out var image))
        {
            try
            {
                image = Ui.LoadImage(_read(AssetDirectory + "GUI/" + name + ".png"));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
            {
                _report($"Could not load GUI artwork {name}: {ex.Message}");
            }
            _images[key] = image;
        }
        return image;
    }

    internal static UiRect FitAvatar(float imageWidth, float imageHeight, float size)
    {
        float inset = size * .12f;
        float top = size * .15f;
        float scale = Math.Min((size - 2 * inset) / imageWidth, (size - top - inset) / imageHeight);
        float width = imageWidth * scale;
        return new UiRect((size - width) / 2, top, width, imageHeight * scale);
    }
}
