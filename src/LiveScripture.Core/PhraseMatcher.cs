namespace LiveScripture.Core;

/// <summary>
/// The short-phrase search: finds a verse from a few of its words said as a phrase of their own ("Jesus wept",
/// "pray without ceasing", "the battle is the Lord's"), or touched in passing inside ordinary talk, or a quote the
/// speech engine half-misheard ("faith come by herring", "the joy of the lord is my strent").
///
/// How it works:
///  * The heard sentence is split into clauses at commas and full stops, and at words that start new talk
///    ("so", "because", "and", "said", "remember"...).
///  * Possible verses come from the exact-wording table (any three words in a row) and from the keyword search,
///    with sound-alike words added ("seizing" may be "ceasing").
///  * Each possible verse, in every version, is lined up word by word with what was heard. Words count as the same
///    when they are the same word, the same word family (cometh/comes), the same kind of little word (thee/you,
///    thy/your, shall/will), or sound the same (weight/wait, herring/hearing, there/their).
///  * A verse is suggested only when the lined-up words are most of their clause, carry enough rare words, and no
///    other verse lines up nearly as well (parallels such as Matthew/Mark/Luke are allowed: the first is shown).
///  * Everyday church sayings that happen to be Bible words ("God is good", "praise the Lord", "in Jesus name")
///    never make a card on their own.
/// </summary>
public sealed class PhraseMatcher
{
    readonly KeywordMatcher _keys;
    readonly QuoteMatcher? _quotes;
    readonly PhraseIndex _ix;

    readonly BibleVersion? _classic;

