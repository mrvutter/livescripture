using LiveScripture.Core;

/// <summary>Reading a passage aloud. "sweep": the whole KJV read out, chapter by chapter, as growing drafts and then the finished
/// piece, listing every time the app would have put up a verse nobody asked for.</summary>
static class Reading
{
    public static int Sweep(BibleLibrary lib)
    {
        var kjv = lib.Reference!;
        int read = 0; var jumps = new List<string>();
        for (int b = 1; b <= 66; b++)
            for (int c = 1; c <= kjv.ChapterCount(b); c++)
            {
                var f = new ScriptureFinder(lib, null);
                f.SetContext(new ScriptureRef(b, c, 1, 1));
                for (int v = 1; v <= kjv.VerseCountIn(b, c); v++)
                {
                    if (kjv.GetVerse(b, c, v) is not { } text) continue;
                    read++;
                    var w = text.Split(' ');
                    for (int n = 5; n < w.Length; n += 5) Note(f.OnDraft(string.Join(' ', w.Take(n))));
                    Note(f.OnFinal(text));
                    void Note(List<Detection> ds) { foreach (var d in ds.Where(d => d.GoesLive)) jumps.Add($"{Books.Get(b).Name} {c}:{v} put up {d.Ref.Display}  (heard \"{d.Heard}\")"); }
                }
            }
        foreach (var j in jumps.Take(60)) Console.WriteLine("JUMP  " + j);
        Console.WriteLine($"sweep: {read:N0} verses read, {jumps.Count} jumps to a verse nobody named");
        return jumps.Count == 0 ? 0 : 1;
    }

    /// <summary>Someone reads a passage: what goes on the screen, in order. Each line is one piece of speech, "a / b / c" its growing drafts.</summary>
    public static List<(string Label, string Got, string Want)> Follow(BibleLibrary lib)
    {
        var res = new List<(string, string, string)>();
        void Case(string label, string want, params string[] speech)
        {
            var f = new ScriptureFinder(lib, null);
            var shown = new List<string>();
            foreach (var s in speech)
            {
                var drafts = s.Split(" / ");
                foreach (var d in drafts) Take(f.OnDraft(d));
                Take(f.OnFinal(drafts[^1]));
            }
            void Take(List<Detection> ds)
            {
                foreach (var d in ds.Where(d => d.GoesLive))
                {
                    var first = $"{d.Ref.Chapter}:{d.Ref.VerseFrom}";   // the window starts a passage at its first verse
                    if (shown.Count == 0 || shown[^1] != first) shown.Add(first);
                }
            }
            res.Add((label, string.Join(" ", shown), want));
        }
        const string open = "Matthew chapter two verse one to sixteen";
        var kjv = lib.Reference!;
        string V(int v) => kjv.GetVerse(40, 2, v)!;
        Case("a passage starts at its first verse and stays there while it is read", "2:1", open, V(1));
        Case("next verse", "2:1 2:2", open, V(1), "Next verse");
        Case("next verse in growing drafts moves once", "2:1 2:2", open, "next / next verse / next verse please / the next verse please read");
        Case("heard, lost and heard again: still once", "2:1 2:2", open, "next verse / next first / next verse");
        Case("next verse said twice in a row is one request", "2:1 2:2", open, "Next verse. Next verse please.");
        Case("next verse, a pause, next verse: two requests", "2:1 2:2 2:3", open, "Next verse.", "Next verse.");
        Case("a number, then next verse", "2:1 2:3 2:4 2:5", open, "Verse three.", "next verse / the next verse", "Next verse.");
        Case("next verse, verse two", "2:1 2:2", open, "next verse / next verse verse two / next verse, verse two. When the");
        Case("next verse three (one breath)", "2:1 2:2 2:3", open, "verse two and", "Next verse three now");
        Case("next verse. One thing...", "2:1 2:2", open, "Next verse. One more thing, church");
        Case("two moves in one long piece", "2:1 2:2 2:3", open, "next verse " + V(2) + " next verse " + V(3));
        Case("a pause between the two words", "2:1 2:2", open, "And the next", "verse please.");
        Case("a number jumps straight there", "2:1 2:10 2:11", open, "verse ten " + V(10), "verse eleven " + V(11));
        Case("previous verse", "2:1 2:2 2:1", open, "next verse", "go back to the previous verse");
        Case("counting carries on across the chapter's end", "2:23 3:1", "Matthew two verse twenty three", "next verse");
        Case("the whole passage read by calling each verse", string.Join(" ", Enumerable.Range(1, 16).Select(n => "2:" + n)),
            new[] { open }.Concat(Enumerable.Range(1, 16).SelectMany(n => n == 1 ? new[] { V(1) } : new[] { n % 2 == 0 ? "Next verse." : $"Verse {n}.", V(n) })).ToArray());
        Case("the passage made out differently at the end does not pull the reader back", "2:1 2:2", "Matthew chapter two verse one to six and / Matthew chapter two verse one to six and verse two " + V(2) + " / Matthew chapter two verse one to sixteen and verse two " + V(2));
        Case("next verse with no passage does nothing", "", "What does the next verse of your life look like");
        Case("the word verse alone does nothing", "2:1", open, "this verse is a powerful verse");
        return res;
    }
}
