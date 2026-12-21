using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using LiveScripture.Core;

namespace LiveScripture;

/// <summary>One verse found by its words.</summary>
public sealed class ResultItem
{
    public required ScriptureRef Ref { get; init; }
    public required IReadOnlyList<(string Text, bool Hit)> Runs { get; init; }
    public string Title => Ref.Display;
}

/// <summary>Fills a TextBlock with text whose searched-for words stand out.</summary>
public static class Marked
{
    public static readonly DependencyProperty RunsProperty = DependencyProperty.RegisterAttached("Runs",
        typeof(IReadOnlyList<(string Text, bool Hit)>), typeof(Marked), new PropertyMetadata(null, (d, e) =>
        {
            if (d is not TextBlock tb) return;
            tb.Inlines.Clear();
            if (e.NewValue is not IReadOnlyList<(string Text, bool Hit)> runs) return;
            foreach (var (text, hit) in runs)
                tb.Inlines.Add(hit ? Ui.Painted(new Run(text) { FontWeight = FontWeights.SemiBold }, "Ref") : new Run(text));
        }));
    public static void SetRuns(DependencyObject d, IReadOnlyList<(string Text, bool Hit)>? v) => d.SetValue(RunsProperty, v);
    public static IReadOnlyList<(string Text, bool Hit)>? GetRuns(DependencyObject d) => (IReadOnlyList<(string Text, bool Hit)>?)d.GetValue(RunsProperty);
}

/// <summary>
/// Find with words lists every verse that has them, in the Find column, the way Found and History list verses:
///  - the exact phrase first, then verses with all the words anywhere, in Bible order;
///  - if none has all the words, the closest verses instead (a misremembered quote still finds its verse);
///  - click or arrow to preview, Enter or double-click to show, "Open chapter" for the whole chapter.
/// A reference (jn 3 16) still goes straight to the chapter, as before.
/// </summary>
public partial class MainWindow
{
    const int MaxResults = 400;
    /// <summary>The words of every verse of the version last searched (one version only, so memory stays small).
    /// Read and written on the window's thread only; the slow work happens elsewhere and hands its result back.</summary>
    (BibleVersion Version, (int Key, string Words)[] Index)? _wordIndex;
    /// <summary>Counts searches, so a slow one that finishes after a newer one is dropped, never shown.</summary>
    int _searchGen;
    /// <summary>The number of the word search under way; it is current only while nothing newer has happened.</summary>
    int _searchingGen = -1;
    bool _searching => _searchingGen == _searchGen;
    Task _lastSearch = Task.CompletedTask;

    bool ResultsOpen => ResultsPanel.Visibility == Visibility.Visible;

    /// <summary>Every verse of a version as " its words in lower case ". Safe off the window's thread: it only reads the Bible.</summary>
    static (int Key, string Words)[] BuildWords(BibleVersion b) =>
        b.AllVerses().OrderBy(v => v.Key)
            .Select(v => (v.Key, " " + string.Join(' ', SpokenText.Words(v.Text.Replace("[", "").Replace("]", ""))) + " ")).ToArray();

    /// <summary>Which verses have the words: the exact phrase first, then all the words anywhere, then the start of words.
    /// Pure work on its inputs, so it runs off the window's thread and the window never freezes while it looks.</summary>
    static (List<int> Keys, bool Prefix) Scan((int Key, string Words)[] idx, string[] words)
    {
        string phrase = " " + string.Join(' ', words) + " ";
        var whole = words.Distinct().Select(w => " " + w + " ").ToArray();
        var exact = idx.Where(v => v.Words.Contains(phrase, StringComparison.Ordinal)).Select(v => v.Key).ToList();
        var exactSet = exact.ToHashSet();
        var all = idx.Where(v => !exactSet.Contains(v.Key) && whole.All(w => v.Words.Contains(w, StringComparison.Ordinal))).Select(v => v.Key).ToList();
        if (exact.Count + all.Count > 0) return (exact.Concat(all).ToList(), false);
        var starts = words.Distinct().Select(w => " " + w).ToArray();   // "love your enem": the words may be the start of words
        return (idx.Where(v => starts.All(w => v.Words.Contains(w, StringComparison.Ordinal))).Select(v => v.Key).ToList(), true);
    }

