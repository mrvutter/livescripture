using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using LiveScripture.Core;
using LiveScripture.Speech;
using Microsoft.Win32;

namespace LiveScripture;

/// <summary>Colours from the shared theme, for the few things drawn from code.</summary>
static class Ui
{
    public static Brush B(string name) => (Brush)Application.Current.FindResource("B." + name);
    /// <summary>Text coloured by name, kept in step when the app switches between dark and light.</summary>
    public static Run Painted(Run r, string name) { r.SetResourceReference(TextElement.ForegroundProperty, "B." + name); return r; }
}

public sealed class FoundItem
{
    public required Detection Detection { get; init; }
    public required string Time { get; init; }
    public string Title => Detection.Ref.Display;
    public string Tag => Detection.Kind switch
    {
        _ when Detection.Step != 0 => Detection.Step > 0 ? "“Next verse” was said" : "Asked to go back",
        DetectionKind.SaidReference => "Pastor said the reference",
        DetectionKind.SameChapter => "Same chapter, verse mentioned",
        DetectionKind.Quoted => Detection.HeardVersion is { } hv ? $"Pastor read this — closest wording: {hv}" : "Pastor read or quoted this",
        _ => Detection.HeardVersion is { } sv ? $"Sounds like this verse — closest wording: {sv}" : "Sounds like this verse (key words match)",
    };
    /// <summary>Microphone: named aloud. Link: same chapter. Book: read or quoted. Question mark: only sounds like it.</summary>
    public string Glyph => Detection.Kind switch
    {
        DetectionKind.SaidReference => "\uE720",
        DetectionKind.SameChapter => "\uE71B",
        DetectionKind.Quoted => "\uE736",
        _ => "\uE897",
    };
    public Brush TagColor => Detection.Kind switch
    {
        DetectionKind.Quoted => Ui.B("Muted"),
        DetectionKind.SoundsLike => Ui.B("Warn"),
        _ => Ui.B("Text"),
    };
    public string Preview { get; set; } = "";
    /// <summary>A passage that was named is read one verse at a time, so it opens at its first verse. One that was read out
    /// or typed stays whole.</summary>
    public ScriptureRef Opens => Detection.Kind is DetectionKind.SaidReference or DetectionKind.SameChapter ? Detection.Ref with { VerseTo = Detection.Ref.VerseFrom } : Detection.Ref;
    public string Why => Opens == Detection.Ref ? Tag : $"{Detection.Ref.Display}, one verse at a time";
}

/// <summary>One verse that went on the screen during this service.</summary>
public sealed class HistoryItem
{
    public required ScriptureRef Ref { get; init; }
    public required string Version { get; init; }
    public required string Time { get; init; }
    public string Title => $"{Ref.Display}  ({Version})";
    public string Tag => $"Shown at {Time}";
    public string Glyph => "\uE7F4";
    public Brush TagColor => Ui.B("Muted");
    public string Preview { get; init; } = "";
}

/// <summary>One verse in the chapter list. Some versions join verses (GNT, MSG): then From-To covers more than one.</summary>
public sealed class VerseRow : System.ComponentModel.INotifyPropertyChanged
{
    public required int From { get; init; }
    public int To { get; set; }
    public required string Text { get; init; }
    public string Number => To > From ? $"{From}-{To}" : $"{From}";
    bool _live;
    public bool IsLive
    {
        get => _live;
        set { if (_live == value) return; _live = value; PropertyChanged?.Invoke(this, new(nameof(IsLive))); }
    }
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;
}

public partial class MainWindow : Window
{
    readonly Settings _s = Settings.Load();
    BibleLibrary? _lib;
    QuoteMatcher? _quotes;
    KeywordMatcher? _keys;
    ScriptureFinder? _finder;
    Task<SpeechEngine>? _engineTask;   // the one voice-model load: shared by the loading screen and Start listening
    string? _engineTaskPath;
    volatile bool _closed;
    LiveTranscriber? _live;
    bool _listening, _loadingEngine;
    readonly OutputWindow _output = new();
    List<DisplayInfo> _screens = new();
    readonly ObservableCollection<FoundItem> _found = new();
    readonly ObservableCollection<HistoryItem> _history = new();
    readonly StringBuilder _transcript = new();
    string _draft = "";
    ScriptureRef? _sel;            // what the operator is looking at (one verse or a range)
    string _selWhy = "";
    bool _onScreen;
    ScriptureRef? _onAir;          // what is on the projector, kept apart from what the operator is checking
    string _onAirVersion = "";
    string? _selVersion;           // version for the checked passage when the pastor read a different one
    List<VerseRow> _rows = new();  // the chapter on view, in order
    (int Book, int Chapter, string Version) _browsing;
    bool _syncing;                 // true while the code (not the operator) is moving the lists
    bool _hereOnly;                // live in this window only: no second screen is connected
    readonly VersionListener _versions = new();
    DateTime _toldUntil;
    bool _testMode, _testOneScreen;
    string? _transcriptFile;
    bool _ready;

    public MainWindow()
    {
        InitializeComponent();
        Width = Math.Min(Width, SystemParameters.WorkArea.Width); Height = Math.Min(Height, SystemParameters.WorkArea.Height);
        FoundList.ItemsSource = _found;
        HistoryList.ItemsSource = _history;
        SetUpGoTo();
        AppTheme.Changed += OnThemeChanged;
        Closed += (_, _) => AppTheme.Changed -= OnThemeChanged;
        if (BibleLibrary.IgnoreInstalled) _s.BibleFolder = null;   // fresh-install test: ignore any folder this computer's settings name

        foreach (var (abbrev, _) in BibleLibrary.Wanted)
        {
            var b = new ToggleButton { Content = abbrev, Style = (Style)FindResource("Segment"), Tag = abbrev, IsChecked = abbrev == _s.Version };
            b.Click += Version_Click;
            VersionPanel.Children.Add(b);
        }
        SetUpMics();

        foreach (var m in SpeechModel.FindOnThisPc(_s.ModelPath)) ModelBox.Items.Add(m);
        if (ModelBox.Items.Count == 0) ModelBox.Items.Add("(no speech model found — use Browse…)");
        ModelBox.SelectedIndex = 0;
        if (_s.ModelPath != null)
            foreach (var it in ModelBox.Items) if (it is SpeechModel sm && sm.Path == _s.ModelPath) ModelBox.SelectedItem = it;
        RefreshGetModel();

        FullRadio.IsChecked = !_s.LowerThird; LowerRadio.IsChecked = _s.LowerThird;
        TopCheck.IsChecked = _s.KeepOnTop; AutoCheck.IsChecked = _s.AutoLive; SaveCheck.IsChecked = _s.SaveTranscript;
        ShowAppearance();
        SetUpUpdates();
        foreach (var b in Books.All) BookBox.Items.Add(b.Name);
        RefreshScreens();
        ApplyAspect();
        UpdateOnAir();
        UpdateShowButton();
        _ready = true;

        PreviewKeyDown += OnKey;
        WatchHand();
        SizeChanged += (_, _) => FitToWidth();
        Closing += (_, _) => { _getModel?.Cancel(); if (!_testMode) { _s.Save(); SaveNotesNow(); } _live?.Dispose(); _output.Close(); _closed = true; if (_engineTask is { IsCompletedSuccessfully: true } et) et.Result.Dispose(); };
        Loaded += async (_, _) => { await LoadBiblesAsync(); OfferTour(); };
    }

    // ---------------- Bibles ----------------

