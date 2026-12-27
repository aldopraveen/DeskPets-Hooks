using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using PetCore;

namespace DeskPet;

/// <param name="LoopFrom">Frame to repeat from, so a clip can play an intro (a fall, say) once.</param>
public sealed record Clip(IReadOnlyList<ImageSource> Frames, double Fps, int LoopFrom);

/// <summary>A folder with a character.json and one horizontal sprite strip per state.</summary>
public sealed class Character
{
    private sealed record Manifest(string? Name, int FrameWidth, int FrameHeight, bool Pixelated, Dictionary<string, StateEntry>? States);
    private sealed record StateEntry(string? File, double Fps, int LoopFrom);

    // Limits for pets from other people: generous for real art, small enough that a bad file can't exhaust memory.
    private const long MaxManifestBytes = 64 * 1024, MaxStripBytes = 16 * 1024 * 1024, MaxStripPixels = 16 * 1024 * 1024;

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static string UserFolder => Path.Combine(Settings.Home, "characters");
    private static string BundledFolder => Path.Combine(AppContext.BaseDirectory, "characters");

    public required string Name { get; init; }
    public required int FrameWidth { get; init; }
    public required int FrameHeight { get; init; }
    public required bool Pixelated { get; init; }
    private readonly Dictionary<string, Clip> _clips = [];

    /// <summary>States a character doesn't draw fall back to its idle animation.</summary>
    public Clip For(PetState state) => _clips.GetValueOrDefault(Key(state)) ?? _clips["idle"];

    private static string Key(PetState s) => s == PetState.NeedsInput ? "needs-input" : s.ToString().ToLowerInvariant();

    /// <summary>Folder names of every character. A user folder replaces a bundled one with the same name.</summary>
    public static IReadOnlyList<string> List() => new[] { UserFolder, BundledFolder }
        .Where(Directory.Exists).SelectMany(Directory.GetDirectories)
        .Where(d => File.Exists(Path.Combine(d, "character.json")))
        .Select(d => Path.GetFileName(d)!).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToList();

    /// <exception cref="InvalidDataException">With a message fit to show the user.</exception>
    public static Character Load(string id)
    {
        if (!SafePaths.IsPlainName(id)) throw new InvalidDataException("That isn't a valid character name.");
        var dir = new[] { UserFolder, BundledFolder }.Select(r => Path.Combine(r, id))
            .FirstOrDefault(d => File.Exists(Path.Combine(d, "character.json")))
            ?? throw new InvalidDataException($"No character named \"{id}\".");
        try
        {
            var manifest = Path.Combine(dir, "character.json");
            if (new FileInfo(manifest).Length > MaxManifestBytes) throw new InvalidDataException($"\"{id}\" has an oversized character.json.");
            var m = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifest), Json);
            if (m?.States is null || m.FrameWidth is < 8 or > 512 || m.FrameHeight is < 8 or > 512)
                throw new InvalidDataException($"\"{id}\" needs states and a frame size from 8 to 512.");

            var c = new Character { Name = m.Name ?? id, FrameWidth = m.FrameWidth, FrameHeight = m.FrameHeight, Pixelated = m.Pixelated };
            foreach (var state in Enum.GetValues<PetState>().Select(Key))
            {
                if (!m.States.TryGetValue(state, out var entry) || entry is null) continue;
                var file = entry.File ?? state + ".png";
                if (!SafePaths.IsSpriteName(file)) throw new InvalidDataException($"\"{id}\": {state} must name a .png in the pet's own folder.");
                var frames = Slice(Path.Combine(dir, file), m);
                c._clips[state] = new Clip(frames, Math.Clamp(entry.Fps, 1, 60), Math.Clamp(entry.LoopFrom, 0, frames.Count - 1));
            }
            if (!c._clips.ContainsKey("idle")) throw new InvalidDataException($"\"{id}\" has no idle animation.");
            return c;
        }
        catch (Exception e) when (e is JsonException or IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException && e is not InvalidDataException)
        {
            throw new InvalidDataException($"Couldn't load \"{id}\": {e.Message}", e);
        }
    }

    private static List<ImageSource> Slice(string file, Manifest m)
    {
        if (new FileInfo(file).Length > MaxStripBytes) throw new InvalidDataException($"{Path.GetFileName(file)} is too large.");
        using var stream = new MemoryStream(File.ReadAllBytes(file));
        // Read the size before decoding: a tiny PNG can claim enormous dimensions.
        var peek = new PngBitmapDecoder(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0];
        if ((long)peek.PixelWidth * peek.PixelHeight > MaxStripPixels)
            throw new InvalidDataException($"{Path.GetFileName(file)} has too many pixels.");
        stream.Position = 0;
        var strip = new PngBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
        var count = strip.PixelWidth / m.FrameWidth;
        if (count == 0 || strip.PixelHeight < m.FrameHeight)
            throw new InvalidDataException($"{Path.GetFileName(file)} is smaller than one frame.");
        var frames = new List<ImageSource>();
        for (var i = 0; i < count; i++)
        {
            var frame = new CroppedBitmap(strip, new Int32Rect(i * m.FrameWidth, 0, m.FrameWidth, m.FrameHeight));
            frame.Freeze();
            frames.Add(frame);
        }
        return frames;
    }
}
