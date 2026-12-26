namespace LiveScripture.Core;

/// <summary>
/// Finds Bible references in spoken text: "John chapter three verse sixteen", "Romans 8:28",
/// "first Corinthians thirteen four through seven", "Psalm one hundred and nineteen", "John 316".
/// Remembers the last book and chapter so "look at verse twenty" means the same chapter.
/// </summary>
public sealed class ReferenceDetector
{
    readonly BibleVersion? _limits;   // chapter/verse counts, to throw away impossible references
    public ScriptureRef? Context { get; private set; }
    DateTime _contextAt;

    public ReferenceDetector(BibleVersion? limits) { _limits = limits; }

    /// <summary>Live speech, not typed text: a book heard only by its typed short form ("song" for Song of Solomon,
    /// "is" for Isaiah) is an everyday word, so like "Mark" it needs a chapter and a verse.</summary>
    public bool Spoken { get; init; }

    /// <summary>Also report "next verse", "previous verse", "go back two verses" (Detection.Step). Whoever asks works out which verse that is.</summary>
    public bool Steps { get; init; }

    public void SetContext(ScriptureRef r) { Context = r; _contextAt = DateTime.UtcNow; }

    static readonly HashSet<string> RangeWords = new() { "-", "to", "through", "thru", "till", "until" };
    static readonly HashSet<string> VerseWords = new() { "verse", "verses", "vs", "v" };
    static readonly HashSet<string> ChapterWords = new() { "chapter", "chapters", "chap", "ch" };

    /// <param name="commit">false for a draft: report what is there but don't move the "current chapter".</param>
    /// <param name="oldTokens">How many tokens at the start were already searched last time (kept only so that a reference
    /// split by a pause joins up). A reference lying wholly inside them is old news and is not reported again.</param>
    public List<Detection> Detect(string text, bool commit = true, int oldTokens = 0)
    {
        var toks = SpokenText.Tokenize(text);
        var found = new List<Detection>();
        // Read left to right, so "John 3:16 … verse 17 … Romans 8:1" keeps verse 17 in John.
        var ctx = Context != null && DateTime.UtcNow - _contextAt < TimeSpan.FromMinutes(15) ? Context : null;

        int stepEnd = -9, stepDir = 0, wentBack = -9;
        for (int i = 0; i < toks.Count; i++)
        {
            if (Steps && ctx != null && StepAt(toks, i) is var (dir, used) && dir != 0)
            {
                // "Next verse. Next verse, please" in one breath is one request said twice; after a pause it is a new one.
                bool fresh = i + used > oldTokens, again = dir == stepDir && i - stepEnd <= 2;
                // "Go back" ... "to the previous verse": a pause in the middle of one request, already acted on.
                if (wentBack >= 0 && i - wentBack <= 2 && toks[wentBack] == "to") again = true;
                if (fresh) { stepEnd = i + used; stepDir = dir; }
                if (toks[i] == GoBack) wentBack = i + 1;
                if (fresh && !again) found.Add(new Detection(ctx, DetectionKind.SameChapter, 0.8, string.Join(' ', toks.Skip(i).Take(used))) { Step = dir });
                i += used - 1;
                continue;
            }
            int j = i;
            ScriptureRef? r = null;
            var kind = DetectionKind.SaidReference;
            double conf = 0;

            var (book, len) = MatchBook(toks, i);
            // "Is" is the typed short form of Isaiah. Spoken it is only "is": "his number is 666", "this is chapter two verse five".
            if (Spoken && len == 1 && toks[i] == "is") book = null;
            if (book != null)
            {
                j = i + len;
                r = ReadChapterVerse(toks, ref j, book, out bool saidChapter);
                if (r == null) continue;
                bool everyday = book.CommonWord || Spoken && !SaidInFull(toks, i, len, book);
                if (everyday && r.WholeChapter && !saidChapter) continue;   // "Mark 4" is too likely to be a name
                // A typed short form heard on its own ("mic one two", "our song 2 5", "Dan 3 30") is a book only with "chapter", "verse" or a colon.
                if (Spoken && len == 1 && !SaidInFull(toks, i, len, book) && !toks.Skip(i).Take(j - i).Any(t => ChapterWords.Contains(t) || VerseWords.Contains(t) || t == ":")) continue;
                conf = r.WholeChapter ? 0.75 : 0.95;
                if (book.CommonWord) conf -= 0.1;
            }
            else if (ctx != null)
            {
                // Follow-ups without a book: "verse twenty", "verses five to seven", "chapter nine verse two".
                r = ReadFollowUp(toks, i, ref j, ctx);
                if (r == null || !IsValid(r)) continue;
                kind = DetectionKind.SameChapter;
                conf = 0.8;
            }
            if (r == null) continue;

            bool isNew = j > oldTokens;
            if (isNew)
            {
                found.Add(new Detection(r, kind, conf, string.Join(' ', toks.Skip(i).Take(j - i))) { AtEnd = OnlyLinkWordsAfter(toks, j), Return = i > 0 && (toks[i - 1] == "back" || i > 1 && toks[i - 1] == "to" && toks[i - 2] == "back") });
                ctx = r; stepDir = 0;
                if (commit) SetContext(r);
            }
            i = j - 1;
        }
        return found;
    }

