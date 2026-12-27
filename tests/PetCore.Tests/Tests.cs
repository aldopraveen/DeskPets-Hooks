using System.Text.Json;
using System.Text.Json.Nodes;
using PetCore;

public class SessionStoreTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0);
    private readonly SessionStore _store = new();

    private PetSession? Send(PetEvent e, string session = "a", double at = 0, bool subagent = false) =>
        _store.Apply(new PetMessage(e, "claude", session, @"C:\code\my-app", subagent), T0.AddSeconds(at));

    [Fact]
    public void Most_urgent_session_wins()
    {
        Send(PetEvent.NeedsInput, "a");
        Send(PetEvent.Working, "b", 1);
        Send(PetEvent.Finished, "c", 2);
        Send(PetEvent.Failed, "d", 3);
        Assert.Equal("a", _store.Current!.Id);
        Assert.Equal(2, _store.ActiveCount);
        _store.Acknowledge();
        Assert.Equal("d", _store.Current!.Id);
        _store.Acknowledge();
        Assert.Equal("c", _store.Current!.Id);
        _store.Acknowledge();
        Assert.Equal("b", _store.Current!.Id);
    }

    [Fact]
    public void Repeated_needs_input_alerts_once()
    {
        Assert.NotNull(Send(PetEvent.NeedsInput));
        Assert.Null(Send(PetEvent.NeedsInput, at: 1));
    }

    [Fact]
    public void Tool_done_clears_needs_input()
    {
        Send(PetEvent.NeedsInput);
        Send(PetEvent.ToolDone, at: 5);
        Assert.Equal(PetState.Working, _store.Current!.State);
    }

    [Fact]
    public void Background_subagent_does_not_revive_a_finished_turn()
    {
        Send(PetEvent.Finished);
        Send(PetEvent.ToolDone, at: 1, subagent: true);
        Assert.Equal(PetState.Finished, _store.Current!.State);
    }

    [Fact]
    public void Session_end_keeps_the_celebration_but_stops_work()
    {
        Send(PetEvent.Finished, "a");
        Send(PetEvent.Working, "b");
        Send(PetEvent.SessionEnded, "a");
        Send(PetEvent.SessionEnded, "b");
        Assert.Equal("a", _store.Current!.Id);
        Assert.Equal(0, _store.ActiveCount);
    }

    [Fact]
    public void Cancelled_turn_goes_idle()
    {
        Send(PetEvent.Working);
        Send(PetEvent.Cancelled);
        Assert.Null(_store.Current);
    }

    [Fact]
    public void A_late_tool_does_not_revive_a_stopped_chat_but_a_prompt_does()
    {
        Send(PetEvent.Working);
        Send(PetEvent.Cancelled, at: 1);
        Send(PetEvent.ToolDone, at: 2);
        Assert.Null(_store.Current);
        Send(PetEvent.Working, at: 3);
        Send(PetEvent.ToolDone, at: 4);
        Assert.Equal(PetState.Working, _store.Current!.State);
    }

    [Fact]
    public void A_dismissed_chat_stays_away_until_it_has_news()
    {
        Send(PetEvent.Working);
        _store.DismissCurrent();
        Send(PetEvent.ToolDone, at: 1);
        Assert.Null(_store.Current);
        Assert.NotNull(Send(PetEvent.Finished, at: 2));
    }

    [Fact]
    public void Alerts_wait_for_a_click_but_silent_work_times_out()
    {
        Send(PetEvent.Finished, "a");
        Send(PetEvent.Working, "b");
        _store.Expire(T0.AddHours(2));
        Assert.Equal(0, _store.ActiveCount);
        Assert.Equal("a", _store.Current!.Id);
        Assert.Equal("a", _store.Acknowledge()!.Id);
        Assert.Null(_store.Current);
        Assert.Equal("a", _store.Acknowledge()!.Id);
    }

    [Fact]
    public void Clicking_while_working_returns_that_chat_and_keeps_it()
    {
        Send(PetEvent.Finished, "a");
        _store.Acknowledge();
        Send(PetEvent.Working, "b", 1);
        Assert.Equal("b", _store.Acknowledge()!.Id);
        Assert.Equal("b", _store.Current!.Id);
    }

    [Fact]
    public void A_new_prompt_replaces_the_finished_alert()
    {
        Send(PetEvent.Finished);
        Send(PetEvent.Working, at: 60);
        Assert.Equal(PetState.Working, _store.Current!.State);
    }
}

