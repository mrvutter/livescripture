using System.IO.Compression;
using Microsoft.Data.Sqlite;

namespace LiveScripture.Core;

/// <summary>
/// Reads a Bible file from older church presentation software, read-only and in place, so it can be converted
/// once into Live Scripture's own format. Only this class knows that layout.
///
/// Layout (worked out from the files on this PC, checked on all 8 versions):
///   books.verse_info  : 8 bytes per verse. uint32 #1 = merged-flag&lt;&lt;29 | (offset &lt;&lt; 10) | length, in characters of the
///                       book's text (merged-flag: this entry also covers the next verse number(s), e.g. GNT Gen 1:6-7);
///                       uint32 #2 = verse&lt;&lt;2 | chapter&lt;&lt;10 | book&lt;&lt;18 (top byte also holds a version id).
///   streams.stream    : one zlib-compressed UTF-8 text per book, with a 2-character prefix.
/// </summary>
public static class LegacyBible
{
    public const string Extension = ".ewb";

    public static BibleVersion Load(string path)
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
        var index = new Dictionary<int, (int Book, int Start, int Len, bool Merged)>();
        var bookText = new string?[67];
        var bookRowToNumber = new Dictionary<long, int>();
        using (var cmd = c.CreateCommand())
        {
            cmd.CommandText = "select rowid, verse_info from books order by rowid";
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                long row = r.GetInt64(0);
                var vi = (byte[])r[1];
                int bookNo = 0;
                for (int i = 0; i + 8 <= vi.Length; i += 8)
                {
                    uint a = BitConverter.ToUInt32(vi, i), m = BitConverter.ToUInt32(vi, i + 4);
                    int bk = (int)((m >> 18) & 0x7F), ch = (int)((m >> 10) & 0xFF), v = (int)((m >> 2) & 0xFF);
                    if (bk < 1 || bk > 66 || ch < 1 || v < 1) continue;
                    bookNo = bk;
                    index[BibleVersion.Key(bk, ch, v)] = (bk, (int)((a >> 10) & 0x7FFFF), (int)(a & 0x3FF), ((a >> 29) & 1) != 0);
                }
                if (bookNo != 0) bookRowToNumber[row] = bookNo;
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
                bookText[bookNo] = sr.ReadToEnd();
            }
        }
        // Entries whose text is missing are kept as empty verses, so verse counts and joined verses stay exactly as before.
        var verses = new Dictionary<int, (string, bool)>(index.Count);
        foreach (var (k, e) in index)
        {
            var t = bookText[e.Book];
            verses[k] = (t != null && 2 + e.Start + e.Len <= t.Length ? t.Substring(2 + e.Start, e.Len) : "", e.Merged);
        }
        return new BibleVersion(abbrev, name, verses);
    }
}
