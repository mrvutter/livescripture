namespace LiveScripture.Core;

/// <summary>
/// The "smart keyword" search: finds a verse the pastor paraphrases, half-quotes, or that the speech engine
/// partly misheard, where the exact-wording search (<see cref="QuoteMatcher"/>) needs seven words in order.
///
/// How it works:
///  * Every verse of all eight versions is reduced to its meaningful words ("quiver", "enemy", "gate"),
///    leaving out little words ("the", "and", "unto"). The eight wordings of one verse are pooled, so
///    "blessed is the man" (AMP) and "happy is the man" (KJV) both lead to Psalm 127:5.
///  * Word families are folded together: going / goeth / went / goes = "go", enemies = enemy, happy = blessed.
///  * Rare words count for much more than common ones: "quiver" points almost straight at one verse;
///    "Lord" says nearly nothing.
///  * A word that is in no Bible at all ("squiver") is read as the nearest Bible word one letter away ("quiver").
/// </summary>
public sealed class KeywordMatcher
{
    readonly Dictionary<string, int> _termId = new();
    int[][] _post = Array.Empty<int[]>();            // term id -> verse keys that contain it (sorted)
    readonly Dictionary<int, int> _len = new();       // verse key -> number of distinct words over all versions
    readonly Dictionary<string, (string Word, int Freq)> _near = new();   // misheard-word repair table
    readonly HashSet<string> _vocab = new();
    ulong[] _pairKey = Array.Empty<ulong>();          // (word id, word id) of key words next to each other, or one apart
    int[] _pairVerse = Array.Empty<int>();             // ...and the verse they occur in, aligned with _pairKey
    double _avgLen;
    List<BibleVersion> _bibles = new();
    public int VerseCount => _len.Count;
    public int Terms => _termId.Count;
    /// <summary>The versions searched (for lining up their wording with what was heard).</summary>
    public IReadOnlyList<BibleVersion> Bibles => _bibles;
    /// <summary>Tables for the short-phrase search (<see cref="PhraseMatcher"/>).</summary>
    public PhraseIndex Phrases { get; private set; } = null!;
    /// <summary>The search for verses told in other words.</summary>
    public MeaningMatcher Meanings { get; private set; } = null!;
    /// <summary>The search-term number of a word, or -1 for little words and words in no Bible.</summary>
    public int TermIdOf(string w) => Term(w.ToLowerInvariant()) is { } t && _termId.TryGetValue(t, out var id) ? id : -1;

    public static KeywordMatcher Build(IEnumerable<BibleVersion> versions)
    {
        var m = new KeywordMatcher();
        m._bibles = versions.ToList();
        versions = m._bibles;
        var freq = new Dictionary<string, int>();
        var docs = new Dictionary<int, HashSet<int>>();
        var pairs = new List<(ulong P, int K)>(4_000_000);
        var seq = new List<int>();
        foreach (var bible in versions)
            foreach (var (key, text) in bible.AllVerses())
            {
                if (!docs.TryGetValue(key, out var set)) docs[key] = set = new HashSet<int>();
                seq.Clear();
                foreach (var w in SpokenText.Words(text))
                {
                    freq[w] = freq.GetValueOrDefault(w) + 1;
                    var t = Term(w);
                    if (t == null) continue;
                    if (!m._termId.TryGetValue(t, out var id)) m._termId[t] = id = m._termId.Count;
                    set.Add(id);
                    seq.Add(id);
                }
                foreach (var p in Pairs(seq)) pairs.Add((p, key));
            }
        var lists = new List<int>[m._termId.Count];
        for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
        foreach (var (key, set) in docs)
        {
            m._len[key] = set.Count;
            foreach (var id in set) lists[id].Add(key);
        }
        m._post = lists.Select(l => { l.Sort(); return l.ToArray(); }).ToArray();
        m._avgLen = m._len.Count == 0 ? 1 : m._len.Values.Average();
        pairs.Sort((a, b) => a.P != b.P ? a.P.CompareTo(b.P) : a.K.CompareTo(b.K));
        var pk = new List<ulong>(pairs.Count); var pv = new List<int>(pairs.Count);
        for (int i = 0; i < pairs.Count; i++)
            if (i == 0 || pairs[i].P != pairs[i - 1].P || pairs[i].K != pairs[i - 1].K) { pk.Add(pairs[i].P); pv.Add(pairs[i].K); }
        m._pairKey = pk.ToArray(); m._pairVerse = pv.ToArray();

        // Repair table: every Bible word of 5+ letters, and that word with any one letter left out, points back to
        // the most common such Bible word. A heard word (or the heard word less one letter) found here is one edit away.
        foreach (var (w, f) in freq)
        {
            m._vocab.Add(w);
            if (w.Length < 5 || Stop.Contains(w) || w.Any(char.IsDigit)) continue;
            void Put(string k) { if (!m._near.TryGetValue(k, out var cur) || cur.Freq < f) m._near[k] = (w, f); }
            Put(w);
            for (int i = 0; i < w.Length; i++) Put(w.Remove(i, 1));
        }
        m.Phrases = PhraseIndex.Build(freq, m.TermIdOf);
        m.Meanings = new MeaningMatcher(m._bibles);
        return m;
    }

