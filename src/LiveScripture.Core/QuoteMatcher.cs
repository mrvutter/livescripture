namespace LiveScripture.Core;

/// <summary>
/// Recognises a verse the pastor reads or quotes without naming it ("the Lord is my shepherd, I shall not want").
/// Every run of three words in every verse of every loaded version goes into one sorted table, so a quote in
/// any of the eight versions is found. Rare word-runs count for more than common ones ("and it came to pass").
/// </summary>
public sealed class QuoteMatcher
{
    ulong[] _hash = Array.Empty<ulong>();
    int[] _verse = Array.Empty<int>();   // verse key (book<<16|chapter<<8|verse), aligned with _hash
    public int Entries => _hash.Length;

    public static QuoteMatcher Build(IEnumerable<BibleVersion> versions)
    {
        var pairs = new List<(ulong H, int K)>(7_000_000);
        foreach (var bible in versions)
            foreach (var (key, text) in bible.AllVerses())
            {
                var w = SpokenText.Words(text);
                var seen = new HashSet<ulong>();
                for (int i = 0; i + 2 < w.Length; i++)
                {
                    var h = Tri(w[i], w[i + 1], w[i + 2]);
                    if (seen.Add(h)) pairs.Add((h, key));
                }
            }
        pairs.Sort((a, b) => a.H != b.H ? a.H.CompareTo(b.H) : a.K.CompareTo(b.K));
        // Drop duplicates (same word-run in the same verse across versions).
        var hs = new List<ulong>(pairs.Count); var ks = new List<int>(pairs.Count);
        for (int i = 0; i < pairs.Count; i++)
            if (i == 0 || pairs[i].H != pairs[i - 1].H || pairs[i].K != pairs[i - 1].K) { hs.Add(pairs[i].H); ks.Add(pairs[i].K); }
        return new QuoteMatcher { _hash = hs.ToArray(), _verse = ks.ToArray() };
    }

    static ulong Tri(string a, string b, string c)
    {
        ulong h = 1469598103934665603UL;
        foreach (var s in new[] { a, b, c })
        {
            foreach (var ch in s) { h ^= ch; h *= 1099511628211UL; }
            h ^= 0x20; h *= 1099511628211UL;
        }
        return h;
    }

    /// <summary>The verses (sorted keys, any version) that contain these three words in a row.</summary>
    public ReadOnlySpan<int> Verses(string a, string b, string c)
    {
        var (lo, hi) = Range(Tri(a, b, c));
        return _verse.AsSpan(lo, hi - lo);
    }

    (int Lo, int Hi) Range(ulong h)
    {
        int lo = 0, hi = _hash.Length;
        while (lo < hi) { int m = (lo + hi) >>> 1; if (_hash[m] < h) lo = m + 1; else hi = m; }
        int s = lo; hi = _hash.Length;
        while (lo < hi) { int m = (lo + hi) >>> 1; if (_hash[m] <= h) lo = m + 1; else hi = m; }
        return (s, lo);
    }

    /// <summary>Best verse quoted in the given words, or null. Needs about seven words in order from one verse.</summary>
    public (int Key, int ToVerse, double Score, int Matched)? Find(IReadOnlyList<string> words)
    {
        if (words.Count < 5 || _hash.Length == 0) return null;
        var score = new Dictionary<int, double>();
        var hits = new Dictionary<int, int>();
        var lastPos = new Dictionary<int, int>();
        var run = new Dictionary<int, int>();
        var bestRun = new Dictionary<int, int>();
        for (int i = 0; i + 2 < words.Count; i++)
        {
            var (lo, hi) = Range(Tri(words[i], words[i + 1], words[i + 2]));
            int n = hi - lo;
            if (n == 0 || n > 400) continue;              // unknown, or far too common to tell verses apart
            double idf = Math.Log(1 + 2000.0 / n);
            for (int p = lo; p < hi; p++)
            {
                int k = _verse[p];
                score[k] = score.GetValueOrDefault(k) + idf;
                hits[k] = hits.GetValueOrDefault(k) + 1;
                int r = lastPos.TryGetValue(k, out var lp) && i - lp <= 2 ? run.GetValueOrDefault(k) + 1 : 1;
                run[k] = r; lastPos[k] = i;
                bestRun[k] = Math.Max(bestRun.GetValueOrDefault(k), r);
            }
        }
        if (score.Count == 0) return null;
        var best = score.OrderByDescending(kv => kv.Value).First();
        int matched = hits[best.Key];
        // At least 4 word-runs (about 6-7 words) mostly in a row, and clearly ahead of the runner-up.
        if (matched < 4 || bestRun[best.Key] < 3 || best.Value < 9) return null;
        double second = score.Where(kv => kv.Key != best.Key && !Adjacent(kv.Key, best.Key)).Select(kv => kv.Value).DefaultIfEmpty(0).Max();
        if (second > best.Value * 0.8) return null;
        // A quote that runs on into the next verse (or started in the one before) is shown as a range.
        int from = best.Key & 0xFF, to = from, chapterKey = best.Key & ~0xFF;
        int need = Math.Max(4, (int)Math.Ceiling(matched * 0.4));   // a neighbour needs a real share, not one shared phrase
        while (from > 1 && hits.GetValueOrDefault(chapterKey | (from - 1)) >= need) from--;
        while (to < 255 && hits.GetValueOrDefault(chapterKey | (to + 1)) >= need) to++;
        return (chapterKey | from, to, best.Value, matched);
    }

    static bool Adjacent(int a, int b) => (a >> 8) == (b >> 8) && Math.Abs((a & 0xFF) - (b & 0xFF)) <= 1;
}
