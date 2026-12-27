using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PetCore;

/// <summary>Adds or removes the pet's hooks in the personal Claude Code and Copilot settings.</summary>
public sealed class HookInstaller(string home, string notifyExe)
{
    private const string ExeName = "pet-notify.exe";

    private static readonly JsonSerializerOptions Format = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly (string Hook, string? Matcher, string Event)[] ClaudeHooks =
    [
        ("UserPromptSubmit", null, "working"),
        ("PostToolUse", null, "tool-done"),
        ("PostToolUseFailure", null, "tool-done"),
        ("PermissionRequest", null, "needs-input"),
        ("PreToolUse", "AskUserQuestion|ExitPlanMode", "needs-input"),
        ("Elicitation", null, "needs-input"),
        ("Stop", null, "finished"),
        ("StopFailure", null, "failed"),
        ("Interrupt", null, "cancelled"), // needs 2.1.335; older versions ignore it with a notice
        ("SessionEnd", null, "session-ended"),
    ];

    private static readonly (string Hook, string? Matcher, string Event)[] CopilotHooks =
    [
        ("userPromptSubmitted", null, "working"),
        ("postToolUse", null, "tool-done"),
        ("notification", "permission_prompt|elicitation_dialog", "needs-input"),
        ("agentStop", null, "finished"),
        ("errorOccurred", null, "failed"),
        ("sessionEnd", null, "session-ended"),
    ];

    public string ClaudeSettings => Path.Combine(home, ".claude", "settings.json");
    public string CopilotHookFile => Path.Combine(home, ".copilot", "hooks", "deskpet.json");

    /// <summary>The new Claude settings text. Everything that isn't ours is kept.</summary>
    /// <exception cref="JsonException">The file isn't plain JSON; nothing should be written.</exception>
    public string BuildClaudeSettings(string? existing, bool install)
    {
        var root = string.IsNullOrWhiteSpace(existing) ? new JsonObject()
            : JsonNode.Parse(existing) as JsonObject ?? throw new JsonException("The settings file is not a JSON object.");
        if (root["hooks"] is { } h && h is not JsonObject) throw new JsonException("\"hooks\" is not a JSON object.");
        var hooks = root["hooks"] as JsonObject ?? new JsonObject();

        RemoveOurs(hooks);
        if (install)
        {
            foreach (var (hook, matcher, evt) in ClaudeHooks)
            {
                var group = new JsonObject();
                if (matcher is not null) group["matcher"] = matcher;
                group["hooks"] = new JsonArray(new JsonObject
                {
                    ["type"] = "command",
                    ["command"] = notifyExe,
                    ["args"] = new JsonArray(evt, "--hook", "--source", "claude"),
                    ["timeout"] = 5,
                });
                if (hooks[hook] is not JsonArray groups) hooks[hook] = groups = new JsonArray();
                groups.Add(group);
            }
        }
        if (hooks.Count == 0) root.Remove("hooks");
        else if (hooks.Parent is null) root["hooks"] = hooks;
        return root.ToJsonString(Format) + "\n";
    }

    public string BuildCopilotHooks()
    {
        var hooks = new JsonObject();
        foreach (var (hook, matcher, evt) in CopilotHooks)
        {
            var entry = new JsonObject { ["type"] = "command" };
            if (matcher is not null) entry["matcher"] = matcher;
            entry["powershell"] = $"& '{PowerShellQuoted(notifyExe)}' {evt} --hook --source copilot";
            entry["timeoutSec"] = 5;
            hooks[hook] = new JsonArray(entry);
        }
        return new JsonObject { ["version"] = 1, ["hooks"] = hooks }.ToJsonString(Format) + "\n";
    }

    /// <returns>A line per file saying what changed.</returns>
    public IEnumerable<string> Run(bool install, DateTime now)
    {
        var claudeText = File.Exists(ClaudeSettings) ? File.ReadAllText(ClaudeSettings) : null;
        if (claudeText is not null || install)
        {
            var updated = BuildClaudeSettings(claudeText, install);
            if (claudeText is not null)
            {
                var backup = $"{ClaudeSettings}.deskpet-{now:yyyyMMdd-HHmmss}.bak";
                File.Copy(ClaudeSettings, backup, overwrite: true);
                yield return "Backed up  " + backup;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ClaudeSettings)!);
            File.WriteAllText(ClaudeSettings, updated);
            yield return "Updated    " + ClaudeSettings;
        }

        if (install)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CopilotHookFile)!);
            File.WriteAllText(CopilotHookFile, BuildCopilotHooks());
            yield return "Wrote      " + CopilotHookFile;
        }
        else if (File.Exists(CopilotHookFile))
        {
            File.Delete(CopilotHookFile);
            yield return "Deleted    " + CopilotHookFile;
        }
    }

    /// <summary>PowerShell also ends a quoted string at curly quotes, which are allowed in folder names.</summary>
    private static string PowerShellQuoted(string s) =>
        string.Concat(s.Select(c => c is '\'' or '\u2018' or '\u2019' or '\u201A' or '\u201B' ? $"{c}{c}" : c.ToString()));

    private static void RemoveOurs(JsonObject hooks)
    {
        foreach (var name in hooks.Select(p => p.Key).ToList())
        {
            if (hooks[name] is not JsonArray groups) continue;
            var removed = false;
            foreach (var group in groups.OfType<JsonObject>().ToList())
            {
                if (group["hooks"] is not JsonArray list) continue;
                foreach (var entry in list.OfType<JsonObject>().Where(IsOurs).ToList()) removed |= list.Remove(entry);
                if (removed && list.Count == 0) groups.Remove(group);
            }
            if (removed && groups.Count == 0) hooks.Remove(name);
        }
    }

    private static bool IsOurs(JsonObject entry) =>
        entry["command"] is JsonValue v && v.TryGetValue<string>(out var command) &&
        command.EndsWith(ExeName, StringComparison.OrdinalIgnoreCase);
}
