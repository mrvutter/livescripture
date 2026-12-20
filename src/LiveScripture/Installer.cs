using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using LiveScripture.Speech;
using Microsoft.Win32;

namespace LiveScripture;

/// <summary>
/// The same exe is also the setup: when its file name contains "Setup" it offers to install or update itself for the
/// current Windows user (no administrator password, no internet). The light speech model travels inside the setup; a
/// "Models" folder beside it, when there is one, is copied in too. Bibles are never copied: the app reads the ones already on the computer.
/// </summary>
internal static class Installer
{
    const string AppName = "Live Scripture";
    static string UninstallKey => _testRoot != null ? @"Software\LiveScriptureSetupTest" : @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LiveScripture";

    /// <summary>Set by the tests: everything, shortcuts and Windows' list of programs included, goes here instead.</summary>
    static string? _testRoot;

    public static string InstallDir => Path.Combine(_testRoot ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"), AppName);
    static string InstalledExe => Path.Combine(InstallDir, "Live Scripture.exe");
    static string CurrentExe => Environment.ProcessPath ?? "";
    static string DesktopLink => Path.Combine(_testRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
    static string StartMenuLink => Path.Combine(_testRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + (_testRoot != null ? " (Start menu).lnk" : ".lnk"));
    static string Version => typeof(Installer).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>Returns true when this run should carry on and open the app.</summary>
    public static bool HandleStartup(string[] args)
    {
        if (args.Contains("--uninstall")) { Uninstall(); return false; }
        if (args.Length >= 3 && args[0] == "--make-setup")   // --make-setup <new setup> <file> [<file>…]
        {
            SetupPayload.Make(CurrentExe, args[1], args.Skip(2));
            return false;
        }
        if (args.Length == 2 && args[0] is "--setup-test" or "--uninstall-test")   // the real steps, without questions, inside one folder
        {
            _testRoot = Path.GetFullPath(args[1]);
            if (args[0] == "--uninstall-test") RemoveEverything(() => { });
            else
                try { CopyFiles(InstallDir, (_, _) => { }); Finish(); }
                catch (Exception ex) { Directory.CreateDirectory(_testRoot); File.WriteAllText(Path.Combine(_testRoot, "error.txt"), Failed(ex)); }
            return false;
        }
        var inside = SetupPayload.Read(CurrentExe);
        if (inside == null && !Path.GetFileNameWithoutExtension(CurrentExe).Contains("Setup", StringComparison.OrdinalIgnoreCase)) return true;
        if (inside == null && new FileInfo(CurrentExe).Length > 250_000_000)   // the program alone is about 90 MB
        {
            MessageBox.Show("This setup file is not complete. Please download or copy it again.", AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }

        bool update = File.Exists(InstalledExe);
        if (MessageBox.Show((update ? $"Update {AppName} on this computer?\n\nYour settings are kept." : $"Install {AppName} on this computer?\n\nIt adds a shortcut to the Desktop and Start menu and works without internet.")
                + (Available().Count == 0 && SpeechModel.FindOnThisPc().Count == 0 ? "\n\nNote: this setup has no speech model with it, so the app will not be able to listen until one is added." : ""),
                AppName, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return false;
        if (!CloseRunningCopies()) return false;

        var need = ToCopy(InstallDir).Sum(j => j.Length) + 300_000_000;
        var drive = new DriveInfo(Path.GetPathRoot(InstallDir)!);
        if (drive.AvailableFreeSpace < need)
        {
            MessageBox.Show($"There is not enough free space. {AppName} needs about {need / 1e9:0.0} GB and drive {drive.Name} has {drive.AvailableFreeSpace / 1e9:0.0} GB free.", AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        var error = CopyWithProgress();
        if (error == null)
            try { Finish(); } catch (Exception ex) { error = ex; }
        if (error != null)
        {
            App.Log(error);
            MessageBox.Show(Failed(error), AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = true, WorkingDirectory = InstallDir });
        return false;
    }

    static string Failed(Exception error) => "Could not finish installing. " + error.Message;

    static void Finish() { CreateShortcut(DesktopLink); CreateShortcut(StartMenuLink); Register(); }

    /// <summary>One file to put in place: where its bytes are, and what they must add up to when that is known.</summary>
    sealed record Job(string From, long Offset, long Length, string Name, string? Sha256);

    /// <summary>Speech models and their licences: those inside this setup, then those in a "Models" folder beside it.</summary>
    static List<Job> Available()
    {
        var jobs = (SetupPayload.Read(CurrentExe)?.Files ?? new()).Select(e => new Job(CurrentExe, e.Offset, e.Length, e.Name, e.Sha256)).ToList();
        var dir = Path.Combine(Path.GetDirectoryName(CurrentExe) ?? "", "Models");
        if (Directory.Exists(dir))
            jobs.AddRange(new DirectoryInfo(dir).GetFiles().Where(f => f.Length > 0 && (f.Extension.ToLowerInvariant() is ".gguf" or ".txt"))
                .Where(f => !jobs.Any(j => j.Name.Equals(f.Name, StringComparison.OrdinalIgnoreCase)))
                .Select(f => new Job(f.FullName, 0, f.Length, f.Name, null)).ToList());
        return jobs;
    }

    static List<Job> ToCopy(string target)
    {
        var inside = SetupPayload.Read(CurrentExe);
        var app = new Job(CurrentExe, 0, inside?.AppLength ?? new FileInfo(CurrentExe).Length, "Live Scripture.exe", inside?.AppSha256);
        var all = Available();
        bool hasLight = all.Any(f => f.Name.Contains("parakeet", StringComparison.OrdinalIgnoreCase));
        // The big, most accurate model is only worth its 2 GB on a computer with a strong graphics card.
        return all.Where(f => !(hasLight && !Graphics.IsStrong && f.Name.Contains("1.7B", StringComparison.OrdinalIgnoreCase)))
            .Where(f => new FileInfo(Path.Combine(target, "Models", f.Name)) is var t && (!t.Exists || t.Length != f.Length))
            .Prepend(app).ToList();
    }

    static void CopyFiles(string target, Action<double, string> progress)
    {
        Directory.CreateDirectory(Path.Combine(target, "Models"));
        var jobs = ToCopy(target);
        double total = jobs.Sum(j => (double)j.Length), done = 0;
        string To(Job j) => Path.Combine(target, j == jobs[0] ? "" : "Models", j.Name);   // the first one is the app
        try
        {
            // Everything is copied under a temporary name and checked before anything is put in place, so a setup that
            // is damaged or interrupted leaves the copy already on the computer as it was.
            foreach (var j in jobs)
            {
                string hash;
                using (var dst = File.Create(To(j) + ".part"))
                    hash = SetupPayload.Copy(j.From, j.Offset, j.Length, dst, n => progress((done += n) / total, j == jobs[0] ? "Copying Live Scripture…" : "Copying the speech model…"));
                if (j.Sha256 != null && hash != j.Sha256) throw new InvalidDataException("This setup file is damaged. Please download or copy it again.");
            }
            foreach (var j in jobs) File.Move(To(j) + ".part", To(j), overwrite: true);
        }
        catch
        {
            foreach (var j in jobs) try { File.Delete(To(j) + ".part"); } catch { }
            throw;
        }
    }

    static Exception? CopyWithProgress()
    {
        Exception? error = null;
        bool finished = false;
        var label = new TextBlock { Text = "Getting ready…", FontSize = 14 };
        var bar = new ProgressBar { Height = 8, Maximum = 1, Margin = new Thickness(0, 14, 0, 0), Foreground = Ui.B("Accent") };
        var panel = new StackPanel { Margin = new Thickness(28, 24, 28, 28) };
        panel.Children.Add(new TextBlock { Text = "Installing Live Scripture", FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
        panel.Children.Add(label); panel.Children.Add(bar);
        var w = new Window
        {
            Title = AppName, Width = 460, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = Ui.B("Window"), Foreground = Ui.B("Text"), Content = panel,
            FontFamily = (System.Windows.Media.FontFamily)Application.Current.Resources["F.Text"],
        };
        w.Closing += (_, e) => e.Cancel = !finished;
        w.Loaded += async (_, _) =>
        {
            try { await Task.Run(() => CopyFiles(InstallDir, (p, t) => w.Dispatcher.BeginInvoke(() => { bar.Value = p; label.Text = $"{t}  {p:0%}"; }))); }
            catch (Exception ex) { error = ex; }
            finished = true;
            w.Close();
        };
        w.ShowDialog();
        return error;
    }

    static bool CloseRunningCopies()
    {
        var others = Process.GetProcesses().Where(p => p.Id != Environment.ProcessId && p.ProcessName.Replace(" ", "").StartsWith("LiveScripture", StringComparison.OrdinalIgnoreCase)).ToList();
        if (others.Count == 0) return true;
        if (MessageBox.Show("Live Scripture is open right now. Close it and carry on?\n\n(During a service, choose No and do this afterwards.)",
                AppName, MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return false;
        foreach (var p in others)
            try { p.CloseMainWindow(); if (!p.WaitForExit(6000)) { p.Kill(); p.WaitForExit(3000); } } catch { }
        return true;
    }

    static void Register()
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallKey);
        key.SetValue("DisplayName", AppName);
        key.SetValue("DisplayVersion", Version);
        key.SetValue("DisplayIcon", InstalledExe);
        key.SetValue("InstallLocation", InstallDir);
        key.SetValue("UninstallString", $"\"{InstalledExe}\" --uninstall");
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    static void Uninstall()
    {
        if (MessageBox.Show($"Remove {AppName} from this computer?\n\nYour saved sermon transcripts are kept.", AppName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        if (!CloseRunningCopies()) return;
        RemoveEverything(() => MessageBox.Show($"{AppName} has been removed.", AppName));
    }

    static void RemoveEverything(Action tellUser)
    {
        foreach (var link in new[] { DesktopLink, StartMenuLink }) try { if (File.Exists(link)) File.Delete(link); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
        tellUser();   // before the files go: this program is one of them, and Windows keeps it while the message is open
        // Only ever removes the folder this setup made; the exe cannot delete itself while it is running, so this waits for it.
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c for /l %i in (1,1,20) do @(ping -n 2 127.0.0.1 >nul & rmdir /s /q \"{InstallDir}\" 2>nul & if not exist \"{InstallDir}\" exit)")
            { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
    }

    static void CreateShortcut(string linkPath)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("Windows could not make the shortcut"))!;
        dynamic link = shell.CreateShortcut(linkPath);
        link.TargetPath = InstalledExe;
        link.WorkingDirectory = InstallDir;
        link.IconLocation = InstalledExe + ",0";
        link.Description = "Finds the scriptures as the pastor speaks";
        link.Save();
    }
}