    async Task LoadBiblesAsync()
    {
        try
        {
            var lib = await Task.Run(() => BibleLibrary.LoadDefault(_s.BibleFolder));
            _lib = lib;
            foreach (ToggleButton b in VersionPanel.Children)
            {
                b.IsEnabled = lib[(string)b.Tag] != null;
                ToolTipService.SetShowOnDisabled(b, true);
                b.ToolTip = b.IsEnabled ? null : $"{b.Tag} is not on this computer yet. Add it in Settings (the gear), under Bibles.";
            }
            if (lib[_s.Version] == null && lib.Versions.Count > 0) SetVersion(lib.Versions[0].Abbrev);
            _finder = new ScriptureFinder(lib, null);
            SyncBrowse();
            if (lib.Versions.Count == 0)
            {
                StatusText.Text = "No Bibles found. Open Settings (the gear) and press Add Bibles.";
                InfoText.Text = "No Bibles found. Press Add Bibles and choose the folder that holds your church's Bible files.";
                return;
            }
            StatusText.Text = $"Bibles ready: {string.Join(", ", lib.Versions.Select(v => v.Abbrev))}. Getting quote recognition ready…";
            // Both searches cover all eight versions at once; they are built side by side (about 4 seconds).
            var quotesTask = Task.Run(() => QuoteMatcher.Build(lib.Versions));
            var keysTask = Task.Run(() => KeywordMatcher.Build(lib.Versions));
            await Task.WhenAll(quotesTask, keysTask);
            _keys = keysTask.Result;
            _quotes = quotesTask.Result;
            _finder = new ScriptureFinder(lib, _quotes, _keys);
            StatusText.Text = _listening ? StatusText.Text : "Ready. Press Start listening when the sermon begins.";
            InfoText.Text = BiblesInfo(lib);
        }
        catch (Exception ex) { App.Log(ex); StatusText.Text = "Could not read the Bibles: " + ex.Message; }
    }

    static string BiblesInfo(BibleLibrary lib)
    {
        var text = $"Ready: {string.Join(", ", lib.Versions.Select(v => v.Abbrev))}. KJV comes with the app. "
            + "Other versions your church has can be added with Add Bibles. They stay on this computer and are never sent anywhere.";
        if (lib.Added.Count > 0) text += $"  Just added: {string.Join(", ", lib.Added)}.";
        if (lib.Problems.Count > 0) text += "  Not loaded: " + string.Join("; ", lib.Problems);
        return text;
    }

    BibleVersion? CurrentBible => _lib?[_s.Version] ?? _lib?.Reference;
    BibleVersion? SelBible => (_selVersion != null ? _lib?[_selVersion] : null) ?? CurrentBible;

    /// <summary>The passage in one version, verse by verse. Some versions join verses (GNT, MSG): then the joined
    /// text is used once and Shown says which verses it covers. Verses is empty if this version doesn't have it.</summary>
    static (List<(int Num, string Text)> Verses, ScriptureRef Shown) Passage(ScriptureRef r, BibleVersion b)
    {
        if (r.WholeChapter) r = r with { VerseFrom = 1, VerseTo = 1 };
        var list = new List<(int, string)>();
        int last = -1;
        for (int v = r.VerseFrom; v <= r.VerseTo; v++)
        {
            var got = b.GetVerseOrJoined(r.Book, r.Chapter, v);
            if (got == null || got.Value.StoredAs == last) continue;
            last = got.Value.StoredAs;
            list.Add((last, got.Value.Text));
        }
        if (list.Count == 0) return (list, r);
        return (list, list[0].Item1 < r.VerseFrom ? r with { VerseFrom = list[0].Item1 } : r);
    }

    static string Plain(List<(int Num, string Text)> verses, bool numbers) =>
        string.Join(" ", verses.Select(v => (numbers && verses.Count > 1 ? v.Num + " " : "") + v.Text));

    static string Preview(ScriptureRef r, BibleVersion b) => Passage(r, b).Verses is { Count: > 0 } vs ? Plain(vs, false) : $"({b.Abbrev} doesn't have this verse)";

    string RefText(ScriptureRef shown, string version) => _s.Style.ShowVersion ? $"{shown.Display} ({version})" : shown.Display;

    // ---------------- Listening ----------------

    async void Listen_Click(object sender, RoutedEventArgs e)
    {
        if (_loadingEngine) return;
        if (!_listening && _openingMic) { StatusText.Text = "Windows is still opening the microphone. Try again in a moment."; return; }
        if (_listening) { StopListening(); return; }
        if (ModelBox.SelectedItem is not SpeechModel model) { StatusText.Text = "No speech model found. Choose one in Settings (the gear, top right)."; return; }
        if (MicBox.SelectedItem is not Mic) { StatusText.Text = "No microphone found."; return; }

        SpeechEngine engine;
        var load = EngineFor(model.Path);
        _loadingEngine = true;
        try
        {
            if (!load.IsCompleted)
            {
                ListenButton.IsEnabled = false;
                ListenText.Text = "Getting ready…";
                StatusText.Text = "Loading the speech model… (10–30 seconds the first time)";
            }
            engine = await load;
        }
        catch (Exception ex)
        {
            App.Log(ex);
            StatusText.Text = ex.Message;
            return;
        }
        finally { _loadingEngine = false; ListenButton.IsEnabled = true; ShowListening(); }

        _live?.Dispose();
        _live = new LiveTranscriber(engine);
        _live.Draft += t => Dispatcher.BeginInvoke(() => OnDraft(t));
        _live.Final += t => Dispatcher.BeginInvoke(() => OnFinal(t));
        _live.Level += l => Dispatcher.BeginInvoke(() => LevelBar.Value = l);
        _live.Problem += p => Dispatcher.BeginInvoke(() => StatusText.Text = "Problem: " + p);
        _live.Timing += (took, len) => Dispatcher.BeginInvoke(() =>
        {
            if (DateTime.UtcNow < _toldUntil) return;
            StatusText.Text = $"Listening — last phrase ({len.TotalSeconds:F0}s of speech) read in {took.TotalSeconds:F1}s"
                + (_live?.FinalsWaiting > 2 ? "  ⚠ falling behind: choose a faster model" : "");
        });
        // Asked again here: the list may have changed while the voice model loaded.
        if (MicBox.SelectedItem is not Mic mic) { StatusText.Text = "No microphone found."; return; }
        _loadingEngine = true; ListenButton.IsEnabled = false; ListenText.Text = "Getting ready…";
        bool open;
        try { open = await OpenMic(mic, starting: true); }
        finally { _loadingEngine = false; ListenButton.IsEnabled = true; ShowListening(); }
        if (!open) return;
        _wantedMic ??= mic;   // unplugged and plugged in again, it is the one to go back to

        _listening = true;
        ShowListening();
        StatusText.Text = $"Listening on {(engine.Backend.Contains("cpu", StringComparison.OrdinalIgnoreCase) ? "the processor" : "the graphics card")}";
    }

    /// <summary>
    /// The voice model for this file, loaded once and shared: the loading screen starts it, and Start listening then
    /// finds it ready. Asking again while it loads waits for the same load; a different file waits for the one in
    /// progress, closes it and loads the new one, so two models are never loading at once.
    /// </summary>
    Task<SpeechEngine> EngineFor(string path)
    {
        if (_engineTask != null && _engineTaskPath == path && !_engineTask.IsFaulted && !_engineTask.IsCanceled) return _engineTask;
        var previous = _engineTask;
        _engineTaskPath = path;
        return _engineTask = SwapEngineAsync(previous, path);
    }

    async Task<SpeechEngine> SwapEngineAsync(Task<SpeechEngine>? previous, string path)
    {
        if (previous != null)
        {
            SpeechEngine? old = null;
            try { old = await previous; } catch { }   // a failed earlier load has nothing to close; its error was already logged
            if (old != null) { _live?.Dispose(); _live = null; old.Dispose(); }
        }
        return await Task.Run(() =>
        {
            var e = SpeechEngine.Load(path);
            if (_closed) { e.Dispose(); throw new OperationCanceledException("The app closed while the voice model was loading."); }
            return e;
        });
    }

    /// <summary>Starts loading the chosen voice model, for the loading screen. Null when there is no model to load.</summary>
    public Task? PrepareVoice() => ModelBox.SelectedItem is SpeechModel m ? EngineFor(m.Path) : null;