    /// <summary>The heard words this search would use, after repair: (term, weight, the word as heard).</summary>
    List<(int Id, double Weight, string Heard)> QueryTerms(IReadOnlyList<string> words) => QueryTerms(words, null);

    List<(int Id, double Weight, string Heard)> QueryTerms(IReadOnlyList<string> words, List<int>? order)
    {
        var best = new Dictionary<int, (double W, string H)>();
        foreach (var raw in words)
        {
            var w = raw.ToLowerInvariant();
            double weight = 1;
            var t = Term(w);
            if (t == null) continue;
            if (!_termId.ContainsKey(t))
            {
                // Not a word of any Bible: maybe misheard. Try one letter added, dropped or changed.
                if (w.Length < 5 || _vocab.Contains(w)) continue;
                string? fix = null; int ff = 0;
                foreach (var k in new[] { w }.Concat(Enumerable.Range(0, w.Length).Select(i => w.Remove(i, 1))))
                    if (_near.TryGetValue(k, out var c) && c.Freq > ff) { fix = c.Word; ff = c.Freq; }
                if (fix == null || Term(fix) is not { } ft || !_termId.ContainsKey(ft)) continue;
                t = ft; weight = 0.6;
            }
            var id = _termId[t];
            order?.Add(id);
            if (!best.TryGetValue(id, out var cur) || cur.W < weight) best[id] = (weight, raw);
        }
        return best.Select(kv => (kv.Key, kv.Value.W, kv.Value.H)).ToList();
    }

    /// <summary>Key words in order, next to each other or with one key word between ("cast … care", "faith … hearing").</summary>
    static IEnumerable<ulong> Pairs(List<int> seq)
    {
        for (int i = 0; i + 1 < seq.Count; i++)
        {
            if (seq[i] != seq[i + 1]) yield return (ulong)(uint)seq[i] << 32 | (uint)seq[i + 1];
            if (i + 2 < seq.Count && seq[i] != seq[i + 2]) yield return (ulong)(uint)seq[i] << 32 | (uint)seq[i + 2];
        }
    }

    (int Lo, int Hi) PairRange(ulong p)
    {
        int lo = 0, hi = _pairKey.Length;
        while (lo < hi) { int m = (lo + hi) >>> 1; if (_pairKey[m] < p) lo = m + 1; else hi = m; }
        int s = lo; hi = _pairKey.Length;
        while (lo < hi) { int m = (lo + hi) >>> 1; if (_pairKey[m] <= p) lo = m + 1; else hi = m; }
        return (s, lo);
    }

    double Idf(int id)
    {
        int df = _post[id].Length, n = _len.Count;
        return Math.Log(1 + (n - df + 0.5) / (df + 0.5));
    }

