namespace LiveScripture.Core;

/// <summary>
/// The "in other words" search: finds a verse told with different words ("24 elders bow", "the salary of sin is death").
/// Used only when the exact-wording, short-phrase and keyword searches found nothing.
///
/// How it works:
///  * Numbers become one word, however they are said: 24, twenty four, four and twenty.
///  * Each meaningful word heard may be met in a verse by itself, or by a related word (<see cref="RelatedWords"/>), which
///    counts for less. One word of the verse can answer for one word heard only.
///  * A verse is suggested only when it accounts for most of what was said, carries enough rare words, has at least one of
///    the very words said, and no verse elsewhere in the Bible does nearly as well. Verses that match the same words heard
///    (the elders bow in five places; Matthew, Mark and Luke tell the same story) are parallels: the closest is shown.
/// </summary>
public sealed class MeaningMatcher
{
    readonly Dictionary<string, int> _id = new();                  // word -> its number
    readonly int[][] _post;                                        // word number -> the verses that have it
    readonly double[] _idf;                                        // word number -> how rare it is
    readonly Dictionary<int, int[][]> _verses = new();             // each verse's word numbers, once per different wording
    readonly int _n;

    public MeaningMatcher(IReadOnlyList<BibleVersion> bibles)
    {
        var post = new List<List<int>>();
        var verses = new Dictionary<int, List<int[]>>();
        foreach (var bible in bibles)
            foreach (var (key, text) in bible.AllVerses())
            {
                var ids = new SortedSet<int>();
                foreach (var t in Terms(SpokenText.Words(text)))
                {
                    if (!_id.TryGetValue(t, out var id)) { _id[t] = id = post.Count; post.Add(new()); }
                    ids.Add(id);
                }
                if (ids.Count == 0) continue;
                if (!verses.TryGetValue(key, out var l)) verses[key] = l = new(1);
                var set = ids.ToArray();
                if (!l.Any(o => o.AsSpan().SequenceEqual(set))) l.Add(set);
            }
        foreach (var (k, l) in verses)
        {
            _verses[k] = l.ToArray();
            foreach (var id in l.SelectMany(x => x).Distinct()) post[id].Add(k);
        }
        _n = Math.Max(1, _verses.Count);
        _post = post.Select(p => p.ToArray()).ToArray();
        _idf = _post.Select(p => Idf(p.Length)).ToArray();
    }

    // ---------------- words ----------------

    static readonly Dictionary<string, int> Ones = new()
    {
        ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7, ["eight"] = 8, ["nine"] = 9,
        ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14, ["fifteen"] = 15, ["sixteen"] = 16,
        ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19,
    };
    static readonly Dictionary<string, int> Tens = new()
    {
        ["twenty"] = 20, ["thirty"] = 30, ["forty"] = 40, ["fifty"] = 50, ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90,
        ["threescore"] = 60, ["fourscore"] = 80,
    };

    /// <summary>The meaningful words, with every number from three up as one word such as "#24".</summary>
    internal static List<string> Terms(IReadOnlyList<string> raw)
    {
        var o = new List<string>();
        var w = raw.Select(x => x.ToLowerInvariant()).ToList();
        for (int i = 0; i < w.Count; i++)
        {
            int n = 0;
            if (w[i].Length <= 6 && int.TryParse(w[i], out var d)) n = d;
            else if (Ones.TryGetValue(w[i], out var u))
            {
                n = u;
                if (u < 10 && i + 2 < w.Count && w[i + 1] == "and" && Tens.TryGetValue(w[i + 2], out var t)) { n = t + u; i += 2; }   // four and twenty
            }
            else if (Tens.TryGetValue(w[i], out var t))
            {
                n = t;
                if (i + 1 < w.Count && Ones.TryGetValue(w[i + 1], out var v) && v < 20) { n += v; i++; }                               // twenty four
                else if (i + 2 < w.Count && w[i + 1] == "and" && Ones.TryGetValue(w[i + 2], out v) && v < 20) { n += v; i += 2; }     // threescore and ten
            }
            if (n > 0)
            {
                while (i + 1 < w.Count && w[i + 1] is "hundred" or "thousand") { n *= w[i + 1] == "hundred" ? 100 : 1000; i++; if (n > 10_000_000) break; }
                if (n >= 3) o.Add("#" + n);
                continue;
            }
            if (!Pidgin.Contains(w[i]) && KeywordMatcher.Term(w[i]) is { } term) o.Add(term);
        }
        return o;
    }

