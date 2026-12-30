using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using LiveScripture.Core;

namespace LiveScripture;

/// <summary>The first-time tour (one part of the window at a time, the rest dimmed) and the tips shown while listening.
/// Nothing in it ever touches the projector: the one thing it moves is the preview.</summary>
public partial class MainWindow
{
    sealed record Stop(Func<FrameworkElement[]> Parts, string Title, string Text);

    List<Stop>? _stops;
    int _stop = -1;                   // -1: the question at the start
    DispatcherTimer? _demo;           // moves the preview in the "next and previous" stop
    int _demoAt;
    (ScriptureRef? Sel, string Why, string? Version) _beforeTour;

    bool TourOpen => TourLayer.Visibility == Visibility.Visible;

    List<Stop> Stops() => _stops ??= new()
    {
        new(() => new FrameworkElement[] { ListenButton, LevelBar }, "Start here", "Choose the microphone, then press Start listening. The small bar moves when the app can hear."),
        new(() => new FrameworkElement[] { FoundTab, FoundList }, "Verses arrive here", "When the preacher says “John three sixteen”, it is listed here and goes on the screen by itself. A verse that was only quoted waits for you: double-click it to show it."),
        new(() => new FrameworkElement[] { VerseList }, "Double-click to show a verse", "One click only previews a verse. Double-click puts it on the screen. The verse on the screen is marked in red."),
        new(() => new FrameworkElement[] { PrevButton, NextButton }, "Next and previous verse", "Use these, or the ↓ and ↑ keys. When the preacher says “next verse”, “go back” or “verse eleven”, the screen moves by itself. Watch the preview move now."),
        new(() => new FrameworkElement[] { ShowButton, ClearButton }, "Show and hide", "Enter shows the previewed verse. Esc takes it off the screen."),
        new(() => new FrameworkElement[] { SearchBox }, "Find any verse", "Press Ctrl+F and type jn 3 16, or a few words you remember from the verse."),
        new(() => new FrameworkElement[] { SettingsButton }, "Settings", "Choose the projector, add your church’s Bibles, and see this tour again at any time."),
    };

    /// <summary>Asked once, on a quiet window: never while listening or with a verse up, and never in a test.</summary>
    void OfferTour()
    {
        TipsCheck.IsChecked = _s.ShowTips;
        if (_s.TourSeen || Settings.ReadOnly || _testMode || _listening || _loadingEngine || _onScreen || SettingsOpen || NotesOpen || _lib is not { Versions.Count: > 0 }) return;
        OpenTour(-1);
    }

    void OpenTour(int at)
    {
        _beforeTour = (_sel, _selWhy, _selVersion);
        SettingsLayer.Visibility = Visibility.Collapsed;
        OpenResults(false);
        FoundList.Focus(); Keyboard.ClearFocus();
        TourLayer.Visibility = Visibility.Visible;
        GoToStop(at);
    }

