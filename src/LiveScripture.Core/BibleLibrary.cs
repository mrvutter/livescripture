namespace LiveScripture.Core;

/// <summary>
/// The Bible versions Live Scripture can show, all in its own format (.lsb):
///   1. the ones that come with the app (KJV only: it is free to share),
///   2. the ones added on this computer, kept in the user's own Bibles folder,
///   3. Bibles from older church presentation software found on this computer or in a folder the user picks:
///      converted once into the user's own Bibles folder, then read from there.
/// Bibles a church has licensed stay on that church's computers: nothing is uploaded or sent anywhere.
/// </summary>
public sealed class BibleLibrary
{
    /// <summary>The versions the church asked for, in the order shown, with the file name older software gives each.</summary>
    public static readonly (string Abbrev, string LegacyFile)[] Wanted =
    {
        ("AMP", "amp"), ("AMPC", "ampc"), ("GNT", "gnt"), ("KJV", "KJV"),
        ("MSG", "msg"), ("NIV", "niv2011"), ("NKJV", "nkjv"), ("NLT", "nlt"),
    };

    /// <summary>For tests only: do not look in the usual places where older software keeps its Bibles.</summary>
    public static bool IgnoreInstalled { get; set; }

    /// <summary>Where converted and added Bibles are kept. Null: keep nothing (tests), read older files directly.</summary>
    public static string? StoreFolder { get; set; } = DefaultStoreFolder;
    public static string DefaultStoreFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiveScripture", "Bibles");
    public static string BuiltInFolder => Path.Combine(AppContext.BaseDirectory, "Bibles");

    public static IEnumerable<string> CandidateFolders()
    {
        var pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        yield return Path.Combine(pd, "Softouch", "EasyWorship.v6.1", "Plugins", "Bibles");
        yield return Path.Combine(pd, "Softouch", "EasyWorship.v7", "Plugins", "Bibles");
        yield return Path.Combine(pd, "Softouch", "EasyWorship", "Plugins", "Bibles");
    }

    public List<BibleVersion> Versions { get; } = new();
    public List<string> Problems { get; } = new();
    /// <summary>Versions converted or added during this load.</summary>
    public List<string> Added { get; } = new();

    public BibleVersion? this[string abbrev] => Versions.FirstOrDefault(v => v.Abbrev.Equals(abbrev, StringComparison.OrdinalIgnoreCase));

    /// <summary>The version used for chapter/verse limits: KJV if present (it numbers every verse), else the first.</summary>
    public BibleVersion? Reference => this["KJV"] ?? Versions.FirstOrDefault();

    /// <summary>True if the folder holds any Bible Live Scripture can use.</summary>
    public static bool FolderHasBibles(string folder) =>
        Directory.Exists(folder) && (Directory.EnumerateFiles(folder, "*" + BibleVersion.Extension).Any()
            || Wanted.Any(w => File.Exists(Path.Combine(folder, w.LegacyFile + LegacyBible.Extension))));

    public static BibleLibrary LoadDefault(string? extraFolder = null)
    {
        var lib = new BibleLibrary();
        var found = new Dictionary<string, BibleVersion>(StringComparer.OrdinalIgnoreCase);

        void ReadOwn(string folder, bool keep)
        {
            if (!Directory.Exists(folder)) return;
            foreach (var f in Directory.EnumerateFiles(folder, "*" + BibleVersion.Extension))
            {
                try
                {
                    var b = BibleVersion.Load(f);
                    if (b.VerseCount < 20000) { lib.Problems.Add($"{b.Abbrev}: file looks incomplete ({b.VerseCount} verses)"); continue; }
                    bool isNew = !found.ContainsKey(b.Abbrev);
                    found[b.Abbrev] = b;
                    if (keep && isNew) { Keep(b); lib.Added.Add(b.Abbrev); }
                }
                catch (Exception ex) { lib.Problems.Add($"{Path.GetFileName(f)}: could not be read ({ex.Message})"); }
            }
        }
        void Keep(BibleVersion b)
        {
            if (StoreFolder == null) return;
            try { b.Save(Path.Combine(StoreFolder, b.Abbrev + BibleVersion.Extension)); }
            catch (Exception ex) { lib.Problems.Add($"{b.Abbrev}: could not be saved on this computer ({ex.Message})"); }
        }

        ReadOwn(BuiltInFolder, keep: false);
        if (StoreFolder != null) ReadOwn(StoreFolder, keep: false);
        if (extraFolder != null) ReadOwn(extraFolder, keep: true);

        // Older Bible files: converted once, only for versions not already here.
        var legacyFolders = (extraFolder != null ? new[] { extraFolder } : Array.Empty<string>())
            .Concat(IgnoreInstalled ? Array.Empty<string>() : CandidateFolders()).Where(Directory.Exists).ToList();
        foreach (var (abbrev, file) in Wanted)
        {
            if (found.ContainsKey(abbrev)) continue;
            var path = legacyFolders.Select(f => Path.Combine(f, file + LegacyBible.Extension)).FirstOrDefault(File.Exists);
            if (path == null) continue;
            try
            {
                var b = LegacyBible.Load(path);
                if (b.VerseCount < 20000) { lib.Problems.Add($"{abbrev}: file looks incomplete ({b.VerseCount} verses)"); continue; }
                found[abbrev] = b;
                Keep(b);
                lib.Added.Add(abbrev);
            }
            catch (Exception ex) { lib.Problems.Add($"{abbrev}: could not be read ({ex.Message})"); }
        }

        foreach (var (abbrev, _) in Wanted)
            if (found.TryGetValue(abbrev, out var b)) lib.Versions.Add(b);
        foreach (var b in found.Values.Where(b => !Wanted.Any(w => w.Abbrev.Equals(b.Abbrev, StringComparison.OrdinalIgnoreCase))).OrderBy(b => b.Abbrev))
            lib.Versions.Add(b);
        return lib;
    }
}