    /// <summary>Starts a word search; the results appear when it is done. The returned task is for the tests to wait on.</summary>
    Task StartWordSearch(string q, bool focusList, ScriptureRef? keep = null) => _lastSearch = Logged(SearchWordsAsync(q, focusList, keep));

    /// <summary>A search nobody waits on still has its errors written to the error log, not lost.</summary>
    static async Task Logged(Task t) { try { await t; } catch (Exception ex) { App.Log(ex); } }

    /// <summary>Searches the version being used for the typed words and lists what it finds. False if nothing at all.</summary>
    /// <param name="keep">After a version change: stay on this verse if it is in the new results.</param>
    /// <returns>true: listed; false: nothing found; null: overtaken by something newer, so nothing was done.</returns>
    async Task<bool?> SearchWordsAsync(string q, bool focusList, ScriptureRef? keep = null)
    {
        int gen = ++_searchGen;
        var b = CurrentBible;
        var words = SpokenText.Words(q);
        if (b == null || words.Length == 0) return false;
        var idx = _wordIndex is { } wi && wi.Version == b ? wi.Index : null;
        _searchingGen = gen;
        var (found, index) = await Task.Run(() =>
        {
            var i = idx ?? BuildWords(b);
            return (Scan(i, words), i);
        });
        if (_searchingGen == gen) _searchingGen = -1;
        if (CurrentBible == b) _wordIndex = (b, index);   // worth keeping even if this search is out of date
        if (gen != _searchGen) return null;   // something newer was picked or searched; this one is out of date
        var keys = found.Keys;
        bool prefix = found.Prefix;
        string head;
        if (keys.Count > 0)
            head = $"{keys.Count} {(keys.Count == 1 ? "verse has" : "verses have")} {(prefix ? "words starting " : "")}“{q.Trim()}” in {b.Abbrev}"
                 + (keys.Count > MaxResults ? $" — showing the first {MaxResults}. Add a word to narrow it." : "");
        else
        {
            // No verse has every word: offer the closest, the way a misheard quote is matched.
            if (_quotes?.Find(words) is { } hit) keys.Add(hit.Key);
            if (_keys != null) keys.AddRange(_keys.Suggest(words, 12).Where(h => h.Matched >= 2).Select(h => h.Key));
            keys = keys.Distinct().Where(k => b.GetVerse(BibleVersion.Unkey(k).Book, BibleVersion.Unkey(k).Chapter, BibleVersion.Unkey(k).Verse) != null).ToList();
            if (keys.Count == 0) { OpenResults(false); return false; }   // don't leave the last search's list under "Not found"
            head = $"No verse has all of “{q.Trim()}”. Closest:";
            prefix = false;   // mark only the words typed, not every word that starts like one
        }

        var hitWords = words.ToHashSet();
        ResultsList.ItemsSource = keys.Take(MaxResults).Select(k =>
        {
            var (bk, c, v) = BibleVersion.Unkey(k);
            return new ResultItem { Ref = new ScriptureRef(bk, c, v, v), Runs = Mark(b.GetVerse(bk, c, v) ?? "", hitWords, prefix) };
        }).ToList();
        ResultsHead.Text = head;
        ResultsHead.ToolTip = head;
        OpenResults(true);
        FindNote.Text = "";
        int at = keep is null ? -1 : ResultsList.Items.Cast<ResultItem>().ToList().FindIndex(r => r.Ref == keep);
        ResultsList.SelectedIndex = Math.Max(0, at);   // previews the first (or the one kept), so Enter shows it
        ResultsList.ScrollIntoView(ResultsList.SelectedItem);
        if (focusList) FocusResult();
        return true;
    }