    void GoToStop(int i)
    {
        var stops = Stops();
        if (i >= stops.Count) { CloseTour(); return; }
        _stop = Math.Max(-1, i);
        bool asking = _stop < 0;
        TourTitle.Text = asking ? "Shall I show you around?" : stops[_stop].Title;
        TourText.Text = asking ? "Seven short stops, about a minute: how verses get on the screen, and the few keys worth knowing." : stops[_stop].Text;
        TourCount.Text = asking ? "" : $"{_stop + 1} of {stops.Count}";
        TourNext.Content = asking ? "Show me" : _stop == stops.Count - 1 ? "Done" : "Next";
        TourSkip.Content = asking ? "Not now" : "Skip";
        TourSkip.Visibility = _stop == stops.Count - 1 ? Visibility.Collapsed : Visibility.Visible;
        TourBack.Visibility = _stop > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_stop == 1 && FoundTab.IsChecked != true) Tab_Click(FoundTab, new RoutedEventArgs());
        // Something to look at in the list and the preview, unless a service is going on.
        bool free = !_onScreen && !_listening;
        if (_stop is 2 or 3 && free) { DeselectCards(); _selVersion = null; Select(new ScriptureRef(43, 3, 16, 16), "Tour"); }
        _demo?.Stop(); _demoAt = 0;
        if (_stop == 3 && free && !_testMode)
        {
            _demo ??= NewDemoTimer();
            _demo.Start();
        }
        PlaceTour();
    }

    DispatcherTimer NewDemoTimer()
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.3) };
        t.Tick += (_, _) => DemoStep();
        Closed += (_, _) => t.Stop();
        return t;
    }

    void DemoStep()
    {
        if (!TourOpen || _onScreen) { _demo?.Stop(); return; }
        Step(_demoAt++ % 4 < 2 ? +1 : -1);   // two on, two back
    }

    void CloseTour()
    {
        _demo?.Stop();
        TourLayer.Visibility = Visibility.Collapsed;
        _s.TourSeen = true;
        _s.Save();
        if (!_onScreen && !_listening && _stop >= 2)   // put back what was being previewed
        {
            _selVersion = _beforeTour.Version;
            if (_beforeTour.Sel is { } was) Select(was, _beforeTour.Why);
        }
        _stop = -1;
        VerseList.Focus();
    }

    /// <summary>Dims all but the part being explained, and puts the card beside it where there is room.</summary>
    void PlaceTour()
    {
        if (!TourOpen) return;
        UpdateLayout();
        double W = TourLayer.ActualWidth, H = TourLayer.ActualHeight;
        TourCard.Measure(new Size(TourCard.Width, double.PositiveInfinity));
        double w = TourCard.Width, h = TourCard.DesiredSize.Height;
        var all = new RectangleGeometry(new Rect(0, 0, W, H));
        if (_stop < 0)
        {
            TourShade.Data = all; TourRing.Visibility = Visibility.Collapsed;
            TourCard.Margin = new Thickness((W - w) / 2, Math.Max(8, (H - h) / 2.4), 0, 0);
            return;
        }
        var hole = Rect.Empty;
        foreach (var p in Stops()[_stop].Parts())
            if (p.IsVisible && p.ActualWidth > 0) hole.Union(p.TransformToVisual(TourLayer).TransformBounds(new Rect(0, 0, p.ActualWidth, p.ActualHeight)));
        if (hole.IsEmpty) hole = new Rect(W / 2, H / 2, 0, 0);
        hole.Inflate(6, 6);
        hole.Intersect(new Rect(3, 3, Math.Max(0, W - 6), Math.Max(0, H - 6)));
        TourShade.Data = new CombinedGeometry(GeometryCombineMode.Exclude, all, new RectangleGeometry(hole, 10, 10));
        TourRing.Visibility = Visibility.Visible;
        TourRing.Margin = new Thickness(hole.X, hole.Y, 0, 0); TourRing.Width = hole.Width; TourRing.Height = hole.Height;
        const double gap = 14;
        double x, y;
        if (hole.Right + gap + w <= W - 8) { x = hole.Right + gap; y = hole.Y; }                    // to the right
        else if (hole.X - gap - w >= 8) { x = hole.X - gap - w; y = hole.Y; }                       // to the left
        else { x = hole.X; y = hole.Bottom + gap + h <= H - 8 ? hole.Bottom + gap : hole.Y - gap - h; }
        TourCard.Margin = new Thickness(Math.Clamp(x, 8, Math.Max(8, W - w - 8)), Math.Clamp(y, 8, Math.Max(8, H - h - 8)), 0, 0);
    }

    void Tour_SizeChanged(object sender, SizeChangedEventArgs e) => PlaceTour();
    void TourNext_Click(object sender, RoutedEventArgs e) => GoToStop(_stop + 1);
    void TourBack_Click(object sender, RoutedEventArgs e) => GoToStop(_stop - 1);
    void TourSkip_Click(object sender, RoutedEventArgs e) => CloseTour();
    void TourAgain_Click(object sender, RoutedEventArgs e) => OpenTour(0);

    void TourKey(KeyEventArgs e)
    {
        e.Handled = true;   // the keys belong to the tour: none may show or hide a verse
        if (e.IsRepeat) return;
        if (e.Key == Key.Escape) CloseTour();
        else if (e.Key is Key.Enter or Key.Space or Key.Right or Key.Down) GoToStop(_stop + 1);
        else if (e.Key is Key.Left or Key.Up && _stop > 0) GoToStop(_stop - 1);
    }

    // ---------------- Tips while listening ----------------

    static readonly string[] Tips =
    {
        "Say or hear “next verse” and the screen moves on by itself. “Verse eleven” jumps straight to verse 11.",
        "“Go back”, “previous verse” and “go back two verses” work too. So does “go back to verse two”.",
        "Say a Bible version and the screen changes to it: “NIV”, “New Living Translation”, “give me the Amplified”.",
        "Double-click any verse in the chapter to put it on the screen. One click only previews it.",
        "↓ is the next verse and ↑ the previous one. If the verse is on the screen, the screen moves too.",
        "Esc takes the verse off the screen. Enter brings it back.",
        "Looking for a verse yourself? Ctrl+F, then type jn 3 16 or a few of its words.",
        "History keeps every verse shown in this service. Double-click one to bring it back.",
        "Want to approve every verse yourself? Switch Auto-live off, above the live picture.",
    };

    void ShowTip()
    {
        bool on = _s.ShowTips && _listening && _s.TipsRead < Tips.Length;
        TipBar.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (!on) return;
        TipText.Text = "Tip: " + Tips[Math.Max(0, _s.TipsRead)];
        TipNext.Content = _s.TipsRead == Tips.Length - 1 ? "Got it" : "Got it, next tip";
    }

    void TipNext_Click(object sender, RoutedEventArgs e) { _s.TipsRead++; _s.Save(); ShowTip(); }
    void TipsOff_Click(object sender, RoutedEventArgs e) => TipsCheck.IsChecked = false;
    void Tips_Changed(object sender, RoutedEventArgs e)
    {
        if (!_ready || _s.ShowTips == (TipsCheck.IsChecked == true)) return;
        _s.ShowTips = TipsCheck.IsChecked == true;
        if (_s.ShowTips && _s.TipsRead >= Tips.Length) _s.TipsRead = 0;   // switched on again after reading them all: from the start
        _s.Save();
        ShowTip();
    }

    async Task TourChecksAsync(string dir)
    {
        var log = new StringBuilder();
        void Is(string what, string got, string want) => log.AppendLine($"{(got == want ? "PASS" : "FAIL")}  {what}: {got}" + (got == want ? "" : $"   (wanted {want})"));
        Is("not offered in a test or with a verse up", TourOpen.ToString(), "False");
        ClearScreen(); OnFinal("Ruth chapter one verse sixteen."); string live = _onAir!.Display;
        OpenTour(0); for (int i = 0; i < 7; i++) TourNext_Click(this, new RoutedEventArgs());
        Is("with a verse up: the tour changes neither the screen nor the preview", $"{_onScreen} {_onAir!.Display == live} {_sel!.Display} open {TourOpen}", "True True Ruth 1:16 open False");
        ClearScreen();
        (double w0, double h0) = (Width, Height);
        foreach (var (w, h, size) in new[] { (w0, h0, "wide"), (1093.0, 574.0, "small") })
        {
            Width = w; Height = h; await Task.Delay(200);
            OpenTour(-1); await Task.Delay(120); Save(this, Path.Combine(dir, $"tour-{size}-0.png"));
            for (int i = 0; i < 7; i++)
            {
                GoToStop(i); await Task.Delay(120);
                Save(this, Path.Combine(dir, $"tour-{size}-{i + 1}.png"));
                var card = new Rect(TourCard.Margin.Left, TourCard.Margin.Top, TourCard.ActualWidth, TourCard.ActualHeight);
                var ring = new Rect(TourRing.Margin.Left, TourRing.Margin.Top, TourRing.Width, TourRing.Height);
                Is($"{size}, stop {i + 1}: card inside the window, not over the part", $"{card.Right <= TourLayer.ActualWidth && card.Bottom <= TourLayer.ActualHeight && card.X >= 0 && card.Y >= 0} {!card.IntersectsWith(ring)}", "True True");
            }
            GoToStop(3); string p0 = _sel!.Display; DemoStep(); string p1 = _sel.Display; DemoStep(); DemoStep(); DemoStep();
            Is($"{size}: the demo moves the preview and comes back; the screen stays empty", $"{p0} {p1} {_sel.Display} {_onScreen}", "John 3:16 John 3:17 John 3:16 False");
            CloseTour();
            Is($"{size}: closing puts the preview back", _sel!.Display, "Ruth 1:16");
        }
        Width = w0; Height = h0;
        var keep = (_s.ShowTips, _s.TipsRead); _s.ShowTips = true; _s.TipsRead = 0; TipsCheck.IsChecked = true;
        _listening = true; ShowTip(); await Task.Delay(150); Is("a tip while listening", TipBar.IsVisible.ToString(), "True");
        Save(this, Path.Combine(dir, "tip.png"));
        foreach (var _ in Tips) TipNext_Click(this, new RoutedEventArgs());
        Is("each tip once, then no more", TipBar.IsVisible.ToString(), "False");
        _s.TipsRead = 0; ShowTip(); TipsOff_Click(this, new RoutedEventArgs()); UpdateLayout(); Is("Turn tips off", $"{TipBar.IsVisible} {_s.ShowTips}", "False False");
        _listening = false; (_s.ShowTips, _s.TipsRead) = keep; TipsCheck.IsChecked = keep.ShowTips; ShowTip();
        OnFinal("Romans chapter eight verse twenty eight.");
        File.WriteAllText(Path.Combine(dir, "tour-checks.txt"), log.ToString());
    }
}
