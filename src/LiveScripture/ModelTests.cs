using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using LiveScripture.Core;
using LiveScripture.Speech;

namespace LiveScripture;

/// <summary>Test modes for the speech model, with no microphone and no real download:
///  --snapshot dir --speech clip.wav [--model name]   loads the model the app would pick, reads the clip, writes speech.txt
///  --snapshot dir --get-model url size sha256        runs "Get the most accurate listening file" against a test server,
///                                                    saving into the test folder only, and writes get-model.txt and pictures
///  --snapshot dir --splash [second-model-file]       pictures of the loading screen, and checks that the voice model is loaded
///                                                    once and shared, so Start listening finds it ready (no microphone opened)</summary>
public partial class MainWindow
{
    public static void SpeechTest(string dir, string wav, string? only)
    {
        Directory.CreateDirectory(dir);
        var log = new List<string> { $"strong graphics card: {Graphics.IsStrong}" };
        var models = SpeechModel.FindOnThisPc();
        log.Add("offered: " + string.Join(" ; ", models.Select(m => $"{m.Label} [{Path.GetFileName(m.Path)}]")));
        var model = only == null ? models.FirstOrDefault() : models.FirstOrDefault(m => Path.GetFileName(m.Path).Contains(only, StringComparison.OrdinalIgnoreCase));
        if (model == null) { log.Add("no model"); File.WriteAllLines(Path.Combine(dir, "speech.txt"), log); return; }
        var t = Stopwatch.StartNew();
        using var engine = SpeechEngine.Load(model.Path);
        log.Add($"loaded {Path.GetFileName(model.Path)} on '{engine.Backend}' in {t.Elapsed.TotalSeconds:F1}s");
        File.WriteAllLines(Path.Combine(dir, "speech.txt"), log);   // written before reading, so a crash still leaves a trace
        var pcm = ReadWav16kMono(wav);
        for (int i = 0; i < 2; i++)
        {
            t.Restart();
            var text = engine.Transcribe(pcm, pcm.Length);
            log.Add($"read {pcm.Length / 16000.0:F1}s of speech in {t.Elapsed.TotalSeconds:F2}s: {text}");
        }
        File.WriteAllLines(Path.Combine(dir, "speech.txt"), log);
    }

    /// <summary>--snapshot dir --hear folder: every recording in the folder goes through the same path as a microphone
    /// (noise, phrases, model), and hear.txt lists what was heard in each. No microphone is opened.</summary>
    public static void HearTest(string dir, string folder, string? only)
    {
        Directory.CreateDirectory(dir);
        var model = SpeechModel.FindOnThisPc().First(m => only == null || Path.GetFileName(m.Path).Contains(only, StringComparison.OrdinalIgnoreCase));
        using var engine = SpeechEngine.Load(model.Path);
        var log = new List<string> { $"# {Path.GetFileName(model.Path)} on {engine.Backend}" };
        foreach (var wav in Directory.GetFiles(folder, "*.wav").OrderBy(f => f))
        {
            var heard = new List<string>(); var t = Stopwatch.StartNew(); int phrases = 0;
            using (var live = new LiveTranscriber(engine))
            {
                live.Final += x => { lock (heard) heard.Add(x); };
                live.Timing += (_, _) => Interlocked.Increment(ref phrases);
                live.Problem += x => { lock (heard) heard.Add("[problem: " + x + "]"); };
                live.Hear(ReadWav16kMono(wav));
                while (live.FinalsWaiting > 0) Thread.Sleep(50);
            }
            log.Add($"{Path.GetFileNameWithoutExtension(wav)}\t{phrases}\t{t.Elapsed.TotalSeconds:F0}\t{string.Join(" | ", heard)}");
            File.WriteAllLines(Path.Combine(dir, "hear.txt"), log);
        }
    }