    void StopListening()
    {
        if (!_openingMic) _live?.Stop();   // otherwise it is closed as soon as Windows has finished opening it
        _listening = false; _openMic = null;
        LevelBar.Value = 0;
        ShowListening();
        StatusText.Text = "Stopped listening." + (_s.SaveTranscript && _raw.Count > 0 ? " The transcript is saved in Documents › Live Scripture; sermon notes follow in a few seconds." : "");
        SaveNotesSoon();
    }

    void OnDraft(string text)
    {
        _draft = text;
        RenderTranscript();
        if (text.Length == 0) _versions.SentenceOver();
        else if (_versions.OnDraft(text) is { } v) VersionAsked(v, "(still being spoken) " + text);
        if (_finder == null) return;
        if (text.Length == 0) { _finder.SentenceOver(); return; }
        foreach (var d in _finder.OnDraft(text)) AddFound(d, "(still being spoken) " + text);
    }

    void OnFinal(string text)
    {
        _draft = "";
        _transcript.Append(text).Append(' ');
        // The window keeps the last few minutes; the whole sermon is in _raw and in the file.
        if (_transcript.Length > 9000) { _transcript.Remove(0, _transcript.Length - 6000); _transcript.Insert(0, '…'); }
        Record($"[{DateTime.Now:HH:mm:ss}] {text}");
        RenderTranscript();
        if (!_listening) SaveNotesSoon();   // the last sentence arrives a moment after STOP
        // Before the verses: "John three sixteen in the NIV" goes up in the NIV at once.
        if (_versions.OnFinal(text) is { } v) VersionAsked(v, text);
        if (_finder == null) return;
        foreach (var d in _finder.OnFinal(text)) AddFound(d, text);
    }

    /// <summary>The pastor named a Bible version. The church stays in it until another is named or picked. With Auto-live off
    /// only the preview changes: what is on the screen waits for the operator, as verses do.</summary>
    void VersionAsked(string abbrev, string heard)
    {
        if (_lib == null) return;
        if (_lib[abbrev] == null)
        {
            Record($"            -- {abbrev} was asked for, but it is not on this computer   from: \"{heard}\"");
            Tell($"The pastor asked for {abbrev}. It is not on this computer: Settings, Add Bibles.");
            return;
        }
        bool toScreen = _s.AutoLive;
        if (_s.Version == abbrev && SelBible?.Abbrev == abbrev && (!toScreen || !_onScreen || _onAirVersion == abbrev)) return;
        Record($"            -- VERSION: {abbrev}   from: \"{heard}\"");
        Tell($"Changed to {abbrev}: the pastor asked for it." + (toScreen || !_onScreen ? "" : " Press SHOW to put it on the screen."));
        SetVersion(abbrev, toScreen);
    }

    /// <summary>A message the operator should have time to read: the "last phrase" line leaves it alone for a few seconds.</summary>
    void Tell(string message) { StatusText.Text = message; _toldUntil = DateTime.UtcNow.AddSeconds(6); }

    void RenderTranscript()
    {
        TranscriptText.Inlines.Clear();
        TranscriptEmpty.Visibility = _transcript.Length == 0 && _draft.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        TranscriptText.Inlines.Add(new Run(_transcript.ToString()));
        if (_draft.Length > 0) TranscriptText.Inlines.Add(Ui.Painted(new Run(_draft) { FontStyle = FontStyles.Italic }, "Muted"));
        TranscriptScroll.ScrollToEnd();
    }

    void AddFound(Detection d, string heard = "")
    {
        _byVoice = true;
        try { AddCard(d, heard); } finally { _byVoice = false; }
    }

    void AddCard(Detection d, string heard)
    {
        var item = new FoundItem { Detection = d, Time = DateTime.Now.ToString("h:mm") };
        if (CurrentBible is { } b) item.Preview = Preview(d.Ref, b);
        // Named again: the card moves to the top instead of appearing twice.
        if (d.GoesLive && _found.FirstOrDefault(f => f.Detection.Ref == d.Ref) is { } old) _found.Remove(old);
        _found.Insert(0, item);
        if (_found.Count > 300) _found.RemoveAt(_found.Count - 1);
        FoundEmpty.Visibility = Visibility.Collapsed;
        Record($"            >> {d.Ref.Display} ({item.Tag.ToLowerInvariant()})" + (heard.Length > 0 ? $"   from: \"{heard}\"" : ""));
        // "Next verse" moves what is on the screen: taken down by the operator, it stays down. If the operator has just
        // moved the same way by hand, they heard it too: moving again would skip a verse.
        if (d.Step != 0 && (!_onScreen && _s.AutoLive || d.Step == _steppedDir && DateTime.UtcNow - _steppedAt < TimeSpan.FromSeconds(4)))
        {
            SetPlace();
            return;
        }
        if (_s.AutoLive && d.GoesLive) { GoLive(item); return; }
        // Follow the sermon: preview the newest find unless the operator is in the middle of something.
        if (!_onScreen && !HandBusy) FoundList.SelectedItem = item;
    }

    /// <summary>The pastor named a verse: put it on the screen without waiting for a click.</summary>
    void GoLive(FoundItem item)
    {
        FoundList.SelectedItem = item;   // previews it too, so the arrows carry on from here (a passage: its first verse)
        // With one screen the verse would cover this window, so it goes live in here only (unless SHOW already put it up).
        _hereOnly = ScreenIsOperators() && !(_onScreen && !_hereOnly);
        ShowSelected();
    }

    /// <summary>True when verses would cover the operator's own (only) screen. Looks again first: the projector may have
    /// been plugged in after the app was opened.</summary>
    bool ScreenIsOperators()
    {
        if (_testMode) return _testOneScreen;
        if (_screens.Count < 2)
        {
            _ready = false; RefreshScreens(); _ready = true;
            if (_screens.Count >= 2) ApplyAspect();
        }
        return _screens.Count < 2;
    }

    // ---------------- Selection and the screen ----------------