    /// <summary>Verses ranked by how well their words cover the heard words (best first).</summary>
    public List<KeywordHit> Rank(IReadOnlyList<string> words, int top = 5)
    {
        var order = new List<int>();
        var q = QueryTerms(words, order);
        var score = new Dictionary<int, double>();
        var pairHits = new Dictionary<int, int>();
        var exact = new Dictionary<int, int>();
        var fuzzy = new Dictionary<int, int>();
        int n = _len.Count;
        const double k1 = 1.2, b = 0.4;
        foreach (var (id, weight, _) in q)
        {
            var post = _post[id];
            if (post.Length > n * 0.06) continue;            // "Lord", "God", "people": in thousands of verses, tells us nothing
            double idf = Idf(id) * weight;
            foreach (var key in post)
            {
                double norm = (k1 + 1) / (1 + k1 * (1 - b + b * _len[key] / _avgLen));
                score[key] = score.GetValueOrDefault(key) + idf * norm;
                if (weight >= 1) exact[key] = exact.GetValueOrDefault(key) + 1; else fuzzy[key] = fuzzy.GetValueOrDefault(key) + 1;
            }
        }
        // Key words heard in the same order as in the verse count extra: that is what tells
        // "cast all your cares on him" (1 Peter 5:7) from any verse that merely mentions casting and caring.
        foreach (var p in Pairs(order).Distinct())
        {
            var (lo, hi) = PairRange(p);
            int df = hi - lo;
            if (df == 0 || df > n * 0.01) continue;
            double w = 0.6 * Math.Log(1 + (double)n / df);
            for (int i = lo; i < hi; i++)
            {
                int key = _pairVerse[i];
                score[key] = score.GetValueOrDefault(key) + w;
                pairHits[key] = pairHits.GetValueOrDefault(key) + 1;
            }
        }
        return score.OrderByDescending(kv => kv.Value).Take(top)
            .Select(kv => new KeywordHit(kv.Key, kv.Value, exact.GetValueOrDefault(kv.Key), fuzzy.GetValueOrDefault(kv.Key)) { InOrder = pairHits.GetValueOrDefault(kv.Key) })
            .ToList();
    }

    /// <summary>The one verse the heard words point to, or null when nothing stands out clearly enough to suggest.</summary>
    public KeywordHit? Find(IReadOnlyList<string> words)
    {
        var judged = Suggest(words, 12);
        if (judged.Count == 0) return null;
        var best = judged[0];
        static double Final(KeywordHit h) => h.Score * (0.5 + h.Coverage);
        bool enough = best.Matched >= 3 ? best.Coverage >= 0.45 : best.Matched == 2 && best.InOrder >= 1 && best.Coverage >= 0.66;
        if (!enough || best.Score < MinScore) return null;
        // ...and clearly ahead of any other verse (the verse beside it doesn't count: passages run on).
        var second = judged.Skip(1).Where(h => !Adjacent(h.Key, best.Key)).Select(Final).DefaultIfEmpty(0).Max();
        if (second > Final(best) / MinLead) return null;
        return best with { Lead = second <= 0 ? 99 : Final(best) / second };
    }

    /// <summary>Best candidates for the heard (or typed) words, best first, each with how much of the verse was heard.
    /// How much of the verse itself was heard, in the version whose wording comes closest, matters: a real quote, even
    /// a loose one, covers most of a verse's key words; a sentence that only shares a word or two with a long verse
    /// ("thank you choir for that wonderful song") does not.</summary>
    public List<KeywordHit> Suggest(IReadOnlyList<string> words, int top = 12)
    {
        var ranked = Rank(words, top);
        if (ranked.Count == 0) return ranked;
        var heard = QueryTerms(words).Select(t => t.Id).ToHashSet();
        return ranked.Select(h => Judge(h, heard)).OrderByDescending(h => h.Score * (0.5 + h.Coverage)).ToList();
    }

    /// <summary>How much of one verse's key words were heard (for checking a find of the exact-wording search).</summary>
    public KeywordHit Coverage(int key, IReadOnlyList<string> words) =>
        Judge(new KeywordHit(key, 0, 0, 0), QueryTerms(words).Select(t => t.Id).ToHashSet());

    /// <summary>The weight used to compare finds: total weight, scaled by how much of the verse was heard.</summary>
    public static double Strength(KeywordHit h) => h.Score * (0.5 + h.Coverage);

    KeywordHit Judge(KeywordHit h, HashSet<int> heard)
    {
        var (b, c, v) = BibleVersion.Unkey(h.Key);
        double bestCov = 0; int bestMatched = 0; string? version = null; bool tie = false;
        foreach (var bible in _bibles)
        {
            if (bible.GetVerseOrJoined(b, c, v) is not { } got) continue;
            var ids = SpokenText.Words(got.Text).Select(Term).OfType<string>()
                .Select(t => _termId.TryGetValue(t, out var id) ? id : -1).Where(id => id >= 0).ToHashSet();
            if (ids.Count == 0) continue;
            int matched = ids.Count(heard.Contains);
            double cov = (double)matched / ids.Count;
            if (cov > bestCov + 1e-9) { bestCov = cov; bestMatched = matched; version = bible.Abbrev; tie = false; }
            else if (Math.Abs(cov - bestCov) < 1e-9 && cov > 0) { tie = true; bestMatched = Math.Max(bestMatched, matched); }
        }
        return h with { Coverage = bestCov, Matched = bestMatched, Version = tie ? null : version };
    }