    /// <summary>Little words of Nigerian English that say nothing about which verse it is.</summary>
    static readonly HashSet<string> Pidgin = new() { "dey", "wey", "don", "una", "abi", "sef", "fit", "wetin", "oga", "comot", "sha", "dem", "make", "makes", "way" };

    double Idf(int df) => Math.Log(1 + (_n - df + 0.5) / (df + 0.5));

    public sealed record Hit(int Key, double Info, int Heard, int Matched, int Exact, double HeardShare, double VerseShare, double Lead)
    {
        public double Score => Info * (0.4 + 0.6 * HeardShare) * (0.6 + 0.4 * VerseShare) * (WellKnown ? 1.25 : 1);
        public bool WellKnown { get; init; }
        internal ulong Mask { get; init; }
    }

    const double RelatedWeight = 0.7;

    /// <summary>The verses that account best for what was heard, best first.</summary>
    public List<Hit> Rank(IReadOnlyList<string> words, int top = 12)
    {
        var heard = Terms(words).Distinct().Take(40).ToArray();
        if (heard.Length < 2) return new();
        // What each heard word is worth in a verse: by itself, or through a related word (worth what the whole idea is worth).
        var id = heard.Select(h => _id.TryGetValue(h, out var x) ? x : -1).ToArray();
        var related = heard.Select(h => RelatedWords.Of(h).Select(r => _id.TryGetValue(r, out var x) ? x : -1).Where(x => x >= 0).ToArray()).ToArray();
        var own = new double[heard.Length]; var idea = new double[heard.Length];
        var score = new Dictionary<int, double>();
        double total = 0;
        for (int i = 0; i < heard.Length; i++)
        {
            var mine = id[i] >= 0 ? _post[id[i]] : Array.Empty<int>();
            var near = new HashSet<int>();
            foreach (var r in related[i]) near.UnionWith(_post[r]);
            near.ExceptWith(mine);
            own[i] = mine.Length == 0 ? 0 : _idf[id[i]];
            idea[i] = near.Count == 0 ? 0 : RelatedWeight * Math.Min(Idf(near.Count + mine.Length), mine.Length == 0 ? 99 : own[i]);
            total += mine.Length == 0 && near.Count == 0 ? UnknownWord : Math.Max(own[i], idea[i] / RelatedWeight);
            foreach (var k in mine) score[k] = score.GetValueOrDefault(k) + own[i];
            foreach (var k in near) score[k] = score.GetValueOrDefault(k) + idea[i];
        }
        var hits = new List<Hit>();
        foreach (var (key, _) in score.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Take(60))
        {
            Hit? best = null;
            foreach (var verse in _verses[key])
            {
                bool Has(int t) => Array.BinarySearch(verse, t) >= 0;
                var used = new HashSet<int>(); double info = 0; int exact = 0; ulong mask = 0;
                for (int i = 0; i < heard.Length; i++) if (id[i] >= 0 && Has(id[i])) { used.Add(id[i]); info += own[i]; exact++; mask |= 1UL << i; }
                for (int i = 0; i < heard.Length; i++)
                {
                    if ((mask >> i & 1) != 0) continue;
                    foreach (var r in related[i])
                        if (!used.Contains(r) && Has(r)) { used.Add(r); info += idea[i]; mask |= 1UL << i; break; }
                }
                double all = verse.Sum(t => _idf[t]), met = used.Sum(t => _idf[t]);
                var h = new Hit(key, info, heard.Length, used.Count, exact, total <= 0 ? 0 : info / total, all <= 0 ? 0 : met / all, 0) { Mask = mask, WellKnown = WellKnownVerses.Has(key) };
                if (best == null || h.Score > best.Score) best = h;
            }
            if (best != null) hits.Add(best);
        }
        return hits.OrderByDescending(h => h.Score).ThenBy(h => h.Key).Take(top).ToList();
    }

