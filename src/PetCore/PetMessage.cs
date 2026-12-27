using System.Text.Json;

namespace PetCore;

public enum PetEvent
{
    Working,
    /// <summary>A tool finished running. Weaker than Working: it never revives a turn that already ended.</summary>
    ToolDone,
    NeedsInput,
    Finished,
    Failed,
    /// <summary>The user interrupted the turn.</summary>
    Cancelled,
    SessionEnded,
}

/// <summary>What the notify command sends to the pet. Deliberately has no field for chat content.</summary>
public sealed record PetMessage(PetEvent Event, string Source, string Session, string Cwd, bool Subagent = false,
    AppOrigin? Origin = null)
{
    /// <summary>Held by the pet while it runs, so the notify command can tell at once whether anyone is listening.</summary>
    public const string RunningMutex = "DeskPet.v1";

    public static string PipeName => "DeskPet.v1." + Environment.UserName;

    public string ToJson() => JsonSerializer.Serialize(this);

    public static PetMessage? FromJson(string json)
    {
        try
        {
            var m = JsonSerializer.Deserialize<PetMessage>(json);
            return m is { Source: not null, Session: not null, Cwd: not null } && Enum.IsDefined(m.Event) ? m : null;
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Accepts "needs-input", "NeedsInput", "finished" and so on.</summary>
    public static bool TryParseEvent(string text, out PetEvent result)
    {
        var name = text.Replace("-", "");
        result = default;
        return name.Length > 0 && char.IsLetter(name[0])
            && Enum.TryParse(name, ignoreCase: true, out result) && Enum.IsDefined(result);
    }
}
