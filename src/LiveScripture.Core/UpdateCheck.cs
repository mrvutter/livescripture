using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;

namespace LiveScripture.Core;

/// <summary>A newer Live Scripture: its version, the page about it, and its setup (null when it can only be fetched from the page).</summary>
public sealed record NewVersion(Version Version, string Page, ModelFile? Setup);

/// <summary>
/// Asks the app's public GitHub page which version is the newest. The request carries nothing but the app's name.
/// A setup is offered for download only when it comes from that same page over a secure connection and GitHub states its
/// fingerprint; the file must match the fingerprint when it arrives and again just before it is started.
/// </summary>
public static class UpdateCheck
{
    const string Repo = "mrvutter/livescripture";
    public const string Latest = "https://api.github.com/repos/" + Repo + "/releases/latest";
    public const string Releases = "https://github.com/" + Repo + "/releases";
    /// <summary>The small setup without the listening file, for computers that have it already; else the whole one.</summary>
    static readonly string[] Setups = { "LiveScripture-Update.exe", "LiveScripture-Setup.exe" };

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiveScripture", "Updates");

    /// <summary>The newer version, or null when this one is the newest. Throws when GitHub cannot be reached.</summary>
    public static async Task<NewVersion?> AskAsync(Version mine, CancellationToken ct, HttpMessageHandler? handler = null)
    {
        using var http = new HttpClient(handler ?? ModelDownload.Ipv4First(), disposeHandler: handler == null) { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 4_000_000 };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("LiveScripture/" + mine.ToString(2));
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        using var res = await http.GetAsync(Latest, ct);
        if (res.StatusCode == HttpStatusCode.NotFound) return null;   // nothing has been published yet
        res.EnsureSuccessStatusCode();
        return Read(await res.Content.ReadAsStringAsync(ct), mine);
    }

    public static NewVersion? Read(string json, Version mine)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!Version.TryParse(Text(root, "tag_name").TrimStart('v', 'V'), out var v) || Whole(v) <= Whole(mine)) return null;
        ModelFile? setup = null;
        if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            foreach (var name in Setups)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    var url = Text(a, "browser_download_url"); var print = Text(a, "digest");
                    if (Text(a, "name") != name || !a.TryGetProperty("size", out var size) || !size.TryGetInt64(out long bytes) || bytes <= 0) continue;
                    if (!url.StartsWith(Releases + "/download/", StringComparison.Ordinal)) continue;
                    if (!print.StartsWith("sha256:") || print.Length != 71) continue;
                    setup = new ModelFile($"Live Scripture {Name(v)} {(name.Contains("Update") ? "Update" : "Setup")}.exe", url, bytes, print[7..].ToLowerInvariant());
                }
                if (setup != null) break;
            }
        return new NewVersion(Whole(v), Releases, setup);
    }

    /// <summary>Is the downloaded setup still exactly the published one?</summary>
    public static async Task<bool> IsIntactAsync(string path, ModelFile file, CancellationToken ct = default)
    {
        if (!File.Exists(path) || new FileInfo(path).Length != file.Size) return false;
        await using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, useAsync: true);
        return Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>All four parts, with nothing left unsaid, so "1.3.6" and "1.3.6.0" are the same and "1.3.6.05" comes after both.</summary>
    public static Version Whole(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));

    /// <summary>As people read it: "1.3.6", and the small steps between as "1.3.6.05".</summary>
    public static string Name(Version v) => $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}" + (v.Revision > 0 ? $".{v.Revision:00}" : "");

    static string Text(JsonElement e, string name) => e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()! : "";
}
