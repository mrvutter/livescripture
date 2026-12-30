namespace LiveScripture.Core;

/// <summary>
/// Glues the detectors to a running transcript. Feed it finished sentences (and, optionally, the
/// still-changing draft) and it returns new suggestions, never repeating one shown in the last two minutes.
/// </summary>
public sealed class ScriptureFinder
{
    readonly ReferenceDetector _refs;
    readonly QuoteMatcher? _quotes;
    readonly KeywordMatcher? _keys;
    readonly PhraseMatcher? _phrases;
    readonly List<string[]> _lastFinals = new();   // the last two finished pieces of speech
    readonly List<(string[] Words, int Final)> _sentences = new();   // their sentences, for the keyword search
    int _finalNo;

    static IEnumerable<string> SentencesOf(string text) =>
        System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?;])\s+").Where(s => s.Trim().Length > 0);

    static IEnumerable<string[]> Sentences(string text) =>
        System.Text.RegularExpressions.Regex.Split(text, @"(?<=[.!?;])\s+")
            .Select(SpokenText.Words).Where(w => w.Length > 0);

    /// <summary>A find of the exact-wording search must share real words with the verse, not only runs of small words
    /// ("and I went to the" once made Isaiah 8:3 out of "my wife and I went to the market").</summary>
    (int Key, int ToVerse, double Score, int Matched)? Checked((int Key, int ToVerse, double Score, int Matched)? q, IReadOnlyList<string> heard)
    {
        if (q == null || _keys == null) return q;
        var c = _keys.Coverage(q.Value.Key, heard);
        return c.Matched >= 3 || c.Coverage >= 0.35 ? q : null;
    }
    readonly BibleLibrary _lib;
    readonly Dictionary<string, DateTime> _recent = new();
    readonly List<string> _wordTail = new();
    string _textTail = "";
    int _tailCount;
    readonly HashSet<string> _named = new();   // verses named so far in the sentence being spoken (its drafts and its final)
    int _backs;                                // "go back" already acted on in that sentence
    int _steps;                                // "next verse" / "previous verse" already acted on in that sentence

    public ScriptureFinder(BibleLibrary lib, QuoteMatcher? quotes, KeywordMatcher? keys = null)
    {
        _keys = keys;
        _phrases = keys != null ? new PhraseMatcher(keys, quotes) : null;
        _refs = new ReferenceDetector(lib.Reference) { Spoken = true, Steps = true };
        _quotes = quotes;
        _lib = lib;
    }

    const System.Text.RegularExpressions.RegexOptions Loose = System.Text.RegularExpressions.RegexOptions.IgnoreCase
        | System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Compiled;
    const string Polite = @"^\W*(?:(?:okay|ok|so|now|and|no|sorry|wait|hold on|please|just|media|amen|hallelujah|i said|let us|let['’]?s|can you|could you|can we|could we)\W+)*";
    const string BackAsked = @"(?:(?:go|take us|take me) back|(?:the )?previous one|the verse before)";
    const string BackMore = @"(?:\W+(?:go back|please|again|one|a bit|a little|small|sir|ma|for me|to that verse|to the last (?:verse|one)|to the verse before))*";

    // "Go back." said on its own, with at most a polite word around it. "Go back to Egypt" and "don't go back" are preaching.
    // It may run on into another request ("go back, go back a little, go back to the previous verse", "go back, let me read it again"),
    // but not into anything else: "Go back, each of you, to your mother's home" is in the Bible.
    static readonly System.Text.RegularExpressions.Regex OnlyGoBack = new(Polite + BackAsked + BackMore
        + @"(?:\W*$|(?<on>\W+to the previous (?:verse|one)\b.*)$|\s*[,;:-]\s*(?<on>(?:let me|let us|let['’]?s|i want|i need|i said|okay|ok|no|yes|yeah|wait|hold on|media|verse|the verse|that verse|that one|thank you|thanks)\b.*)$)", Loose);
    // Said twice in a row it is asking, whatever comes next: no need to wait for the end of the sentence.
    static readonly System.Text.RegularExpressions.Regex GoBackTwice = new(Polite + @"go back\W+(?:(?:a bit|a little|please|again)\W+)?go back\b" + BackMore + @"(?!\W+(?:home|and)\b)", Loose);
    // "Let's go to 17", "go back to sixteen again": the word "verse" left out. Only as a whole sentence.
    static readonly System.Text.RegularExpressions.Regex ToNumber = new(Polite
        + @"(?:go|take us|take me|take it|move|jump)(?<back> back)? to (?<n>[\w -]+?)(?:\W+(?:again|please|now|sir|ma))*\W*$", Loose);
    // How the voice engine writes "next verse" for some accents ("Next bus.", "Nesbas."). Only as a whole sentence.
    static readonly System.Text.RegularExpressions.Regex MisheardVerse = new(Polite
        + @"(?:the )?(?:(?<dir>next|nest|nex|previous)\W+(?:bus|buss|bas|bass|vas|vass|vase|vess|vest|vast)|nes[bv]as+)(?:\W+(?:again|please|sir|ma))*\W*$", Loose);

    /// <summary>Puts short requests into the words the detector knows. In a sentence still being said, "go back" may be about to
    /// become "go back home" and "twenty" to become "twenty three", so there only "go back, go back" counts.</summary>
    string MarkRequests(string text, bool finished)
    {
        var before = SpokenText.Words(_textTail).ToList();
        var said = new List<string>();
        foreach (var s in SentencesOf(text))
        {
            said.Add(finished ? Finished(s) : GoBackTwice.Match(s) is { Success: true } two && !IsReading(before, two.Value) ? ReferenceDetector.GoBack + " " + s[two.Length..] : s);
            before.AddRange(SpokenText.Words(s));
        }
        return string.Join(' ', said);

        string Finished(string s)
        {
            if (OnlyGoBack.Match(s) is { Success: true } m)
            {
                var on = m.Groups["on"];
                return IsReading(before, on.Success ? s[..on.Index] : s) ? s : ReferenceDetector.GoBack + " " + on.Value;
            }
            if (MisheardVerse.Match(s) is { Success: true } v) return v.Groups["dir"].Value.StartsWith("prev", StringComparison.OrdinalIgnoreCase) ? "previous verse" : "next verse";
            if (ToNumber.Match(s) is { Success: true } t)
            {
                var toks = SpokenText.Tokenize(t.Groups["n"].Value);
                var (n, used) = SpokenText.ReadNumber(toks, 0);
                if (used > 0 && used == toks.Count) return $"go{t.Groups["back"].Value} to verse {n}";
            }
            return s;
        }
    }

    static readonly string[] BackWords = { "go back", "take us back", "take me back" };
    List<(int Book, int Chapter, string Words, string[] Before)>? _backInBible;   // every place these words are in the Bible, with the words leading up to them

    /// <summary>The Bible has these words too ("not to go back to Herod"), and a pause in the wrong place leaves them standing
    /// alone. What was heard just before tells reading from asking: the last three words leading up to them there, or, in the
    /// chapter being read, four of the last eight in order (the voice engine mishears some).</summary>
    bool IsReading(List<string> before, string sentence)
    {
        var said = string.Join(' ', SpokenText.Words(sentence));
        if (BackWords.FirstOrDefault(said.Contains) is not { } words) return false;
        _backInBible ??= BackInBible();
        var parts = words.Split(' ');
        // Once the words themselves have been read out, what follows is new: "...and I cannot go back." "Go back."
        int from = 0;
        for (int i = 0; i + parts.Length <= before.Count; i++) if (before.Skip(i).Take(parts.Length).SequenceEqual(parts)) from = i + parts.Length;
        var heard = before.Skip(from).TakeLast(8).ToArray();
        var polite = SpokenText.Words(said[..said.IndexOf(words, StringComparison.Ordinal)]);   // "let us", "okay so"
        var here = _refs.Context;
        foreach (var x in _backInBible)
        {
            if (x.Words != words || !x.Before.TakeLast(polite.Length).SequenceEqual(polite)) continue;
            var lead = x.Before[..^polite.Length];
            bool sameChapter = here != null && x.Book == here.Book && x.Chapter == here.Chapter;
            if (lead.Length == 0) { if (sameChapter && here!.VerseFrom == 1) return true; continue; }   // the chapter opens with it
            if (heard.Length == 0) continue;
            if (heard.Length >= 3 && lead.Length >= 3 && heard.TakeLast(3).SequenceEqual(lead.TakeLast(3))) return true;
            if (sameChapter && lead.TakeLast(2).Contains(heard[^1]) && InOrder(lead, heard) >= Math.Min(4, lead.Length)) return true;
        }
        return false;
    }

    /// <summary>How many words two short runs share, in the same order.</summary>
    static int InOrder(string[] a, string[] b)
    {
        var n = new int[a.Length + 1, b.Length + 1];
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Length; j++)
                n[i, j] = a[i - 1] == b[j - 1] ? n[i - 1, j - 1] + 1 : Math.Max(n[i - 1, j], n[i, j - 1]);
        return n[a.Length, b.Length];
    }

    List<(int, int, string, string[])> BackInBible()
    {
        var found = new List<(int, int, string, string[])>();
        foreach (var bible in _lib.Versions)
            for (int b = 1; b <= 66; b++)
                for (int c = 1; c <= bible.ChapterCount(b); c++)
                    for (int v = 1; v <= bible.VerseCountIn(b, c); v++)
                    {
                        if (bible.GetVerse(b, c, v) is not { } t || !t.Contains(" back", StringComparison.OrdinalIgnoreCase)
                            || !BackWords.Any(w => t.Contains(w, StringComparison.OrdinalIgnoreCase))) continue;
                        var lead = v > 1 ? SpokenText.Words(bible.GetVerse(b, c, v - 1) ?? "") : Array.Empty<string>();
                        var all = lead.Concat(SpokenText.Words(t)).ToArray();
                        for (int i = lead.Length; i < all.Length; i++)
                            foreach (var w in BackWords)
                            {
                                var parts = w.Split(' ');
                                if (all.Skip(i).Take(parts.Length).SequenceEqual(parts)) found.Add((b, c, w, all[Math.Max(0, i - 8)..i]));
                            }
                    }
        return found;
    }

    public ScriptureRef? Context => _refs.Context;
    public void SetContext(ScriptureRef r) => _refs.SetContext(r);

    /// <summary>Call with each finished piece of transcript.</summary>
    public List<Detection> OnFinal(string text)
    {
        // Keep the end of the previous sentence, so "...turn to Romans" + "eight twenty eight" still joins up.
        var joined = (_textTail + " " + MarkRequests(text, finished: true)).Trim();
        var results = Named(_refs.Detect(joined, commit: false, oldTokens: _tailCount));
        _named.Clear(); _steps = _backs = 0;   // the next sentence starts fresh: naming the same verse again counts again
        var tailToks = SpokenText.Tokenize(joined);
        _tailCount = Math.Min(10, tailToks.Count);
        _textTail = string.Join(' ', tailToks.Skip(tailToks.Count - _tailCount));

        bool quoted = false;
        if (_quotes != null)
        {
            var newWords = SpokenText.Words(text);
            _wordTail.AddRange(newWords);
            if (_wordTail.Count > 60) _wordTail.RemoveRange(0, _wordTail.Count - 60);
            // Newest words first (this sentence plus a little before it), then the longer memory.
            var recent = _wordTail.Skip(Math.Max(0, _wordTail.Count - (newWords.Length + 12))).ToList();
            var q = Checked(_quotes.Find(recent), recent);
            var heard = recent;
            if (q == null) { heard = _wordTail.ToList(); q = Checked(_quotes.Find(heard), heard); }
            if (q != null)
            {
                var (b, c, v) = BibleVersion.Unkey(q.Value.Key);
                var r = new ScriptureRef(b, c, v, q.Value.ToVerse);
                var d = new Detection(r, DetectionKind.Quoted, Math.Min(0.95, 0.5 + q.Value.Matched * 0.05), "") { HeardVersion = ClosestVersion(r, heard) };
                if (Filter(new List<Detection> { d }).Count == 1) results.Add(d);
                // Matched (new or already listed): forget those words so they can't hide the next quote.
                _wordTail.Clear();
                quoted = true;
            }
        }
        // Not read word for word? Then the smart keyword search: the pastor's own wording, a paraphrase, or a quote
        // the speech engine half-misheard. This sentence alone first, then with the sentence before it.
        if (_keys != null)
        {
            _lastFinals.Add(SpokenText.Words(text));   // kept whole for the record of what was heard
            _sentences.AddRange(Sentences(text).Select(x => (x, _finalNo)));
            _finalNo++;
            _sentences.RemoveAll(x => x.Final < _finalNo - 2);   // this piece of speech and the one before it
            if (_sentences.Count > 8) _sentences.RemoveRange(0, _sentences.Count - 8);
            if (_lastFinals.Count > 2) _lastFinals.RemoveAt(0);
            if (quoted) { _lastFinals.Clear(); _sentences.Clear(); }
            else
            {
                // Search each sentence, and runs of up to three sentences together, that include something just said:
                // "Your going out is blessed. Your coming in is blessed." should not be drowned by the
                // "In the name of Jesus Christ" said straight after. The strongest find wins.
                KeywordHit? k = null;
                for (int i = 0; i < _sentences.Count; i++)
                    for (int len = 1; len <= 3 && i + len <= _sentences.Count; len++)
                    {
                        if (_sentences[i + len - 1].Final != _finalNo - 1) continue;   // nothing new in this run
                        var words = _sentences.Skip(i).Take(len).SelectMany(x => x.Words).ToList();
                        if (words.Count < 4) continue;
                        if (_keys.Find(words) is not { } hit || (k != null && KeywordMatcher.Strength(hit) <= KeywordMatcher.Strength(k))) continue;
                        // Sentences joined up must each bring some of the verse's words: otherwise one sentence is doing
                        // all the work and the others only add chance matches ("...into your hands" + "trusting God").
                        // A find that needs several sentences must also cover most of the verse: loose word-sharing
                        // across a minute of announcements is chance.
                        if (len > 1 && (hit.Coverage < 0.75 || _sentences.Skip(i).Take(len).Any(x => _keys.Coverage(hit.Key, x.Words).Matched == 0))) continue;
                        k = hit;
                    }
                // The short-phrase search, on each sentence just said: a few words of a verse said as a phrase of their
                // own ("Jesus wept", "the battle is the Lord's"), touched in passing, or a quote half-misheard.
                // When it finds one it is preferred: it needs the verse's own words in the verse's own order.
                PhraseMatcher.Hit? p = null;
                if (_phrases != null)
                    foreach (var s in SentencesOf(text))
                        if (_phrases.Find(s) is { } h && (p == null || h.Score > p.Score)) p = h;
                if (p != null)
                {
                    var (b, c, v) = BibleVersion.Unkey(p.Key);
                    var d = new Detection(new ScriptureRef(b, c, v, v), DetectionKind.SoundsLike, Math.Min(0.85, 0.4 + 0.05 * p.Matched), "")
                    { HeardVersion = p.Version };
                    if (Filter(new List<Detection> { d }).Count == 1) results.Add(d);
                    _lastFinals.Clear(); _sentences.Clear();
                }
                else
                {
                    // Not in the Bible's own words in their own order: perhaps it was told in other words ("24 elders bow").
                    MeaningMatcher.Hit? told = null;
                    if (results.Count == 0)
                        foreach (var s in SentencesOf(text))
                            if ((_keys.Meanings.Find(s) ?? (k != null ? _keys.Meanings.Rather(s) : null)) is { } h && (told == null || h.Score > told.Score)) told = h;
                    // The keyword search knows more about word order, so it wins, unless it points at a verse seldom quoted
                    // and this one at a well-known verse.
                    if (k != null && (told == null || !told.WellKnown || WellKnownVerses.Has(k.Key))) told = null;
                    else k = null;
                    if ((k?.Key ?? told?.Key) is { } key)
                    {
                        var (b, c, v) = BibleVersion.Unkey(key);
                        double sure = k != null ? Math.Min(0.8, 0.4 + 0.4 * k.Coverage) : Math.Min(0.7, 0.35 + 0.35 * told!.HeardShare);
                        var d = new Detection(new ScriptureRef(b, c, v, v), DetectionKind.SoundsLike, sure, "") { HeardVersion = k?.Version };
                        if (Filter(new List<Detection> { d }).Count == 1) results.Add(d);
                        _lastFinals.Clear(); _sentences.Clear();
                    }
                }
            }
        }
        return results;
    }

    /// <summary>The sentence ended without any finished text (a cough, a chair): the next one starts fresh.</summary>
    public void SentenceOver() { _named.Clear(); _steps = _backs = 0; }

    /// <summary>Early look at the sentence still being spoken: spoken references only, so the card can appear sooner.</summary>
    public List<Detection> OnDraft(string draft)
    {
        // Only full chapter-and-verse references: a half-heard "Romans eight" would otherwise make a second card.
        // ...and never one that runs to the last word heard: "Romans eight twenty" may be about to become 8:28.
        return Named(_refs.Detect((_textTail + " " + MarkRequests(draft, finished: false)).Trim(), commit: false, oldTokens: _tailCount)
            .Where(d => d.Step != 0 || !d.Ref.WholeChapter && !d.AtEnd).ToList());
    }

    /// <summary>
    /// What is new in this reading of the sentence. The same sentence is read again and again while it is spoken, so
    /// everything already acted on is left out, and anything said BEFORE that but only made out now must not go up:
    /// the reader has moved on. Keeps the place, so "verse eleven" and "next verse" count from where the reading is.
    /// </summary>
    List<Detection> Named(List<Detection> found)
    {
        // A lone "go back" is counted apart from the other moves: a draft may not have made it out yet.
        static bool Lone(Detection d) => d.Heard == ReferenceDetector.GoBack;
        // A move acted on in a draft that is now made out as "go back" and more: the same request.
        int early = _steps - found.Count(d => d.Step != 0 && !Lone(d));
        int steps = 0, backs = 0, lastDone = -1;
        for (int i = 0; i < found.Count; i++)
            if (Lone(found[i])) continue;
            else if (found[i].Step != 0 ? ++steps <= _steps : _named.Contains(Name(found[i]))) lastDone = i;
        var keep = new List<Detection>();
        steps = 0;
        for (int i = 0; i < found.Count; i++)
        {
            var d = found[i];
            bool past = i < lastDone;
            if (d.Step != 0)
            {
                if (Lone(d))
                {
                    if (++backs <= _backs) continue;
                    _backs = backs;
                    if (early-- > 0) continue;
                }
                else
                {
                    if (++steps <= _steps) continue;
                    _steps = steps;
                }
                if (past || _refs.Context is not { } here || Move(here, d.Step) is not { } to) continue;
                _refs.SetContext(to);
                keep.Add(d with { Ref = to });
                continue;
            }
            // "verse five" from before a change of chapter would be read as a verse of the new chapter.
            if (past && d.Kind == DetectionKind.SameChapter) continue;
            var kept = Filter(new List<Detection> { d });
            if (past) { keep.AddRange(kept.Select(k => k with { Past = true })); continue; }
            // A passage is read from its first verse on: that is where the reading is now.
            if (d.Ref.WholeChapter || kept.Count > 0) _refs.SetContext(d.Ref with { VerseTo = d.Ref.VerseFrom });
            keep.AddRange(kept);
        }
        return keep;
    }

    static string Name(Detection d) => d.Return ? "back to " + d.Ref.Display : d.Ref.Display;

    /// <summary>So many verses on or back, stopping at the book's ends. Null when it cannot move at all.</summary>
    ScriptureRef? Move(ScriptureRef from, int by)
    {
        ScriptureRef? at = null;
        for (int n = Math.Abs(by); n > 0 && Neighbour(at ?? from, Math.Sign(by)) is { } next; n--) at = next;
        return at;
    }

    /// <summary>The verse after or before this one, going into the next or previous chapter of the same book. Null at the book's ends.</summary>
    public ScriptureRef? Neighbour(ScriptureRef r, int dir)
    {
        if (_lib.Reference is not { } b) return null;
        int ch = r.Chapter, v = dir > 0 ? r.VerseTo + 1 : r.VerseFrom - 1;
        if (v > b.VerseCountIn(r.Book, ch)) { if (ch >= b.ChapterCount(r.Book)) return null; ch++; v = 1; }
        if (v < 1) { if (ch <= 1) return null; ch--; v = b.VerseCountIn(r.Book, ch); }
        return new ScriptureRef(r.Book, ch, v, v);
    }

    List<Detection> Filter(List<Detection> ds)
    {
        var now = DateTime.UtcNow;
        var keep = new List<Detection>();
        foreach (var d in ds)
        {
            var k = d.Ref.Display;
            if (d.GoesLive)
            {
                // Named out loud: always reported, once per sentence, even if it was quoted or named a minute ago.
                // The pastor is calling for it now, and something else may be on the screen.
                if (!_named.Add(Name(d))) continue;
                _recent[k] = now;
                keep.Add(d);
                continue;
            }
            if (_recent.TryGetValue(k, out var t) && now - t < TimeSpan.FromMinutes(2)) continue;
            _recent[k] = now;
            keep.Add(d);
        }
        return keep;
    }

    /// <summary>All versions are searched together; this says which one's wording the pastor was actually reading,
    /// by counting the 3-word runs heard that appear in each version's text of that passage.
    /// Returns null when two or more versions match equally well (e.g. KJV and NKJV often share wording).</summary>
    public string? ClosestVersion(ScriptureRef r, IReadOnlyList<string> heardWords)
    {
        static IEnumerable<string> Runs(IReadOnlyList<string> w) { for (int i = 0; i + 2 < w.Count; i++) yield return w[i] + " " + w[i + 1] + " " + w[i + 2]; }
        var heardRuns = Runs(heardWords).ToHashSet();
        if (heardRuns.Count == 0) return null;
        var scores = new List<(string Abbrev, int Hits)>();
        foreach (var bible in _lib.Versions)
        {
            var sb = new System.Text.StringBuilder();
            for (int v = r.VerseFrom; v <= Math.Max(r.VerseFrom, r.VerseTo); v++)
                if (bible.GetVerseOrJoined(r.Book, r.Chapter, v) is { } got) sb.Append(got.Text).Append(' ');
            var runs = Runs(SpokenText.Words(sb.ToString())).ToHashSet();
            scores.Add((bible.Abbrev, heardRuns.Count(runs.Contains)));
        }
        var ordered = scores.OrderByDescending(x => x.Hits).ToList();
        if (ordered.Count == 0 || ordered[0].Hits < 2) return null;
        if (ordered.Count > 1 && ordered[1].Hits >= ordered[0].Hits) return null;
        return ordered[0].Abbrev;
    }
}