    void Found_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || FoundList.SelectedItem is not FoundItem f) return;
        Deselect(HistoryList); Deselect(ResultsList);
        // A read-aloud verse opens in the version whose wording the pastor used (if one stood out).
        _selVersion = f.Detection.HeardVersion is { } hv && _lib?[hv] != null ? hv : null;
        Select(f.Opens, f.Why);
    }

    void Found_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (!OnItem(sender, e)) return;
        if (_firstClick is FoundItem f && _found.Contains(f)) FoundList.SelectedItem = f;   // a new card may have pushed the rows down in between
        if (FoundList.SelectedItem is FoundItem) ShowByHand();
    }

    void History_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || HistoryList.SelectedItem is not HistoryItem h) return;
        Deselect(FoundList); Deselect(ResultsList);
        _selVersion = _lib?[h.Version] != null ? h.Version : null;
        Select(h.Ref, $"Shown earlier, at {h.Time}");
    }

    void History_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (!OnItem(sender, e)) return;
        if (_firstClick is HistoryItem h && _history.Contains(h)) HistoryList.SelectedItem = h;
        if (HistoryList.SelectedItem is HistoryItem) ShowByHand();
    }

    /// <summary>The button that appears on a row under the mouse: preview it and put it up in one click.</summary>
    void RowShow_Click(object sender, RoutedEventArgs e)
    {
        switch (((FrameworkElement)sender).DataContext)
        {
            case FoundItem f: FoundList.SelectedItem = f; break;
            case HistoryItem h: HistoryList.SelectedItem = h; break;
            case VerseRow v: ByHand(() => VerseList.SelectedItem = v); break;
            case ResultItem r: ResultsList.SelectedItem = r; ShowByHand(); FocusResult(); return;
            default: return;
        }
        ShowByHand();
        VerseList.Focus();
    }

    /// <summary>Double-clicks on the scroll bar or empty space must never put something on the screen.</summary>
    static bool OnItem(object list, MouseButtonEventArgs e) =>
        e.ChangedButton == MouseButton.Left && e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement((ItemsControl)list, d) is ListBoxItem;

    /// <summary>Takes the highlight off a card once the preview has moved on, so clicking that card again brings it back.</summary>
    void Deselect(ListBox list) { bool was = _syncing; _syncing = true; list.SelectedIndex = -1; _syncing = was; }
    void DeselectCards() { Deselect(FoundList); Deselect(HistoryList); Deselect(ResultsList); }

    // ---------------- The chapter in order ----------------

    /// <summary>Makes the chapter list match the preview: same chapter and version, previewed verses ringed, live ones red.</summary>
    void SyncBrowse()
    {
        var b = SelBible;
        if (b == null) return;
        int book = _sel?.Book ?? 1, ch = _sel?.Chapter ?? 1;
        bool was = _syncing; _syncing = true;
        try
        {
            if (_browsing != (book, ch, b.Abbrev))
            {
                var reference = _lib!.Reference ?? b;
                if (_browsing.Book != book || ChapterBox.Items.Count == 0)
                {
                    if (_typing != BookBox) BookBox.SelectedIndex = book - 1;
                    ChapterBox.Items.Clear();
                    for (int c = 1; c <= reference.ChapterCount(book); c++) ChapterBox.Items.Add(c);
                }
                if (_typing != ChapterBox) ChapterBox.SelectedIndex = ch - 1;
                _browsing = (book, ch, b.Abbrev);
                _rows = new List<VerseRow>();
                int n = Math.Max(reference.VerseCountIn(book, ch), b.VerseCountIn(book, ch));
                for (int v = 1; v <= n; v++)
                {
                    if (b.GetVerseOrJoined(book, ch, v) is not { } got) continue;
                    if (got.StoredAs < v && _rows.Count > 0 && _rows[^1].From == got.StoredAs) _rows[^1].To = v;
                    else _rows.Add(new VerseRow { From = v, To = v, Text = got.Text });
                }
                bool hadKeys = VerseList.IsKeyboardFocusWithin;
                VerseList.ItemsSource = _rows;
                RefillVerseBox();
                if (hadKeys) VerseList.Focus();
            }
            bool liveHere = _onScreen && _onAir is { } a && a.Book == book && a.Chapter == ch;
            foreach (var r in _rows) r.IsLive = liveHere && r.To >= _onAir!.VerseFrom && r.From <= _onAir.VerseTo;

            var want = _sel == null ? new List<VerseRow>() : _rows.Where(r => r.To >= _sel.VerseFrom && r.From <= _sel.VerseTo).ToList();
            if (!want.SequenceEqual(VerseList.SelectedItems.Cast<VerseRow>().OrderBy(r => r.From)))
            {
                VerseList.UnselectAll();
                foreach (var r in want) VerseList.SelectedItems.Add(r);
            }
            if (want.Count > 0) KeepInSight(_rows.IndexOf(want[0]));
        }
        finally { _syncing = was; }
        ShowGoToTexts();
    }

    void Verse_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || VerseList.SelectedItems.Count == 0) return;
        var rows = VerseList.SelectedItems.Cast<VerseRow>().ToList();
        DeselectCards();
        ByHand(() => Select(new ScriptureRef(_browsing.Book, _browsing.Chapter, rows.Min(r => r.From), rows.Max(r => r.To)), ""));
    }

    void Verse_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (!OnItem(sender, e)) return;
        // The verse meant is the one under the FIRST click, whatever has happened to the list since.
        if (_firstClick is ScriptureRef r && _sel != r) { DeselectCards(); _selVersion = _firstClickVersion; ByHand(() => Select(r, "")); }
        ShowByHand();
    }

    void Book_Changed(object sender, SelectionChangedEventArgs e) { if (!_syncing && _typing != BookBox && BookBox.SelectedIndex >= 0) Browse(BookBox.SelectedIndex + 1, 1); }
    void Chapter_Changed(object sender, SelectionChangedEventArgs e) { if (!_syncing && _typing != ChapterBox && ChapterBox.SelectedIndex >= 0) Browse(_browsing.Book, ChapterBox.SelectedIndex + 1); }

    void Browse(int book, int chapter)
    {
        if (_lib == null) return;
        OpenResults(false);   // choosing a book or chapter brings the chapter back
        DeselectCards();
        Select(new ScriptureRef(book, chapter, 1, 1), "");
    }

    /// <summary>After choosing a book or chapter, the arrow keys go back to moving through verses.</summary>
    void Browse_Closed(object? sender, EventArgs e) => VerseList.Focus();

    void Tab_Click(object sender, RoutedEventArgs e)
    {
        bool history = sender == HistoryTab;
        FoundTab.IsChecked = !history; HistoryTab.IsChecked = history;
        FoundList.Visibility = history ? Visibility.Collapsed : Visibility.Visible;
        HistoryList.Visibility = history ? Visibility.Visible : Visibility.Collapsed;
        FoundEmpty.Visibility = !history && _found.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        HistoryEmpty.Visibility = history && _history.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    void Select(ScriptureRef r, string why)
    {
        ++_searchGen;   // something was picked: a word search still running must not take the preview over afterwards
        _sel = r.WholeChapter ? r with { VerseFrom = 1, VerseTo = 1 } : r;
        _selWhy = r.WholeChapter ? why + " — chapter only, starting at verse 1" : why;
        RenderSelected();
    }

    /// <summary>Draws the preview exactly as the screen would show it.</summary>
    void RenderSelected()
    {
        var b = SelBible;
        // The lit button is the version being looked at, also when a verse opened in the one the pastor was reading.
        foreach (ToggleButton t in VersionPanel.Children) t.IsChecked = (string)t.Tag == (b?.Abbrev ?? _s.Version);
        SyncBrowse();
        if (_sel == null || b == null) { UpdateShowButton(); return; }
        var p = Passage(_sel, b);
        SelRef.Text = $"{p.Shown.Display}  ({b.Abbrev})";
        string note = _selVersion != null && _selVersion != _s.Version ? $" — shown in {b.Abbrev}" : "";
        if (p.Verses.Count == 0)
        {
            PreviewSlide.ShowNothing();
            SelWhy.Text = _selWhy + $" — {b.Abbrev} doesn't have this verse. Pick another version above.";
        }
        else
        {
            PreviewSlide.Show(_s.Style, _s.LowerThird, RefText(p.Shown, b.Abbrev), p.Verses);
            PreviewSlide.UpdateLayout();
            SelWhy.Text = _selWhy + note + (PreviewSlide.TooLong ? "  ⚠ Too long to fit well — show fewer verses at a time." : "");
        }
        UpdateShowButton();
    }

    bool SelectedIsOnAir => _onScreen && !_hereOnly && _onAir != null && _onAir == _sel && _onAirVersion == SelBible?.Abbrev;

    /// <summary>SHOW is lit when there is something new to show; HIDE when something is on the screen.</summary>
    void UpdateShowButton()
    {
        ShowButton.IsEnabled = !SelectedIsOnAir && _sel != null && SelBible is { } b && Passage(_sel, b).Verses.Count > 0;
        ClearButton.IsEnabled = _onScreen;
    }

    // After a click the keys carry on from the verse list, so the arrows and Enter keep working.
    void Show_Click(object sender, RoutedEventArgs e) { ShowByHand(); KeysBack(); }

    void ToggleShow() { if (SelectedIsOnAir) ClearScreen(); else ShowByHand(); }

    /// <summary>The operator asked for it: it goes on the chosen screen, even if that is the only one.</summary>
    void ShowByHand() { _hereOnly = false; ShowSelected(); }

    /// <summary>Puts the passage being previewed on the projector and adds it to the history.</summary>
    void ShowSelected()
    {
        var b = SelBible;
        if (_sel == null || b == null || Passage(_sel, b).Verses.Count == 0) return;
        _onAir = _sel;
        _onAirVersion = b.Abbrev;
        SetPlace();
        RenderOnAir();
        if (!_onScreen) return;
        var last = _history.FirstOrDefault();
        if (last == null || last.Ref != _onAir || last.Version != _onAirVersion)
        {
            _history.Insert(0, new HistoryItem { Ref = _onAir, Version = _onAirVersion, Time = DateTime.Now.ToString("h:mm"), Preview = Preview(_onAir, b) });
            HistoryEmpty.Visibility = Visibility.Collapsed;
            Record($"            ** SHOWN {(_hereOnly ? "IN THE APP ONLY (no second screen)" : "ON SCREEN")}: {_onAir.Display} ({_onAirVersion})");
        }
    }

    /// <summary>"Now verse seventeen" and "next verse" count from what is on the screen, not from whatever the operator is looking through.</summary>
    void SetPlace() { if (_onAir != null) _finder?.SetContext(_onAir with { VerseTo = LastVerse(_onAir, _lib?[_onAirVersion]) }); }

    /// <summary>Some versions join verses ("1-2"): the last verse the text really covers, so the next one is not the same text again.</summary>
    static int LastVerse(ScriptureRef r, BibleVersion? b)
    {
        int v = r.VerseTo;
        if (b?.GetVerseOrJoined(r.Book, r.Chapter, v) is not { } here) return v;
        while (b.GetVerseOrJoined(r.Book, r.Chapter, v + 1) is { } next && next.StoredAs == here.StoredAs) v++;
        return v;
    }

    /// <summary>Draws what is on air (never the passage merely being previewed). Used again when the look,
    /// screen or version changes, so those never swap in a different verse.</summary>
    void RenderOnAir()
    {
        var b = _lib?[_onAirVersion];
        if (_onAir == null || b == null) return;
        var p = Passage(_onAir, b);
        if (p.Verses.Count == 0) { StatusText.Text = $"{b.Abbrev} doesn't have {_onAir.Display}; the screen was left as it was."; return; }
        var reference = RefText(p.Shown, b.Abbrev);
        if (!_testMode && !_hereOnly)   // the test never touches the projector
        {
            if (ScreenBox.SelectedItem is not DisplayInfo screen) { StatusText.Text = "No screen chosen for verses (Settings)."; return; }
            _output.KeepOnTop = _s.KeepOnTop;
            _output.SetTarget(screen.Bounds);
            _output.ShowSlide(_s.Style, _s.LowerThird, reference, p.Verses);
            _output.ShowOutput();
        }
        LiveSlide.Show(_s.Style, _s.LowerThird, reference, p.Verses);
        LiveSlide.Visibility = Visibility.Visible;
        _onScreen = true;
        UpdateOnAir();
        UpdateShowButton();
    }

    void Clear_Click(object sender, RoutedEventArgs e) { ClearScreen(); VerseList.Focus(); }

    void ClearScreen()
    {
        _output.HideOutput();
        _onScreen = false; _hereOnly = false;
        LiveSlide.Visibility = Visibility.Hidden;
        UpdateOnAir();
        UpdateShowButton();
    }

    void UpdateOnAir()
    {
        if (_onScreen && _onAir != null)
        {
            OnAirText.Text = $"{(_hereOnly ? "Live here only" : "On screen")}: {_onAir.Display} ({_onAirVersion})";
            LiveHead.Text = _hereOnly ? "Live here only" : "Live";
            OnAirBadge.SetResourceReference(Border.BackgroundProperty, "B.LiveSoft");
            OnAirDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.Stop"); OnAirText.SetResourceReference(TextBlock.ForegroundProperty, "B.LiveText");
            LiveRef.Text = $"{_onAir.Display}  ({_onAirVersion})";
            LiveRef.SetResourceReference(TextBlock.ForegroundProperty, "B.LiveText"); LiveFrame.SetResourceReference(Border.BorderBrushProperty, "B.Stop");
        }
        else
        {
            OnAirText.Text = "Nothing on the screen";
            OnAirBadge.Background = Brushes.Transparent;
            OnAirDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "B.LineStrong"); OnAirText.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
            LiveHead.Text = "Live";
            LiveRef.Text = "Nothing on the screen";
            LiveRef.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
            LiveFrame.SetResourceReference(Border.BorderBrushProperty, "B.LineStrong");
        }
        KeepAwake();
        SyncBrowse();
    }

    void Style_Click(object sender, RoutedEventArgs e)
    {
        var size = ScreenSize();
        var w = new StyleWindow(this, _s, size, () =>
        {
            // Preview what is selected; if nothing is, the example verse.
            if (_sel != null && SelBible is { } b && Passage(_sel, b) is { Verses.Count: > 0 } p) return (RefText(p.Shown, b.Abbrev), p.Verses);
            var bible = CurrentBible;
            var sample = new ScriptureRef(23, 53, 5, 5);
            if (bible != null && Passage(sample, bible) is { Verses.Count: > 0 } q) return (RefText(q.Shown, bible.Abbrev), q.Verses);
            return ("Isaiah 53:5", new List<(int, string)> { (5, "But He was wounded for our transgressions, He was bruised for our iniquities.") });
        }, () =>
        {
            _ready = false; FullRadio.IsChecked = !_s.LowerThird; LowerRadio.IsChecked = _s.LowerThird; _ready = true;
            RenderSelected();
            if (_onScreen) RenderOnAir();
        });
        w.ShowDialog();
    }

    Size ScreenSize() => ScreenBox.SelectedItem is DisplayInfo d && d.Bounds.Width > 0 ? new Size(d.Bounds.Width, d.Bounds.Height) : new Size(1920, 1080);

    void ApplyAspect()
    {
        var sz = ScreenSize();
        PreviewSlide.SetAspect(sz.Width, sz.Height);
        LiveSlide.SetAspect(sz.Width, sz.Height);
    }

    void Prev_Click(object sender, RoutedEventArgs e) { Step(-1); KeysBack(); }
    void Next_Click(object sender, RoutedEventArgs e) { Step(+1); KeysBack(); }
    /// <summary>After a button, the keys go back to the list being worked: the search results or the chapter.</summary>
    void KeysBack() { if (ResultsOpen) FocusResult(); else VerseList.Focus(); }

    /// <summary>Moves one verse on (pastors usually read straight through), crossing into the next chapter if needed.
    /// If the passage being stepped is the one on the screen, the screen follows.</summary>
    void Step(int dir)
    {
        var b = _lib?.Reference;
        if (_sel == null || b == null) return;
        if (StepResults(dir)) return;   // moving through search results: the preview only, never the screen
        bool wasOnAir = _onScreen && _onAir == _sel;
        int book = _sel.Book, ch = _sel.Chapter, v = dir > 0 ? LastVerse(_sel, SelBible) + 1 : _sel.VerseFrom - 1;
        if (v > b.VerseCountIn(book, ch)) { if (ch < b.ChapterCount(book)) { ch++; v = 1; } else return; }
        if (v < 1) { if (ch > 1) { ch--; v = b.VerseCountIn(book, ch); } else return; }
        _sel = new ScriptureRef(book, ch, v, v);
        _selWhy = "";
        DeselectCards();
        RenderSelected();
        if (wasOnAir) { _steppedDir = dir; _steppedAt = DateTime.UtcNow; ShowSelected(); }
    }

    void Version_Click(object sender, RoutedEventArgs e) => SetVersion((string)((ToggleButton)sender).Tag);

    void SetVersion(string abbrev, bool toScreen = true)
    {
        _s.Version = abbrev;
        _selVersion = null;
        if (CurrentBible is { } bible)
        {
            foreach (var f in _found) f.Preview = Preview(f.Detection.Ref, bible);
            FoundList.Items.Refresh();
        }
        RenderSelected();
        // search again in this version (also when the first search is still running), keeping the verse being previewed
        if ((ResultsOpen || _searching) && SearchBox.Text.Trim() is { Length: > 0 } q) StartWordSearch(q, focusList: false, keep: _sel);
        // Changing version on purpose also changes the version of what is on the screen (same verse).
        // A few versions leave a verse out (Acts 8:37 in the NIV): then the screen keeps the text and the name it had.
        if (toScreen && _onScreen && _onAir != null && _lib?[abbrev] is { } to)
        {
            if (Passage(_onAir, to).Verses.Count > 0) { _onAirVersion = abbrev; RenderOnAir(); }
            else Tell($"{abbrev} doesn't have {_onAir.Display}, so the screen stays in {_onAirVersion}.");
        }
        if (!_testMode) _s.Save();
    }

    // ---------------- Typed search ----------------

    void Search_KeyDown(object sender, KeyEventArgs e) { if (e.Key == Key.Enter) { if (!e.IsRepeat) Find(); e.Handled = true; } }   // a held Enter searches once
    void Search_Changed(object sender, TextChangedEventArgs e)
    {
        SearchClear.Visibility = SearchBox.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (SearchBox.Text.Length == 0) OpenResults(false);   // clearing the search brings the chapter back, and stops one still running
    }
    void SearchClear_Click(object sender, RoutedEventArgs e) { SearchBox.Clear(); FindNote.Text = ""; SearchBox.Focus(); }

    void Find() => _ = FindAsync();

    // ---------------- Keys ----------------

    /// <summary>The usual presenter keys: Down/Page Down = next verse, Up/Page Up = previous, Enter = show/hide, Esc = hide.</summary>
    void OnKey(object sender, KeyEventArgs e)
    {
        if (TourOpen) { TourKey(e); return; }
        if (NotesOpen) { if (e.Key == Key.Escape) { CloseNotes(); e.Handled = true; } return; }   // and to the notes
        if (SettingsOpen)   // keys belong to the settings while they are open
        {
            if (e.Key == Key.Escape && Keyboard.FocusedElement is not ComboBoxItem) { SettingsLayer.Visibility = Visibility.Collapsed; VerseList.Focus(); e.Handled = true; }
            return;
        }
        if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { SearchBox.Focus(); SearchBox.SelectAll(); e.Handled = true; return; }
        if (Keyboard.FocusedElement is ComboBoxItem) return;   // a list is open: Esc closes it, the arrows move in it
        if (Keyboard.FocusedElement is TextBox or ComboBox)
        {
            if (e.Key != Key.Escape) return;
            if (SearchBox.IsKeyboardFocused && SearchBox.Text.Length > 0) { SearchBox.Clear(); FindNote.Text = ""; }   // Esc in the search box clears it
            else if (new[] { BookBox, ChapterBox, VerseBox }.FirstOrDefault(c => c.IsDropDownOpen) is { } open) open.IsDropDownOpen = false;
            else if (BookSuggest.IsOpen) CloseSuggestions();   // the matching books: Esc closes the list, the screen stays
            else ClearScreen();
            e.Handled = true;
            return;
        }
        switch (e.Key)
        {
            case Key.Escape: ClearScreen(); e.Handled = true; break;
            case Key.Enter: if (!e.IsRepeat) ToggleShow(); e.Handled = true; break;   // a held key must not flash it on and off
            case Key.Space: ShowByHand(); e.Handled = true; break;
            case Key.Up: case Key.PageUp: case Key.Left: Step(-1); e.Handled = true; break;
            case Key.Down: case Key.PageDown: case Key.Right: Step(+1); e.Handled = true; break;
        }
    }

    // ---------------- Settings ----------------

    bool SettingsOpen => SettingsLayer.Visibility == Visibility.Visible;
    void Settings_Click(object sender, RoutedEventArgs e)
    {
        if (SettingsOpen) { SettingsLayer.Visibility = Visibility.Collapsed; VerseList.Focus(); }
        else { OpenLayer(SettingsLayer, SettingsPanel, 16); ScreenBox.Focus(); }
    }
    void Scrim_Click(object sender, MouseButtonEventArgs e) { SettingsLayer.Visibility = Visibility.Collapsed; VerseList.Focus(); }

    async void BibleFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog { Title = "Choose the folder that holds your Bible files" };
        if (dlg.ShowDialog(this) != true) return;
        if (!BibleLibrary.FolderHasBibles(dlg.FolderName)) { InfoText.Text = "That folder has no Bible files Live Scripture can read. Choose the folder your Bible files are in."; return; }
        await UseBibleFolderAsync(dlg.FolderName);
        if (_lib != null && _lib.Added.Count == 0 && _lib.Problems.Count == 0)
            InfoText.Text = BiblesInfo(_lib) + "  Nothing new in that folder: those versions were already here.";
        _s.Save();
    }

    async Task UseBibleFolderAsync(string? folder)
    {
        _s.BibleFolder = folder;
        _browsing = default;
        await LoadBiblesAsync();
        RenderSelected();
    }

    void RefreshScreens()
    {
        _screens = DisplayInfo.GetAll();
        ScreenBox.Items.Clear();
        foreach (var d in _screens) ScreenBox.Items.Add(d);
        var pick = _screens.FirstOrDefault(d => d.DeviceName == _s.OutputDevice)
                   ?? _screens.FirstOrDefault(d => !d.IsPrimary) ?? _screens.FirstOrDefault();
        ScreenBox.SelectedItem = pick;
    }

    void Screen_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || ScreenBox.SelectedItem is not DisplayInfo d) return;
        _s.OutputDevice = d.DeviceName; _s.Save();
        ApplyAspect();
        RenderSelected();
        if (_onScreen) RenderOnAir();
    }

    void Model_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || ModelBox.SelectedItem is not SpeechModel m) return;
        _s.ModelPath = m.Path; _s.Save();
        if (_listening) StatusText.Text = "New speech model will be used next time you press Start listening.";
    }

    void BrowseModel_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog { Filter = "Speech model (*.gguf)|*.gguf", Title = "Choose a speech model file" };
        if (dlg.ShowDialog(this) != true) return;
        var m = SpeechModel.Describe(dlg.FileName, chosen: true)!;
        ModelBox.Items.Insert(0, m);
        ModelBox.SelectedItem = m;
    }

    void Layout_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _s.LowerThird = LowerRadio.IsChecked == true; _s.Save();
        RenderSelected();
        if (_onScreen) RenderOnAir();
    }

    void Options_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        _s.KeepOnTop = TopCheck.IsChecked == true;
        _s.AutoLive = AutoCheck.IsChecked == true;
        _s.SaveTranscript = SaveCheck.IsChecked == true;
        _s.LookForUpdates = UpdateCheckBox.IsChecked == true;
        _s.Save();
        if (_onScreen) RenderOnAir();
    }

    /// <summary>Dark, Light or Match Windows: applied at once and remembered.</summary>
    void Appearance_Click(object sender, RoutedEventArgs e)
    {
        _s.Appearance = (string)((FrameworkElement)sender).Tag;
        ShowAppearance();
        AppTheme.Apply(_s.Appearance);
        if (!_testMode) _s.Save();
    }
    /// <summary>The found and shown lists colour their icons by code: draw them again in the new colours.</summary>
    void OnThemeChanged() { FoundList.Items.Refresh(); HistoryList.Items.Refresh(); }
    void ShowAppearance() { foreach (ToggleButton b in AppearancePanel.Children) b.IsChecked = (string)b.Tag == _s.Appearance; }

    // ---------------- Test mode: renders pictures off-screen, no speech engine, nothing on any display ----------------

    /// <summary>What someone sees on a new install (KJV only), then after Add Bibles, then after a restart.</summary>
    async Task FreshInstallChecksAsync(string dir)
    {
        var log = new List<string>();
        void Is(string what, object got, object want) => log.Add($"{(Equals(got, want) ? "PASS" : "FAIL")}  {what}: {got}" + (Equals(got, want) ? "" : $" (expected {want})"));
        Directory.CreateDirectory(dir);
        string Enabled() => string.Join(",", VersionPanel.Children.OfType<ToggleButton>().Where(b => b.IsEnabled).Select(b => (string)b.Tag));
        Is("new install: versions that can be pressed", Enabled(), "KJV");
        Is("new install: ready, not 'no Bibles'", StatusText.Text.StartsWith("No Bibles"), false);
        Is("Bibles text names no file type", InfoText.Text.Contains(".ewb") || InfoText.Text.Contains(".lsb"), false);
        SearchBox.Text = "jn 3 16"; Find();
        Is("KJV opens John 3:16", $"{SelBible?.Abbrev} {CurrentBible?.GetVerse(43, 3, 16)?.StartsWith("For God so loved")} {FindNote.Text.StartsWith("Enter shows it")} {VerseList.Items.Count > 0}", "KJV True True True");
        SearchBox.Text = "";
        SettingsLayer.Visibility = Visibility.Visible; await Task.Delay(300);
        Save(this, Path.Combine(dir, "new-install.png"));
        SettingsLayer.Visibility = Visibility.Collapsed;

        var folder = BibleLibrary.CandidateFolders().FirstOrDefault(Directory.Exists);
        if (folder == null) { log.Add("SKIP  no church Bible folder on this computer to add from"); File.WriteAllLines(Path.Combine(dir, "new-install-checks.txt"), log); return; }
        Is("folder is recognised", BibleLibrary.FolderHasBibles(folder), true);
        await UseBibleFolderAsync(folder);
        Is("after Add Bibles: versions that can be pressed", VersionPanel.Children.OfType<ToggleButton>().Count(b => b.IsEnabled), 8);
        Is("after Add Bibles: versions added", _lib?.Added.Count ?? -1, 7);
        var store = BibleLibrary.StoreFolder;
        Is("added versions kept in Live Scripture's own format", store != null && Directory.Exists(store) ? Directory.GetFiles(store, "*" + BibleVersion.Extension).Length : 0, 7);
        _s.BibleFolder = null;       // like a restart without the folder: the kept copies must be enough
        await UseBibleFolderAsync(null);
        Is("after restart: versions that can be pressed", VersionPanel.Children.OfType<ToggleButton>().Count(b => b.IsEnabled), 8);
        Is("after restart: nothing converted again", _lib?.Added.Count ?? -1, 0);
        Is("version buttons in all", VersionPanel.Children.Count, 8);
        File.WriteAllLines(Path.Combine(dir, "new-install-checks.txt"), log);
    }

    public async Task DemoSnapshotAsync(string dir)
    {
        while (_quotes == null && !StatusText.Text.StartsWith("No Bibles") && !StatusText.Text.StartsWith("Could not")) await Task.Delay(200);
        _testMode = true;
        _s.SaveTranscript = false;
        if (BibleLibrary.IgnoreInstalled) await FreshInstallChecksAsync(dir);
        foreach (var line in new[]
        {
            "Good morning church. Today we are talking about the love of God.",
            "Turn with me to John chapter three verse sixteen.",
            "For God so loved the world that he gave his only begotten Son.",
            "And Paul reminds us in Romans eight twenty eight that all things work together for good.",
            "Now drop down to verse thirty one. If God be for us, who can be against us?",
            "Trust in the Lord with all your heart and lean not on your own understanding.",
        }) OnFinal(line);
        OnDraft("and the psalmist says in Psalm twenty three");
        FoundList.SelectedIndex = 0;   // the newest card: a verse read aloud
        await Task.Delay(300);
        Directory.CreateDirectory(dir);
        Save(this, Path.Combine(dir, "operator.png"));
        File.WriteAllText(Path.Combine(dir, "live.txt"), string.Join(Environment.NewLine, _history.Reverse().Select(h => h.Title)));
        static IEnumerable<T> All<T>(DependencyObject d) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
            {
                var c = VisualTreeHelper.GetChild(d, i);
                if (c is T t) yield return t;
                foreach (var x in All<T>(c)) yield return x;
            }
        }
        var rowButtons = new[] { All<Button>(FoundList).ElementAt(1), All<Button>(VerseList).ElementAt(5) };
        foreach (var b in rowButtons) b.Visibility = Visibility.Visible;   // as under the mouse
        Save(this, Path.Combine(dir, "operator-hover.png"));
        foreach (var b in rowButtons) b.ClearValue(VisibilityProperty);
        Notes_Click(this, new RoutedEventArgs()); await Task.Delay(300);
        Save(this, Path.Combine(dir, "notes.png"));
        CloseNotes();
        (double w0, double h0) = (Width, Height);
        // Common small laptops: 1366x768, and 1366x768 with Windows set to 125%.
        foreach (var (w1, h1, name) in new[] { (1366.0, 728.0, "operator-1366.png"), (1093.0, 574.0, "operator-small.png") })
        {
            Width = w1; Height = h1; await Task.Delay(300);
            Save(this, Path.Combine(dir, name));
        }
        Notes_Click(this, new RoutedEventArgs()); await Task.Delay(300);
        Save(this, Path.Combine(dir, "notes-small.png"));
        CloseNotes();
        SettingsLayer.Visibility = Visibility.Visible; await Task.Delay(200);
        Save(this, Path.Combine(dir, "settings-small.png"));
        SettingsLayer.Visibility = Visibility.Collapsed;
        Width = w0; Height = h0;
        await Task.Delay(300);
        OperatorChecks(dir);
        await ReadingChecksAsync(dir);
        await TourChecksAsync(dir);
        await GoToChecksAsync(dir);
        await FindChecksAsync(dir);
        await ThemeChecksAsync(dir);
        await Task.Delay(300);
        Save(this, Path.Combine(dir, "operator-live-in-list.png"));
        ClearScreen(); await Task.Delay(200);
        Save(this, Path.Combine(dir, "operator-hidden.png"));
        _s.SaveTranscript = true; SavingChecks(dir);
        await Task.Delay(200); Save(this, Path.Combine(dir, "operator-empty.png"));
        var bible = CurrentBible!;
        var bg = Path.Combine(dir, "test-bg.jpg");
        var style = new SlideStyle { BackgroundImage = File.Exists(bg) ? bg : null };
        void Slide(string file, ScriptureRef r, bool lower, SlideStyle st)
        {
            var v = new SlideView();
            var p = Passage(r, bible);
            v.Show(st, lower, $"{p.Shown.Display} ({bible.Abbrev})", p.Verses);
            v.Measure(new Size(v.Width, v.Height)); v.Arrange(new Rect(0, 0, v.Width, v.Height)); v.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)v.Width, (int)v.Height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(dir, file)); enc.Save(fs);
            File.AppendAllText(Path.Combine(dir, "slides.txt"), $"{file}: {p.Shown.Display} too long={v.TooLong}{Environment.NewLine}");
        }
        Slide("slide-isaiah-53-5.png", new ScriptureRef(23, 53, 5, 5), false, style);
        Slide("slide-short-john-11-35.png", new ScriptureRef(43, 11, 35, 35), false, style);
        Slide("slide-long-psalm-23-1-6.png", new ScriptureRef(19, 23, 1, 6), false, style);
        Slide("slide-band-romans-8-28.png", new ScriptureRef(45, 8, 28, 28), true, style);
        var plain = new SlideStyle { FontFamily = "Georgia", Bold = false, Outline = 0, Shadow = false, RefPosition = "Above", Align = "Left", RefColor = "#8FD3FF" };
        var zoomed = style.Clone(); zoomed.BgZoom = 2.5; zoomed.BgFocusX = 0.15; zoomed.BgFocusY = 0.2;
        Slide("slide-zoomed-bg.png", new ScriptureRef(23, 53, 5, 5), false, zoomed);
        Slide("slide-other-style.png", new ScriptureRef(23, 53, 5, 5), false, plain);
        // The Screen Look window itself, off-screen.
        var sw = new StyleWindow(this, _s, new Size(1920, 1080), () => (RefText(new ScriptureRef(23, 53, 5, 5), bible.Abbrev), Passage(new ScriptureRef(23, 53, 5, 5), bible).Verses), () => { })
        { WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000, ShowInTaskbar = false, ShowActivated = false, SaveOnClose = false };
        sw.Show();
        await Task.Delay(400);
        Save(sw, Path.Combine(dir, "screen-look-window.png"));
        sw.Close();
        File.WriteAllText(Path.Combine(dir, "found.txt"), string.Join(Environment.NewLine, _found.Reverse().Select(f => $"{f.Title} | {f.Tag}"))
            + Environment.NewLine + $"Bibles: {string.Join(",", _lib!.Versions.Select(v => v.Abbrev))}"
            + Environment.NewLine + $"Projected font: {_s.Style.FontFamily} / reference {_s.Style.RefFontFamily}"
            + Environment.NewLine + $"Engine files present: {File.Exists(Path.Combine(TranscribeNative.EngineDir, "transcribe.dll"))} / {File.Exists(Path.Combine(TranscribeNative.EngineDir, "ggml-vulkan.dll"))}"
            + Environment.NewLine + $"Speech models offered: {string.Join(" ; ", ModelBox.Items.Cast<object>().Select(m => m is SpeechModel sm ? $"{sm.Label} [{sm.Path}]" : m))}");
    }

    /// <summary>Works the controls the way an operator would and writes down what happened.</summary>
    void OperatorChecks(string dir)
    {
        var log = new StringBuilder();
        string Live() => _onScreen ? $"{_onAir!.Display} {_onAirVersion}" : "nothing";
        string Rings() => string.Join(",", VerseList.SelectedItems.Cast<VerseRow>().Select(r => r.Number));
        string Reds() => string.Join(",", _rows.Where(r => r.IsLive).Select(r => r.Number));
        void Is(string what, string got, string want) => log.AppendLine($"{(got == want ? "PASS" : "FAIL")}  {what}: {got}" + (got == want ? "" : $"   (wanted {want})"));
        void Click(Button b) { if (b.IsEnabled) b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); }
        string v = _s.Version, other = v == "KJV" ? "NIV" : "KJV";

        Is("a verse only read aloud is not put up", Live(), $"Romans 8:31 {v}");
        OnFinal("Go back to John three sixteen."); Is("named again goes live again", Live(), $"John 3:16 {v}");
        Is("no second card for it", _found.Count(f => f.Title == "John 3:16").ToString(), "1");
        Is("chapter list follows", $"{BookBox.SelectedItem} {ChapterBox.SelectedItem} ring {Rings()} red {Reds()}", "John 3 ring 16 red 16");
        Is("whole chapter listed in order", $"{_rows.Count} in order {_rows.Select(r => r.From).SequenceEqual(Enumerable.Range(1, _rows.Count))}", "36 in order True");
        Click(NextButton); Is("down button, screen follows", Live() + " red " + Reds(), $"John 3:17 {v} red 17");
        Click(PrevButton); Is("up button, screen follows", Live(), $"John 3:16 {v}");
        VerseList.SelectedIndex = 19; Is("click a verse previews only", $"{_sel!.Display}; live {Live()}", $"John 3:20; live John 3:16 {v}");
        OnFinal("And look at verse eighteen."); Is("'verse eighteen' means the chapter on the screen", Live(), $"John 3:18 {v}");
        RowShow_Click(new Button { DataContext = _rows[4] }, new RoutedEventArgs()); Is("show button on a verse row", Live(), $"John 3:5 {v}");
        RowShow_Click(new Button { DataContext = _found.First(f => f.Title == "Romans 8:28") }, new RoutedEventArgs()); Is("show button on a found row", Live(), $"Romans 8:28 {v}");
        RowShow_Click(new Button { DataContext = _history.First(h => h.Title.StartsWith("John 3:18")) }, new RoutedEventArgs()); Is("show button in the history", Live(), $"John 3:18 {v}");
        Click(ClearButton); Is("HIDE", Live(), "nothing");
        Is("HIDE greys out, SHOW lights up", $"{ClearButton.IsEnabled} {ShowButton.IsEnabled}", "False True");
        Click(ShowButton); Is("SHOW", Live(), $"John 3:18 {v}");
        SetVersion(other); Is("version button changes the live verse and the list", $"{Live()}; list {_browsing.Version}", $"John 3:18 {other}; list {other}");
        SetVersion(v);
        BookBox.SelectedIndex = 18; ChapterBox.SelectedIndex = 22; Is("browse by book and chapter", $"{_sel!.Display}, {_rows.Count} verses; live {Live()}", $"Psalms 23:1, 6 verses; live John 3:18 {v}");
        SearchBox.Text = "rom 8 28"; Find(); Is("Find by reference", $"{_sel!.Display} ring {Rings()}", "Romans 8:28 ring 28");
        _s.AutoLive = false; OnFinal("Turn to Genesis one verse one."); Is("Auto-live off: waits for a click", Live(), $"John 3:18 {v}"); _s.AutoLive = true;
        ClearScreen(); _testOneScreen = true;
        OnFinal("Please open Ephesians two verse eight."); Is("one screen: goes live in the window only", $"{Live()} here only {_hereOnly}, SHOW lit {ShowButton.IsEnabled}", $"Ephesians 2:8 {v} here only True, SHOW lit True");
        Save(this, Path.Combine(dir, "operator-one-screen.png"));
        Click(ShowButton); Is("one screen: SHOW puts it up", $"{Live()} here only {_hereOnly}", $"Ephesians 2:8 {v} here only False");
        OnFinal("And verse nine."); Is("one screen: stays up for the next verse", $"{Live()} here only {_hereOnly}", $"Ephesians 2:9 {v} here only False");
        ClearScreen(); OnFinal("And verse ten."); _testOneScreen = false;
        OnFinal("Now Philippians four verse thirteen."); Is("projector plugged in: goes out to it", $"{Live()} here only {_hereOnly}", $"Philippians 4:13 {v} here only False");
        SetVersion("GNT"); int joined = 0;
        for (int b = 1; b <= 66 && joined == 0; b++) { Browse(b, 1); joined = _rows.Count(r => r.To > r.From); }
        Is("joined verses shown once (GNT)", (joined > 0 && _rows.Zip(_rows.Skip(1)).All(p => p.Second.From == p.First.To + 1)).ToString(), "True");
        SetVersion(v);
        var t = System.Diagnostics.Stopwatch.StartNew(); Browse(19, 119); VerseList.UpdateLayout();
        log.AppendLine($"INFO  opening the longest chapter (Psalm 119, {_rows.Count} verses): {t.ElapsedMilliseconds} ms");
        t.Restart(); OnFinal("Romans chapter eight verse twenty eight."); VerseList.UpdateLayout();
        Is("last", Live(), $"Romans 8:28 {v}");
        log.AppendLine($"INFO  from the finished sentence to the verse being up: {t.ElapsedMilliseconds} ms (not counting hearing it)");
        File.WriteAllText(Path.Combine(dir, "operator-checks.txt"), log.ToString());
    }

    static void Save(Window w, string path, double scale = 1)
    {
        var el = (FrameworkElement)w.Content;
        el.UpdateLayout();
        var m = el.Margin;
        double W = el.ActualWidth + m.Left + m.Right, H = el.ActualHeight + m.Top + m.Bottom;
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Round(W * scale), (int)Math.Round(H * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle(w.Background, null, new Rect(0, 0, W, H));
            dc.DrawRectangle(new VisualBrush(el) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, el.ActualWidth, el.ActualHeight) }, null, new Rect(m.Left, m.Top, el.ActualWidth, el.ActualHeight));
        }
        rtb.Render(dv);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var fs = File.Create(path); enc.Save(fs);
    }
}