    /// <summary>Find: a reference goes straight to its chapter; words list every verse that has them.</summary>
    async Task FindAsync()
    {
        var q = SearchBox.Text.Trim();
        if (q.Length == 0 || _lib == null) return;
        var det = new ReferenceDetector(_lib.Reference).Detect(q);
        if (det.Count > 0)
        {
            OpenResults(false);   // also drops a word search still running
            DeselectCards();
            _selVersion = null;
            Select(det[0].Ref, "");
            FindNote.Text = "Enter shows it, the arrows move verse by verse";
            VerseList.Focus();   // so Enter shows it and the arrows move on
            return;
        }
        const string looking = "Looking…";
        FindNote.Text = looking;
        var t = SearchWordsAsync(q, focusList: true);
        _lastSearch = t;
        bool? listed;
        try { listed = await t; }
        catch (Exception ex) { App.Log(ex); listed = false; }
        if (listed == false) FindNote.Text = "Not found. Try a reference like “jn 3 16” or “Romans 8:28”, or more words from the verse.";
        else if (listed == null && FindNote.Text == looking) FindNote.Text = "";   // overtaken by something newer: don't leave "Looking…" behind
    }

    /// <summary>Splits a verse into plain and searched-for words.</summary>
    static IReadOnlyList<(string Text, bool Hit)> Mark(string text, HashSet<string> words, bool prefix)
    {
        var runs = new List<(string, bool)>();
        int i = 0;
        while (i < text.Length)
        {
            int j = i;
            bool letter = char.IsLetterOrDigit(text[i]);
            while (j < text.Length && (char.IsLetterOrDigit(text[j]) || text[j] is '\'' or '’') == letter) j++;
            if (j == i) j++;
            var piece = text[i..j];
            bool hit = letter && SpokenText.Words(piece) is { Length: 1 } w && (words.Contains(w[0]) || prefix && words.Any(x => w[0].StartsWith(x, StringComparison.Ordinal)));
            if (runs.Count > 0 && runs[^1].Item2 == hit) runs[^1] = (runs[^1].Item1 + piece, hit); else runs.Add((piece, hit));
            i = j;
        }
        return runs;
    }

    void OpenResults(bool open)
    {
        ResultsPanel.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        VerseList.Visibility = open ? Visibility.Collapsed : Visibility.Visible;
        if (!open) { ++_searchGen; bool was = _syncing; _syncing = true; ResultsList.SelectedIndex = -1; _syncing = was; }
    }

    void FocusResult()
    {
        if (ResultsList.SelectedItem == null && ResultsList.Items.Count > 0) ResultsList.SelectedIndex = 0;
        ResultsList.UpdateLayout();
        if (ResultsList.ItemContainerGenerator.ContainerFromItem(ResultsList.SelectedItem) is ListBoxItem li) li.Focus(); else ResultsList.Focus();
    }

