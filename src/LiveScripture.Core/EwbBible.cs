using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace LiveScripture.Core;

/// <summary>
/// Reads a Bible file (.ewb) in place, read-only. Nothing is copied out to disk.
///
/// Layout (worked out from the files on this PC, checked on all 8 versions):
///   books.verse_info  : 8 bytes per verse. uint32 #1 = merged-flag&lt;&lt;29 | (offset &lt;&lt; 10) | length, in characters of the
///                       book's text (merged-flag: this entry also covers the next verse number(s), e.g. GNT Gen 1:6-7);
///                       uint32 #2 = verse&lt;&lt;2 | chapter&lt;&lt;10 | book&lt;&lt;18 (top byte also holds a version id).
///   streams.stream    : one zlib-compressed UTF-8 text per book, with a 2-character prefix.
/// </summary>
public sealed class EwbBible
{
    public string Abbrev { get; }
    public string Name { get; }
    public string FilePath { get; }

    // key = book<<16 | chapter<<8 | verse  ->  (book text index, start, length)
    readonly Dictionary<int, (int Book, int Start, int Len, bool Merged)> _index = new();
    readonly string[] _bookText = new string[67];
    readonly int[][] _versesPerChapter = new int[67][];

    public static int Key(int book, int chapter, int verse) => (book << 16) | (chapter << 8) | verse;
    public static (int Book, int Chapter, int Verse) Unkey(int key) => (key >> 16, (key >> 8) & 0xFF, key & 0xFF);

    EwbBible(string path, string abbrev, string name) { FilePath = path; Abbrev = abbrev; Name = name; }

    public static EwbBible Load(string path)
    {
        var cs = new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        using var c = new SqliteConnection(cs);
        c.Open();
        string abbrev, name;
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "select abbrev_name, name from header limit 1";
            using var r = cmd.ExecuteReader();
            r.Read(); abbrev = r.GetString(0).Trim(); name = r.GetString(1).Trim();
        }
        var bible = new EwbBible(path, abbrev, name);

        var bookRowToNumber = new Dictionary<long, int>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "select rowid, verse_info from books order by rowid";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                long row = r.GetInt64(0);
                var vi = (byte[])r[1];
                var maxVerse = new Dictionary<int, int>();
                int bookNo = 0;
                for (int i = 0; i + 8 <= vi.Length; i += 8)
                {
                    uint a = BitConverter.ToUInt32(vi, i), m = BitConverter.ToUInt32(vi, i + 4);
                    int bk = (int)((m >> 18) & 0x7F), ch = (int)((m >> 10) & 0xFF), v = (int)((m >> 2) & 0xFF);
                    if (bk < 1 || bk > 66 || ch < 1 || v < 1) continue;
                    bookNo = bk;
                    bible._index[Key(bk, ch, v)] = (bk, (int)((a >> 10) & 0x7FFFF), (int)(a & 0x3FF), ((a >> 29) & 1) != 0);
                    maxVerse[ch] = Math.Max(maxVerse.GetValueOrDefault(ch), v);
                }
                if (bookNo == 0) continue;
                bookRowToNumber[row] = bookNo;
                int chapters = maxVerse.Count == 0 ? 0 : maxVerse.Keys.Max();
                bible._versesPerChapter[bookNo] = Enumerable.Range(1, chapters).Select(ch => maxVerse.GetValueOrDefault(ch)).ToArray();
            }
        }
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "select rowid, stream from streams";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                if (!bookRowToNumber.TryGetValue(r.GetInt64(0), out int bookNo)) continue;
                using var z = new ZLibStream(new MemoryStream((byte[])r[1]), CompressionMode.Decompress);
                using var sr = new StreamReader(z, System.Text.Encoding.UTF8);
                bible._bookText[bookNo] = sr.ReadToEnd();
            }
        }
        return bible;
    }

    public int VerseCount => _index.Count;
    public int ChapterCount(int book) => book is >= 1 and <= 66 ? _versesPerChapter[book]?.Length ?? 0 : 0;
    public int VerseCountIn(int book, int chapter)
    {
        var a = book is >= 1 and <= 66 ? _versesPerChapter[book] : null;
        return a != null && chapter >= 1 && chapter <= a.Length ? a[chapter - 1] : 0;
    }

    public string? GetVerse(int book, int chapter, int verse)
    {
        if (!_index.TryGetValue(Key(book, chapter, verse), out var e)) return null;
        var t = _bookText[e.Book];
        if (t == null || 2 + e.Start + e.Len > t.Length) return null;
        return Clean(t.Substring(2 + e.Start, e.Len));
    }

    /// <summary>The text for a verse, or — when this version joins it to the verse before (GNT, MSG) — the joined
    /// text and the verse number it is stored under. Null if the version really has no such verse.</summary>
    public (string Text, int StoredAs)? GetVerseOrJoined(int book, int chapter, int verse)
    {
        var t = GetVerse(book, chapter, verse);
        if (!string.IsNullOrEmpty(t)) return (t, verse);
        for (int p = verse - 1; p >= 1 && verse - p <= 6; p--)
            if (_index.TryGetValue(Key(book, chapter, p), out var e))
                return e.Merged && GetVerse(book, chapter, p) is { Length: > 0 } pt ? (pt, p) : null;
        return null;
    }

    public IEnumerable<(int Key, string Text)> AllVerses()
    {
        foreach (var (k, e) in _index)
        {
            var t = _bookText[e.Book];
            if (t != null && 2 + e.Start + e.Len <= t.Length) yield return (k, t.Substring(2 + e.Start, e.Len));
        }
    }

    /// <summary>KJV marks added words as [was]; show them plainly.</summary>
    static string Clean(string s) => s.Replace("[", "").Replace("]", "").Trim();
}
