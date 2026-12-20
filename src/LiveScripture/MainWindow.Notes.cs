using System.Diagnostics;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Threading;
using LiveScripture.Core;
using LiveScripture.Speech;
using Microsoft.Win32;

namespace LiveScripture;

/// <summary>Text with references marked \u0001…\u0002, shown with the references in gold.</summary>
public static class Rich
{
    public static readonly DependencyProperty MarkedProperty = DependencyProperty.RegisterAttached("Marked", typeof(string), typeof(Rich), new PropertyMetadata(null, (d, e) =>
    {
        var t = (TextBlock)d;
        t.Inlines.Clear();
        foreach (var part in ((string?)e.NewValue ?? "").Split('\u0001'))
        {
            int end = part.IndexOf('\u0002');
            if (end >= 0) t.Inlines.Add(new Run(part[..end]) { Foreground = Ui.B("Ref") });
            if (end + 1 < part.Length) t.Inlines.Add(new Run(part[(end + 1)..]));
        }
    }));
    public static string? GetMarked(DependencyObject d) => (string?)d.GetValue(MarkedProperty);
    public static void SetMarked(DependencyObject d, string? v) => d.SetValue(MarkedProperty, v);
}

public sealed record NoteBlock(string? Heading, string Marked);

/// <summary>Everything a long service needs besides finding verses: the record of the sermon, the notes made from it,
/// keeping the computer awake and bringing a lost microphone back.</summary>
public partial class MainWindow
{
    // ---------------- The record of the sermon ----------------

    readonly List<string> _raw = new();      // every line of this sermon, kept even when saving is switched off
    DateTime _sermonStart = DateTime.Now;
    int _savedLines;                         // how much of _raw the saved notes already cover

    string? _testFolder;   // test mode writes here, never to Documents
    bool MayWrite => !_testMode || _testFolder != null;

