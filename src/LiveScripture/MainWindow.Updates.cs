using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Threading;
using LiveScripture.Core;

namespace LiveScripture;

/// <summary>
/// Settings › Updates. About once a day, when there is internet and nobody is listening, the app asks whether a newer version
/// is out. If so, a small button appears in the top bar and nothing else happens: downloading and installing wait for the
/// operator, and installing waits for the end of the service. The Store keeps its own copy up to date.
/// </summary>
public partial class MainWindow
{
    static readonly Version Mine = UpdateCheck.Whole(typeof(MainWindow).Assembly.GetName().Version!);
    static readonly string MyName = UpdateCheck.Name(Mine);
    static readonly TimeSpan Between = TimeSpan.FromHours(24);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetCurrentPackageFullName(ref int length, char[]? name);
    static bool FromStore { get { int n = 0; return GetCurrentPackageFullName(ref n, null) != 15700; } }   // 15700: not a Store app

    HttpMessageHandler? _updateHandler;   // tests answer in GitHub's place
    string _updateFolder = UpdateCheck.Folder;
    DispatcherTimer? _updateTimer;
    NewVersion? _newer;
    string? _updateFile;                  // downloaded and checked, ready to install
    bool _asking;
    CancellationTokenSource? _getUpdate;

    void SetUpUpdates()
    {
        UpdateCheckBox.IsChecked = _s.LookForUpdates;
        if (FromStore)
        {
            UpdateText.Text = $"You have version {MyName}. The Microsoft Store keeps it up to date by itself.";
            UpdateButtons.Visibility = UpdateCheckBox.Visibility = Visibility.Collapsed;
            return;
        }
        ShowUpdate(null);
        if (Settings.ReadOnly) return;   // tests never go online by themselves
        _ = Task.Run(ForgetOldSetups);
        _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        _updateTimer.Tick += async (_, _) =>
        {
            _updateTimer.Interval = TimeSpan.FromHours(1);   // no internet now? it tries again within the hour
            if (UpdateIsDue(DateTime.UtcNow)) await LookForUpdateAsync(asked: false);
        };
        _updateTimer.Start();
        Closed += (_, _) => { _updateTimer.Stop(); _getUpdate?.Cancel(); };
    }

    bool UpdateIsDue(DateTime now) => _s.LookForUpdates && !_listening && _newer == null
        && (_s.LastUpdateCheck is not { } last || now - last >= Between || last > now);

    /// <summary>Setups already used, or half-fetched for a version that is installed by now.</summary>
    void ForgetOldSetups()
    {
        try
        {
            if (!Directory.Exists(_updateFolder)) return;
            foreach (var f in Directory.GetFiles(_updateFolder, "Live Scripture *.exe*"))
                if (Version.TryParse(Path.GetFileName(f).Split(' ')[2], out var v) && v <= Mine) File.Delete(f);
        }
        catch (Exception ex) { App.Log(ex); }
    }

    async Task LookForUpdateAsync(bool asked)
    {
        if (_asking || _getUpdate != null) return;
        _asking = true;
        UpdateCheckButton.IsEnabled = false;
        if (asked) UpdateText.Text = "Checking…";
        try
        {
            _newer = await Task.Run(() => UpdateCheck.AskAsync(Mine, CancellationToken.None, _updateHandler));
            _s.LastUpdateCheck = DateTime.UtcNow;
            _s.Save();
            _updateFile = null;
            ShowUpdate(_newer == null ? $"You have version {MyName}, the newest one." : null);
        }
        catch (Exception ex)
        {
            // Offline is normal for this app: only somebody who pressed the button is told.
            if (asked) { App.Log(ex); ShowUpdate($"You have version {MyName}. The app could not check for a newer one: there seems to be no internet connection."); }
        }
        finally { _asking = false; UpdateCheckButton.IsEnabled = true; }
    }

