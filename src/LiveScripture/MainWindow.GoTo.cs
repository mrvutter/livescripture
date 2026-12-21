using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using LiveScripture.Core;

namespace LiveScripture;

/// <summary>
/// Book, chapter and verse can be typed: "gen", Tab (or Space), "10", Tab, "33", Enter, Enter.
///  - The book box completes the name as you type (gen → Genesis, 1 s → 1 Samuel, jn → John), and the chapter list and
///    preview follow at once.
///  - Tab or Space moves on to the next box; the chapter and verse boxes take numbers (the verse also a range, 3-5).
///  - The preview changes as you type. Enter in the verse box confirms and moves to the verse list; Enter again shows it.
/// The lists still open with a click, as before.
/// </summary>
public partial class MainWindow
{
    /// <summary>The box the operator is typing in. While they type, its text is theirs: nothing else may overwrite it.</summary>
    ComboBox? _typing;
    bool _completing;
    Key _lastKey;
    /// <summary>Shift, Ctrl… held down. The test's pretend key presses set this, so a real key someone holds while it runs cannot leak in.</summary>
    ModifierKeys? _testModifiers;
    ModifierKeys Mods => _testModifiers ?? Keyboard.Modifiers;

    void SetUpGoTo()
    {
        foreach (var box in new[] { BookBox, ChapterBox, VerseBox })
        {
            box.PreviewKeyDown += GoTo_PreviewKeyDown;
            box.PreviewTextInput += GoTo_PreviewTextInput;
            box.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(GoTo_TextChanged));
            box.AddHandler(UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler((_, e) =>
            {
                if (e.NewFocus is TextBox tb && e.OldFocus is not ComboBoxItem) Dispatcher.BeginInvoke(tb.SelectAll);
            }), true);
            // Leaving the box (not just moving into its own list) ends typing at once, before whatever was clicked acts.
            box.LostKeyboardFocus += (_, e) => { if (_typing == box && !IsInside(box, e.NewFocus)) EndTyping(); };
        }
    }

    static bool IsInside(ComboBox box, IInputElement? f) =>
        f is DependencyObject d && (box.IsAncestorOf(d) || d is ComboBoxItem ci && ItemsControl.ItemsControlFromItemContainer(ci) == box);

    static TextBox? Edit(ComboBox box) { box.ApplyTemplate(); return box.Template?.FindName("PART_EditableTextBox", box) as TextBox; }

    /// <summary>The part the operator typed, without the name the box filled in after it.</summary>
    static string Typed(ComboBox box)
    {
        var tb = Edit(box);
        if (tb == null) return box.Text;
        return tb.SelectionLength > 0 && tb.SelectionStart + tb.SelectionLength == tb.Text.Length ? tb.Text[..tb.SelectionStart] : tb.Text;
    }

    static string Norm(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();

    /// <summary>The book a few typed letters stand for: the start of its name, its short form, or a usual abbreviation.</summary>
    BookInfo? MatchBook(string typed)
    {
        var n = Norm(typed);
        if (n.Length == 0) return null;
        var b = Books.All.FirstOrDefault(x => Norm(x.Name).StartsWith(n, StringComparison.Ordinal)) ?? Books.All.FirstOrDefault(x => Norm(x.Short).StartsWith(n, StringComparison.Ordinal));
        if (b != null || n.Length < 2 || _lib?.Reference is not { } reference) return b;
        var d = new ReferenceDetector(reference).Detect(typed.Trim() + " 1:1");
        return d.Count > 0 ? Books.Get(d[0].Ref.Book) : null;
    }

    void GoTo_PreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var box = (ComboBox)sender;
        if (box != BookBox && !e.Text.All(c => char.IsDigit(c) || (box == VerseBox && c == '-'))) { e.Handled = true; return; }
        _typing = box;
        OpenResults(false);
    }

    void GoTo_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var box = (ComboBox)sender;
        _lastKey = e.Key;
        if (box.IsDropDownOpen && e.Key is Key.Up or Key.Down or Key.Enter) return;   // moving in the open list
        if (e.Key is Key.Up or Key.Down) { EndTyping(); return; }                       // stepping through the list as before
        if (e.Key is Key.Back or Key.Delete) { _typing = box; return; }
        if (e.Key == Key.Tab && Mods == ModifierKeys.Shift)   // Shift+Tab: back to the box before
        {
            if (box == BookBox) return;
            e.Handled = true;
            EndTyping();
            FocusBox(box == VerseBox ? ChapterBox : BookBox);
            return;
        }
        bool move = e.Key == Key.Tab && Mods == ModifierKeys.None
                 || e.Key == Key.Enter
                 || e.Key == Key.Space && (box != BookBox || Typed(box).Any(char.IsLetter) && MatchBook(Typed(box)) != null);
        if (!move) return;
        e.Handled = true;
        if (box == BookBox) CommitBook();
        else if (box == ChapterBox) CommitChapter();
        else CommitVerse(e.Key == Key.Enter);
    }

    void GoTo_TextChanged(object sender, TextChangedEventArgs e)
    {
        var box = (ComboBox)sender;
        if (_completing || _typing != box || _lib == null) return;
        var tb = Edit(box);
        if (tb == null) return;
        var text = tb.Text;
        if (box == BookBox)
        {
            var m = MatchBook(text);
            if (m == null) return;
            if (_lastKey is not (Key.Back or Key.Delete) && m.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase) && text.Length < m.Name.Length)
            {
                _completing = true;
                tb.Text = m.Name;
                tb.Select(text.Length, m.Name.Length - text.Length);
                _completing = false;
            }
            if (m.Number != _browsing.Book) Browse(m.Number, 1);
        }
        else if (box == ChapterBox)
        {
            if (int.TryParse(text, out int c) && c >= 1 && c <= ChapterBox.Items.Count && c != _browsing.Chapter) Browse(_browsing.Book, c);
        }
        else if (ParseVerses(text) is { } v) { DeselectCards(); Select(new ScriptureRef(_browsing.Book, _browsing.Chapter, v.From, v.To), ""); }
    }

    (int From, int To)? ParseVerses(string text)
    {
        int max = _rows.Count > 0 ? _rows.Max(r => r.To) : 0;
        var parts = text.Split('-', StringSplitOptions.TrimEntries);
        if (!int.TryParse(parts[0], out int a) || a < 1 || a > max) return null;
        int b = a;
        if (parts.Length > 1 && parts[1].Length > 0 && (!int.TryParse(parts[1], out b) || b < a)) return null;
        return (a, Math.Min(b, max));
    }

    void CommitBook()
    {
        var m = MatchBook(Typed(BookBox)) ?? MatchBook(BookBox.Text);
        EndTyping();
        if (m == null) { FindNote.Text = "No book starts like that. Try the first letters of its name, like gen, ps or 1 cor."; FocusBox(BookBox); return; }
        FindNote.Text = "";
        if (m.Number != _browsing.Book) Browse(m.Number, 1);
        ShowGoToTexts();
        FocusBox(ChapterBox);
    }

    void CommitChapter()
    {
        EndTyping();
        FocusBox(VerseBox);
    }

    void CommitVerse(bool enter)
    {
        bool ok = ParseVerses(VerseBox.Text) != null;
        EndTyping();
        if (!ok) { FocusBox(VerseBox); return; }
        OpenResults(false);   // the chapter, so the second Enter has somewhere to go
        VerseList.Focus();
        if (enter) FindNote.Text = "Press Enter again to show it. The arrows move verse by verse.";
    }

    /// <summary>Typing is over: the boxes show the chapter and verses that are really previewed.</summary>
    void EndTyping() { _typing = null; ShowGoToTexts(); }

    void FocusBox(ComboBox box) { if (Edit(box) is { } tb) { tb.Focus(); tb.SelectAll(); } }

    /// <summary>Puts book, chapter and verse in the three boxes, leaving alone the one being typed in.</summary>
    void ShowGoToTexts()
    {
        bool was = _syncing; _syncing = true; _completing = true;
        try
        {
            // Text set as well: after typing, the selection may already be right while the box still shows the typed letters.
            if (_typing != BookBox && _browsing.Book >= 1) { BookBox.SelectedIndex = _browsing.Book - 1; BookBox.Text = Books.Get(_browsing.Book).Name; }
            if (_typing != ChapterBox && _browsing.Chapter >= 1)
            {
                ChapterBox.SelectedIndex = Math.Min(_browsing.Chapter, ChapterBox.Items.Count) - 1;
                ChapterBox.Text = _browsing.Chapter.ToString();
            }
            if (_typing != VerseBox)
            {
                var t = _sel == null || _sel.Book != _browsing.Book || _sel.Chapter != _browsing.Chapter ? "" :
                    _sel.VerseFrom == _sel.VerseTo ? $"{_sel.VerseFrom}" : $"{_sel.VerseFrom}-{_sel.VerseTo}";
                if (VerseBox.Text != t) { VerseBox.SelectedIndex = -1; VerseBox.Text = t; }
            }
        }
        finally { _syncing = was; _completing = false; }
    }

    /// <summary>The verse list always matches the chapter, even when the chapter changes while someone is typing a verse
    /// (the pastor named another one): what they typed stays as it was.</summary>
    void RefillVerseBox()
    {
        var tb = Edit(VerseBox);
        string? typed = _typing == VerseBox ? tb?.Text : null;
        int caret = tb?.CaretIndex ?? 0;
        bool was = _completing; _completing = true;
        try
        {
            VerseBox.Items.Clear();
            int last = _rows.Count > 0 ? _rows.Max(r => r.To) : 0;
            for (int v = 1; v <= last; v++) VerseBox.Items.Add(v);
            if (typed != null && tb != null && tb.Text != typed) { tb.Text = typed; tb.CaretIndex = Math.Min(caret, typed.Length); }
        }
        finally { _completing = was; }
    }

    void VerseBox_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing || _typing == VerseBox || VerseBox.SelectedItem is not int v) return;
        OpenResults(false);
        DeselectCards();
        Select(new ScriptureRef(_browsing.Book, _browsing.Chapter, v, v), "");
    }

    // ---------------- Test: typing as an operator would ----------------

    /// <summary>Sends a key the way the keyboard would: the window sees it first, then the box, then it bubbles back.</summary>
    bool PressKey(Key k)
    {
        _testModifiers = ModifierKeys.None;
        try
        {
            var target = Keyboard.FocusedElement as UIElement ?? this;
            var src = PresentationSource.FromVisual(this)!;
            var a = new KeyEventArgs(Keyboard.PrimaryDevice, src, 0, k) { RoutedEvent = Keyboard.PreviewKeyDownEvent };
            target.RaiseEvent(a);
            if (a.Handled) return true;
            var b = new KeyEventArgs(Keyboard.PrimaryDevice, src, 0, k) { RoutedEvent = Keyboard.KeyDownEvent };
            target.RaiseEvent(b);
            return b.Handled;
        }
        finally { _testModifiers = null; }
    }

    /// <summary>Types text one character at a time into whatever has the keyboard, as a person would.</summary>
    void TypeKeys(string text)
    {
        Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);   // what a person's pause lets happen
        foreach (var c in text)
        {
            if (c == ' ' && PressKey(Key.Space)) continue;
            if (Keyboard.FocusedElement is IInputElement el)
                TextCompositionManager.StartComposition(new TextComposition(InputManager.Current, el, c.ToString()));
        }
    }

    async Task GoToChecksAsync(string dir)
    {
        var log = new System.Text.StringBuilder();
        void Is(string what, string got, string want) => log.AppendLine($"{(got == want ? "PASS" : "FAIL")}  {what}: {got}" + (got == want ? "" : $"   (wanted {want})"));
        string Live() => _onScreen ? $"{_onAir!.Display}" : "nothing";
        string Boxes() => $"[{Edit(BookBox)?.Text}] [{Edit(ChapterBox)?.Text}] [{Edit(VerseBox)?.Text}]";
        string Focus() => Keyboard.FocusedElement switch { TextBox t when t.TemplatedParent is ComboBox c => c.Name, FrameworkElement f => f.Name, _ => "none" };
        ClearScreen();
        Activate(); await Task.Delay(200);

        FocusBox(BookBox); TypeKeys("gen"); await Task.Delay(150);
        Is("gen completes to Genesis, the rest highlighted", $"{Edit(BookBox)!.Text} | {Edit(BookBox)!.SelectedText}", "Genesis | esis");
        Is("the chapter list and preview follow at once", _sel!.Display, "Genesis 1:1");
        Save(this, Path.Combine(dir, "goto-1-book.png"));
        PressKey(Key.Tab);
        Is("Tab moves to the chapter box", Focus(), "ChapterBox");
        TypeKeys("10"); await Task.Delay(100);
        Is("typing the chapter shows it", _sel!.Display, "Genesis 10:1");
        TypeKeys(" ");
        Is("Space moves to the verse box", Focus(), "VerseBox");
        TypeKeys("3"); TypeKeys("2"); await Task.Delay(150);
        Is("typing the verse previews it as you go", _sel!.Display + " | " + Boxes(), "Genesis 10:32 | [Genesis] [10] [32]");
        Save(this, Path.Combine(dir, "goto-2-verse.png"));
        PressKey(Key.Enter);
        Is("first Enter confirms, nothing goes up yet", $"{Live()} focus {Focus()}", "nothing focus VerseList");
        PressKey(Key.Enter); await Task.Delay(150);
        Is("second Enter shows it", Live(), "Genesis 10:32");
        Save(this, Path.Combine(dir, "goto-3-shown.png"));

        FocusBox(BookBox); TypeKeys("1 cor"); PressKey(Key.Tab); TypeKeys("13"); PressKey(Key.Tab); TypeKeys("4-7");
        Is("numbered book with a space, and a range", _sel!.Display + " | " + Boxes(), "1 Corinthians 13:4-7 | [1 Corinthians] [13] [4-7]");
        PressKey(Key.Enter); PressKey(Key.Enter);
        Is("range shown", Live(), "1 Corinthians 13:4-7");

        FocusBox(BookBox); TypeKeys("jn 3 16"); PressKey(Key.Enter); PressKey(Key.Enter);
        Is("short forms work (jn), Space between all three", Live() + " | " + Boxes(), "John 3:16 | [John] [3] [16]");

        FocusBox(BookBox); TypeKeys("ps"); PressKey(Key.Tab); TypeKeys("abc23x"); 
        Is("letters are ignored in the chapter box", Edit(ChapterBox)!.Text, "23");
        PressKey(Key.Tab); TypeKeys("999");
        Is("a verse past the end changes nothing", _sel!.Display, "Psalms 23:1");
        FocusBox(VerseBox); TypeKeys("6"); PressKey(Key.Enter);
        Is("after a wrong verse, a right one still works", _sel!.Display, "Psalms 23:6");

        FocusBox(BookBox); TypeKeys("zzz"); PressKey(Key.Tab);
        Is("an unknown book keeps the box and says why", $"{Focus()} | {FindNote.Text.StartsWith("No book")}", "BookBox | True");
        VerseList.Focus(); FindNote.Text = "";
        Is("leaving the box shows the book being previewed", Boxes() + " " + _sel!.Display, "[Zephaniah] [1] [1] Zephaniah 1:1");

        BookBox.SelectedIndex = 42; await Task.Delay(50);
        Is("choosing from the list still works", _sel!.Display + " | " + Boxes(), "John 1:1 | [John] [1] [1]");
        ClearScreen();
        File.WriteAllText(Path.Combine(dir, "goto-checks.txt"), log.ToString());
    }
}
