using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LiveScripture.Core;

namespace LiveScripture;

/// <summary>Keeps the chapter list still under the operator's hand. The list moves only when the verse was chosen somewhere
/// else (the pastor, the arrow keys, a search), only when that verse is not already in sight, and never while the mouse is
/// working in it.</summary>
public partial class MainWindow
{
    object? _firstClick;            // what the first click of a double-click landed on: a verse, or a card
    string? _firstClickVersion;
    DateTime _handAt, _steppedAt;   // last mouse or wheel use in the lists; last verse moved on the screen by hand
    int _steppedDir;
    Point _mouseWas;
    bool _byHand;                   // the change being made comes from the list itself
    bool _byVoice;                  // the change being made comes from the sermon: only that waits for the hand
    ScriptureRef? _inSight; string _inSightVersion = "";   // what the list was last placed for
    DispatcherTimer? _placeLater;

    bool HandBusy => DateTime.UtcNow - _handAt < TimeSpan.FromSeconds(2.5);

    void WatchHand()
    {
        foreach (var list in new ListBox[] { VerseList, FoundList, HistoryList })
        {
            list.PreviewMouseLeftButtonDown += (_, e) => { _handAt = DateTime.UtcNow; if (e.ClickCount == 1) NoteFirstClick((e.OriginalSource as FrameworkElement)?.DataContext); };
            list.PreviewMouseWheel += (_, _) => _handAt = DateTime.UtcNow;
            // Windows also reports a "move" when the list moves under a mouse lying still: only a real move counts.
            list.PreviewMouseMove += (_, e) => { var p = e.GetPosition(this); if (p != _mouseWas) { _mouseWas = p; _handAt = DateTime.UtcNow; } };
        }
        Closed += (_, _) => _placeLater?.Stop();
    }

    void NoteFirstClick(object? on)
    {
        _firstClick = on is VerseRow r ? new ScriptureRef(_browsing.Book, _browsing.Chapter, r.From, r.To) : on;
        _firstClickVersion = _selVersion;
    }

    void ByHand(Action change) { bool was = _byHand; _byHand = true; try { change(); } finally { _byHand = was; } }

    /// <summary>Windows scrolls a half-hidden row into view when it is clicked, which moves the row away before the second click.</summary>
    void Verse_BringIntoView(object sender, RequestBringIntoViewEventArgs e) => e.Handled = true;

    void KeepInSight(int i)
    {
        if (_inSight == _sel && _inSightVersion == _browsing.Version) return;   // drawn again, nothing chosen
        if (_byVoice && HandBusy)
        {
            _placeLater ??= NewPlaceTimer();
            _placeLater.Start();
            return;
        }
        _inSight = _sel; _inSightVersion = _browsing.Version;
        if (!_byHand) PlaceRow(i);
    }