    /// <summary>A recording played at its real speed through the real listening and finding, noting each verse that would go
    /// up and when. It has to run at real speed: the early looks at a sentence go by the clock.</summary>
    public static void ReadTest(string dir, string folder, string? only)
    {
        Directory.CreateDirectory(dir);
        var model = SpeechModel.FindOnThisPc().First(m => only == null || Path.GetFileName(m.Path).Contains(only, StringComparison.OrdinalIgnoreCase));
        var lib = BibleLibrary.LoadDefault();
        using var engine = SpeechEngine.Load(model.Path);
        var log = new List<string> { $"# {Path.GetFileName(model.Path)} on {engine.Backend}" };
        foreach (var wav in Directory.GetFiles(folder, "*.wav").OrderBy(f => f))
        {
            var finder = new ScriptureFinder(lib, null); var versions = new VersionListener();
            var t = Stopwatch.StartNew(); var shown = new List<string>();
            void Note(List<Detection> ds) { foreach (var d in ds.Where(d => d.GoesLive)) shown.Add($"{t.Elapsed.TotalSeconds:F1}s {d.Ref.Display}"); }
            void Heard(string? v) { if (v != null) shown.Add($"{t.Elapsed.TotalSeconds:F1}s VERSION {v}"); }
            log.Add("== " + Path.GetFileNameWithoutExtension(wav));
            using (var live = new LiveTranscriber(engine))
            {
                live.Draft += x => { lock (finder) { if (x.Length == 0) { finder.SentenceOver(); versions.SentenceOver(); } else { Heard(versions.OnDraft(x)); Note(finder.OnDraft(x)); } } };
                live.Final += x => { lock (finder) { log.Add($"   {t.Elapsed.TotalSeconds:F1}s heard: {x}"); Heard(versions.OnFinal(x)); Note(finder.OnFinal(x)); } };
                var sound = ReadWav16kMono(wav);
                for (int i = 0; i < sound.Length; i += 1600)
                {
                    live.Hear(sound[i..Math.Min(sound.Length, i + 1600)], last: i + 1600 >= sound.Length);
                    var due = TimeSpan.FromSeconds((i + 1600) / 16000.0) - t.Elapsed;
                    if (due > TimeSpan.Zero) Thread.Sleep(due);
                }
                while (live.FinalsWaiting > 0) Thread.Sleep(50);
                Thread.Sleep(1500);
            }
            log.Add("   up: " + string.Join(" | ", shown));
            File.WriteAllLines(Path.Combine(dir, "read.txt"), log);
        }
    }

    static float[] ReadWav16kMono(string p)
    {
        var b = File.ReadAllBytes(p);
        for (int i = 12; i + 8 <= b.Length;)
        {
            var id = System.Text.Encoding.ASCII.GetString(b, i, 4); int len = BitConverter.ToInt32(b, i + 4);
            if (id == "data") { var f = new float[len / 2]; for (int k = 0; k < f.Length; k++) f[k] = BitConverter.ToInt16(b, i + 8 + k * 2) / 32768f; return f; }
            i += 8 + len;
        }
        throw new InvalidDataException("No sound in " + p);
    }

    public async Task GetModelTestAsync(string dir, string url, long size, string sha)
    {
        while (_quotes == null && !StatusText.Text.StartsWith("No Bibles")) await Task.Delay(200);
        _testMode = true;
        Directory.CreateDirectory(dir);
        var log = new List<string> { $"strong graphics card: {Graphics.IsStrong}", "before: " + string.Join(" ; ", ModelBox.Items.Cast<object>()) };
        // The real offer, as an operator sees it before pressing the button.
        foreach (var it in ModelBox.Items.Cast<object>().OfType<SpeechModel>().Where(m => m.Path.Contains("qwen3-asr-1.7b", StringComparison.OrdinalIgnoreCase)).ToList()) ModelBox.Items.Remove(it);
        RefreshGetModel();
        SettingsLayer.Visibility = Visibility.Visible; await Task.Delay(300);
        Save(this, Path.Combine(dir, "get-1-offer.png"));
        var file = new ModelFile("Qwen3-ASR-1.7B-test.gguf", url, size, sha);
        var job = GetModelAsync(file, Path.Combine(dir, "models"));
        for (int i = 0; i < 100 && !GetModelStatus.Text.StartsWith("Downloading… 1"); i++) await Task.Delay(50);
        await Task.Delay(400);
        Save(this, Path.Combine(dir, "get-2-downloading.png"));
        log.Add("while downloading: " + GetModelStatus.Text);
        bool ok = await job;
        await Task.Delay(300);
        Save(this, Path.Combine(dir, "get-3-done.png"));
        log.Add($"finished: {ok}; message: {GetModelText.Text}");
        log.Add("after: " + string.Join(" ; ", ModelBox.Items.Cast<object>()) + " | chosen: " + ModelBox.SelectedItem);
        log.Add("files: " + string.Join(", ", Directory.GetFiles(Path.Combine(dir, "models")).Select(Path.GetFileName)));
        File.WriteAllLines(Path.Combine(dir, "get-model.txt"), log);
    }

