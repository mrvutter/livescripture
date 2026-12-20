namespace LiveScripture.Core;

/// <summary>
/// The Bibles the church already has on its computer, read where they are installed.
/// The texts are licensed to the church: this app reads them on this PC only and
/// never copies, bundles or uploads them.
/// </summary>
public sealed class BibleLibrary
{
    /// <summary>The versions the church asked for, in the order shown, with the file each one lives in.</summary>
    public static readonly (string Abbrev, string File)[] Wanted =
    {
        ("AMP", "amp.ewb"), ("AMPC", "ampc.ewb"), ("GNT", "gnt.ewb"), ("KJV", "KJV.ewb"),
        ("MSG", "msg.ewb"), ("NIV", "niv2011.ewb"), ("NKJV", "nkjv.ewb"), ("NLT", "nlt.ewb"),
    };

    /// <summary>For tests only: behave as if there were no Bibles on this computer.</summary>
    public static bool IgnoreInstalled { get; set; }

    public static IEnumerable<string> CandidateFolders()
    {
        var pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
        // 6.1 holds the full set on this PC; the older folder is a fallback.
        yield return Path.Combine(pd, "Softouch", "EasyWorship.v6.1", "Plugins", "Bibles");
        yield return Path.Combine(pd, "Softouch", "EasyWorship.v7", "Plugins", "Bibles");
        yield return Path.Combine(pd, "Softouch", "EasyWorship", "Plugins", "Bibles");
    }

    public List<EwbBible> Versions { get; } = new();
    public List<string> Problems { get; } = new();

    public EwbBible? this[string abbrev] => Versions.FirstOrDefault(v => v.Abbrev.Equals(abbrev, StringComparison.OrdinalIgnoreCase));

    /// <summary>The version used for chapter/verse limits: KJV if present (it numbers every verse), else the first.</summary>
    public EwbBible? Reference => this["KJV"] ?? Versions.FirstOrDefault();

    public static BibleLibrary LoadDefault(string? extraFolder = null)
    {
        var lib = new BibleLibrary();
        var folders = (extraFolder != null ? new[] { extraFolder } : Array.Empty<string>()).Concat(IgnoreInstalled ? Array.Empty<string>() : CandidateFolders()).Where(Directory.Exists).ToList();
        foreach (var (abbrev, file) in Wanted)
        {
            var path = folders.Select(f => Path.Combine(f, file)).FirstOrDefault(File.Exists);
            if (path == null) { lib.Problems.Add($"{abbrev}: not found in the Bible folder"); continue; }
            try
            {
                var b = EwbBible.Load(path);
                if (b.VerseCount < 20000) { lib.Problems.Add($"{abbrev}: file looks incomplete ({b.VerseCount} verses)"); continue; }
                lib.Versions.Add(b);
            }
            catch (Exception ex) { lib.Problems.Add($"{abbrev}: could not be read ({ex.Message})"); }
        }
        return lib;
    }
}
