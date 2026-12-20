using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using LiveScripture.Speech;
using Microsoft.Win32;

namespace LiveScripture;

/// <summary>
/// The same exe is also the setup: when its file name contains "Setup" it offers to install or update itself for the
/// current Windows user (no administrator password, no internet). The speech models travel in a "Models" folder beside
/// the setup and are copied in with it. Bibles are never copied: the app reads the ones already on the computer.
/// </summary>
internal static class Installer
{
    const string AppName = "Live Scripture";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LiveScripture";

    public static string InstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
    static string InstalledExe => Path.Combine(InstallDir, "Live Scripture.exe");
    static string CurrentExe => Environment.ProcessPath ?? "";
    static string DesktopLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
    static string StartMenuLink => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");
    static string Version => typeof(Installer).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";

    /// <summary>Returns true when this run should carry on and open the app.</summary>
    public static bool HandleStartup(string[] args)
    {
        if (args.Contains("--uninstall")) { Uninstall(); return false; }
        if (args.Length == 2 && args[0] == "--setup-test")   // copies the files only: no shortcuts, no registry
        {
            CopyFiles(args[1], (_, _) => { });
            return false;
        }
        if (!Path.GetFileNameWithoutExtension(CurrentExe).Contains("Setup", StringComparison.OrdinalIgnoreCase)) return true;

        bool update = File.Exists(InstalledExe);
        if (MessageBox.Show((update ? $"Update {AppName} on this computer?\n\nYour settings are kept." : $"Install {AppName} on this computer?\n\nIt adds a shortcut to the Desktop and Start menu and works without internet.")
                + (ModelsBeside().Count == 0 && SpeechModel.FindOnThisPc().Count == 0 ? "\n\nNote: the “Models” folder is not next to this setup, so the app will not be able to listen until a speech model is added." : ""),
                AppName, MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return false;
        if (!CloseRunningCopies()) return false;

        var need = new FileInfo(CurrentExe).Length + ModelsToCopy(InstallDir).Sum(f => f.Length) + 300_000_000;
        var drive = new DriveInfo(Path.GetPathRoot(InstallDir)!);
        if (drive.AvailableFreeSpace < need)
        {
            MessageBox.Show($"There is not enough free space. {AppName} needs about {need / 1e9:0.0} GB and drive {drive.Name} has {drive.AvailableFreeSpace / 1e9:0.0} GB free.", AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        var error = CopyWithProgress();
        if (error == null)
            try { CreateShortcut(DesktopLink); CreateShortcut(StartMenuLink); Register(); } catch (Exception ex) { error = ex; }
        if (error != null)
        {
            App.Log(error);
            MessageBox.Show("Could not finish installing: " + error.Message, AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
        Process.Start(new ProcessStartInfo(InstalledExe) { UseShellExecute = true, WorkingDirectory = InstallDir });
        return false;
    }

    static List<FileInfo> ModelsBeside()
    {
        var dir = Path.Combine(Path.GetDirectoryName(CurrentExe) ?? "", "Models");
        return Directory.Exists(dir) ? new DirectoryInfo(dir).GetFiles().Where(f => f.Length > 0).ToList() : new();
    }

    /// <summary>The big, most accurate model is only worth its 2 GB on a computer with a strong graphics card.</summary>
    static List<FileInfo> ModelsToCopy(string target)
    {
        var all = ModelsBeside();
        bool hasLight = all.Any(f => f.Name.Contains("parakeet", StringComparison.OrdinalIgnoreCase));
        return all.Where(f => !(hasLight && !Graphics.IsStrong && f.Name.Contains("1.7B", StringComparison.OrdinalIgnoreCase)))
            .Where(f => new FileInfo(Path.Combine(target, "Models", f.Name)) is var t && (!t.Exists || t.Length != f.Length)).ToList();
    }

    static void CopyFiles(string target, Action<double, string> progress)
    {
        Directory.CreateDirectory(Path.Combine(target, "Models"));
        var jobs = new List<(FileInfo From, string To)> { (new FileInfo(CurrentExe), Path.Combine(target, "Live Scripture.exe")) };
        jobs.AddRange(ModelsToCopy(target).Select(f => (f, Path.Combine(target, "Models", f.Name))));
        double total = jobs.Sum(j => (double)j.From.Length), done = 0;
        var buffer = new byte[4 << 20];
        foreach (var (from, to) in jobs)
        {
            // Copy under a temporary name first, so an interrupted copy is never mistaken for a good file.
            var part = to + ".part";
            using (var src = from.OpenRead())
            using (var dst = File.Create(part))
                for (int n; (n = src.Read(buffer)) > 0;)
                {
                    dst.Write(buffer, 0, n);
                    done += n;
                    progress(done / total, from.Extension == ".gguf" ? "Copying the speech model…" : "Copying Live Scripture…");
                }
            File.Move(part, to, overwrite: true);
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
        if (MessageBox.Show("Live Scripture is open right now. Close it so it can be updated?\n\n(During a service, choose No and update afterwards.)",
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
        foreach (var link in new[] { DesktopLink, StartMenuLink }) try { if (File.Exists(link)) File.Delete(link); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
        // Only ever removes the folder this setup made; the exe cannot delete itself while it is running.
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c timeout /t 2 /nobreak >nul & rmdir /s /q \"{InstallDir}\"") { CreateNoWindow = true, UseShellExecute = false });
        MessageBox.Show($"{AppName} has been removed.", AppName);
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
