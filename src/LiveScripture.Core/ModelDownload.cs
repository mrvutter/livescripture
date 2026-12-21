using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace LiveScripture.Core;

/// <summary>A speech model file the app can fetch once, with the exact size and fingerprint it must have.</summary>
public sealed record ModelFile(string FileName, string Url, long Size, string Sha256);

/// <summary>Where a download has got to, for the progress bar.</summary>
public readonly record struct DownloadProgress(long Done, long Total, bool Checking);

/// <summary>
/// Fetches a speech model into the user's own Models folder. The app is offline at every other moment; this runs only
/// when the operator presses the button for it, and sends nothing but the request for the file.
///  - The file arrives as "name.part", so the app never offers or loads a half-finished model.
///  - A dropped connection carries on from where it stopped, also after the app is closed and opened again.
///  - The finished file must match its size and fingerprint before it is renamed and used.
/// </summary>
public static class ModelDownload
{
    /// <summary>Qwen3-ASR 1.7B (Apache License 2.0), pinned to one exact published version of the file.</summary>
    public static readonly ModelFile MostAccurate = new(
        "Qwen3-ASR-1.7B-Q8_0.gguf",
        "https://huggingface.co/handy-computer/Qwen3-ASR-1.7B-gguf/resolve/92282af1610a2db19d66f2bef1e260f5deca782d/Qwen3-ASR-1.7B-Q8_0.gguf",
        2_185_030_624,
        "9a0d81792dfea2d5f278b8a63deb3ea6e02139ce42c2301f32ea19c4f77526b7");

    /// <summary>The user's own Models folder (inside the app's private storage in the Store version).</summary>
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "LiveScripture", "Models");

    const int Attempts = 8;
    static readonly TimeSpan Stall = TimeSpan.FromSeconds(60);

    /// <summary>Downloads (or finishes downloading) the file and returns its path once it is complete and checked.</summary>
    public static async Task<string> GetAsync(ModelFile file, string folder, IProgress<DownloadProgress>? progress, CancellationToken ct, HttpMessageHandler? handler = null)
    {
        Directory.CreateDirectory(folder);
        var final = Path.Combine(folder, file.FileName);
        var part = final + ".part";
        if (File.Exists(final) && new FileInfo(final).Length == file.Size) return final;

        long have = File.Exists(part) ? new FileInfo(part).Length : 0;
        if (have > file.Size) { File.Delete(part); have = 0; }
        var free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))!).AvailableFreeSpace;
        if (free < file.Size - have + 200_000_000)
            throw new DownloadProblem($"There is not enough free space on this computer. It needs about {Gb(file.Size - have + 200_000_000)} free; it has {Gb(free)}.");

        using var http = new HttpClient(handler ?? Ipv4First(), disposeHandler: handler == null) { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("LiveScripture/1.3");

        Exception? last = null;
        for (int attempt = 0; attempt < Attempts && have < file.Size; attempt++)
        {
            if (attempt > 0) await Task.Delay(TimeSpan.FromSeconds(Math.Min(30, 2 << attempt)), ct);
            long before = have;
            try { have = await FetchAsync(http, file, part, have, progress, ct); last = null; }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException or DownloadProblem)
            {
                last = ex;
                have = File.Exists(part) ? new FileInfo(part).Length : 0;
                if (ex is DownloadProblem { Final: true }) { try { File.Delete(part); } catch { } break; }
            }
            if (have > before) attempt = -1;   // it moved forward: start counting failed tries again
            if (have >= file.Size) break;
        }
        if (last is DownloadProblem { Final: true } final1) throw final1;
        if (have < file.Size)
            throw new DownloadProblem("The download stopped before it finished. Check the internet connection and press the button again: it will carry on from where it stopped.", last);

        progress?.Report(new DownloadProgress(file.Size, file.Size, true));
        string sum;
        await using (var fs = new FileStream(part, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, useAsync: true))
            sum = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct)).ToLowerInvariant();
        if (sum != file.Sha256)
        {
            File.Delete(part);
            throw new DownloadProblem("The file did not arrive intact. Please press the button again to download it afresh.");
        }
        File.Move(part, final, overwrite: true);
        return final;
    }

    /// <summary>One connection: asks for the rest of the file and appends it. Returns how much of the file is now here.</summary>
    static async Task<long> FetchAsync(HttpClient http, ModelFile file, string part, long have, IProgress<DownloadProgress>? progress, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, file.Url);
        if (have > 0) req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(have, null);
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
        stall.CancelAfter(Stall);
        using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, stall.Token);
        if (res.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable) return have;   // already complete
        if (res.StatusCode == HttpStatusCode.NotFound || res.StatusCode == HttpStatusCode.Forbidden || res.StatusCode == HttpStatusCode.Gone)
            throw new DownloadProblem("The file is no longer at the place the app gets it from. Please look for a newer version of Live Scripture.") { Final = true };
        res.EnsureSuccessStatusCode();
        bool resumed = res.StatusCode == HttpStatusCode.PartialContent && have > 0;
        if (!resumed) have = 0;   // the server sent the whole file: start again from the beginning
        if (res.Content.Headers.ContentLength is long len && have + len != file.Size)
            throw new DownloadProblem("The server offered a different file than expected. Please look for a newer version of Live Scripture.") { Final = true };

        await using var src = await res.Content.ReadAsStreamAsync(stall.Token);
        await using var dst = new FileStream(part, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 1 << 20, useAsync: true);
        var buf = new byte[1 << 20];
        var lastReport = DateTime.MinValue;
        while (true)
        {
            stall.CancelAfter(Stall);   // a connection that sends nothing for a minute is dropped and tried again
            int n = await src.ReadAsync(buf, stall.Token);
            if (n == 0) break;
            if (have + n > file.Size) throw new DownloadProblem("The server sent more than expected.") { Final = true };
            await dst.WriteAsync(buf.AsMemory(0, n), ct);
            have += n;
            if (DateTime.UtcNow - lastReport > TimeSpan.FromMilliseconds(250)) { lastReport = DateTime.UtcNow; progress?.Report(new DownloadProgress(have, file.Size, false)); }
        }
        await dst.FlushAsync(ct);
        progress?.Report(new DownloadProgress(have, file.Size, false));
        return have;
    }

    /// <summary>Tries IPv4 addresses first: on some networks IPv6 has no route and a connection would hang before falling back.</summary>
    static SocketsHttpHandler Ipv4First() => new()
    {
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = TimeSpan.FromSeconds(20),
        ConnectCallback = async (ctx, ct) =>
        {
            var addrs = await Dns.GetHostAddressesAsync(ctx.DnsEndPoint.Host, ct);
            Exception? last = null;
            foreach (var a in addrs.OrderBy(a => a.AddressFamily == AddressFamily.InterNetwork ? 0 : 1))
            {
                var s = new Socket(a.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try { await s.ConnectAsync(a, ctx.DnsEndPoint.Port, ct); return new NetworkStream(s, ownsSocket: true); }
                catch (Exception ex) { s.Dispose(); last = ex; }
            }
            throw last ?? new SocketException((int)SocketError.HostNotFound);
        },
    };

    public static string Gb(long bytes) => bytes >= 1_000_000_000 ? $"{bytes / 1e9:0.0} GB" : $"{bytes / 1e6:0} MB";
}

/// <summary>A download problem with a message the operator can act on.</summary>
public sealed class DownloadProblem : Exception
{
    public DownloadProblem(string message, Exception? inner = null) : base(message, inner) { }
    public bool Final { get; init; }
}
