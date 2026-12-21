using System.Diagnostics;
using System.IO;
using System.Windows;
using LiveScripture.Core;
using LiveScripture.Speech;

namespace LiveScripture;

/// <summary>Test modes for the speech model, with no microphone and no real download:
///  --snapshot dir --speech clip.wav [--model name]   loads the model the app would pick, reads the clip, writes speech.txt
///  --snapshot dir --get-model url size sha256        runs "Get the most accurate listening file" against a test server,
///                                                    saving into the test folder only, and writes get-model.txt and pictures</summary>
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
}
