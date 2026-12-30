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

    /// <summary>"pieces": every version read out in pieces broken anywhere, as pauses do, each piece a finished sentence of its own.
    /// Nothing may move or go up. Prints places only, never the text.</summary>
    public static int Pieces(BibleLibrary lib)
    {
        int total = 0, bad = 0, moved = 0;
        foreach (var bible in lib.Versions)
        {
            int pieces = 0; var jumps = new List<string>();
            for (int b = 1; b <= 66; b++)
                for (int c = 1; c <= bible.ChapterCount(b); c++)
                {
                    var words = Enumerable.Range(1, bible.VerseCountIn(b, c)).Select(v => bible.GetVerse(b, c, v)).Where(t => t != null)
                        .SelectMany(t => t!.Split(' ', StringSplitOptions.RemoveEmptyEntries)).ToArray();
                    void Read(IEnumerable<string> parts)
                    {
                        var f = new ScriptureFinder(lib, null);
                        f.SetContext(new ScriptureRef(b, c, 2, 2));
                        foreach (var p in parts)
                        {
                            pieces++;
                            foreach (var d in f.OnDraft(p).Concat(f.OnFinal(p)).Where(d => d.GoesLive))
                            {
                                if (d.Step != 0) { moved++; Console.WriteLine($"MOVED  {bible.Abbrev} {Books.Get(b).Name} {c} (heard \"{d.Heard}\")"); }
                                jumps.Add($"{bible.Abbrev} {Books.Get(b).Name} {c} put up {d.Ref.Display}  (heard \"{d.Heard}\")");
                            }
                        }
                    }
                    foreach (int size in new[] { 2, 3, 5, 8 })
                        for (int from = 0; from < (size == 2 ? 2 : 1); from++)
                            Read(words.Skip(from).Chunk(size).Select(x => string.Join(' ', x)));
                    Read(System.Text.RegularExpressions.Regex.Split(string.Join(' ', words), @"(?<=[.,;:!?])\s+").Where(x => x.Length > 0));
                }
            foreach (var j in jumps.Distinct()) Console.WriteLine("JUMP  " + j);
            Console.WriteLine($"pieces: {bible.Abbrev}: {pieces:N0} pieces, {jumps.Count} jumps");
            total += pieces; bad += jumps.Count;
        }
        Console.WriteLine($"pieces: {total:N0} in all, {moved} times moved by the Bible's own words, {bad} other places named in the text itself");
        return moved == 0 ? 0 : 1;
    }

    /// <summary>"asked": the other side of "pieces". Where the Bible itself says "go back", every verse of the chapter is read to its end
    /// and then someone asks to go back: how often is that taken for reading?</summary>
    public static int Asked(BibleLibrary lib)
    {
        int asked = 0; var missed = new List<string>();
        foreach (var bible in lib.Versions)
        {
            var f = new ScriptureFinder(lib, null);
            for (int b = 1; b <= 66; b++)
                for (int c = 1; c <= bible.ChapterCount(b); c++)
                {
                    var verses = Enumerable.Range(1, bible.VerseCountIn(b, c)).Select(v => (v, Text: bible.GetVerse(b, c, v))).Where(x => x.Text != null).ToList();
                    if (!verses.Any(x => x.Text!.Contains("go back", StringComparison.OrdinalIgnoreCase))) continue;
                    foreach (var (v, text) in verses)
                        foreach (var ask in new[] { "Go back.", "Let us go back.", "Okay so go back.", "And now go back.", "Can you go back." })
                        {
                            if (b == 1 && c == 1 && v == 1) continue;
                            f.OnFinal(text!); f.SetContext(new ScriptureRef(b, c, v, v));
                            asked++;
                            if (v > 1 && !f.OnFinal(ask).Any(d => d.Step < 0)) missed.Add($"{bible.Abbrev} {Books.Get(b).Name} {c}:{v} \"{ask}\"");
                        }
                }
        }
        foreach (var m in missed.Take(20)) Console.WriteLine("MISSED  " + m);
        Console.WriteLine($"asked: {asked:N0} times in chapters that say it themselves, {missed.Count} taken for reading");
        return 0;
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
        string vow = kjv.GetVerse(7, 11, 35)!;
        Case("\"go back\" read out of the verse, broken by a pause: not a request", "11:35", "Judges eleven verse thirty five", vow[..vow.IndexOf("go back")], "go back.");
        Case("the same words quoted from another chapter", "2:1", open, vow[..vow.IndexOf("go back")], "Go back.");
        Case("asked for in that same chapter: it works", "11:35 11:34", "Judges eleven verse thirty five", vow, "Go back.");
        Case("asked for right after reading a verse", "2:12 2:11", "Matthew two verse twelve", V(12), "Go back.");
        Case("the number is 666 is not Isaiah", "2:1", open, "and his number is 666", "what we give is one tenth", "the service is 10:30", "our song 2 5");
        foreach (var s in new[] { "Let us go back.", "Okay so go back.", "And now go back.", "Can you go back." }) Case($"asked politely: {s}", "2:5 2:4", "Matthew two verse five", s);
        Case("sound check: mic one two", "2:1", open, "Check, mic one two", "mic one, mic one two three", "Dan 3 30", "phil 2 5");
        Case("short names with chapter or verse, and numbered ones", "3:20 13:4 2:20", "Rev chapter three verse twenty", "1 Cor thirteen four", "Gal two verse twenty");
        Case("this is chapter three verse two: the book being read", "2:1 3:2", open, "This is chapter three verse two");
        Case("Isaiah by its name still works", "2:1 40:31", open, "Isaiah forty verse thirty one");
        const string at5 = "Matthew two verse five";
        foreach (var s in new[] { "Go back.", "go back", "Okay, go back please.", "No, go back.", "Let's go back.", "Go back, go back.", "Go back. Go back.", "Go back one.",
                     "The previous one.", "The verse before.", "Go back one verse.", "Go back a verse", "One verse back please", "Take us back one verse",
                     "Go back to the previous verse.", "Go back to the previous one.", "Go back. Go back to the previous verse.", "Read the verse before that.", "And the previous verse says" })
            Case($"back one: {s}", "2:5 2:4", at5, s);
        foreach (var s in new[] { "Go back two verses.", "Two verses back." }) Case($"back two: {s}", "2:5 2:3", at5, s);
        Case("forward two", "2:5 2:7", at5, "go forward two verses");
        foreach (var s in new[] { "Go back to verse two.", "Back to verse 2", "Let us go back to verse two again", "go / go back / go back to / go back to verse / go back to verse two / go back to verse two please" })
            Case($"back to a verse: {s}", "2:5 2:2", at5, s);
        foreach (var s in new[] { "They wanted to go back to Egypt.", "Don't go back.", "I will never go back", "When you go back home, tell them.", "go / go back / go back home / go back home tonight",
                     "Go back to your seats.", "You can go back.", "We sang two verses back to back.", "Move back.", "Take it back!", "He brought me back.", "Let us move forward.", "It was a year before that." })
            Case($"not a request: {s}", "2:5", at5, s);
        Case("go back, a pause, to the previous verse: one request", "2:5 2:4", at5, "Go back.", "To the previous verse.");
        Case("go back, a pause, to verse two", "2:5 2:4 2:2", at5, "Go back.", "To verse two.");
        // As heard in a real session, 30 December 2026.
        Case("asked again and again in one breath: one verse back", "2:5 2:4", at5, "Okay, okay, okay, go back, go back a little, go back, go back to the previous verse.");
        Case("the same while being said: goes back at once, and only once", "2:5 2:4", at5, "okay okay go back / okay okay go back go back a / okay okay okay go back, go back a little, go back / Okay, okay, okay, go back, go back a little, go back, go back to the previous verse.");
        Case("go back go back, then next verse in the same breath", "2:5 2:4 2:5", at5, "go back go back / go back go back next verse / Go back, go back. Next verse.");
        foreach (var s in new[] { "Go back, let me read it again.", "I said go back.", "Can we go back?", "Hold on, go back.", "Go back to that verse.", "Go back to the last verse.", "Amen. Go back." }) Case($"go back: {s}", "2:5 2:4", at5, s);
        foreach (var s in new[] { "Go back, each of you, to your mother's home.", "Go back, and tell them what you saw.", "When you fall, go back.", "Go back home, go back home.", "go back go back home / Go back, go back home.", "Go back to your first love." })
            Case($"not a request: {s}", "2:5", at5, s);
        foreach (var s in new[] { "Let's go back to 2 again", "Go back to two.", "Okay, let's go to 2", "Take us back to verse 2." }) Case($"the word verse left out: {s}", "2:5 2:2", at5, s);
        foreach (var s in new[] { "Let us go to 200.", "Let's go to 2 people.", "We go to two services.", "Let's go to the two of them." }) Case($"not a verse: {s}", "2:5", at5, s);
        foreach (var s in new[] { "Next bus.", "Nesbas.", "Okay, next vas.", "nest vass" }) Case($"next verse misheard: {s}", "2:5 2:6", at5, s);
        Case("previous verse misheard", "2:5 2:4", at5, "Previous bus.");
        foreach (var s in new[] { "The next bus leaves at noon.", "I missed the next bus." }) Case($"a real bus: {s}", "2:5", at5, s);
        Case("go back twice with a pause", "2:5 2:4 2:3", at5, "Go back.", "Go back.");
        Case("back and forward", "2:5 2:4 2:5 2:4", at5, "Go back.", "Next verse.", "Previous verse.");
        Case("next verse heard in a draft, go back only at the end", "2:5 2:6 2:5", at5, "next verse / next verse go back / Next verse. Go back.");
        Case("go back then next verse in one piece: next is not done twice", "2:5 2:6", at5, "go back next verse / Go back. Next verse.");
        Case("back to a verse already named in the same breath", "2:2 2:3 2:2", "Matthew two verse two and / Matthew two verse two and verse three says / Matthew two verse two and verse three says go back to verse two please");
        Case("back over the chapter's start", "2:1 1:25", "Matthew two verse one", "Go back.");
        Case("back at the start of the book does nothing", "1:1", "Matthew one verse one", "Go back.");
        Case("back more verses than there are stops at the first", "1:3 1:1", "Matthew one verse three", "Go back ten verses.");
        Case("go back with nothing open does nothing", "", "Go back.");
        Case("counting carries on across the chapter's end", "2:23 3:1", "Matthew two verse twenty three", "next verse");
        Case("the whole passage read by calling each verse", string.Join(" ", Enumerable.Range(1, 16).Select(n => "2:" + n)),
            new[] { open }.Concat(Enumerable.Range(1, 16).SelectMany(n => n == 1 ? new[] { V(1) } : new[] { n % 2 == 0 ? "Next verse." : $"Verse {n}.", V(n) })).ToArray());
        Case("the passage made out differently at the end does not pull the reader back", "2:1 2:2", "Matthew chapter two verse one to six and / Matthew chapter two verse one to six and verse two " + V(2) + " / Matthew chapter two verse one to sixteen and verse two " + V(2));
        Case("next verse with no passage does nothing", "", "What does the next verse of your life look like");
        Case("the word verse alone does nothing", "2:1", open, "this verse is a powerful verse");
        return res;
    }
}
