namespace PetCore;

/// <summary>Checks for names that come from files other people may have written.</summary>
public static class SafePaths
{
    /// <summary>
    /// True for a plain file or folder name. Pets are shared between people, and an absolute or network path in one
    /// (\\server\share\x.png) would make Windows contact that server and offer it the user's login.
    /// </summary>
    public static bool IsPlainName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Length <= 100 && name.Trim('.', ' ').Length > 0
        && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    public static bool IsSpriteName(string? name) =>
        IsPlainName(name) && name!.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
}
