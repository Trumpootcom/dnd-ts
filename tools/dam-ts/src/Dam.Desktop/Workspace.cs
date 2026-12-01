using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dam.Desktop;

internal sealed record LibraryEntry(string MetadataPath, string Name, string ImagePath, string Details)
{
    public static LibraryEntry Read(string path, bool map)
    {
        return Read(path, ReadMetadata(File.ReadAllBytes(path)), map);
    }

    internal static JsonObject ReadMetadata(byte[] bytes) =>
        JsonNode.Parse(bytes) as JsonObject ?? throw new InvalidDataException("Expected a library JSON object.");

    internal static LibraryEntry Read(string path, JsonObject json, bool map)
    {
        var name = (string?)json["name"] ?? Path.GetFileNameWithoutExtension(path);
        var image = Resolve(path, (string?)json[map ? "file" : "portrait"]);
        var details = map
            ? $"{ReadWidth(json)} ft wide"
            : string.Join(" · ", new[] { (string?)json["size"], (string?)json["type"],
                (string?)json["height"] is { Length: > 0 } height ? $"Height: {height}" : null }
                .Where(value => !string.IsNullOrWhiteSpace(value)));
        return new LibraryEntry(path, name, image, details);
    }

    public static string Resolve(string owner, string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
            throw new InvalidDataException("An image or resource path is missing.");
        return Path.GetFullPath(reference, Path.GetDirectoryName(owner)!);
    }

    private static double ReadWidth(JsonObject map)
    {
        var width = (double?)map["widthFeet"];
        return width is > 0 && double.IsFinite(width.Value)
            ? width.Value : throw new InvalidDataException("Map width must be positive and finite.");
    }
}

internal sealed class CreatureDocument(string path)
{
    private readonly byte[] snapshot = File.ReadAllBytes(path);
    public JsonObject Metadata => LibraryEntry.ReadMetadata(snapshot);

    public static double ReadYOffset(JsonObject metadata)
    {
        if (metadata["y_offset"] is null)
            return 0;
        if (metadata["y_offset"] is JsonValue value && value.TryGetValue<double>(out var feet) && double.IsFinite(feet))
            return feet;
        throw new InvalidDataException("Creature y_offset must be a finite number in feet.");
    }

    public static string? Validate(string name, string size, string type, string height)
    {
        if (name.Length == 0 || size.Length == 0 || type.Length == 0)
            return "Enter a name, size, and type.";
        if (height.Length > 0 && !TryReadHeight(height, out _))
            return "Enter a positive height in feet or feet-inches, such as 5 or 5-2. Inches must be 0–11.";
        return null;
    }

    public static bool TryReadHeight(string height, out long totalInches)
    {
        var parts = height.Split('-');
        var inches = 0;
        totalInches = 0;
        if (!int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var feet) ||
            parts.Length > 2 ||
            (parts.Length == 2 && !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out inches)) ||
            inches > 11)
            return false;
        totalInches = feet * 12L + inches;
        return totalInches > 0;
    }

    public LibraryEntry Save(string name, string size, string type, string height, double yOffset)
    {
        if (Validate(name, size, type, height) is { } error)
            throw new InvalidDataException(error);
        var json = CreateDraft(name, size, type, height, yOffset);
        var entry = LibraryEntry.Read(path, json, map: false);
        WorkspaceJson.Save(path, snapshot, json);
        return entry;
    }

    public JsonObject CreateDraft(string name, string size, string type, string height, double yOffset)
    {
        var json = Metadata;
        json["name"] = name;
        json["size"] = size;
        json["type"] = type;
        if (height.Length == 0)
            json.Remove("height");
        else
            json["height"] = height;
        if (yOffset != 0 || json.ContainsKey("y_offset"))
            json["y_offset"] = yOffset;
        return json;
    }
}

internal sealed class AdventureDocument
{
    private readonly string path;
    private byte[] snapshot;
    private readonly JsonObject document;

    public AdventureDocument(string path)
    {
        this.path = path;
        snapshot = File.ReadAllBytes(path);
        document = JsonNode.Parse(snapshot) as JsonObject
            ?? throw new InvalidDataException("Expected an adventure JSON object.");
        Encounters = (document["encounters"]?.AsArray() ?? []).Select(RequireObject).ToArray();
    }

