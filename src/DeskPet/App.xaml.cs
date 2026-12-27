using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace DeskPet;

public partial class App : Application
{
    private Mutex? _single;
    private TrayMenu? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _single = new Mutex(true, PetCore.PetMessage.RunningMutex, out var first);
        if (!first) { Shutdown(); return; }

        // One tiny window: drawing it on the CPU costs almost nothing and saves the GPU driver's memory.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

        var window = new PetWindow(Settings.Load());
        _tray = new TrayMenu(window);
        window.Start();
        _ = PipeListener.RunAsync(m => Dispatcher.BeginInvoke(() => window.Receive(m)));
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        base.OnExit(e);
    }
}