    string Folder(string name) =>
        Path.Combine(_testFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Live Scripture", name);

    /// <summary>Writes the line down at once, so a power cut loses nothing that was already heard.</summary>
    void Record(string line)
    {
        if (_raw.Count == 0) _sermonStart = DateTime.Now;
        _raw.Add(line);
        if (!_s.SaveTranscript || !MayWrite) return;
        try
        {
            if (_transcriptFile == null)
            {
                Directory.CreateDirectory(Folder("Transcripts"));
                _transcriptFile = Free(Path.Combine(Folder("Transcripts"), $"Sermon {_sermonStart:yyyy-MM-dd HHmm}.txt"));
                if (_raw.Count > 1) File.WriteAllLines(_transcriptFile, _raw.Take(_raw.Count - 1));   // saving was switched on part-way
            }
            File.AppendAllText(_transcriptFile, line + Environment.NewLine);
        }
        catch { }
    }

    static string Free(string path)
    {
        for (int i = 1; ; i++)
        {
            var p = i == 1 ? path : Path.Combine(Path.GetDirectoryName(path)!, $"{Path.GetFileNameWithoutExtension(path)} ({i}){Path.GetExtension(path)}");
            if (!File.Exists(p)) return p;
        }
    }

    // ---------------- Saving notes ----------------

    const int WorthKeeping = 120;   // words; a microphone test is not a sermon
    readonly Dictionary<string, (string Path, DateTime Written)> _written = new();

    /// <summary>Saves, replacing the earlier save of the same sermon, but never a file someone has edited or has open in Word.</summary>
    string SaveNotes(SermonNotes n, string extension)
    {
        Directory.CreateDirectory(Folder("Sermon Notes"));
        var key = $"Sermon notes {n.Start:yyyy-MM-dd HHmm}{extension}";
        void Write(string p) { if (extension == ".docx") n.SaveWord(p); else File.WriteAllText(p, n.ToText(), new UTF8Encoding(true)); }
        string? path = null;
        if (_written.TryGetValue(key, out var w) && File.Exists(w.Path) && File.GetLastWriteTimeUtc(w.Path) == w.Written)
        {
            try { using (File.Open(w.Path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { } path = w.Path; }
            catch (IOException) { }
        }
        path ??= Free(Path.Combine(Folder("Sermon Notes"), key));
        Write(path);
        _written[key] = (path, File.GetLastWriteTimeUtc(path));
        return path;
    }

    SermonNotes CurrentNotes() => SermonNotes.Build(_raw, _sermonStart, _lib);

    /// <summary>Saves the Word notes of this sermon if anything was said since the last save. Returns the file.</summary>
    string? SaveNotesNow()
    {
        if (!MayWrite || !_s.SaveTranscript || _raw.Count == _savedLines) return null;
        try
        {
            var n = CurrentNotes();
            if (n.WordCount < WorthKeeping) return null;
            var path = SaveNotes(n, ".docx");
            _savedLines = _raw.Count;
            return path;
        }
        catch (Exception ex) { App.Log(ex); return null; }
    }

    DispatcherTimer? _saveSoon;
    void SaveNotesSoon()
    {
        if (_testMode) return;
        if (_saveSoon == null)
        {
            _saveSoon = new DispatcherTimer { Interval = TimeSpan.FromSeconds(6) };
            _saveSoon.Tick += (_, _) =>
            {
                _saveSoon.Stop();
                if (!_listening && SaveNotesNow() is { } p) StatusText.Text = $"Sermon notes saved: Documents › Live Scripture › Sermon Notes › {Path.GetFileName(p)}";
            };
        }
        _saveSoon.Stop(); _saveSoon.Start();
    }

    // ---------------- The notes panel ----------------

    SermonNotes? _notes;
    bool _earlier;            // looking at an earlier sermon, not this one
    string? _lastFile;

    bool NotesOpen => NotesLayer.Visibility == Visibility.Visible;

    void Notes_Click(object sender, RoutedEventArgs e)
    {
        _earlier = false;
        NotesMessageBar.Visibility = Visibility.Collapsed;
        ShowNotes(CurrentNotes());
        OpenLayer(NotesLayer, NotesPanel, -16);
        NotesCopy.Focus();
    }

    void NotesClose_Click(object sender, RoutedEventArgs e) => CloseNotes();
    void NotesScrim_Click(object sender, MouseButtonEventArgs e) => CloseNotes();
    void CloseNotes() { NotesLayer.Visibility = Visibility.Collapsed; VerseList.Focus(); }

    void ShowNotes(SermonNotes n)
    {
        _notes = n;
        bool any = n.Paragraphs.Count > 0;
        NotesCopy.IsEnabled = NotesWord.IsEnabled = NotesText.IsEnabled = any;
        NotesNew.IsEnabled = _raw.Count > 0;
        var blocks = new List<NoteBlock>();
        if (!any)
        {
            NotesWhen.Text = "Nothing heard yet.";
            blocks.Add(new(null, "Press Start listening and the sermon is written here in paragraphs, with the scriptures written out properly. It is also saved as a Word document when you stop. You can open an earlier sermon with the button above."));
        }
        else
        {
            int minutes = (int)Math.Max(1, Math.Round((n.End - n.Start).TotalMinutes));
            NotesWhen.Text = $"{n.Start:dddd d MMMM yyyy, h:mm} {n.Start.ToString("tt", System.Globalization.CultureInfo.InvariantCulture).ToLowerInvariant()} · {(minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min")} · {n.WordCount:N0} words. Written by the computer, so some words may be misheard.";
            static string List(List<SermonNotes.Mention> l) => string.Join("  ·  ", l.Select(m => $"\u0001{SermonNotes.Written(m.Ref)}\u0002"));
            if (n.Named.Count > 0) blocks.Add(new("Scriptures mentioned", List(n.Named)));
            if (n.Recognised.Count > 0) blocks.Add(new("Read or quoted, please check", List(n.Recognised)));
            blocks.AddRange(n.Paragraphs.Select(p => new NoteBlock(p.Heading, p.Marked)));
        }
        NotesList.ItemsSource = blocks;
        if (blocks.Count > 0) NotesList.ScrollIntoView(blocks[0]);
    }

    /// <summary>The notes on view; for the sermon still going on, made again so the newest words are in.</summary>
    SermonNotes Fresh()
    {
        if (!_earlier) ShowNotes(CurrentNotes());
        return _notes!;
    }

    void Say(string text, string? file = null)
    {
        NotesMessage.Text = text; _lastFile = file;
        NotesShow.Visibility = file == null ? Visibility.Collapsed : Visibility.Visible;
        NotesMessageBar.Visibility = Visibility.Visible;
    }

    void NotesCopy_Click(object sender, RoutedEventArgs e)
    {
        var text = Fresh().ToAiText();
        for (int i = 0; ; i++)   // another program can hold the clipboard for a moment
            try { Clipboard.SetDataObject(text, true); break; }
            catch (Exception) when (i < 5) { Thread.Sleep(60); }
            catch (Exception ex) { App.Log(ex); Say("Windows would not let the app copy just now. Please try again."); return; }
        ShowCopied();
        Say("Copied, with instructions on top. Paste it into any AI assistant (Ctrl+V) to get clean notes and nuggets.");
    }

    DispatcherTimer? _copied;
    /// <summary>The button itself says it worked, for two seconds.</summary>
    void ShowCopied()
    {
        CopyIcon.Text = "\uE73E"; CopyLabel.Text = "Copied";
        if (_copied == null)
        {
            _copied = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _copied.Tick += (_, _) => { _copied.Stop(); CopyIcon.Text = "\uE8C8"; CopyLabel.Text = "Copy for AI"; };
        }
        _copied.Stop(); _copied.Start();
    }

    void NotesWord_Click(object sender, RoutedEventArgs e) => SaveFromPanel(".docx");
    void NotesText_Click(object sender, RoutedEventArgs e) => SaveFromPanel(".txt");

    void SaveFromPanel(string extension)
    {
        try { var path = SaveNotes(Fresh(), extension); Say($"Saved as {Path.GetFileName(path)} in Documents › Live Scripture › Sermon Notes.", path); }
        catch (Exception ex) { App.Log(ex); Say("The file could not be saved: " + ex.Message); }
    }

    void NotesShow_Click(object sender, RoutedEventArgs e)
    {
        if (_lastFile != null) try { Process.Start("explorer.exe", $"/select,\"{_lastFile}\""); } catch { }
    }

    void NotesEarlier_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Title = "Choose an earlier sermon", Filter = "Transcripts|*.txt" };
        if (Directory.Exists(Folder("Transcripts"))) dlg.InitialDirectory = Folder("Transcripts");
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            var n = SermonNotes.FromFile(dlg.FileName, _lib);
            if (n.Paragraphs.Count == 0) { Say("That file is not a transcript from Live Scripture, or nothing was heard in it."); return; }
            _earlier = true;
            NotesMessageBar.Visibility = Visibility.Collapsed;
            ShowNotes(n);
        }
        catch (Exception ex) { App.Log(ex); Say("That file could not be opened: " + ex.Message); }
    }

    void NotesNew_Click(object sender, RoutedEventArgs e)
    {
        bool hadWords = _raw.Count > _savedLines;
        var saved = SaveNotesNow();
        if (hadWords && saved == null && !_testMode && _s.SaveTranscript && CurrentNotes().WordCount >= WorthKeeping) { Say("The notes could not be saved, so nothing was cleared."); return; }
        if (!_s.SaveTranscript && !_testMode && MessageBox.Show(this, "Saving is switched off in Settings, so this sermon will be lost. Start a new one anyway?", "Start a new sermon", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        NewSermon();
        _earlier = false;
        ShowNotes(CurrentNotes());
        Say(saved != null ? "The last sermon is saved. This is a new one." : "Ready for a new sermon.", saved);
    }

    /// <summary>An empty page. Listening, and whatever is on the screen, carry on.</summary>
    void NewSermon()
    {
        _raw.Clear(); _savedLines = 0; _transcriptFile = null;
        _transcript.Clear(); _draft = ""; RenderTranscript();
        _found.Clear(); _history.Clear();
        Tab_Click(HistoryTab.IsChecked == true ? HistoryTab : FoundTab, new RoutedEventArgs());
    }

    // ---------------- Hours at a time ----------------

    string? _micName;
    bool _fixingMic;
    DispatcherTimer? _micWatch;

    void ShowListening()
    {
        ListenText.Text = _listening ? "Stop listening" : "Start listening";
        ListenMark.CornerRadius = new CornerRadius(_listening ? 1.5 : 4);
        ListenButton.Style = (Style)FindResource(_listening ? "Quiet" : "Primary");   // bright only while it is the next thing to do
        KeepAwake();
        if (_micWatch == null) { _micWatch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) }; _micWatch.Tick += (_, _) => WatchMicrophone(); }
        _micWatch.IsEnabled = _listening;
    }

    /// <summary>Windows must not go to sleep or switch the screens off while the app listens or shows a verse.</summary>
    void KeepAwake()
    {
        if (_testMode) return;
        Native.SetThreadExecutionState(_listening || _onScreen
            ? Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED | Native.ES_DISPLAY_REQUIRED
            : Native.ES_CONTINUOUS);
    }

    /// <summary>A pulled cable or a dead wireless pack must not end the transcript: keep trying until the same microphone is back.</summary>
    void WatchMicrophone()
    {
        if (!_listening || _live == null || _live.SinceSound < TimeSpan.FromSeconds(5)) return;
        StatusText.Text = "No sound is arriving from the microphone. Check its cable; listening carries on by itself when it is back.";
        LevelBar.Value = 0;
        var now = LiveTranscriber.Microphones();
        int i = _micName == null ? -1 : now.IndexOf(_micName);
        if (i < 0) return;   // not back yet
        _fixingMic = true;
        try
        {
            MicBox.Items.Clear();
            foreach (var m in now) MicBox.Items.Add(m);
            MicBox.SelectedIndex = i;
            _live.Start(i);
            StatusText.Text = "The microphone is back. Listening.";
        }
        catch (Exception ex) { App.Log(ex); }
        finally { _fixingMic = false; }
    }

    /// <summary>A panel slides in a little way from its edge. It closes at once, and so does everything the keyboard does.</summary>
    void OpenLayer(FrameworkElement layer, FrameworkElement panel, double from)
    {
        layer.Visibility = Visibility.Visible;
        if (_testMode || !SystemParameters.ClientAreaAnimation) return;
        var ease = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut };
        var slide = new System.Windows.Media.TranslateTransform();
        panel.RenderTransform = slide;
        slide.BeginAnimation(System.Windows.Media.TranslateTransform.XProperty, new System.Windows.Media.Animation.DoubleAnimation(from, 0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
        layer.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)) { EasingFunction = ease });
    }

    // ---------------- Fitting small windows ----------------

    void FitToWidth()
    {
        LookLabel.Visibility = ActualWidth < 1160 ? Visibility.Collapsed : Visibility.Visible;
        NotesLabel.Text = ActualWidth < 1300 ? "Notes" : "Sermon notes";
        SelWhy.Visibility = ActualWidth < 1300 ? Visibility.Collapsed : Visibility.Visible;   // the Found list says it too
        MicBox.Width = ActualWidth < 1160 ? 120 : 200;
        // The notes cover the transcript, the finds and the chapter, never the preview, the live picture or the buttons.
        NotesPanel.Width = Math.Max(480, (ActualWidth - 16) * 2.8 / 4.05);
    }
}
