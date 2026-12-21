using System.IO;
using System.Windows;

namespace LiveScripture;

public partial class App : Application
{
    const string InstanceName = "LiveScripture.SingleInstance";
    const string WakeName = "LiveScripture.BringToFront";
    Mutex? _instance;

    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "LiveScripture");

    protected override void OnStartup(StartupEventArgs e)
    {
        // A surprise error must never take the verse off the screen mid-sermon: log it and keep going.
        DispatcherUnhandledException += (_, ex) => { Log(ex.Exception); ex.Handled = true; };
        AppDomain.CurrentDomain.UnhandledException += (_, ex) => Log(ex.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, ex) => { Log(ex.Exception); ex.SetObserved(); };

        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        bool snapshot = e.Args.Length > 0 && e.Args[0] == "--snapshot";
        Settings.ReadOnly = snapshot;
        _instance = new Mutex(!snapshot, snapshot ? InstanceName + ".Test" : InstanceName, out bool first);
        if (!first)
        {
            try { EventWaitHandle.OpenExisting(WakeName).Set(); } catch { }
            Shutdown();
            return;
        }
        var wake = new EventWaitHandle(false, EventResetMode.AutoReset, WakeName);
        new Thread(() =>
        {
            while (wake.WaitOne())
                Dispatcher.BeginInvoke(() =>
                {
                    if (MainWindow == null) return;
                    if (MainWindow.WindowState == WindowState.Minimized) MainWindow.WindowState = WindowState.Normal;
                    MainWindow.Activate();
                });
        }) { IsBackground = true }.Start();

        base.OnStartup(e);
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((w, _) => AppTheme.TitleBar((Window)w)));
        // Test pictures are always dark, whatever this computer's operator chose, so they compare run to run.
        AppTheme.Apply(e.Args.Length > 0 && e.Args[0] == "--snapshot" ? AppTheme.Dark : Settings.Load().Appearance);
        if (e.Args.Length >= 2 && e.Args[0] == "--snapshot" && Array.IndexOf(e.Args, "--speech") is int sp and > 0 && sp + 1 < e.Args.Length)
        {
            int mi = Array.IndexOf(e.Args, "--model");
            try { LiveScripture.MainWindow.SpeechTest(e.Args[1], e.Args[sp + 1], mi > 0 && mi + 1 < e.Args.Length ? e.Args[mi + 1] : null); } catch (Exception ex) { Log(ex); }
            Shutdown();
            return;
        }
        if (e.Args.Length >= 2 && e.Args[0] == "--snapshot")
        {
            // Tests never write into the real Bibles folder: a fresh-install test keeps its copies in its own folder, others keep none.
            bool fresh = e.Args.Contains("--no-bibles");
            LiveScripture.Core.BibleLibrary.IgnoreInstalled = fresh;
            LiveScripture.Core.BibleLibrary.StoreFolder = fresh ? System.IO.Path.Combine(e.Args[1], "bible-store") : null;
            // Test mode: off-screen, never focused, closes itself.
            var w = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000, ShowInTaskbar = false, ShowActivated = false };
            w.Show();
            w.Dispatcher.BeginInvoke(async () => { try { int g = Array.IndexOf(e.Args, "--get-model"); if (g > 0 && g + 3 < e.Args.Length) await w.GetModelTestAsync(e.Args[1], e.Args[g + 1], long.Parse(e.Args[g + 2]), e.Args[g + 3]); else if (e.Args.Contains("--store")) await w.StorePicturesAsync(e.Args[1]); else if (e.Args.Contains("--looks")) await w.LooksPicturesAsync(e.Args[1]); else if (e.Args.Contains("--long")) await w.LongServiceAsync(e.Args[1]); else await w.DemoSnapshotAsync(e.Args[1]); } catch (Exception ex) { Log(ex); } Shutdown(); });
            return;
        }
        var main = new MainWindow();
        MainWindow = main;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        main.Show();
    }

    public static void Log(Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.AppendAllText(Path.Combine(DataDir, "error.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\n\n");
        }
        catch { }
    }
}