    const double UnknownWord = 6;

    static bool Near(int a, int b) => (a >> 8) == (b >> 8) && Math.Abs((a & 0xFF) - (b & 0xFF)) <= 3;

    static readonly HashSet<string> Leads = new() { "say", "says", "said", "saying", "saith", "that", "remember", "tells", "told", "how", "where", "when", "because", "so" };

    /// <summary>The verse this sentence tells, or null when none stands out. The whole sentence first; then the pieces between
    /// commas, or after words such as "says" and "that", because the telling often sits inside other talk.</summary>
    public Hit? Find(string sentence)
    {
        var words = SpokenText.Words(sentence);
        if (IsSaying(words)) return null;
        if (Best(words) is { } whole && Accept(whole)) return whole;
        Hit? found = null;
        void Try(IReadOnlyList<string> piece)
        {
            if (piece.Count < 3 || piece.Count >= words.Length || IsSaying(piece)) return;
            if (Best(piece) is { } h && h.WellKnown && h.HeardShare >= 0.75 && Accept(h) && (found == null || h.Score > found.Score)) found = h;
        }
        foreach (var piece in sentence.Split(new[] { ',', ';', ':', '.', '!', '?' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var w = SpokenText.Words(piece);
            Try(w);
            for (int i = 0; i + 3 < w.Length; i++) if (Leads.Contains(w[i].ToLowerInvariant())) Try(w.Skip(i + 1).ToList());
        }
        return found;
    }

    // Everyday church sayings that happen to be nearly a verse.
    static readonly HashSet<string>[] Sayings = new[] { "you are blessed and highly favoured", "I am blessed and highly favored", "Holy Ghost fire", "receive it in Jesus name" }
        .Select(s => Terms(SpokenText.Words(s)).ToHashSet()).ToArray();
    static bool IsSaying(IReadOnlyList<string> words) { var t = Terms(words); return Sayings.Any(s => s.SetEquals(t)); }

    public Hit? Best(IReadOnlyList<string> words)
    {
        var r = Rank(words);
        if (r.Count == 0) return null;
        var best = r[0];
        // A verse that answers the same words heard is a parallel, not a rival; so is a neighbour in the same passage.
        var rival = r.Skip(1).Where(o => !Near(o.Key, best.Key) && o.Mask != best.Mask).Select(o => o.Score).DefaultIfEmpty(0).Max();
        int same = r.Skip(1).Count(o => !Near(o.Key, best.Key) && o.Mask == best.Mask && o.Score > best.Score * 0.8);
        return best with { Lead = same > 5 ? 0 : rival <= 0 ? 99 : best.Score / rival };
    }

    /// <summary>The keyword search has already found this sentence to be like scripture, but at a verse seldom quoted: the
    /// well-known verse it tells better, if there is one.</summary>
    public Hit? Rather(string sentence) =>
        Best(SpokenText.Words(sentence)) is { WellKnown: true, Matched: >= 3, Exact: >= 1, HeardShare: >= 0.6, Lead: >= 1 } h ? h : null;

    /// <summary>Sure enough to suggest? Set on the practice lines, where a wrong card counted three to four times a missed
    /// one. A verse preachers seldom quote needs much more behind it.</summary>
    public static bool Accept(Hit h)
    {
        if (h.Exact < 1 || h.Matched < 3) return false;
        return h.WellKnown
            ? h.Matched == 3 ? h.Info >= 12.5 && h.HeardShare >= 0.6 && h.Lead >= 1.2 || h.Info >= 11.5 && h.HeardShare >= 0.85 && h.Lead >= 1.5 : h.Info >= 12.5 && h.HeardShare >= 0.4 && h.Lead >= 1.15
            : h.Matched == 3 ? h.Info >= 15 && h.HeardShare >= 0.75 && h.Lead >= 1.4 : h.Info >= 14.5 && h.HeardShare >= 0.6 && h.Lead >= 1.25;
    }
}