    void Result_Selected(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || ResultsList.SelectedItem is not ResultItem r) return;
        Deselect(FoundList); Deselect(HistoryList);
        _selVersion = null;
        Select(r.Ref, "Found by its words");
    }

    void Result_DoubleClick(object sender, MouseButtonEventArgs e) { if (OnItem(sender, e) && ResultsList.SelectedItem is ResultItem) ShowByHand(); }

    /// <summary>"Open chapter": the whole chapter, this verse picked; the arrows then go verse by verse.</summary>
    void ResultChapter_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is not ResultItem r) return;
        OpenChapterOf(r);
    }

    void OpenChapterOf(ResultItem r)
    {
        DeselectCards();
        _selVersion = null;
        Select(r.Ref, "");
        OpenResults(false);
        VerseList.Focus();
        FindNote.Text = "Back to the search: press Enter in the search box again.";
    }

    void ResultsClose_Click(object sender, RoutedEventArgs e) { OpenResults(false); VerseList.Focus(); }

    /// <summary>Up and down move through the results while one of them is being previewed.</summary>
    bool StepResults(int dir)
    {
        if (!ResultsOpen || ResultsList.SelectedItem is not ResultItem r || r.Ref != _sel) return false;
        int i = Math.Clamp(ResultsList.SelectedIndex + dir, 0, ResultsList.Items.Count - 1);
        ResultsList.SelectedIndex = i;
        ResultsList.ScrollIntoView(ResultsList.SelectedItem);
        if (ResultsList.IsKeyboardFocusWithin) FocusResult();
        return true;
    }

    // ---------------- Test: searching by words as an operator would ----------------

    async Task FindChecksAsync(string dir)
    {
        var log = new System.Text.StringBuilder();
        void Is(string what, string got, string want) => log.AppendLine($"{(got == want ? "PASS" : "FAIL")}  {what}: {got}" + (got == want ? "" : $"   (wanted {want})"));
        string Live() => _onScreen ? $"{_onAir!.Display}" : "nothing";
        string Shown() => ResultsOpen ? "results" : "chapter";
        string Focus() => Keyboard.FocusedElement switch { TextBox tb when tb.TemplatedParent is ComboBox c => c.Name, FrameworkElement f => f.Name, _ => "none" };
        BibleVersion? BibleOf(string v) => _lib?[v];
        var items = () => ResultsList.Items.Cast<ResultItem>().ToList();
        string v0 = _s.Version, other = v0 == "KJV" ? (_lib!["NIV"] != null ? "NIV" : "KJV") : "KJV";
        ClearScreen(); _wordIndex = null;

        var t = System.Diagnostics.Stopwatch.StartNew();
        SearchBox.Focus(); SearchBox.Text = "love your enemies"; PressKey(Key.Enter); await _lastSearch;
        log.AppendLine($"INFO  first word search in {_s.Version} (includes reading the whole Bible once): {t.ElapsedMilliseconds} ms");
        Is("words list the verses, not one chapter", $"{Shown()}, {items().Count >= 2}", "results, True");
        string Text(ResultItem i) => string.Concat(i.Runs.Select(r => r.Text));
        int phraseCount = items().TakeWhile(i => SpokenText.Words(Text(i)) is var w && string.Join(' ', w).Contains("love your enemies")).Count();
        Is("verses with the exact phrase come first, then the rest", (phraseCount >= 3 && items().Skip(phraseCount).All(i => !string.Join(' ', SpokenText.Words(Text(i))).Contains("love your enemies"))).ToString(), "True");
        Is("Matthew 5:44 is among them", items().Any(i => i.Title == "Matthew 5:44").ToString(), "True");
        string first = items()[0].Title;
        Is("the first one is previewed, keys are on the list", $"{_sel!.Display} | list has keys {ResultsList.IsKeyboardFocusWithin}", $"{first} | list has keys True");
        Is("the words are marked in the verse", string.Join("/", items()[0].Runs.Where(r => r.Hit).Select(r => r.Text.ToLowerInvariant())).Contains("enemies").ToString(), "True");
        log.AppendLine($"INFO  {ResultsHead.Text}: {string.Join(", ", items().Take(8).Select(i => i.Title))}");
        await Task.Delay(200); Save(this, Path.Combine(dir, "find-1-results.png"));

        PressKey(Key.Down);
        Is("Down previews the next result", $"{_sel!.Display} live {Live()}", $"{items()[1].Title} live nothing");
        PressKey(Key.Enter);
        Is("Enter shows it", Live(), items()[1].Title);
        PressKey(Key.Down);
        Is("Down moves the preview only, the screen stays", $"{_sel!.Display} live {Live()}", $"{items()[2 % items().Count].Title} live {items()[1].Title}");
        PressKey(Key.Up); PressKey(Key.Up);
        Is("Up goes back", _sel!.Display, first);
        ResultsList.SelectedIndex = items().Count - 1;
        Is("a click previews it", _sel!.Display, items()[^1].Title);
        var mt = items().First(i => i.Title == "Matthew 5:44");
        RowShow_Click(new Button { DataContext = mt }, new RoutedEventArgs());
        Is("the show button on a result", Live(), "Matthew 5:44");

        ResultChapter_Click(new Button { DataContext = mt }, new RoutedEventArgs());
        Is("Open chapter: the whole chapter with the verse picked", $"{Shown()} {_sel!.Display} {_rows.Count > 40} ring {string.Join(",", VerseList.SelectedItems.Cast<VerseRow>().Select(r => r.Number))}", "chapter Matthew 5:44 True ring 44");
        PressKey(Key.Down);
        Is("then the arrows go verse by verse, the screen follows as usual", $"{_sel!.Display} live {Live()}", "Matthew 5:45 live Matthew 5:45");
        await Task.Delay(150); Save(this, Path.Combine(dir, "find-2-chapter.png"));

        SearchBox.Focus(); PressKey(Key.Enter); await _lastSearch;
        Is("Enter in the search box brings the results back", Shown(), "results");
        SearchBox.Text = "";
        Is("clearing the search brings the chapter back", Shown(), "chapter");

        SearchBox.Text = "love your enem"; await FindAsync();
        Is("the start of a word works", $"{Shown()} {items().Any(i => i.Title == "Matthew 5:44")} {ResultsHead.Text.Contains("starting")}", "results True True");
        SearchBox.Text = "for god so loved the wrld that he gave"; await FindAsync();
        Is("a misremembered quote still finds its verse", $"{Shown()} {items().Take(3).Any(i => i.Title == "John 3:16")} {ResultsHead.Text.StartsWith("No verse has all")}", "results True True");
        SearchBox.Text = "jn 3 16"; await FindAsync();
        Is("a reference still goes straight to the chapter", $"{Shown()} {_sel!.Display}", "chapter John 3:16");

        SearchBox.Text = "shepherd"; await FindAsync(); int before = items().Count;
        SetVersion(other); await _lastSearch;
        Is("changing version searches again in it", $"{Shown()} {ResultsHead.Text.EndsWith("in " + other)}", "results True");
        log.AppendLine($"INFO  'shepherd': {before} in {v0}, {items().Count} in {other}");
        SetVersion(v0); await _lastSearch;
        SearchBox.Text = "zzqx"; await FindAsync();
        Is("nonsense says so and keeps the preview", FindNote.Text.StartsWith("Not found").ToString(), "True");
        var slow = StartWordSearch("love one another", false); OpenResults(false); await slow;
        Is("a search finishing after you moved on does not pop back up", Shown(), "chapter");
        _wordIndex = null; SearchBox.Text = "love one another"; var pending = FindAsync();
        FocusBox(BookBox); TypeKeys("gal"); await pending;
        Is("typing a book while a search runs: the search gives way, no note left behind", $"{Shown()} {_sel!.Display} [{FindNote.Text}]", "chapter Galatians 1:1 []");
        VerseList.Focus();
        Browse(43, 3); _wordIndex = null; SearchBox.Text = "love one another"; pending = FindAsync();
        FocusBox(VerseBox); TypeKeys("5"); await pending;
        Is("typing a verse while a search runs: the search gives way", $"{Shown()} {_sel!.Display} [{FindNote.Text}]", "chapter John 3:5 []");
        VerseList.Focus();
        t.Restart(); SearchBox.Text = "the"; await FindAsync();
        log.AppendLine($"INFO  a very common word: {ResultsHead.Text} ({t.ElapsedMilliseconds} ms)");
        Is("a very common word is capped and says so", $"{items().Count} {ResultsHead.Text.Contains("Add a word")}", $"{MaxResults} True");

        FocusBox(BookBox); TypeKeys("rom");
        Is("typing a book brings the chapter back", $"{Shown()} {_sel!.Display}", "chapter Romans 1:1");

        // What a second reader of the code found, each tried for real:
        RowShow_Click(new Button { DataContext = _rows[0] }, new RoutedEventArgs());   // Romans 1:1 on the screen
        SearchBox.Focus(); SearchBox.Text = "grace"; PressKey(Key.Escape);
        Is("Esc in the search box clears the search and leaves the screen alone", $"[{SearchBox.Text}] live {Live()}", "[] live Romans 1:1");
        FocusBox(BookBox); BookBox.IsDropDownOpen = true; PressKey(Key.Escape);
        Is("Esc with a book list open closes the list, the screen stays", $"{BookBox.IsDropDownOpen} live {Live()}", "False live Romans 1:1");
        VerseList.Focus(); PressKey(Key.Escape);
        Is("Esc anywhere else still hides the verse", Live(), "nothing");

        _wordIndex = null; SearchBox.Text = "faith hope"; var p1 = FindAsync();
        FoundList.SelectedItem = _found.First(f => f.Title == "Philippians 4:13"); await p1;
        Is("clicking a card while a search runs: the card wins", $"{Shown()} {_sel!.Display} [{FindNote.Text}]", "chapter Philippians 4:13 []");

        _wordIndex = null; SearchBox.Text = "shepherd"; var p2 = FindAsync();
        SetVersion(other); await p2; await _lastSearch;
        Is("changing version while the first search runs: results are for the new version", $"{Shown()} {ResultsHead.Text.EndsWith("in " + other)}", "results True");
        SetVersion(v0); await _lastSearch;
        ResultsList.SelectedItem = items().First(i => i.Title == "Psalms 23:1"); var kept = _sel!.Display;   // has "shepherd" in both versions
        SetVersion(other); await _lastSearch;
        Is("changing version keeps the result being previewed", _sel!.Display, kept);
        SetVersion(v0); await _lastSearch;

        FocusBox(VerseBox); PressKey(Key.Enter);
        Is("Enter in the verse box with results open: back to the chapter, keys in the list", $"{Shown()} {Focus()}", "chapter VerseList");
        PressKey(Key.Enter);
        Is("and the second Enter shows it", Live(), kept);
        ClearScreen();

        SearchBox.Text = "shepherd"; await FindAsync();
        SearchBox.Text = "qqzzxx wwvvkk"; await FindAsync();
        Is("Not found does not leave the last search's list showing", $"{Shown()} {FindNote.Text.StartsWith("Not found")}", "chapter True");

        Browse(19, 23); FocusBox(VerseBox); TypeKeys("4");
        FoundList.SelectedItem = _found.First(f => f.Title == "Romans 8:28");
        Is("the pastor names a verse while you type one: the verse list follows, your typing stays", $"{VerseBox.Items.Count} [{Edit(VerseBox)!.Text}]", $"{BibleOf(_s.Version)!.VerseCountIn(45, 8)} [4]");
        FoundList.Focus(); FoundList.SelectedItem = null; FoundList.SelectedItem = _found.First(f => f.Title == "Philippians 4:13");
        Is("clicking a card mid-typing: typing ends, the boxes show the card's verse", $"{VerseBox.Items.Count} [{Edit(VerseBox)!.Text}]", $"{BibleOf(_s.Version)!.VerseCountIn(50, 4)} [13]");
        Browse(1, 1); FocusBox(BookBox); TypeKeys("gem"); VerseList.Focus();
        Is("letters typed but not used are put back to the real book", Edit(BookBox)!.Text, "Genesis");
        VerseList.Focus(); SearchBox.Text = ""; FindNote.Text = "";
        ClearScreen();
        File.WriteAllText(Path.Combine(dir, "find-checks.txt"), log.ToString());
    }
}