    public PhraseMatcher(KeywordMatcher keys, QuoteMatcher? quotes)
    {
        _keys = keys; _quotes = quotes; _ix = keys.Phrases;
        _classic = keys.Bibles.FirstOrDefault(b => b.Abbrev.Equals("KJV", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>For tuning: receives one line per judged sentence (references and numbers only).</summary>
    public static Action<string>? Debug;
    /// <summary>For tuning: keep the matched heard words in each hit.</summary>
    public static bool Tuning;

    // ---------------- the heard sentence ----------------

    readonly record struct HeardWord(string Text, int Id, int Term, int Sound, int Cls, bool Filler, bool Boundary);

    /// <summary>Words of the sentence, and whether a clause ends after each one (comma, full stop, dash...).</summary>
    static (List<string> Words, List<bool> BreakAfter) Tokenize(string text)
    {
        var words = new List<string>(); var brk = new List<bool>();
        var sb = new System.Text.StringBuilder();
        bool pendingBreak = false;
        void Flush()
        {
            if (sb.Length == 0) return;
            if (pendingBreak && brk.Count > 0) brk[^1] = true;
            pendingBreak = false;
            words.Add(sb.ToString()); brk.Add(false); sb.Clear();
        }
        var t = text.ToLowerInvariant();
        for (int i = 0; i < t.Length; i++)
        {
            char ch = t[i];
            if (char.IsLetterOrDigit(ch)) { sb.Append(ch); continue; }
            if (ch == '\'' || ch == '’') continue;
            // A hyphen between letters ("in-laws") joins nothing and breaks nothing.
            bool innerHyphen = ch == '-' && sb.Length > 0 && i + 1 < t.Length && char.IsLetter(t[i + 1]);
            Flush();
            if (!innerHyphen && ",;:.!?—–()\"“”‘-".Contains(ch)) { if (brk.Count > 0) brk[^1] = true; }
        }
        Flush();
        return (words, brk);
    }

    /// <summary>"with out" -> "without", "under standing" -> "understanding": speech engines split long words.</summary>
    List<string> Join(List<string> w, List<bool>? brk, List<bool>? brkOut)
    {
        var o = new List<string>(w.Count);
        for (int i = 0; i < w.Count; i++)
        {
            if (i + 1 < w.Count && (brk == null || !brk[i]) && w[i].Length + w[i + 1].Length >= 6 && (_ix.Joinable.Contains(w[i] + w[i + 1])
                // a word the speech engine split into a piece that is no word at all ("in herit")
                || _ix.Id.ContainsKey(w[i] + w[i + 1]) && (!_ix.Id.ContainsKey(w[i]) || !_ix.Id.ContainsKey(w[i + 1]))))
            {
                o.Add(w[i] + w[i + 1]); brkOut?.Add(brk![i + 1]); i++;
                continue;
            }
            o.Add(w[i]); brkOut?.Add(brk != null && brk[i]);
        }
        return o;
    }

    HeardWord Info(string w)
    {
        int id = _ix.Id.TryGetValue(w, out var x) ? x : -1;
        int term = id >= 0 ? _ix.TermOf[id] : _keys.TermIdOf(w);
        return new HeardWord(w, id, term, _ix.SoundIdOf(w), PhraseIndex.ClassOf(w), Fillers.Contains(w), BoundaryWords.Contains(w));
    }

    // ---------------- matching ----------------

    public sealed record Hit(int Key, double Score, int Matched, int Exact, int Fuzzy, double Info, double Coverage,
        double Density, int Versions, int Rivals, int SpanStart, int SpanEnd, int ClauseLen, bool Cliche, string? Version)
    {
        /// <summary>The old wording (KJV) lines up as well as the best version does.</summary>
        public bool Classic { get; init; }
        public int SpanLen => SpanEnd - SpanStart;
        /// <summary>How rare (in the Bibles) each matched heard word is, in the order heard.</summary>
        public double[] MatchedIdf { get; init; } = Array.Empty<double>();
        /// <summary>Matched words out of the stretch between commas / full stops around them.</summary>
        public double PieceCoverage { get; init; }
        /// <summary>Matched words that are search words (not little words like "the", "for", "church").</summary>
        public int Meaningful { get; init; }
        /// <summary>A matched word is one that usually starts new talk ("after", "if", "and").</summary>
        public bool JoinerMatched { get; init; }
        /// <summary>Verse words passed over inside the matched stretch ("God is [not] in this place").</summary>
        public int Skipped { get; init; }
        /// <summary>The matched words make a whole saying in the verse: they start where a clause starts (or after "and",
        /// "for"...) and stop where it stops. "Greet one another" runs on ("...with"), so it is only part of one.</summary>
        public bool Unit { get; init; }
        /// <summary>For tuning output: the matched heard words.</summary>
        public string MatchedText { get; init; } = "";
    }

    const double Mis = 0.7, Gap = 0.6;

    struct Cell
    {
        public float S; public short Start, Last, Matched, Exact, Fuzzy, Skipped, VStart, VLast; public float Info; public ulong Mask;
    }

    /// <summary>Lines up the heard words with one verse's words (local alignment: the best stretch of each).</summary>
    Cell Align(int n, int[] ids, Func<int, float[]> scores, ref Cell[] row0, ref Cell[] row1)
    {
        int m = ids.Length;
        Array.Clear(row0, 0, m + 1); Cell top = default;
        for (int i = 0; i < n; i++)
        {
            Array.Clear(row1, 0, m + 1);
            for (int j = 1; j <= m; j++)
            {
                float sc = ids[j - 1] < 0 ? 0 : scores(ids[j - 1])[i];
                var d = row0[j - 1];
                Cell cell = default;
                if (sc > 0)
                {
                    cell = d; cell.S = d.S + sc;
                    if (d.S <= 0 || d.Matched == 0) { cell = default; cell.S = sc; cell.Start = (short)i; cell.VStart = (short)(j - 1); }
                    cell.Last = (short)i; cell.VLast = (short)(j - 1); cell.Matched++; cell.Mask |= 1UL << i;
                    if (sc >= 0.99f) cell.Exact++; else if (sc < 0.7f) cell.Fuzzy++;
                    cell.Info += (float)(_ix.Idf[ids[j - 1]] * sc);
                }
                else if (d.S - Mis > 0) { cell = d; cell.S = d.S - (float)Mis; cell.Skipped++; }
                var up = row0[j]; if (up.S - Gap > cell.S) { cell = up; cell.S = up.S - (float)Gap; }
                var left = row1[j - 1]; if (left.S - Gap > cell.S) { cell = left; cell.S = left.S - (float)Gap; cell.Skipped++; }
                if (cell.S < 0) cell = default;
                row1[j] = cell;
                if (cell.S > top.S) top = cell;
            }
            (row0, row1) = (row1, row0);
        }
        return top;
    }

    static readonly HashSet<string> ClauseOpeners = new() { "and", "for", "but", "yea", "o", "that", "so", "then" };
    static readonly HashSet<string> ClauseClosers = new() { "and", "for", "but" };

    /// <summary>Verse words first..last stand as a saying of their own: a clause starts there and ends there.</summary>
    static bool IsUnit(List<string> vw, List<bool> vb, int m, int first, int last)
    {
        bool start = first == 0 || vb[first - 1] || ClauseOpeners.Contains(vw[first - 1]);
        bool end = last >= m - 1 || vb[last] || ClauseClosers.Contains(vw[last + 1]);
        return start && end;
    }

    /// <summary>The best-lined-up verse for this sentence: the best of those that pass if any does, else the best of all.</summary>
    public Hit? Best(string sentence)
    {
        var all = Judge(sentence);
        if (all.Count == 0) return null;
        var ok = all.Where(Accept).ToList();
        var pool = ok.Count > 0 ? ok : all;
        double top1 = pool.Max(h => h.Score);
        // Near-equal ones are parallels (Matthew / Mark / Luke, OT quoted in the NT): the old wording first, then the most
        // versions, then the first in Bible order.
        return pool.Where(h => h.Score >= top1 - 0.05).OrderByDescending(h => h.Classic).ThenByDescending(h => h.Versions).ThenBy(h => h.Key).First();
    }

    /// <summary>Every possible verse for this sentence, lined up and measured (not yet judged).</summary>
    public List<Hit> Judge(string sentence)
    {
        var hits = new List<Hit>();
        var (raw, rawBrk) = Tokenize(sentence);
        if (raw.Count == 0) return hits;
        var brk = new List<bool>();
        var words = Join(raw, rawBrk, brk);
        if (words.Count > 40) { words = words.Skip(words.Count - 40).ToList(); brk = brk.Skip(brk.Count - 40).ToList(); }
        var heard = words.Select(Info).ToArray();
        int n = heard.Length;
        if (heard.Count(h => !h.Filler) < 2) return hits;

        // ---- possible verses
        var votes = new Dictionary<int, int>();
        if (_quotes != null)
            for (int i = 0; i + 2 < n; i++)
            {
                var span = _quotes.Verses(words[i], words[i + 1], words[i + 2]);
                if (span.Length == 0 || span.Length > 800) continue;
                foreach (var k in span) votes[k] = votes.GetValueOrDefault(k) + 1;
            }
        var cands = votes.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Take(24).Select(kv => kv.Key).ToList();
        var query = new List<string>(words);
        foreach (var h in heard)
        {
            if (h.Filler || h.Text.Length < 3) continue;
            query.AddRange(_ix.Alternatives(h.Text, h.Term));
        }
        foreach (var r in _keys.Rank(query, 16)) if (!cands.Contains(r.Key)) cands.Add(r.Key);
        if (cands.Count == 0) return hits;

        // ---- line each one up with what was heard, in every version
        var memo = new Dictionary<int, float[]>();
        float[] Scores(int vid)
        {
            if (memo.TryGetValue(vid, out var a)) return a;
            a = new float[n];
            for (int i = 0; i < n; i++) a[i] = (float)Same(heard[i], vid);
            memo[vid] = a;
            return a;
        }
        // Each verse gives its best-lined-up version; and the old wording (KJV) on its own when it lines up less well,
        // because a short quote is usually said in the old words even when a modern version happens to share more words.
        var results = new List<(int Key, Cell C, int Versions, string? Version, bool Classic, bool Unit)>();
        var row0 = new Cell[130]; var row1 = new Cell[130];
        foreach (var key in cands)
        {
            var (b, c, v) = BibleVersion.Unkey(key);
            Cell best = default, kjv = default; string? bestVer = null; var perVersion = new List<float>(); bool hasKjv = false;
            bool kjvUnit = false; var units = new List<(float S, bool Unit)>();
            foreach (var bible in _keys.Bibles)
            {
                var text = bible.GetVerse(b, c, v);
                if (string.IsNullOrEmpty(text)) continue;
                var (tw, tb) = Tokenize(text);
                var vb = new List<bool>();
                var vw = Join(tw, tb, vb);
                int m = Math.Min(vw.Count, 128);
                if (m == 0) continue;
                var ids = new int[m];
                for (int j = 0; j < m; j++) ids[j] = _ix.Id.TryGetValue(vw[j], out var id) ? id : -1;
                var top = Align(n, ids, Scores, ref row0, ref row1);
                perVersion.Add(top.S);
                bool unit = top.Matched > 0 && IsUnit(vw, vb, m, top.VStart, top.VLast);
                if (bible == _classic) { kjv = top; hasKjv = true; kjvUnit = unit; }
                units.Add((top.S, unit));
                if (top.S > best.S + 1e-4) { best = top; bestVer = bible.Abbrev; }
                else if (Math.Abs(top.S - best.S) <= 1e-4 && top.S > 0) bestVer = null;
            }
            if (best.Matched == 0) continue;
            bool bestUnit = units.Any(u => u.Unit && u.S >= best.S - 1e-4);   // any of the versions that line up best
            int versions = perVersion.Count(s => s >= best.S - 0.35);
            bool classic = _classic != null ? hasKjv && kjv.S >= best.S - 0.35 : versions >= 3;
            results.Add((key, best, versions, bestVer, classic, classic && hasKjv ? kjvUnit || bestUnit : bestUnit));
            if (!classic && hasKjv && kjv.Matched >= 2)
                results.Add((key, kjv, perVersion.Count(s => s >= kjv.S - 0.35), _classic!.Abbrev, true, kjvUnit));
        }

        // ---- measure each: the clause around its matched words, and the other verses that line up nearly as well
        foreach (var r in results)
        {
            var bc = r.C;
            var (mask, s0, e0, L, R, clause) = Clause(bc.Mask, heard, brk);
            int matched = System.Numerics.BitOperations.PopCount(mask);
            if (matched == 0) continue;
            int rivals = results.Count(o => o.Key != r.Key && !Adjacent(o.Key, r.Key) && o.C.S >= bc.S * 0.85
                                             && (o.C.Mask & mask) != 0 && (!r.Classic || o.Classic));
            var idx = Enumerable.Range(0, n).Where(i => (mask >> i & 1) != 0).ToArray();
            // The stretch between punctuation around the matched words, fillers not counted.
            int pl = s0; while (pl > 0 && !brk[pl - 1]) pl--;
            int pr = e0; while (pr < n && !brk[pr - 1]) pr++;
            int piece = Enumerable.Range(pl, pr - pl).Count(i => !heard[i].Filler || (mask >> i & 1) != 0);
            hits.Add(new Hit(r.Key, bc.S, matched, bc.Exact - (bc.Matched - matched), bc.Fuzzy, bc.Info, clause == 0 ? 0 : (double)matched / clause,
                (double)matched / (e0 - s0), r.Versions, rivals, s0, e0, clause, IsCliche(words, s0, e0, L, R), r.Version)
            {
                Classic = r.Classic,
                MatchedIdf = idx.Select(i => heard[i].Id >= 0 ? _ix.Idf[heard[i].Id] : 0).ToArray(),
                PieceCoverage = piece == 0 ? 0 : (double)matched / piece,
                Meaningful = idx.Count(i => heard[i].Term >= 0),
                JoinerMatched = idx.Any(i => heard[i].Boundary),
                Skipped = bc.Skipped,
                Unit = r.Unit,
                MatchedText = Debug != null || Tuning ? string.Join(" ", idx.Select(i => words[i])) : "",
            });
        }
        if (Debug != null)
            foreach (var h in hits.Where(Accept)) Debug($"    [phrase] {Ref(h.Key)} S={h.Score:F2} m={h.Matched} ex={h.Exact} info={h.Info:F1} cov={h.Coverage:F2} riv={h.Rivals} kjv={h.Classic}");
        return hits;
    }

    /// <summary>The clause the matched words sit in. The talk is cut into pieces at commas and full stops and before
    /// words that start new talk ("so", "and", "said"); a piece at either end that holds only one matched word is let go
    /// ("iron sharpeneth iron, so choose..." matches "so" too, but the quote ends at the comma). Returns the matched words
    /// kept, the span they cover, the clause around them and its length (fillers and unmatched joining words not counted).</summary>
    static (ulong Mask, int S0, int E0, int L, int R, int Len) Clause(ulong mask, HeardWord[] heard, List<bool> brk)
    {
        int n = heard.Length;
        var seg = new int[n]; int sg = 0;
        for (int i = 0; i < n; i++)
        {
            if (i > 0 && (brk[i - 1] || heard[i].Boundary)) sg++;
            seg[i] = sg;
        }
        int Count(int g) { int c = 0; for (int i = 0; i < n; i++) if (seg[i] == g && (mask >> i & 1) != 0) c++; return c; }
        while (true)
        {
            int first = -1, last = -1;
            for (int i = 0; i < n; i++) if ((mask >> i & 1) != 0) { if (first < 0) first = i; last = i; }
            if (first < 0 || seg[first] == seg[last]) break;
            int cf = Count(seg[first]), cl = Count(seg[last]);
            if (cf > 1 && cl > 1) break;
            int drop = cf <= cl ? seg[first] : seg[last];
            for (int i = 0; i < n; i++) if (seg[i] == drop) mask &= ~(1UL << i);
        }
        int s0 = -1, e0 = -1;
        for (int i = 0; i < n; i++) if ((mask >> i & 1) != 0) { if (s0 < 0) s0 = i; e0 = i + 1; }
        if (s0 < 0) return (0, 0, 0, 0, 0, 0);
        int L = s0; while (L > 0 && seg[L - 1] == seg[s0]) L--;
        int R = e0; while (R < n && seg[R] == seg[e0 - 1]) R++;
        int len = 0;
        for (int i = L; i < R; i++)
        {
            bool m = (mask >> i & 1) != 0;
            if (m) { len++; continue; }
            if (heard[i].Filler) continue;
            if (heard[i].Boundary && (i == 0 || seg[i - 1] != seg[i])) continue;   // the joining word that starts a piece
            len++;
        }
        return (mask, s0, e0, L, R, len);
    }

    static string Ref(int key) { var (b, c, v) = BibleVersion.Unkey(key); return new ScriptureRef(b, c, v, v).Display; }

    /// <summary>The verse to suggest for this sentence, or null.</summary>
    public Hit? Find(string sentence)
    {
        var h = Best(sentence);
        return h != null && Accept(h) ? h : null;
    }

    public static bool Accept(Hit h)
    {
        if (h.Cliche) return false;
        if (h.Matched < 2 || h.Exact < 1) return false;
        if (h.Fuzzy * 3 > h.Matched) return false;
        if (h.Density < 0.7) return false;
        // A long stretch of one verse, most of what was said, and no other verse like it: a loose quote in any version.
        if (h.Matched >= 8 && h.Coverage >= 0.6 && h.Rivals == 0 && h.Info >= 25 && h.Exact >= h.Matched * 0.75) return true;
        if (h.Coverage < 0.75) return false;
        if (h.Matched <= 6)
        {
            // A few words: the old wording everyone quotes (KJV), or wording most versions share; nearly word for word.
            if (!h.Classic && h.Versions < 4) return false;
            if (h.Fuzzy > (h.Matched <= 3 ? 0 : 1)) return false;
            if (h.Exact < h.Matched - 1) return false;
            if (h.Matched >= 5 && h.Coverage < 0.85) return false;
            // A few everyday words with a verse word left out between them: the verse may say the opposite.
            if (h.Skipped > 0 && h.MatchedIdf.Max() < 4.5) return false;
            if (h.Matched <= 4)
            {
                // Very short: the whole clause, word for word, and it must carry real words, not only little ones.
                if (h.Coverage < 0.99) return false;
                // Word for word, except one word of the same family ("prayed" for "pray") or one sound-alike in four.
                if (h.Exact < h.Matched && !(h.Exact == h.Matched - 1 && h.Info >= 12 && (h.Fuzzy == 0 || h.Matched == 4))) return false;
                // Part of a longer verse saying ("greet one another [with...]", "[hath] closed your eyes"): everyday words
                // that happen to sit inside a verse. Only a weighty phrase may stop short of the verse's own clause.
                if (!h.Unit && h.Info < 15) return false;
                if (h.Matched <= 3)
                {
                    if (h.JoinerMatched) return false;
                    if (h.Matched == 2 && (h.PieceCoverage < 0.5 || h.Meaningful < 2)) return false;
                    if (h.Meaningful < 2 && !(h.Meaningful == 1 && h.MatchedIdf.Max() >= 5.5 && h.PieceCoverage >= 0.99)) return false;
                }
            }
            // A saying shared by several verses (parallels) is fine if the words carry weight; a common one is not.
            if (h.Rivals > (h.Matched >= 5 && h.Info >= 15 ? 6 : 2)) return false;
        }
        else
        {
            if (h.Rivals > 2) return false;
            // Seven or more words that only one modern version words that way, and mostly little words: ordinary talk.
            if (!h.Classic && h.Versions < 2 && h.Info < 2.4 * h.Matched) return false;
        }
        return h.Info >= MinInfo;
    }

    public static double MinInfo = 7.5;

    /// <summary>How alike a heard word and a Bible word are: 1 the same, less for a looser likeness, 0 not alike.</summary>
    double Same(HeardWord h, int vid)
    {
        if (h.Id == vid && vid >= 0) return 1;
        if (h.Term >= 0 && h.Term == _ix.TermOf[vid]) return 0.85;
        if (h.Cls > 0 && h.Cls == PhraseIndex.ClassOf(_ix.Words[vid])) return 0.75;
        if (h.Filler) return 0;
        if (h.Sound >= 0 && h.Sound == _ix.SoundOf[vid]) return 0.6;
        var w = _ix.Words[vid];
        if (h.Text.Length >= 4 && w.Length >= 4 && OneEdit(h.Text, w)) return 0.5;
        return 0;
    }

    static bool OneEdit(string a, string b)
    {
        if (Math.Abs(a.Length - b.Length) > 1 || a == b) return false;
        if (a.Length == b.Length)
        {
            int diff = 0;
            for (int i = 0; i < a.Length && diff < 2; i++) if (a[i] != b[i]) diff++;
            return diff == 1;
        }
        if (a.Length < b.Length) (a, b) = (b, a);
        for (int i = 0, j = 0, skips = 0; i < a.Length; i++)
        {
            if (j < b.Length && a[i] == b[j]) { j++; continue; }
            if (++skips > 1) return false;
        }
        return true;
    }

    static bool Adjacent(int a, int b) => (a >> 8) == (b >> 8) && Math.Abs((a & 0xFF) - (b & 0xFF)) <= 1;

    // ---------------- word lists ----------------

    /// <summary>Little words that carry nothing in speech ("o" in Nigerian English, "um", "amen").</summary>
    static readonly HashSet<string> Fillers = new() { "o", "oh", "ooh", "ah", "eh", "ehn", "um", "uh", "er", "erm", "hmm", "amen", "sef", "abi", "okay", "ok", "yeah" };

    /// <summary>Words that end one piece of talk and start another: a quote rarely runs across them.</summary>
    static readonly HashSet<string> BoundaryWords = new()
    {
        "so", "because", "cause", "cos", "and", "but", "then", "when", "if", "or", "while", "since", "until", "after", "before",
        "said", "say", "says", "saying", "shouted", "shout", "told", "tell", "telling", "remember", "remembered", "whisper",
        "whispered", "declare", "declared", "confess", "confessed", "prayed", "wrote", "written", "sang", "sing", "quote",
        "quoted", "like", "asked", "answered", "replied", "screamed", "cried", "reminded", "know", "knew", "thought", "think",
        "believe", "heard", "hear", "read", "reads", "meaning", "means", "mean", "which", "who",
    };

    /// <summary>Everyday church sayings that are also Bible words but point at no one verse when said on their own.</summary>
    static readonly string[][] Cliches = new[]
    {
        "god is good", "god is great", "god is faithful", "god is able", "god is awesome", "god is in control", "jesus is lord",
        "praise the lord", "praise god", "praise him", "thank you lord", "thank you jesus", "thank you father", "thank god",
        "glory to god", "glory be to god", "to god be the glory", "give god the glory", "give him glory", "god bless you",
        "god bless", "the lord is good", "in jesus name", "in jesus mighty name", "in the name of jesus", "in the name of jesus christ",
        "the name of jesus", "the name of the lord", "the blood of jesus", "by the blood of jesus", "the blood of the lamb",
        "holy ghost fire", "it is well", "fear not", "let us pray", "lift up your hands", "the word of god", "the word of the lord",
        "the holy spirit", "the holy ghost", "the son of god", "the lord jesus christ", "jesus christ", "christ jesus", "lord jesus",
        "the kingdom of god", "the kingdom of heaven", "the house of the lord", "the house of god", "the presence of the lord",
        "the presence of god", "the glory of god", "the glory of the lord", "the love of god", "the grace of god", "the power of god",
        "the will of god", "the spirit of god", "the man of god", "the people of god", "the children of god", "the church of god",
        "king of kings", "lord of lords", "lord have mercy", "the most high", "god almighty", "almighty god", "lord god almighty",
        "our father", "the lamb of god", "the body of christ", "in christ", "god will do it", "god will make a way",
        "the devil is a liar", "jesus loves you", "god loves you", "jesus saves", "jesus is coming", "peace be with you",
        "the lord be with you", "grace and peace", "bless the lord", "o lord", "lord god", "our god", "my god", "dear lord",
        "heavenly father", "son of man", "the gospel", "good news", "the lord", "lord", "god", "jesus", "amen", "hallelujah",
        "god is with us", "god is with you", "the lord is with you", "the lord bless you", "be blessed", "you are blessed",
        "stand up", "sit down", "come forward", "let us stand", "let us worship", "worship the lord", "worship him", "sing to the lord",
        "o come let us adore him", "clap your hands", "lift your hands", "raise your hands", "clap for jesus", "born again", "the end time", "the last days", "the world", "this world", "the earth",
    }.Select(s => s.Split(' ')).ToArray();

    /// <summary>True when the heard clause (or the matched words) is wholly part of an everyday church saying.</summary>
    static bool IsCliche(List<string> words, int s0, int e0, int L, int R)
    {
        bool Inside(int a, int b)
        {
            var seg = words.Skip(a).Take(b - a).Where(w => !Fillers.Contains(w)).ToArray();
            if (seg.Length == 0) return true;
            foreach (var c in Cliches)
                for (int i = 0; i + seg.Length <= c.Length; i++)
                {
                    bool ok = true;
                    for (int k = 0; k < seg.Length && ok; k++) ok = c[i + k] == seg[k];
                    if (ok) return true;
                }
            return false;
        }
        return Inside(s0, e0) || Inside(L, R);
    }
}

/// <summary>Tables for the short-phrase search, made once with the keyword search's tables.</summary>
public sealed class PhraseIndex
{
    public Dictionary<string, int> Id { get; } = new();
    public string[] Words = Array.Empty<string>();
    public int[] TermOf = Array.Empty<int>();
    public int[] SoundOf = Array.Empty<int>();
    public double[] Idf = Array.Empty<double>();
    public HashSet<string> Joinable { get; } = new();
    readonly Dictionary<string, int> _soundId = new();
    int[][] _bySound = Array.Empty<int[]>();   // sound -> its words, most common first (at most 4)
    int[] _freq = Array.Empty<int>();

    internal static PhraseIndex Build(Dictionary<string, int> freq, Func<string, int> termId)
    {
        var ix = new PhraseIndex();
        var words = freq.Keys.Where(w => !w.Any(char.IsDigit)).OrderByDescending(w => freq[w]).ThenBy(w => w, StringComparer.Ordinal).ToArray();
        ix.Words = words;
        ix._freq = words.Select(w => freq[w]).ToArray();
        for (int i = 0; i < words.Length; i++) ix.Id[words[i]] = i;
        ix.TermOf = words.Select(termId).ToArray();
        double total = freq.Values.Sum() / 25.0;   // about the number of verse texts (a verse is ~25 words)
        ix.Idf = ix._freq.Select(f => Math.Log(1 + total / (f + 1.0))).ToArray();
        var bySound = new List<List<int>>();
        ix.SoundOf = new int[words.Length];
        for (int i = 0; i < words.Length; i++)
        {
            var k = SoundKey(words[i]);
            if (!ix._soundId.TryGetValue(k, out var sid)) { ix._soundId[k] = sid = bySound.Count; bySound.Add(new List<int>()); }
            ix.SoundOf[i] = sid;
            if (bySound[sid].Count < 4) bySound[sid].Add(i);
        }
        ix._bySound = bySound.Select(l => l.ToArray()).ToArray();
        // Long Bible words that are two Bible words run together ("without", "understanding", "thanksgiving").
        foreach (var w in words)
        {
            if (w.Length < 6) continue;
            for (int k = 2; k <= w.Length - 2; k++)
                if (ix.Id.ContainsKey(w[..k]) && ix.Id.ContainsKey(w[k..])) { ix.Joinable.Add(w); break; }
        }
        return ix;
    }

    public int SoundIdOf(string w) => _soundId.TryGetValue(SoundKey(w), out var s) ? s : -1;

    /// <summary>Bible words a heard word may have been: one that sounds the same ("seizing" -> "ceasing"), or the heard
    /// word with one letter too many ("swept" -> "wept"). For finding possible verses only.</summary>
    public IEnumerable<string> Alternatives(string w, int term)
    {
        int sid = SoundIdOf(w);
        if (sid >= 0 && SoundKey(w).Length >= 3)
            foreach (var id in _bySound[sid].Take(2))
                if (Words[id] != w && (term < 0 || TermOf[id] != term)) yield return Words[id];
        if (w.Length >= 4)
            for (int i = 0; i < w.Length; i++)
            {
                var d = w.Remove(i, 1);
                if (Id.TryGetValue(d, out var id) && _freq[id] >= 20) { yield return d; break; }
            }
    }

    /// <summary>Small words that stand in for each other in old and modern wording: thee/you, thy/your, shall/will.</summary>
    public static int ClassOf(string w) => w switch
    {
        "you" or "thee" or "thou" or "ye" => 1,
        "your" or "thy" or "thine" or "yours" => 2,
        "will" or "shall" or "wilt" or "shalt" => 3,
        "has" or "have" or "hath" or "hast" or "had" => 4,
        "does" or "doth" or "do" or "doeth" or "dost" or "did" or "didst" => 5,
        "unto" or "to" => 6,
        "upon" or "on" => 7,
        "that" or "which" or "who" or "whom" => 8,
        "my" or "mine" => 9,
        "a" or "an" => 10,
        "say" or "says" or "saith" or "said" => 11,
        "yourself" or "thyself" => 12,
        "is" or "be" => 13,
        _ => 0,
    };

    /// <summary>A rough sound of a word, so mishearings meet: weight/wait, herring/hearing, there/their, strent/strength,
    /// tings/things, whirled/world, profits/prophets. Vowels drop out (except a first one), letters that sound alike
    /// become one, silent letters go.</summary>
    public static string SoundKey(string w)
    {
        if (w.Length == 0) return "";
        var s = w.ToLowerInvariant();
        if (s.StartsWith("kn") || s.StartsWith("gn") || s.StartsWith("wr") || s.StartsWith("ps")) s = s[1..];
        if (s.StartsWith("wh")) s = "w" + s[2..];
        s = s.Replace("tch", "ch").Replace("ph", "f").Replace("gh", "").Replace("ck", "k").Replace("dg", "j")
             .Replace("sch", "sk").Replace("chr", "kr").Replace("tion", "xn").Replace("sion", "xn").Replace("sh", "x")
             .Replace("ch", "x").Replace("th", "t").Replace("ngt", "nt").Replace("ng", "nk").Replace("q", "k").Replace("x", "x");
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            char next = i + 1 < s.Length ? s[i + 1] : ' ';
            char o;
            if ("aeiouy".Contains(c)) { if (sb.Length == 0) o = 'a'; else continue; }
            else if (c == 'c') o = "eiy".Contains(next) ? 's' : 'k';
            else if (c == 'z') o = 's';
            else if (c == 'd') o = 't';
            else if (c == 'v') o = 'f';
            else if (c == 'w' || c == 'h') { if (sb.Length == 0) o = c; else continue; }
            else o = c;
            if (sb.Length > 0 && sb[^1] == o) continue;
            sb.Append(o);
        }
        return sb.ToString();
    }
}
