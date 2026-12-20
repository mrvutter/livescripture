using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace LiveScripture;

/// <summary>
/// Files carried inside the setup, after the end of the program itself, so one file installs everything.
/// Layout: program, the files one after another, a JSON list of them, the length of that list (8 bytes), and a mark (16 bytes).
/// </summary>
internal sealed class SetupPayload
{
    public sealed record Entry(string Name, long Offset, long Length, string Sha256);
    public sealed record Contents(long AppLength, string AppSha256, List<Entry> Files);

    static readonly byte[] Mark = Encoding.ASCII.GetBytes("LIVESCRIPTURE-01");

    /// <summary>What the file carries, or null when it is only the program.</summary>
    public static Contents? Read(string exe)
    {
        try
        {
            using var f = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (f.Length < 24) return null;
            var tail = new byte[24];
            f.Seek(-24, SeekOrigin.End);
            f.ReadExactly(tail);
            if (!tail.AsSpan(8).SequenceEqual(Mark)) return null;
            long size = BitConverter.ToInt64(tail, 0);
            if (size <= 0 || size > 1_000_000 || size > f.Length - 24) return null;
            var json = new byte[size];
            f.Seek(-24 - size, SeekOrigin.End);
            f.ReadExactly(json);
            return JsonSerializer.Deserialize<Contents>(json);
        }
        catch { return null; }
    }

    /// <summary>Makes a setup out of the program at <paramref name="app"/> and the given files.</summary>
    public static void Make(string app, string output, IEnumerable<string> files)
    {
        long appLength = Read(app)?.AppLength ?? new FileInfo(app).Length;
        var entries = new List<Entry>();
        using (var o = File.Create(output + ".part"))
        {
            var appHash = Copy(app, 0, appLength, o, _ => { });
            foreach (var path in files)
            {
                long at = o.Position, length = new FileInfo(path).Length;
                var hash = Copy(path, 0, length, o, _ => { });
                entries.Add(new Entry(Path.GetFileName(path), at, length, hash));
            }
            var json = JsonSerializer.SerializeToUtf8Bytes(new Contents(appLength, appHash, entries));
            o.Write(json);
            o.Write(BitConverter.GetBytes((long)json.Length));
            o.Write(Mark);
        }
        File.Move(output + ".part", output, overwrite: true);
    }

    /// <summary>Copies part of a file and returns the SHA-256 of what was copied.</summary>
    public static string Copy(string from, long offset, long length, Stream to, Action<int> copied)
    {
        using var src = new FileStream(from, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16, FileOptions.SequentialScan);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        src.Seek(offset, SeekOrigin.Begin);
        var buffer = new byte[4 << 20];
        while (length > 0)
        {
            int n = src.Read(buffer, 0, (int)Math.Min(buffer.Length, length));
            if (n == 0) throw new EndOfStreamException("The setup file is not complete.");
            to.Write(buffer, 0, n);
            sha.AppendData(buffer, 0, n);
            length -= n;
            copied(n);
        }
        return Convert.ToHexString(sha.GetHashAndReset());
    }
}