    /// <summary>Stands in for GitHub: answers the version question and serves the setup, or is unreachable.</summary>
    sealed class FakeGitHub : System.Net.Http.HttpMessageHandler
    {
        public string Tag = "v1.3.4"; public byte[] Setup = Array.Empty<byte>(); public bool Offline, Damaged, Slow, None; public int Asked;
        protected override async Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage q, CancellationToken ct)
        {
            Interlocked.Increment(ref Asked);
            if (Offline) throw new System.Net.Http.HttpRequestException("no internet (test)");
            if (q.RequestUri!.ToString() == UpdateCheck.Latest)
            {
                if (None) return new(System.Net.HttpStatusCode.NotFound);
                var print = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Setup)).ToLowerInvariant();
                object Asset(string n) => new { name = n, size = Setup.Length, digest = "sha256:" + print, browser_download_url = $"{UpdateCheck.Releases}/download/{Tag}/{n}" };
                return new(System.Net.HttpStatusCode.OK) { Content = new System.Net.Http.StringContent(System.Text.Json.JsonSerializer.Serialize(new { tag_name = Tag, assets = new[] { Asset("LiveScripture-Setup.exe"), Asset("LiveScripture-Update.exe") } })) };
            }
            if (Slow) await Task.Delay(1500, ct);
            var body = (byte[])Setup.Clone(); if (Damaged) body[5] ^= 1;
            return new(System.Net.HttpStatusCode.OK) { Content = new System.Net.Http.ByteArrayContent(body) };
        }
    }

    /// <summary>--snapshot dir --updates: the whole update path against a stand-in for GitHub. Nothing is installed.</summary>
    public async Task UpdateTestAsync(string dir)
    {
        while (_quotes == null && !StatusText.Text.StartsWith("No Bibles")) await Task.Delay(200);
        _testMode = true;
        Directory.CreateDirectory(dir);
        var log = new List<string>(); int fails = 0;
        void Is(string what, bool ok) { if (!ok) fails++; log.Add($"{(ok ? "PASS" : "FAIL")}  {what}   [{UpdateText.Text}]"); }
        var hub = new FakeGitHub { Setup = new byte[3_000_000] }; new Random(5).NextBytes(hub.Setup);
        _updateHandler = hub; _updateFolder = Path.Combine(dir, "updates");
        var next = new Version(Mine.Major, Mine.Minor, Mine.Build + 1);
        if (Directory.Exists(_updateFolder)) Directory.Delete(_updateFolder, true);

        Is("no question is sent by itself in a test", hub.Asked == 0);
        var now = DateTime.UtcNow;
        _s.LookForUpdates = true; _s.LastUpdateCheck = null; Is("never asked: due", UpdateIsDue(now));
        _s.LastUpdateCheck = now.AddHours(-23); Is("asked 23 hours ago: not due", !UpdateIsDue(now));
        _s.LastUpdateCheck = now.AddHours(-25); Is("asked 25 hours ago: due", UpdateIsDue(now));
        _s.LastUpdateCheck = now.AddDays(30); Is("computer clock was wrong: due", UpdateIsDue(now));
        _s.LastUpdateCheck = null; _listening = true; Is("while listening: waits", !UpdateIsDue(now)); _listening = false;
        _s.LookForUpdates = false; Is("switched off: never", !UpdateIsDue(now)); _s.LookForUpdates = true;

        var before = UpdateText.Text;
        hub.Offline = true;
        await LookForUpdateAsync(asked: false); Is("offline by itself: says nothing", UpdateText.Text == before && UpdateButton.Visibility != Visibility.Visible && _s.LastUpdateCheck == null);
        await LookForUpdateAsync(asked: true); Is("offline after Check now: says so", UpdateText.Text.Contains("no internet"));
        hub.Offline = false; hub.None = true;
        await LookForUpdateAsync(asked: true); Is("nothing published yet: newest", UpdateText.Text.Contains("newest"));
        hub.None = false;
        foreach (var t in new[] { "v" + MyName, "v1.0.0", "nonsense" }) { hub.Tag = t; await LookForUpdateAsync(asked: true); Is($"published {t}: newest", UpdateText.Text.Contains("newest") && _newer == null); }
        SettingsLayer.Visibility = Visibility.Visible; SettingsScroll.ScrollToEnd(); await Task.Delay(300);
        Save(this, Path.Combine(dir, "update-1-newest.png"));
        SettingsLayer.Visibility = Visibility.Collapsed;

        hub.Tag = $"v{Mine.Major}.{Mine.Minor}.{Mine.Build}.{Mine.Revision + 1:00}"; await LookForUpdateAsync(asked: true); Is("a small step up counts as newer, and reads the same", UpdateText.Text.Contains(hub.Tag[1..] + " is out"));
        hub.Tag = "v" + next;
        await LookForUpdateAsync(asked: false); Is("newer one: button appears, no window opens", UpdateButton.Visibility == Visibility.Visible && !SettingsOpen);
        Is("the small update is chosen", _newer!.Setup!.Url.EndsWith("LiveScripture-Update.exe"));
        await Task.Delay(300); Save(this, Path.Combine(dir, "update-2-top-bar.png"));
        double w0 = Width; Width = MinWidth; await Task.Delay(400); Save(this, Path.Combine(dir, "update-3-narrow.png")); Width = w0;
        Update_Click(this, new RoutedEventArgs()); await Task.Delay(500);
        Save(this, Path.Combine(dir, "update-4-offer.png"));

        hub.Slow = true;
        var job = GetUpdateAsync(_newer.Setup); await Task.Delay(500);
        Save(this, Path.Combine(dir, "update-5-downloading.png"));
        _getUpdate!.Cancel(); await job; Is("stopped", _updateFile == null && UpdateText.Text.StartsWith("Stopped"));
        hub.Slow = false; hub.Damaged = true;
        await GetUpdateAsync(_newer.Setup); Is("damaged on the way: refused", _updateFile == null && UpdateText.Text.Contains("intact"));
        hub.Damaged = false;
        await GetUpdateAsync(_newer.Setup); Is("downloaded", _updateFile != null && File.Exists(_updateFile) && UpdateText.Text.Contains("ready"));
        await Task.Delay(300); Save(this, Path.Combine(dir, "update-6-ready.png"));

        _listening = true; Is("install while listening: refused", !await InstallUpdateAsync(_newer.Setup, _updateFile!) && App.RunAfterExit == null); _listening = false;
        _onScreen = true; Is("install with a verse up: refused", !await InstallUpdateAsync(_newer.Setup, _updateFile!) && App.RunAfterExit == null); _onScreen = false;
        var file = _updateFile!;
        var bytes = File.ReadAllBytes(file); bytes[9] ^= 1; File.WriteAllBytes(file, bytes);
        Is("changed on the disk: refused and removed", !await InstallUpdateAsync(_newer.Setup, file) && App.RunAfterExit == null && !File.Exists(file));
        await GetUpdateAsync(_newer.Setup);
        Is("installs when all is well", await InstallUpdateAsync(_newer.Setup, _updateFile!) && App.RunAfterExit == _updateFile);
        App.RunAfterExit = null;
        File.WriteAllText(Path.Combine(_updateFolder, $"Live Scripture {MyName} Update.exe"), "old");
        ForgetOldSetups();
        Is("used setups are cleared away, the new one stays", Directory.GetFiles(_updateFolder).Length == 1);

        _updateHandler = null; _newer = null;   // and once for real
        await LookForUpdateAsync(asked: true); Is("the real GitHub page answers", UpdateText.Text.Contains("newest") || _newer != null);
        log.Add(fails == 0 ? "ALL PASSED" : $"{fails} FAILED");
        File.WriteAllLines(Path.Combine(dir, "updates.txt"), log);
    }

    public async Task SplashTestAsync(string dir, string? secondModel)
    {
        _testMode = true;
        Directory.CreateDirectory(dir);
        var log = new List<string>();
        int fails = 0;
        void Is(string what, bool ok, string detail = "") { if (!ok) fails++; log.Add($"{(ok ? "PASS" : "FAIL")}  {what}{(detail.Length > 0 ? "  (" + detail + ")" : "")}"); }

        // Pictures, dark and light, with the bar caught part-way along.
        foreach (var look in new[] { AppTheme.Dark, AppTheme.Light })
        {
            AppTheme.Apply(look);
            var sp = new SplashWindow { Left = -32000, Top = -32000, ShowInTaskbar = false, ShowActivated = false };
            sp.Show();
            sp.Say("Loading the voice model…");
            await Task.Delay(500);
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(sp.ActualWidth * 2), (int)(sp.ActualHeight * 2), 192, 192, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render((Visual)sp.Content);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (var fs = File.Create(Path.Combine(dir, $"splash-{look.ToLowerInvariant()}.png"))) enc.Save(fs);
            sp.Close();
        }
        AppTheme.Apply(AppTheme.Dark);

        if (ModelBox.SelectedItem is not SpeechModel model) { Is("a voice model is offered", false, "none found"); File.WriteAllLines(Path.Combine(dir, "splash-checks.txt"), log); return; }
        var t = Stopwatch.StartNew();
        var first = PrepareVoice()!;
        Is("the loading screen starts the load without waiting on the screen", !first.IsCompleted, $"{t.ElapsedMilliseconds} ms to return");
        var again = EngineFor(model.Path);
        Is("asking again while it loads shares the same load", ReferenceEquals(first, again));
        var engine = await (Task<SpeechEngine>)first;
        log.Add($"INFO  loading the voice model ({Path.GetFileName(model.Path)}) took {t.Elapsed.TotalSeconds:F1} s on '{engine.Backend}'");

        t.Restart();
        var atClick = EngineFor(model.Path);
        Is("Start listening then finds it ready at once", atClick.IsCompletedSuccessfully && t.ElapsedMilliseconds < 50, $"{t.ElapsedMilliseconds} ms");
        Is("and it is the same loaded model, not a second copy", ReferenceEquals(await atClick, engine) && engine.IsOpen);
        var text = await Task.Run(() => engine.Transcribe(new float[16000], 16000));
        Is("the loaded model can be used", text != null);

        // A file that is not there fails, and the next request with the real file loads it again.
        var bad = EngineFor(Path.Combine(dir, "no-such-model.gguf"));
        try { await bad; Is("a missing file is refused", false); } catch (Exception ex) { Is("a missing file is refused", true, ex.Message); }
        var back = EngineFor(model.Path);
        Is("after a failure the real file loads again", !back.IsCompleted);
        try { await back; Is("…and is ready", back.IsCompletedSuccessfully); } catch (Exception ex) { Is("…and is ready", false, ex.Message); }

        if (secondModel != null && File.Exists(secondModel))
        {
            var a = await EngineFor(model.Path);
            var b = await EngineFor(secondModel);
            Is("choosing another model loads it", !ReferenceEquals(a, b));
            Is("and the one before is closed", !a.IsOpen && b.IsOpen);
        }
        File.WriteAllLines(Path.Combine(dir, "splash-checks.txt"), log.Append($"{(fails == 0 ? "ALL PASS" : fails + " FAILED")}"));
    }
}
