using System.IO;
using System.Text.Json;

namespace DeskPet;

public sealed class Settings
{
    /// <summary>Settings and extra characters live here. DESKPET_HOME overrides it for testing.</summary>
    public static string Home { get; } = Environment.GetEnvironmentVariable("DESKPET_HOME")
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".deskpet");

    private static string FilePath => Path.Combine(Home, "settings.json");

    /// <summary>Where the pet's feet are, in screen pixels. Null until it is first dragged.</summary>
    public int? X { get; set; }
    public int? Y { get; set; }
    public string Character { get; set; } = "pip";
    /// <summary>Size of one sprite pixel at 100% display scaling.</summary>
    public int Size { get; set; } = 3;
    public bool Muted { get; set; }
    /// <summary>Off by default: the pet only appears once a chat starts.</summary>
    public bool ShowWhenIdle { get; set; }
    /// <summary>Leave the pet out of screenshots, recordings and screen shares.</summary>
    public bool HideFromCapture { get; set; } = true;
    /// <summary>Follow the cursor around instead of staying at X, Y.</summary>
    public bool FollowCursor { get; set; }

    public static Settings Load()
    {
        try
        {
            var s = JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath)) ?? new Settings();
            s.Size = Math.Clamp(s.Size, 2, 4);
            s.Character ??= "pip";
            return s;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new Settings(); }
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Home);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { /* the pet still works, it just forgets */ }
    }
}