    DispatcherTimer NewPlaceTimer()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        t.Tick += (_, _) => { if (HandBusy) return; t.Stop(); SyncBrowse(); };
        return t;
    }

    ScrollViewer? VerseScroll => VisualTreeHelper.GetChildrenCount(VerseList) > 0 ? Find<ScrollViewer>(VerseList) : null;
    static T? Find<T>(DependencyObject d) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++)
        {
            var c = VisualTreeHelper.GetChild(d, i);
            if ((c as T ?? Find<T>(c)) is { } got) return got;
        }
        return null;
    }

    /// <summary>Where a row is in the part of the list that can be seen: top and bottom, 0 being the top edge.</summary>
    (double Top, double Bottom)? RowSpan(ScrollViewer sv, int i) =>
        VerseList.ItemContainerGenerator.ContainerFromIndex(i) is FrameworkElement el && sv.Content is UIElement
            ? (el.TranslatePoint(default, sv).Y, el.TranslatePoint(new Point(0, el.ActualHeight), sv).Y) : null;

    /// <summary>In sight with the verse after it? Then nothing moves. Otherwise the verse before it goes to the top, so a
    /// whole page can be read before the list has to move again.</summary>
    void PlaceRow(int i)
    {
        VerseList.UpdateLayout();
        if (VerseScroll is not { } sv || RowSpan(sv, i) is not { } row) return;
        double end = RowSpan(sv, Math.Min(_rows.Count - 1, i + 1))?.Bottom ?? row.Bottom;
        if (row.Top >= -1 && end <= sv.ViewportHeight + 1) return;
        double top = RowSpan(sv, Math.Max(0, i - 1))?.Top ?? row.Top;
        if (row.Bottom - top > sv.ViewportHeight) top = row.Top;   // two long verses in a small window: the one wanted comes first
        sv.ScrollToVerticalOffset(sv.VerticalOffset + top);
        sv.UpdateLayout();
    }

    /// <summary>Test: a passage read verse by verse, and a chapter list that stays where it is.</summary>
    async Task ReadingChecksAsync(string dir)
    {
        var log = new StringBuilder();
        void Is(string what, string got, string want) => log.AppendLine($"{(got == want ? "PASS" : "FAIL")}  {what}: {got}" + (got == want ? "" : $"   (wanted {want})"));
        string Live() => _onScreen ? _onAir!.Display : "nothing";
        void Later() { _handAt = _steppedAt = default; }
        double Offset() { VerseList.UpdateLayout(); return Math.Round(VerseScroll!.VerticalOffset); }
        string RowsNow() { VerseList.UpdateLayout(); return string.Join(",", Enumerable.Range(0, _rows.Count).Select(i => Math.Round(RowSpan(VerseScroll!, i)!.Value.Top))); }
        string InSight() { VerseList.UpdateLayout(); int i = _rows.FindIndex(r => r.IsLive); var s = RowSpan(VerseScroll!, i)!.Value; return (s.Top >= -1 && s.Top < VerseScroll!.ViewportHeight - 20).ToString(); }

        SearchBox.Text = ""; FindNote.Text = ""; string version = _s.Version;
        OnFinal("Matthew chapter two verse one to sixteen."); Is("a passage starts at its first verse", Live(), "Matthew 2:1");
        Is("only that verse is red in the list", string.Join(",", _rows.Where(r => r.IsLive).Select(r => r.Number)), "1");
        Is("the card names the whole passage", _found[0].Title, "Matthew 2:1-16");
        await Task.Delay(200); Save(this, Path.Combine(dir, "reading-1.png"));
        OnFinal("Next verse."); Is("\"next verse\"", Live(), "Matthew 2:2");
        OnFinal("Verse three."); Is("\"verse three\"", Live(), "Matthew 2:3");
        OnDraft("the next verse"); OnDraft("the next verse says"); OnDraft(""); Is("heard twice while being said: moves once", Live(), "Matthew 2:4");
        OnFinal("Next verse."); Is("after a sentence that came to nothing it still works", Live(), "Matthew 2:5");
        Later(); Step(+1); OnFinal("Next verse."); Is("the operator pressed Down at the same moment: no verse skipped", Live(), "Matthew 2:6");
        Later(); OnFinal("Next verse."); Is("and the next one counts from there", Live(), "Matthew 2:7");
        VerseList.SelectedIndex = 18; Is("the operator looks at another verse: the screen stays", $"{_sel!.Display}; {Live()}", "Matthew 2:19; Matthew 2:7");
        OnFinal("Next verse."); Is("\"next verse\" counts from the screen, not from the preview", Live(), "Matthew 2:8");
        OnFinal("Previous verse."); Is("\"previous verse\"", Live(), "Matthew 2:7");
        OnFinal("Go back."); Is("\"go back\"", $"{Live()}, {_found[0].Tag}", "Matthew 2:6, Asked to go back");
        Later(); Step(-1); OnFinal("Go back."); Is("the operator pressed Up at the same moment: no verse skipped", Live(), "Matthew 2:5");
        OnFinal("Go back two verses."); Is("\"go back two verses\"", Live(), "Matthew 2:3");
        OnFinal("Go back to verse two."); Is("\"go back to verse two\"", Live(), "Matthew 2:2");
        OnFinal("They wanted to go back to Egypt. Do not go back."); Is("preaching about going back: the screen stays", Live(), "Matthew 2:2");
        OnFinal("Verse seven."); Is("and forward again", Live(), "Matthew 2:7");
        var kjv = _lib!.Reference!;
        for (int v = 7; v <= 16; v++) OnFinal(kjv.GetVerse(40, 2, v)!);
        Is("reading on without calling a verse: the screen stays, nothing else goes up", Live(), "Matthew 2:7");
        foreach (var (b, c, v) in new[] { (43, 3, 16), (19, 23, 1), (45, 8, 28), (1, 1, 1), (50, 4, 13) }) { Later(); OnDraft(kjv.GetVerse(b, c, v)!); OnFinal(kjv.GetVerse(b, c, v)!); }
        foreach (var line in new[] { "The Lord takes care of me like a shepherd, so I have everything I need.", "God loved this world so much that he gave us his only son.", "Jesus wept.", "Can two walk together, except they be agreed?" }) { Later(); OnFinal(line); }
        Is("some of them only sounded alike", _found.Any(f => f.Detection.Kind == DetectionKind.SoundsLike).ToString(), "True");
        Is("live, five other scriptures read word for word, none named: only in Found", $"screen {Live()}, preview {_sel!.Display}, chapter {_rows.First(r => r.IsLive).Number} of {_rows.Count}, listed {_found.Count(f => f.Detection.Kind == DetectionKind.Quoted) >= 4}", "screen Matthew 2:7, preview Matthew 2:7, chapter 7 of 23, listed True");
        OnFinal("John chapter ten verse ten."); Is("live, a scripture called by name: it switches", $"{Live()}, preview {_sel!.Display}", "John 10:10, preview John 10:10");
        ClearScreen(); OnFinal(kjv.GetVerse(23, 40, 31)!); Is("not live: a scripture read aloud shows in the preview, and nothing goes up", $"{Live()}, preview {_sel!.Display}", "nothing, preview Isaiah 40:31");
        OnFinal("Matthew two verse seven.");
        ClearScreen(); OnFinal("Next verse."); Is("hidden by the operator: \"next verse\" does not bring it back", Live(), "nothing");
        OnFinal("Matthew two verse one to sixteen.");
        bool sight = true; for (int v = 2; v <= 16; v++) { OnFinal($"Verse {v}."); sight &= InSight() == "True"; }
        Is("read to the end by number", $"{Live()}, always in sight {sight}", "Matthew 2:16, always in sight True");

        // The list under the hand.
        OnFinal("John chapter three verse sixteen."); await Task.Delay(100);
        var before = RowsNow();
        int n = 0; string moved = "";
        for (int i = 0; i < _rows.Count; i++)
        {
            NoteFirstClick(_rows[i]); ((ListBoxItem)VerseList.ItemContainerGenerator.ContainerFromIndex(i)).Focus(); VerseList.SelectedIndex = i;   // as a click does
            if (RowsNow() != before) moved += $" click {_rows[i].Number}";
            ShowByHand(); VerseList.Focus();
            if (RowsNow() != before) moved += $" show {_rows[i].Number}";
            n++;
        }
        Is($"clicking and showing each of the {n} verses: no row moves by a single point", moved, "");
        ClearScreen(); Is("hiding moves nothing", (RowsNow() == before).ToString(), "True");
        FindNote.Text = "A note"; bool a = RowsNow() == before; double y = VerseList.TranslatePoint(default, this).Y;
        FindNote.Text = ""; UpdateLayout(); Is("a note above the list moves nothing", $"{a} {y == VerseList.TranslatePoint(default, this).Y}", "True True");
        // The pastor calls another verse of the chapter while the operator's mouse is in the list.
        Later(); OnFinal("John chapter three verse one."); double top = Offset();
        _handAt = DateTime.UtcNow; OnFinal("Verse thirty four."); Is("the mouse is working in the list: it goes up, the list waits", $"{Live()}, moved {Offset() != top}", "John 3:34, moved False");
        // The operator's own click on a card is followed at once, however busy the mouse is.
        Later(); OnFinal("John chapter three verse one."); ClearScreen(); UpdateLayout();
        var card = (ListBoxItem)FoundList.ItemContainerGenerator.ContainerFromIndex(1);
        card.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Mouse.PreviewMouseDownEvent });
        FoundList.SelectedIndex = 1; VerseList.UpdateLayout(); var seen = RowSpan(VerseScroll!, 33)!.Value;
        Is("a click on a card shows its verse in the chapter at once", $"{_sel!.Display}, mouse busy {HandBusy}, in sight {seen.Top >= -1 && seen.Top < VerseScroll!.ViewportHeight - 20}", "John 3:34, mouse busy True, in sight True");
        Later(); OnFinal("John chapter three verse one."); top = Offset(); _handAt = DateTime.UtcNow; OnFinal("Verse thirty four.");
        _handAt = DateTime.UtcNow.AddSeconds(-2); await Task.Delay(1600); Is("and catches up once the mouse rests", $"moved {Offset() != top}, in sight {InSight()}", "moved True, in sight True");
        // Another chapter comes up between the two clicks of a double-click.
        NoteFirstClick(_rows[1]); VerseList.SelectedIndex = 1; OnFinal("Romans eight verse twenty eight.");
        var hit = (ListBoxItem)VerseList.ItemContainerGenerator.ContainerFromIndex(3);
        VerseList.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = Control.MouseDoubleClickEvent, Source = hit });
        Is("another chapter came up between the two clicks: the verse first clicked goes up", Live(), "John 3:2");
        Later();
        VersionChecks(dir, Is);
        SetVersion("GNT");
        if (SelBible?.Abbrev == "GNT")
        {
            // A joined verse: "next" must bring new text.
            (int B, int C, int V)? j = null;
            for (int bk = 1; bk <= 66 && j == null; bk++) { Browse(bk, 1); if (_rows.FirstOrDefault(r => r.To > r.From) is { } r) j = (bk, 1, r.From); }
            if (j is { } g)
            {
                Select(new ScriptureRef(g.B, g.C, g.V, g.V), ""); ShowByHand(); var row = _rows.First(r => r.From == g.V);
                OnFinal("Next verse."); Is("joined verses (GNT): next goes past all of them", _onAir!.VerseFrom.ToString(), (row.To + 1).ToString());
                Later(); Select(new ScriptureRef(g.B, g.C, g.V, g.V), ""); Step(+1); Is("joined verses (GNT): so does Down", _sel!.VerseFrom.ToString(), (row.To + 1).ToString());
            }
        }
        SetVersion(version);
        Later(); OnFinal("Romans chapter eight verse twenty eight.");
        File.WriteAllText(Path.Combine(dir, "reading-checks.txt"), log.ToString());
    }

    /// <summary>Test: the pastor names a Bible version, and the lit version button is the one being looked at.</summary>
    void VersionChecks(string dir, Action<string, string, string> Is)
    {
        if (_lib is not { Versions.Count: 8 }) { Is("version by voice: needs all eight Bibles", (_lib?.Versions.Count ?? 0).ToString(), "8"); return; }
        string was = _s.Version;
        string Now() => _onScreen ? $"{_onAir!.Display} {_onAirVersion}" : "nothing";
        string Lit() => string.Join(",", VersionPanel.Children.OfType<ToggleButton>().Where(b => b.IsChecked == true).Select(b => (string)b.Tag));
        SetVersion("NKJV"); OnFinal("John chapter three verse sixteen."); Is("before", $"{Now()}, lit {Lit()}", "John 3:16 NKJV, lit NKJV");
        OnFinal("N I V."); Is("\"N I V\": the verse and the button change", $"{Now()}, preview {SelBible!.Abbrev}, list {_browsing.Version}, lit {Lit()}", "John 3:16 NIV, preview NIV, list NIV, lit NIV");
        Save(this, Path.Combine(dir, "version-by-voice.png"));
        Is("and the operator is told", StatusText.Text, "Changed to NIV: the pastor asked for it.");
        OnFinal("Next verse."); Is("the next verse stays in it", Now(), "John 3:17 NIV");
        OnFinal("Romans chapter eight verse twenty eight."); Is("so does another scripture", Now(), "Romans 8:28 NIV");
        OnFinal("New Living Translation."); Is("said in full", $"{Now()}, lit {Lit()}", "Romans 8:28 NLT, lit NLT");
        OnFinal("The message today is about good news, and God amplified it."); Is("everyday words change nothing", Now(), "Romans 8:28 NLT");
        OnFinal("Message translation."); Is("Message translation", Now(), "Romans 8:28 MSG");
        OnFinal("Amplified version."); Is("Amplified version", Now(), "Romans 8:28 AMP");
        OnDraft("John three sixteen in the KJV"); OnDraft("John three sixteen in the KJV says"); OnFinal("John three sixteen in the KJV says so."); Is("verse and version in one breath", Now(), "John 3:16 KJV");
        OnDraft("NIV please"); SetVersion("NKJV"); OnFinal("NIV, please."); Is("the operator chose another while it was being said: theirs stays", Now(), "John 3:16 NKJV");
        OnFinal("English Standard Version."); Is("one that is not here: nothing changes, the operator is told", $"{Now()}, {StatusText.Text.Contains("ESV")}", "John 3:16 NKJV, True");
        OnFinal("Acts chapter eight verse thirty seven."); OnFinal("NIV."); bool has = Passage(_onAir!, _lib["NIV"]!).Verses.Count > 0;
        Is("a verse that version leaves out: the screen keeps its text and its name", Now(), has ? "Acts 8:37 NIV" : "Acts 8:37 NKJV");
        SetVersion("NKJV"); OnFinal("John three sixteen."); _s.AutoLive = false; OnFinal("NLT.");
        Is("Auto-live off: only the preview changes", $"{Now()}, preview {SelBible!.Abbrev}, SHOW lit {ShowButton.IsEnabled}", "John 3:16 NKJV, preview NLT, SHOW lit True"); _s.AutoLive = true;
        SetVersion("NKJV"); ClearScreen(); OnFinal("NIV."); Is("nothing on the screen: nothing goes up", $"{Now()}, lit {Lit()}", "nothing, lit NIV");

        // A verse read aloud opens in the version whose wording was used, and its button lights up.
        SetVersion("NKJV"); ClearScreen(); FoundList.SelectedIndex = -1;
        var read = new FoundItem { Detection = new Detection(new ScriptureRef(45, 12, 2, 2), DetectionKind.Quoted, 0.9, "") { HeardVersion = "NLT" }, Time = "" };
        _found.Insert(0, read); FoundList.SelectedItem = read;
        Is("found in another version: the button follows", $"preview {SelBible!.Abbrev}, lit {Lit()}", "preview NLT, lit NLT");
        Save(this, Path.Combine(dir, "version-follows.png"));
        Step(+1); Is("reading on from it: still that version", $"{SelBible!.Abbrev}, lit {Lit()}", "NLT, lit NLT");
        OnFinal("John three sixteen."); Is("a scripture named next: back in the church's version", $"{Now()}, lit {Lit()}", "John 3:16 NKJV, lit NKJV");
        FoundList.SelectedItem = read; Version_Click(VersionPanel.Children.OfType<ToggleButton>().First(b => (string)b.Tag == "NLT"), new RoutedEventArgs());
        OnFinal("John three sixteen."); Is("clicking the lit button keeps that version", $"{Now()}, lit {Lit()}", "John 3:16 NLT, lit NLT");
        _found.Remove(read); SetVersion(was);
    }
}