    public string Title => (string?)document["title"] ?? Path.GetFileName(path);
    public JsonObject[] Encounters { get; }
    public static JsonObject RequireObject(JsonNode? node) =>
        node as JsonObject ?? throw new InvalidDataException("Expected a JSON object in the adventure.");
    public static string EncounterLabel(JsonObject encounter) =>
        string.Join(" · ", new[] { (string?)encounter["id"], (string?)encounter["name"] }
            .Where(value => !string.IsNullOrWhiteSpace(value)));

    public string Describe(JsonObject item, bool map)
    {
        var reference = (string?)item[map ? "location" : "creature"];
        var file = (string?)item["file"];
        var name = (string?)item["name"];
        if (name is null && reference is not null)
            name = Path.GetFileNameWithoutExtension(reference.Replace('\\', '/'));
        name ??= Path.GetFileNameWithoutExtension(file?.Replace('\\', '/')) ?? "Unnamed";
        return map ? name + (item["widthFeet"] is { } width ? $" · {width} ft wide" : "")
            : $"{item["tokenId"]}   {name}" +
            (item["qty"] is { } quantity ? $"  ×{quantity}" : "");
    }

    public void AddMapAndSave(JsonObject encounter, string image, string? location, double? width)
    {
        if (Path.GetExtension(image).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg" or ".bmp" or ".webp"))
            throw new InvalidDataException("Choose a PNG, JPEG, BMP, or WebP map image.");
        if (!File.Exists(image))
            throw new FileNotFoundException("Map image is missing.", image);
        var maps = encounter["maps"]?.AsArray();
        var stem = Path.GetFileNameWithoutExtension(image);
        if (maps is not null && maps.Any(node => string.Equals(
                Path.GetFileNameWithoutExtension(ResolveMap(RequireObject(node))), stem, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("A map with that image filename is already assigned to this encounter.");

        var directory = Path.GetDirectoryName(path)!;
        var reference = Path.GetRelativePath(directory, location ?? image);
        if (Path.IsPathRooted(reference))
            throw new InvalidDataException("Choose a map on the same drive as the adventure.");
        reference = reference.Replace('\\', '/');
        var map = location is null
            ? new JsonObject { ["file"] = reference, ["widthFeet"] = width }
            : new JsonObject { ["location"] = reference };

        // Prepare the full replacement before changing the open document.
        var updated = (JsonObject)document.DeepClone();
        var target = updated["encounters"]![Array.IndexOf(Encounters, encounter)]!.AsObject();
        var updatedMaps = target["maps"] as JsonArray;
        if (updatedMaps is null)
            target["maps"] = updatedMaps = new JsonArray();
        updatedMaps.Add(map.DeepClone());
        snapshot = WorkspaceJson.Save(path, snapshot, updated);
        if (maps is null)
            encounter["maps"] = maps = new JsonArray();
        maps.Add(map);
    }

    private string ResolveMap(JsonObject item)
    {
        var reference = (string?)item["location"];
        return reference is null ? LibraryEntry.Resolve(path, (string?)item["file"])
            : LibraryEntry.Read(LibraryEntry.Resolve(path, reference), map: true).ImagePath;
    }
}

internal static class WorkspaceJson
{
    public static byte[] Save(string path, byte[] snapshot, JsonObject document)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(document, new JsonSerializerOptions { WriteIndented = true });
        var lockPath = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        var lockKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(lockPath)));
        using var mutex = new Mutex(false, $"dnd-ts-dam-{lockKey}");
        try
        {
            if (!mutex.WaitOne(0))
                throw new IOException("Another Desktop Adventure Manager window is saving this file.");
        }
        catch (AbandonedMutexException)
        {
            // The interrupted save released the lock. Compare the file with the open snapshot below.
        }

        var directory = Path.GetDirectoryName(path)!;
        var temporary = Path.Combine(directory, $".dam-{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllBytes(temporary, bytes);
            if (!File.ReadAllBytes(path).AsSpan().SequenceEqual(snapshot))
                throw new IOException("The file changed on disk. Reopen it before saving.");
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            finally { mutex.ReleaseMutex(); }
        }
        return bytes;
    }
}