    void ShowUpdate(string? message)
    {
        bool busy = _getUpdate != null;
        UpdateButton.Visibility = _newer != null ? Visibility.Visible : Visibility.Collapsed;
        UpdateLabel.Text = $"Update to {(_newer == null ? "" : UpdateCheck.Name(_newer.Version))}";
        UpdateCheckButton.Visibility = _newer == null ? Visibility.Visible : Visibility.Collapsed;
        UpdateGetButton.Visibility = UpdateNewsButton.Visibility = _newer != null && !busy ? Visibility.Visible : Visibility.Collapsed;
        UpdateProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        UpdateGetText.Text = _updateFile != null ? "Close and install"
            : _newer?.Setup is { } f ? $"Download ({ModelDownload.Gb(f.Size)})" : "Open the download page";
        UpdateText.Text = message ?? (_newer == null ? $"You have version {MyName}."
            : _updateFile != null ? $"Version {UpdateCheck.Name(_newer.Version)} is ready. Your settings, Bibles and sermon notes stay as they are."
            : $"Version {UpdateCheck.Name(_newer.Version)} is out. You have version {MyName}.");
    }

    void UpdateCheck_Click(object sender, RoutedEventArgs e) => _ = LookForUpdateAsync(asked: true);
    void UpdateNews_Click(object sender, RoutedEventArgs e) => OpenPage(_newer?.Page ?? UpdateCheck.Releases);
    void UpdateStop_Click(object sender, RoutedEventArgs e) => _getUpdate?.Cancel();

    /// <summary>The top-bar button: shows the update in Settings.</summary>
    void Update_Click(object sender, RoutedEventArgs e)
    {
        if (!SettingsOpen) Settings_Click(sender, e);
        Dispatcher.BeginInvoke(() => { SettingsScroll.ScrollToEnd(); UpdateGetButton.Focus(); }, DispatcherPriority.Loaded);
    }

    async void UpdateGet_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_newer == null || _getUpdate != null) return;
            if (_newer.Setup is not { } setup) { OpenPage(_newer.Page); return; }
            if (_updateFile == null) await GetUpdateAsync(setup); else await InstallUpdateAsync(setup, _updateFile);
        }
        catch (Exception ex) { App.Log(ex); ShowUpdate("The update did not work: " + ex.Message); }
    }

    async Task GetUpdateAsync(ModelFile setup)
    {
        _getUpdate = new CancellationTokenSource();
        var token = _getUpdate.Token;
        string? message = null;
        UpdateBar.Value = 0; UpdateStatus.Text = "Connecting…";
        ShowUpdate(null);
        var progress = new Progress<DownloadProgress>(p =>
        {
            UpdateBar.Value = p.Total > 0 ? (double)p.Done / p.Total : 0;
            UpdateStatus.Text = p.Checking ? "Checking the file…" : $"{ModelDownload.Gb(p.Done)} of {ModelDownload.Gb(p.Total)}";
        });
        try { _updateFile = await Task.Run(() => ModelDownload.GetAsync(setup, _updateFolder, progress, token, _updateHandler), token); }
        catch (OperationCanceledException) { message = "Stopped. Press Download to carry on from where it stopped."; }
        catch (DownloadProblem ex) { App.Log(ex); message = ex.Message; }
        finally { _getUpdate.Dispose(); _getUpdate = null; }
        ShowUpdate(message);
    }

    /// <summary>True when the app is closing to install.</summary>
    async Task<bool> InstallUpdateAsync(ModelFile setup, string file)
    {
        if (_listening || _onScreen) { ShowUpdate("The app has to close to update. Stop listening and clear the screen first."); return false; }
        UpdateGetButton.IsEnabled = false;
        try
        {
            if (!await Task.Run(() => UpdateCheck.IsIntactAsync(file, setup)))
            {
                try { File.Delete(file); } catch (IOException) { }
                _updateFile = null;
                ShowUpdate("The downloaded file was damaged. Please download it again.");
                return false;
            }
        }
        finally { UpdateGetButton.IsEnabled = true; }
        if (_listening || _onScreen) return false;   // a service began meanwhile
        App.RunAfterExit = file;
        if (!_testMode) Close();
        return true;
    }

    static void OpenPage(string url)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true })?.Dispose(); }
        catch (Exception ex) { App.Log(ex); }
    }
}
