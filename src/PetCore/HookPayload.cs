using System.Text.Json;

namespace PetCore;

/// <summary>Builds a message from the JSON that Claude Code or Copilot sends to a hook on stdin.</summary>
public static class HookPayload
{
    /// <returns>Null when the event should not reach the pet.</returns>
    public static PetMessage? Parse(PetEvent evt, string source, string json)
    {
        JsonElement root;
        try
        {
            using var doc = JsonDocument.Parse(json);
            root = doc.RootElement.Clone();
        }
        catch (JsonException) { return new PetMessage(evt, source, "default", ""); }
        if (root.ValueKind != JsonValueKind.Object) return new PetMessage(evt, source, "default", "");

        // Copilot reports tool errors the agent recovers from as errors too; those are not a failed chat.
        if (evt == PetEvent.Failed &&
            (Text(root, "errorContext") == "tool_execution" ||
             (root.TryGetProperty("recoverable", out var r) && r.ValueKind == JsonValueKind.True)))
            return null;

        return new PetMessage(evt, source,
            Text(root, "session_id") ?? Text(root, "sessionId") ?? "default",
            Text(root, "cwd") ?? "",
            Text(root, "agent_id") is not null || Text(root, "agentId") is not null);
    }

    private static string? Text(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
}