    /// <summary>Stands for "Go back." said as a sentence of its own (ScriptureFinder puts it in).</summary>
    public const string GoBack = "goback";

    /// <summary>How many verses to move and how many words said it: "next verse" +1, "previous verse" -1, "go back two verses" -2,
    /// "one verse back", "the verse before that". 0 for anything else.</summary>
    static (int By, int Used) StepAt(List<string> toks, int i)
    {
        string At(int k) => k >= 0 && k < toks.Count ? toks[k] : "";
        bool Verse(int k) => At(k) is "verse" or "verses";
        (int N, int Used) Count(int k)
        {
            if (At(k) == "a" && At(k + 1) == "verse") return (1, 1);
            var (n, u) = SpokenText.ReadNumber(toks, k);
            return n is >= 1 and <= 20 ? (n, u) : (0, 0);
        }

        if (At(i) == GoBack) return (-1, 1);
        if (NextOrPrevious(toks, i) is var one && one != 0) return (one, 2);
        if (At(i) is "back" or "forward")
        {
            int dir = At(i) == "back" ? -1 : 1, k = i + 1;
            if (Count(k) is { Used: > 0 } c && Verse(k + c.Used)) return (dir * c.N, 1 + c.Used + 1);   // "back two verses"
            if (dir < 0 && At(k) == "to")
            {
                k += At(k + 1) == "the" ? 2 : 1;
                if (NextOrPrevious(toks, k) == -1 || At(k) == "previous" && At(k + 1) == "one") return (-1, k + 2 - i);
            }
            return (0, 0);
        }
        // "two verses back", but not "two verses back to back"
        if (Count(i) is { Used: > 0 } m && Verse(i + m.Used) && At(i + m.Used + 1) is "back" or "forward" && At(i + m.Used + 2) != "to")
            return (At(i + m.Used + 1) == "back" ? -m.N : m.N, m.Used + 2);
        if (At(i) == "verse" && At(i - 1) == "the" && At(i + 1) == "before" && (At(i + 2) is "that" or "it" || At(i + 2) == "this" && At(i + 3) == "one"))
            return (-1, 3);
        return (0, 0);
    }

    /// <summary>+1 for "next verse", -1 for "previous verse", 0 for anything else. With a number after it ("next verse,
    /// verse three" is two things, "next verse three" is one) the number says it better, except "one": "Next verse. One thing..."</summary>
    static int NextOrPrevious(List<string> toks, int i)
    {
        if (i >= toks.Count) return 0;
        int dir = toks[i] is "next" or "following" ? 1 : toks[i] == "previous" ? -1 : 0;
        if (dir == 0 || i + 1 >= toks.Count || toks[i + 1] != "verse") return 0;
        var (n, used) = SpokenText.ReadNumber(toks, i + 2);
        return used > 0 && n != 1 ? 0 : dir;
    }

    static ScriptureRef? ReadFollowUp(List<string> toks, int i, ref int j, ScriptureRef ctx)
    {
        if (ChapterWords.Contains(toks[i]))
        {
            var (c, cu) = SpokenText.ReadNumber(toks, i + 1);
            int k = i + 1 + cu;
            if (cu == 0 || k >= toks.Count || !(VerseWords.Contains(toks[k]) || toks[k] == ":")) return null;
            var (v, vu) = SpokenText.ReadNumber(toks, k + 1);
            if (vu == 0) return null;
            j = k + 1 + vu;
            return new ScriptureRef(ctx.Book, c, v, ReadRangeEnd(toks, ref j, v));
        }
        if (VerseWords.Contains(toks[i]) && toks[i] != "v")
        {
            var (v, vu) = SpokenText.ReadNumber(toks, i + 1);
            if (vu == 0) return null;
            j = i + 1 + vu;
            return new ScriptureRef(ctx.Book, ctx.Chapter, v, ReadRangeEnd(toks, ref j, v));
        }
        return null;
    }

    /// <summary>The book was heard by one of its spoken names, not only by a short form made for typing.</summary>
    static bool SaidInFull(List<string> toks, int i, int len, BookInfo book)
    {
        int skip = book.IsNumbered ? 1 : 0;
        var said = string.Join(' ', toks.Skip(i + skip).Take(len - skip));
        return book.Spoken.Contains(said);
    }

