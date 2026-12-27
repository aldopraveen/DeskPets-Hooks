namespace PetCore;

/// <summary>Values are ordered by urgency: a higher one wins the pet's attention.</summary>
public enum PetState { Idle, Working, Finished, Failed, NeedsInput }

public sealed record PetSession(string Source, string Id, string Cwd, PetState State, DateTime Since, DateTime Updated,
    AppOrigin? Origin = null)
{
    public string ProjectName
    {
        get
        {
            var name = Path.GetFileName(Cwd.TrimEnd('\\', '/'));
            return name.Length > 0 ? name : Cwd;
        }
    }
}

/// <summary>Tracks every running chat and decides which one the pet shows. Not thread-safe.</summary>
public sealed class SessionStore
{
    /// <summary>Alerts wait for a click; this only clears ones that were forgotten.</summary>
    public static readonly TimeSpan AlertTimeout = TimeSpan.FromHours(12);
    /// <summary>Long enough for a slow tool, short enough that a chat that vanished doesn't type forever.</summary>
    public static readonly TimeSpan WorkingTimeout = TimeSpan.FromMinutes(15);

    /// <summary>Far more chats than anyone runs; stops a misbehaving script from filling memory.</summary>
    public const int MaxSessions = 200;

    private readonly Dictionary<(string, string), PetSession> _sessions = [];

    /// <summary>Chats that were stopped or dismissed. A tool that reports late must not bring them back; a new prompt does.</summary>
    private readonly HashSet<(string, string)> _quiet = [];

    /// <summary>The last chat that wanted attention, so a click still works while the pet is idle.</summary>
    public PetSession? LastAlert { get; private set; }

    public int ActiveCount => _sessions.Values.Count(s => s.State is PetState.Working or PetState.NeedsInput);

    public PetSession? Current => _sessions.Values
        .OrderByDescending(s => s.State).ThenByDescending(s => s.Since).FirstOrDefault();

    /// <returns>The session when this event is a new alert (finished, failed or needs input), otherwise null.</returns>
    public PetSession? Apply(PetMessage m, DateTime now)
    {
        var key = (m.Source, m.Session);
        _sessions.TryGetValue(key, out var old);

        if (old is null && _sessions.Count >= MaxSessions) _sessions.Remove(_sessions.MinBy(s => s.Value.Updated).Key);

        PetState next;
        switch (m.Event)
        {
            case PetEvent.Cancelled:
                Quieten(key);
                return null;
            case PetEvent.SessionEnded:
                // A one-shot run ends right after it finishes; let that celebration play out.
                if (old?.State is PetState.Working or PetState.NeedsInput) _sessions.Remove(key);
                return null;
            case PetEvent.ToolDone:
                if (_quiet.Contains(key)) return null;
                // A background subagent can outlive the turn that started it.
                if (m.Subagent && old?.State is not (PetState.Working or PetState.NeedsInput)) return null;
                next = PetState.Working;
                break;
            case PetEvent.NeedsInput: next = PetState.NeedsInput; break;
            case PetEvent.Finished: next = PetState.Finished; break;
            case PetEvent.Failed: next = PetState.Failed; break;
            default: next = PetState.Working; break;
        }

        _quiet.Remove(key);
        var cwd = m.Cwd.Length > 0 ? m.Cwd : old?.Cwd ?? "";
        var same = old?.State == next;
        var session = new PetSession(m.Source, m.Session, cwd, next, same && next != PetState.Finished ? old!.Since : now, now, m.Origin ?? old?.Origin);
        _sessions[key] = session;

        if (next == PetState.Working || (same && next == PetState.NeedsInput)) return null;
        LastAlert = session;
        return session;
    }

    /// <summary>Clears the alert on show and returns its session (or the last alert if the pet is idle).</summary>
    public PetSession? Acknowledge()
    {
        var current = Current;
        if (current is null) return LastAlert;
        if (current.State == PetState.Working) return current;
        _sessions.Remove((current.Source, current.Id));
        return current;
    }

    /// <summary>Stops showing the current chat, whatever it is doing, until its next prompt or alert.</summary>
    public void DismissCurrent()
    {
        if (Current is { } s) Quieten((s.Source, s.Id));
    }

    private void Quieten((string, string) key)
    {
        _sessions.Remove(key);
        if (_quiet.Count >= MaxSessions) _quiet.Clear();
        _quiet.Add(key);
    }

    /// <summary>Drops sessions whose state has run its course.</summary>
    public void Expire(DateTime now)
    {
        foreach (var (key, s) in _sessions.ToList())
        {
            var limit = s.State == PetState.Working ? WorkingTimeout : AlertTimeout;
            if (now - s.Updated >= limit) _sessions.Remove(key);
        }
    }
}
