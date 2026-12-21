using System.IO.Compression;
using System.Text;

namespace LiveScripture.Core;

/// <summary>
/// One Bible version in Live Scripture's own format (.lsb): a compressed text file, one verse per line.
///
///   LSB 1
///   ABBREV&lt;tab&gt;Full name
///   key&lt;tab&gt;flag&lt;tab&gt;text        key = book&lt;&lt;16 | chapter&lt;&lt;8 | verse; flag 1 = this entry also covers the
///                                    next verse number(s), e.g. GNT Gen 1:6-7
/// Tabs, line breaks and backslashes inside the text are written as \t, \n, \r and \\.
/// </summary>
public sealed class BibleVersion
{
    public const string Extension = ".lsb";
    const string Magic = "LSB 1";

    public string Abbrev { get; }
    public string Name { get; }

    // In file order, which is also the order the matchers see the verses.
    readonly Dictionary<int, (string Text, bool Merged)> _verses;
    readonly int[][] _versesPerChapter = new int[67][];

    public static int Key(int book, int chapter, int verse) => (book << 16) | (chapter << 8) | verse;
    public static (int Book, int Chapter, int Verse) Unkey(int key) => (key >> 16, (key >> 8) & 0xFF, key & 0xFF);

    internal BibleVersion(string abbrev, string name, Dictionary<int, (string Text, bool Merged)> verses)
    {
        Abbrev = abbrev; Name = name; _verses = verses;
        var max = new Dictionary<int, Dictionary<int, int>>();
        foreach (var k in verses.Keys)
        {
            var (b, c, v) = Unkey(k);
            if (b < 1 || b > 66) continue;
            if (!max.TryGetValue(b, out var chs)) max[b] = chs = new();
            chs[c] = Math.Max(chs.GetValueOrDefault(c), v);
        }
        foreach (var (b, chs) in max)
            _versesPerChapter[b] = Enumerable.Range(1, chs.Keys.Max()).Select(ch => chs.GetValueOrDefault(ch)).ToArray();
    }

    public int VerseCount => _verses.Count;
    public int ChapterCount(int book) => book is >= 1 and <= 66 ? _versesPerChapter[book]?.Length ?? 0 : 0;
    public int VerseCountIn(int book, int chapter)
    {
        var a = book is >= 1 and <= 66 ? _versesPerChapter[book] : null;
        return a != null && chapter >= 1 && chapter <= a.Length ? a[chapter - 1] : 0;
    }

    public string? GetVerse(int book, int chapter, int verse)
        => _verses.TryGetValue(Key(book, chapter, verse), out var e) ? Clean(e.Text) : null;

    /// <summary>The text for a verse, or — when this version joins it to the verse before (GNT, MSG) — the joined
    /// text and the verse number it is stored under. Null if the version really has no such verse.</summary>
    public (string Text, int StoredAs)? GetVerseOrJoined(int book, int chapter, int verse)
    {
        var t = GetVerse(book, chapter, verse);
        if (!string.IsNullOrEmpty(t)) return (t, verse);
        for (int p = verse - 1; p >= 1 && verse - p <= 6; p--)
            if (_verses.TryGetValue(Key(book, chapter, p), out var e))
                return e.Merged && GetVerse(book, chapter, p) is { Length: > 0 } pt ? (pt, p) : null;
        return null;
    }

    public IEnumerable<(int Key, string Text)> AllVerses()
    {
        foreach (var (k, e) in _verses) yield return (k, e.Text);
    }

    internal IEnumerable<(int Key, string Text, bool Merged)> Entries()
    {
        foreach (var (k, e) in _verses) yield return (k, e.Text, e.Merged);
    }

    /// <summary>Some versions mark added words as [was]; show them plainly.</summary>
    static string Clean(string s) => s.Replace("[", "").Replace("]", "").Trim();

    // ---------------- File ----------------

    public static BibleVersion Load(string path)
    {
        using var fs = File.OpenRead(path);
        using var z = new GZipStream(fs, CompressionMode.Decompress);
        using var r = new StreamReader(z, Encoding.UTF8);
        if (r.ReadLine() != Magic) throw new InvalidDataException("not a Live Scripture Bible file");
        var head = (r.ReadLine() ?? "").Split('\t');
        if (head.Length < 2 || head[0].Length == 0) throw new InvalidDataException("the file has no version name");
        var verses = new Dictionary<int, (string, bool)>(32000);
        string? line;
        while ((line = r.ReadLine()) != null)
        {
            if (line.Length == 0) continue;
            int a = line.IndexOf('\t'), b = a < 0 ? -1 : line.IndexOf('\t', a + 1);
            if (b < 0) throw new InvalidDataException("a verse line is damaged");
            verses[int.Parse(line.AsSpan(0, a))] = (Unescape(line[(b + 1)..]), line.AsSpan(a + 1, b - a - 1) is "1");
        }
        return new BibleVersion(head[0], head[1], verses);
    }

    /// <summary>Writes the file next to its final place first, so a half-written file never replaces a good one.</summary>
    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var tmp = path + ".part";
        using (var fs = File.Create(tmp))
        using (var z = new GZipStream(fs, CompressionLevel.SmallestSize))
        using (var w = new StreamWriter(z, new UTF8Encoding(false)) { NewLine = "\n" })
        {
            w.WriteLine(Magic);
            w.WriteLine($"{Escape(Abbrev)}\t{Escape(Name)}");
            foreach (var (k, e) in _verses) w.WriteLine($"{k}\t{(e.Merged ? 1 : 0)}\t{Escape(e.Text)}");
        }
        File.Move(tmp, path, overwrite: true);
    }

    static string Escape(string s) => s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\n", "\\n").Replace("\r", "\\r");
    static string Unescape(string s)
    {
        if (!s.Contains('\\')) return s;
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] != '\\' || i + 1 == s.Length) { sb.Append(s[i]); continue; }
            sb.Append(s[++i] switch { 't' => '\t', 'n' => '\n', 'r' => '\r', var c => c });
        }
        return sb.ToString();
    }
}