    public static double MinScore = 12;
    public static double MinLead = 1.5;

    static bool Adjacent(int a, int b) => (a >> 8) == (b >> 8) && Math.Abs((a & 0xFF) - (b & 0xFF)) <= 1;

    /// <summary>Which meaningful words of the heard text appear in this text (for "whose wording is closest").</summary>
    public static HashSet<string> Meaningful(IEnumerable<string> words) => words.Select(w => Term(w.ToLowerInvariant())).OfType<string>().ToHashSet();

    // ---------------- word handling ----------------

    /// <summary>The word as a search term, or null for little words that say nothing about which verse it is.</summary>
    public static string? Term(string w)
    {
        if (w.Length < 3 || Stop.Contains(w) || w.All(char.IsDigit)) return null;
        if (Same.TryGetValue(w, out var s)) w = s;
        var st = Stem(w);
        return st.Length < 3 || Stop.Contains(st) ? null : st;
    }

    static readonly string[] Suffixes = { "ingly", "edly", "ings", "eth", "est", "ing", "ed", "es", "s", "ly" };

    /// <summary>Folds a word family to one form: blessed/blessing/blesseth -> bles, gates/gate -> gat.</summary>
    public static string Stem(string w)
    {
        if (Irregular.TryGetValue(w, out var ir)) w = ir;
        if (w.Length <= 3) return w;
        if (w.EndsWith("ies") && w.Length > 4) w = w[..^3] + "y";
        else
            foreach (var suf in Suffixes)
            {
                if (!w.EndsWith(suf) || w.Length - suf.Length < 3) continue;
                if (suf == "s" && (w.EndsWith("ss") || w.EndsWith("us") || w.EndsWith("is"))) break;
                w = w[..^suf.Length];
                break;
            }
        if (w.Length > 3 && w[^1] == 'e') w = w[..^1];
        if (w.Length > 3 && w[^1] == w[^2] && !"aeiou".Contains(w[^1])) w = w[..^1];
        return w;
    }

    // Old and modern forms, and the words people say in place of the Bible's.
    static readonly Dictionary<string, string> Same = new()
    {
        ["happy"] = "blessed", ["happier"] = "blessed", ["kids"] = "children", ["kid"] = "child", ["folks"] = "people",
        ["scared"] = "fear", ["afraid"] = "fear", ["frightened"] = "fear", ["worry"] = "anxious", ["worried"] = "anxious",
        ["gonna"] = "go", ["devil"] = "devil", ["satan"] = "satan", ["everlasting"] = "eternal", ["sons"] = "children",
        ["daughters"] = "children", ["glad"] = "joy", ["strengthen"] = "strength", ["strengthens"] = "strength", ["strengtheneth"] = "strength",
        ["strengthened"] = "strength", ["strengthening"] = "strength", ["strengthenest"] = "strength", ["joyful"] = "joy", ["cares"] = "care", ["anxieties"] = "anxious",
    };

    static readonly Dictionary<string, string> Irregular = new()
    {
        ["went"] = "go", ["goes"] = "go", ["goeth"] = "go", ["going"] = "go", ["gone"] = "go", ["goest"] = "go",
        ["came"] = "come", ["cometh"] = "come", ["comest"] = "come", ["coming"] = "come",
        ["hath"] = "have", ["hast"] = "have", ["had"] = "have", ["having"] = "have", ["has"] = "have",
        ["doth"] = "do", ["did"] = "do", ["didst"] = "do", ["doeth"] = "do", ["done"] = "do",
        ["saith"] = "say", ["said"] = "say", ["says"] = "say", ["spake"] = "speak", ["spoke"] = "speak", ["spoken"] = "speak",
        ["children"] = "child", ["men"] = "man", ["women"] = "woman", ["brethren"] = "brother", ["feet"] = "foot", ["teeth"] = "tooth",
        ["lives"] = "life", ["wives"] = "wife", ["knew"] = "know", ["known"] = "know", ["gave"] = "give", ["given"] = "give",
        ["took"] = "take", ["taken"] = "take", ["saw"] = "see", ["seen"] = "see", ["ate"] = "eat", ["eaten"] = "eat",
        ["wrought"] = "work", ["slew"] = "slay", ["slain"] = "slay", ["sware"] = "swear", ["sworn"] = "swear",
        ["arose"] = "arise", ["risen"] = "rise", ["rose"] = "rise", ["fell"] = "fall", ["fallen"] = "fall",
        ["thought"] = "think", ["brought"] = "bring", ["sought"] = "seek", ["taught"] = "teach", ["bought"] = "buy",
        ["fought"] = "fight", ["caught"] = "catch", ["began"] = "begin", ["begun"] = "begin", ["wept"] = "weep",
        ["kept"] = "keep", ["slept"] = "sleep", ["felt"] = "feel", ["left"] = "leave", ["sent"] = "send", ["built"] = "build",
        ["stood"] = "stand", ["understood"] = "understand", ["sat"] = "sit", ["led"] = "lead", ["fed"] = "feed",
        ["fled"] = "flee", ["bore"] = "bear", ["born"] = "bear", ["borne"] = "bear", ["wore"] = "wear", ["drew"] = "draw",
        ["grew"] = "grow", ["threw"] = "throw", ["flew"] = "fly", ["blew"] = "blow", ["found"] = "find", ["bound"] = "bind",
        ["won"] = "win", ["sang"] = "sing", ["sung"] = "sing", ["drank"] = "drink", ["drunk"] = "drink", ["ran"] = "run",
        ["mice"] = "mouse", ["oxen"] = "ox", ["geese"] = "goose", ["sheep"] = "sheep",
    };

