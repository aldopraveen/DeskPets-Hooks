namespace PetCore;

/// <summary>Matches a chat's folder to a VS Code window title such as "app.ts - my-app - Visual Studio Code".</summary>
public static class WindowTitle
{
    /// <returns>Index of the best title, or -1. The chat may run in a subfolder, so parents are tried too.</returns>
    public static int BestMatch(IReadOnlyList<string> titles, string cwd)
    {
        var path = cwd.TrimEnd('\\', '/');
        while (path.Length > 0)
        {
            var folder = Path.GetFileName(path);
            if (folder.Length == 0) break;
            for (var i = 0; i < titles.Count; i++)
                if (HasFolder(titles[i], folder)) return i;
            path = Path.GetDirectoryName(path) ?? "";
        }
        return -1;
    }

    private static bool HasFolder(string title, string folder)
    {
        // Pad so a folder name matches only a whole " - " part, even if the name itself contains " - ".
        var padded = " - " + title + " - ";
        return new[] { " - ", " (", " [" }.Any(end =>
            padded.Contains(" - " + folder + end, StringComparison.OrdinalIgnoreCase));
    }
}