public class HookPayloadTests
{
    [Fact]
    public void Reads_both_naming_styles_and_drops_chat_text()
    {
        var a = HookPayload.Parse(PetEvent.Finished, "claude",
            """{"session_id":"s1","cwd":"C:\\x","last_assistant_message":"secret","agent_id":"z"}""")!;
        var b = HookPayload.Parse(PetEvent.Finished, "copilot", """{"sessionId":"s2","cwd":"C:\\y"}""")!;
        Assert.Equal(("s1", @"C:\x", true), (a.Session, a.Cwd, a.Subagent));
        Assert.Equal(("s2", @"C:\y", false), (b.Session, b.Cwd, b.Subagent));
        Assert.DoesNotContain("secret", a.ToJson());
        Assert.Equal(a, PetMessage.FromJson(a.ToJson()));
    }

    [Theory]
    [InlineData("""{"errorContext":"tool_execution","recoverable":false}""", true)]
    [InlineData("""{"errorContext":"model_call","recoverable":true}""", true)]
    [InlineData("""{"errorContext":"model_call","recoverable":false}""", false)]
    public void Ignores_recoverable_errors(string json, bool ignored) =>
        Assert.Equal(ignored, HookPayload.Parse(PetEvent.Failed, "copilot", json) is null);

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("[]")]
    public void Survives_bad_input(string json) => Assert.NotNull(HookPayload.Parse(PetEvent.Working, "x", json));

    [Theory]
    [InlineData("needs-input", true)]
    [InlineData("Finished", true)]
    [InlineData("3", false)]
    [InlineData("nope", false)]
    public void Parses_event_names(string text, bool ok) => Assert.Equal(ok, PetMessage.TryParseEvent(text, out _));

    [Fact]
    public void Rejects_malformed_pipe_messages()
    {
        Assert.Null(PetMessage.FromJson("{}"));
        Assert.Null(PetMessage.FromJson("hello"));
        Assert.Null(PetMessage.FromJson("""{"Event":99,"Source":"a","Session":"b","Cwd":"c"}"""));
    }
}

public class WindowTitleTests
{
    private static readonly string[] Titles =
        ["a.ts - my-app-old - Visual Studio Code", "Welcome - my-app - Visual Studio Code", "api [SSH: box] - Visual Studio Code"];

    [Theory]
    [InlineData(@"C:\code\my-app", 1)]
    [InlineData(@"C:\code\my-app\src\deep", 1)]
    [InlineData(@"C:\code\api", 2)]
    [InlineData(@"C:\code\app", -1)]
    [InlineData("", -1)]
    public void Finds_the_right_window(string cwd, int expected) => Assert.Equal(expected, WindowTitle.BestMatch(Titles, cwd));
}

public class HookInstallerTests
{
    private const string Existing = """
        {"model":"opus","hooks":{"Stop":[{"hooks":[{"type":"command","command":"echo hi"}]}],"PreCompact":[]}}
        """;
    private readonly HookInstaller _installer = new(@"C:\home", @"C:\Users\A B\.deskpet\app\pet-notify.exe");

    [Fact]
    public void Install_keeps_other_settings_and_is_repeatable()
    {
        var once = _installer.BuildClaudeSettings(Existing, true);
        var root = JsonNode.Parse(once)!;
        Assert.Equal("opus", (string)root["model"]!);
        Assert.Equal(2, root["hooks"]!["Stop"]!.AsArray().Count);
        Assert.Equal(once, _installer.BuildClaudeSettings(once, true));
    }

    [Fact]
    public void Uninstall_restores_the_original()
    {
        var restored = _installer.BuildClaudeSettings(_installer.BuildClaudeSettings(Existing, true), false);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Existing), JsonNode.Parse(restored)));
        Assert.Equal("{}", _installer.BuildClaudeSettings(_installer.BuildClaudeSettings(null, true), false).Trim());
    }

    [Fact]
    public void Refuses_a_broken_settings_file() =>
        Assert.ThrowsAny<JsonException>(() => _installer.BuildClaudeSettings("{ // comment\n}", true));
}