    /// <summary>Words that occur everywhere and say nothing about which verse it is (old and modern English, and sermon talk).</summary>
    static readonly HashSet<string> Stop = new(StringComparer.Ordinal)
    {
        "the","and","for","that","this","with","from","but","not","are","was","were","been","being","have","has","had","his","her",
        "him","she","they","them","their","theirs","its","our","ours","you","your","yours","yourself","yourselves","who","whom",
        "whose","which","what","when","where","why","how","all","any","each","every","some","such","than","then","there","these",
        "those","into","onto","upon","unto","out","over","under","about","after","before","again","also","very","just","only",
        "own","same","too","can","could","will","would","shall","should","may","might","must","let","lets","one","now","even",
        "yet","nor","either","neither","both","here","because","while","until","till","whether","though","although","off","down",
        "thee","thou","thy","thine","thyself","art","shalt","wilt","hast","hath","doth","dost","didst","wast","wert","ye","yea",
        "nay","lo","behold","verily","thereof","therefore","wherefore","whereby","wherein","thereby","therein","herein","hither",
        "thither","whither","shouldest","wouldest","couldest","mayest","canst","oft","saying","say","said","says","saith",
        "like","well","much","many","more","most","less","other","another",
        "which","upon","among","against","through","throughout","without","within","toward","towards","near","also","therefore",
        "have","do","does","did","done","doing","because","is","am","be","it","of","to","in","on","at","by","or","as","an","if",
        "so","no","my","me","we","us","he","i","a","mine","myself","himself","herself","itself","ourselves","themselves",
        // sermon talk and speech fillers (Bible words such as go, come, man, day are kept: rarity weighting handles them)
        "okay","yeah","amen","hallelujah","church","today","tonight","everybody","somebody","someone","anybody",
        "something","anything","everything","nothing","really","actually","gonna","wanna","gotta","talking","talk",
        "want","wanted","need","right","lot","lots","verse","verses","chapter","chapters","book","bible","scripture",
        "scriptures","passage","pastor","brother","sister","praise","neighbour","neighbor","friends","please","thank",
        "thanks","welcome","yes","dont","doesnt","didnt","cant","wont","isnt","arent","wasnt","werent","im","ive","youre",
        "youve","hes","shes","theyre","weve","thats","theres","ill","youll","shell","whats","whos","heres","oh","ah","uh",
        "um","hmm","kind","sort","maybe","still","already","put","get","got","okay","alright","guys","stuff",
    };
}

/// <summary>A verse found from keywords: its key, total weight, words heard exactly / repaired, and how far it led the next verse.</summary>
public sealed record KeywordHit(int Key, double Score, int Exact, int Fuzzy)
{
    public double Lead { get; init; }
    /// <summary>How many pairs of key words were heard in the verse's own order.</summary>
    public int InOrder { get; init; }
    /// <summary>Share of the verse's key words that were heard, in the closest version (0 to 1).</summary>
    public double Coverage { get; init; }
    /// <summary>Number of the verse's key words heard, in that version.</summary>
    public int Matched { get; init; }
    /// <summary>The version whose wording was closest (null if several were equally close).</summary>
    public string? Version { get; init; }
}