    static (BookInfo? Book, int Len) MatchBook(List<string> toks, int i)
    {
        int start = i;
        // "the book of romans", "the gospel of john", "the epistle to the hebrews"
        foreach (var (pt, book) in Books.Patterns)
        {
            if (start + pt.Length > toks.Count) continue;
            bool ok = true;
            for (int k = 0; k < pt.Length && ok; k++) ok = toks[start + k] == pt[k];
            if (ok) return (book, pt.Length);
        }
        return (null, 0);
    }

    ScriptureRef? ReadChapterVerse(List<string> toks, ref int j, BookInfo book, out bool saidChapter)
    {
        saidChapter = false;
        int start = j;
        if (j < toks.Count && ChapterWords.Contains(toks[j])) { saidChapter = true; j++; }
        var (c, cu) = SpokenText.ReadNumber(toks, j);
        if (cu == 0) { j = start; return null; }
        j += cu;

        // "John 316" (speech recognition dropped the colon): split when the whole number is not a chapter.
        if (cu == 1 && toks[j - 1].All(char.IsDigit) && c > ChapterCount(book.Number) && toks[j - 1].Length >= 3)
        {
            var s = toks[j - 1];
            for (int cut = 1; cut < s.Length; cut++)
            {
                int cc = int.Parse(s[..cut]), vv = int.Parse(s[cut..]);
                var guess = new ScriptureRef(book.Number, cc, vv, vv);
                if (vv > 0 && IsValid(guess)) return guess with { VerseTo = ReadRangeEnd(toks, ref j, vv) };
            }
            j = start; return null;
        }

        int v = 0;
        int k = j;
        if (k < toks.Count && toks[k] == "and" && k + 1 < toks.Count && VerseWords.Contains(toks[k + 1])) k++;
        if (k < toks.Count && (toks[k] == ":" || VerseWords.Contains(toks[k])))
        {
            var (vv, vu) = SpokenText.ReadNumber(toks, k + 1);
            if (vu > 0) { v = vv; j = k + 1 + vu; }
        }
        else if (k < toks.Count && toks[k] == "and" && (!book.CommonWord || saidChapter) && SpokenText.ReadNumber(toks, k + 1) is { Used: > 0 } av && av.Value != c + 1
                 && IsValid(new ScriptureRef(book.Number, c, av.Value, av.Value)))
        {
            // "second Corinthians five and seventeen" is 5:17; "Romans eight and nine" is two chapters. Books that are
            // everyday words need "chapter" too: "he acts two and four years old" is not Acts 2:4.
            v = av.Value; j = k + 1 + av.Used;
        }
        else
        {
            // "romans eight twenty eight": a second number straight after the chapter is the verse
            var (vv, vu) = SpokenText.ReadNumber(toks, j);
            if (vu > 0) { v = vv; j += vu; }
        }

        var r = new ScriptureRef(book.Number, c, v, v);
        if (v > 0) r = r with { VerseTo = ReadRangeEnd(toks, ref j, v) };
        if (!IsValid(r))
        {
            // The "verse" might have been a stray number ("Psalm 23 five times"): keep the chapter only.
            var chapterOnly = new ScriptureRef(book.Number, c, 0, 0);
            if (IsValid(chapterOnly)) return chapterOnly;
            j = start; return null;
        }
        return r;
    }

    static int ReadRangeEnd(List<string> toks, ref int j, int from)
    {
        if (j < toks.Count && (RangeWords.Contains(toks[j]) || toks[j] == "and"))
        {
            var (to, tu) = SpokenText.ReadNumber(toks, j + 1);
            // "sixteen and seventeen" is a passage; "sixteen and forty" is not twenty-five verses.
            if (tu > 0 && to > from && to <= from + (toks[j] == "and" ? 1 : 40)) { j += 1 + tu; return to; }
        }
        return from;
    }

    int ChapterCount(int book) => _limits?.ChapterCount(book) ?? 150;

    bool IsValid(ScriptureRef r)
    {
        if (r.Chapter < 1) return false;
        if (_limits == null) return r.Chapter <= 150 && r.VerseFrom <= 176;
        if (r.Chapter > _limits.ChapterCount(r.Book)) return false;
        if (r.WholeChapter) return true;
        int n = _limits.VerseCountIn(r.Book, r.Chapter);
        return r.VerseFrom >= 1 && r.VerseFrom <= n && r.VerseTo <= n;
    }

    // Words that mean more numbers are coming: "one hundred and…", "verse…", "four to…".
    static readonly HashSet<string> LinkWords = new() { "and", "to", "through", "thru", "till", "until", "-", ":", "verse", "verses", "chapter", "hundred", "v", "vs" };

    /// <summary>True when nothing but linking words follows position j, i.e. the reference may still be growing.</summary>
    static bool OnlyLinkWordsAfter(IReadOnlyList<string> toks, int j)
    {
        for (int k = j; k < toks.Count; k++) if (!LinkWords.Contains(toks[k])) return false;
        return true;
    }
}
