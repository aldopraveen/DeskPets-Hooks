using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using PetCore;

const string Usage = """
    Tells the desktop pet what is happening.

      pet-notify <event> [--source NAME] [--session ID] [--cwd FOLDER]
      pet-notify <event> --hook --source NAME      read session and folder from hook JSON on stdin
      pet-notify where                             print which app a click on the pet would open from here
      pet-notify preview-hooks                     print the hook settings without changing anything
      pet-notify install-hooks | uninstall-hooks

    Events: working, tool-done, needs-input, finished, failed, cancelled, session-ended
    """;

if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
{
    Console.WriteLine(Usage);
    return 0;
}

string? Option(string name)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
}

if (args[0] is "preview-hooks" or "install-hooks" or "uninstall-hooks")
{
    var installer = new HookInstaller(
        Option("--home") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Option("--exe") ?? Environment.ProcessPath!);
    try
    {
        if (args[0] == "preview-hooks")
        {
            var existing = File.Exists(installer.ClaudeSettings) ? File.ReadAllText(installer.ClaudeSettings) : null;
            using var before = JsonDocument.Parse(string.IsNullOrWhiteSpace(existing) ? "{}" : existing);
            using var after = JsonDocument.Parse(installer.BuildClaudeSettings(existing, install: true));
            var kept = before.RootElement.EnumerateObject().Select(p => p.Name).Where(n => n != "hooks");
            Console.WriteLine($"{installer.ClaudeSettings}\nUnchanged settings: {string.Join(", ", kept)}\n\"hooks\" becomes:");
            Console.WriteLine(after.RootElement.GetProperty("hooks").GetRawText());
            Console.WriteLine($"\n{installer.CopilotHookFile} (whole file):\n{installer.BuildCopilotHooks()}");
        }
        else
        {
            foreach (var line in installer.Run(args[0] == "install-hooks", DateTime.Now)) Console.WriteLine(line);
        }
        return 0;
    }
    catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
    {
        Console.Error.WriteLine("Hooks not changed: " + e.Message);
        return 1;
    }
}

if (args[0] == "where")
{
    var origin = AppOrigin.Find(mayDetach: Console.IsOutputRedirected);
    Console.WriteLine(origin is null ? "No app window found above this process."
        : $"{origin.Name} (process {origin.Pid}{(origin.Window != 0 ? ", exact window known" : "")})");
    return 0;
}

var isHook = args.Contains("--hook");
if (!PetMessage.TryParseEvent(args[0], out var evt))
{
    Console.Error.WriteLine($"Unknown event '{args[0]}'.\n\n{Usage}");
    // Some hooks treat a failing command as "block this action", so never fail inside one.
    return isHook ? 0 : 1;
}

if (!Mutex.TryOpenExisting(PetMessage.RunningMutex, out var running))
{
    if (!isHook) Console.Error.WriteLine("The pet isn't running.");
    return 0;
}
running.Dispose();

try
{
    var source = Option("--source") ?? "script";
    PetMessage? message;
    if (isHook)
    {
        using var stdin = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
        var read = stdin.ReadToEndAsync();
        message = read.Wait(1000) ? HookPayload.Parse(evt, source, read.Result) : null;
    }
    else
    {
        message = new PetMessage(evt, source, Option("--session") ?? "default", Option("--cwd") ?? Environment.CurrentDirectory);
    }

    if (message is not null)
    {
        if (evt is not (PetEvent.Cancelled or PetEvent.SessionEnded))
            message = message with { Origin = AppOrigin.Find(mayDetach: isHook) };
        using var pipe = new NamedPipeClientStream(".", PetMessage.PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
        pipe.Connect(200);
        pipe.Write(Encoding.UTF8.GetBytes(message.ToJson()));
    }
}
catch (Exception e)
{
    // The pet isn't running, or is busy. That must never hold up or break a chat.
    if (!isHook) Console.Error.WriteLine("The pet didn't answer: " + e.Message);
}
return 0;