public class OriginTests
{
    private static readonly AppOrigin App = new(42, 7, "claude");

    [Fact]
    public void Origin_travels_with_the_message_and_is_remembered()
    {
        var sent = PetMessage.FromJson(new PetMessage(PetEvent.Working, "claude", "a", @"C:\x", Origin: App).ToJson())!;
        Assert.Equal(App, sent.Origin);
        var store = new SessionStore();
        store.Apply(sent, DateTime.Now);
        Assert.Equal(App, store.Apply(new PetMessage(PetEvent.Finished, "claude", "a", ""), DateTime.Now)!.Origin);
    }

    [Fact]
    public void Missing_app_gives_no_window_instead_of_another_app() =>
        Assert.Equal(IntPtr.Zero, Desktop.FindWindow(new AppOrigin(-1, 0, "no-such-app-xyz"), @"C:\x"));
}

public class FollowerTests
{
    private static readonly (double, double, double, double) Screen = (50, 50, 1870, 1030);
    private readonly Follower _pet = new();

    private void Run(double x, double y, int frames = 300)
    {
        for (var i = 0; i < frames; i++) _pet.Step(x, y, 100, 170, Screen, .016);
    }

    private double Distance(double x, double y) => Math.Sqrt(Math.Pow(_pet.X - x, 2) + Math.Pow(_pet.Y - y, 2));

    [Fact]
    public void Comes_over_and_stops_beside_the_cursor()
    {
        _pet.Place(200, 200);
        Run(1200, 700);
        Assert.InRange(Distance(1200, 700), 98, 102);
        Assert.False(_pet.Moving);
    }

    [Fact]
    public void Holds_still_when_the_cursor_reaches_for_it()
    {
        _pet.Place(500, 500);
        foreach (var x in new[] { 620, 560, 500 }) Run(x, 500);
        Assert.Equal((500, 500), (_pet.X, _pet.Y));
    }

    [Fact]
    public void Crosses_from_another_screen_and_stays_inside_the_edges()
    {
        _pet.Place(-1500, 400);
        Run(0, 0);
        Assert.InRange(_pet.X, 48, 60);
        Assert.InRange(_pet.Y, 48, 1030);
        Assert.False(_pet.Moving);
    }
}

public class SecurityTests
{
    [Theory]
    [InlineData("idle.png", true)]
    [InlineData("my cat.PNG", true)]
    [InlineData(@"\\evil\share\x.png", false)]
    [InlineData("//evil/share/x.png", false)]
    [InlineData(@"..\..\x.png", false)]
    [InlineData(@"C:\x.png", false)]
    [InlineData("C:x.png", false)]
    [InlineData("https://evil.example/x.png", false)]
    [InlineData("idle.gif", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Sprites_must_be_in_the_pets_own_folder(string? name, bool ok) => Assert.Equal(ok, SafePaths.IsSpriteName(name));

    [Theory]
    [InlineData("grey-wizard", true)]
    [InlineData("..", false)]
    [InlineData(@"\\evil\share", false)]
    public void Character_names_cannot_leave_the_folder(string name, bool ok) => Assert.Equal(ok, SafePaths.IsPlainName(name));

    [Theory]
    [InlineData("C:\\O'Brien\\pet-notify.exe", "'C:\\O''Brien\\pet-notify.exe'")]
    [InlineData("C:\\O\u2019Brien\\pet-notify.exe", "'C:\\O\u2019\u2019Brien\\pet-notify.exe'")]
    public void Quotes_in_the_install_path_cannot_break_out(string exe, string quoted)
    {
        var json = JsonNode.Parse(new HookInstaller("h", exe).BuildCopilotHooks())!;
        Assert.StartsWith("& " + quoted + " ", (string)json["hooks"]!["agentStop"]![0]!["powershell"]!);
    }

    [Fact]
    public void Session_count_is_capped()
    {
        var store = new SessionStore();
        for (var i = 0; i < 1000; i++) store.Apply(new PetMessage(PetEvent.Working, "s", i.ToString(), ""), DateTime.Now);
        Assert.Equal(SessionStore.MaxSessions, store.ActiveCount);
    }
}
