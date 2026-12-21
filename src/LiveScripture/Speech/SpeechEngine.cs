using System.IO;
using System.Runtime.InteropServices;
using static LiveScripture.Speech.TranscribeNative;

namespace LiveScripture.Speech;

/// <summary>A speech model file found on this computer.</summary>
public sealed record SpeechModel(string Path, string Label, int Rank)
{
    public override string ToString() => Label;

    public static List<SpeechModel> FindOnThisPc(string? extraFile = null)
    {
        var list = new List<SpeechModel>();
        if (extraFile != null && File.Exists(extraFile)) list.Add(Describe(extraFile, chosen: true)!);
        // Models that came with the setup first, then any already on this computer.
        var folders = new[]
        {
            System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Environment.ProcessPath) ?? "", "Models"),
            Core.ModelDownload.Folder,   // a model fetched with "Get the most accurate listening file"
            System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".cache", "huggingface", "hub"),
        };
        foreach (var f in folders.Where(Directory.Exists).SelectMany(d => Directory.EnumerateFiles(d, "*.gguf", SearchOption.AllDirectories)))
        {
            if (!f.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase)) continue;   // never a half-downloaded ".part" file
            var n = System.IO.Path.GetFileName(f).ToLowerInvariant();
            if (list.Any(m => System.IO.Path.GetFileName(m.Path).Equals(n, StringComparison.OrdinalIgnoreCase))) continue;
            if (Describe(f, chosen: false) is { } m1) list.Add(m1);
        }
        return list.OrderBy(m => m.Rank).ToList();
    }

    /// <summary>What a model is good at, in plain words. A file the operator picked is always accepted and comes first.</summary>
    /// <summary>True when the most accurate model is already on this computer.</summary>
    public static bool HasMostAccurate(IEnumerable<object> found) =>
        found.OfType<SpeechModel>().Any(m => System.IO.Path.GetFileName(m.Path).Contains("qwen3-asr-1.7b", StringComparison.OrdinalIgnoreCase));

    public static SpeechModel? Describe(string f, bool chosen)
    {
        // Without a separate graphics card the big model cannot keep up with speech, so the light one leads.
        bool strong = Graphics.IsStrong;
        var n = System.IO.Path.GetFileName(f).ToLowerInvariant();
        var (label, rank) =
            n.Contains("qwen3-asr-1.7b") ? (strong ? "Most accurate" : "Most accurate (slow on this computer)", strong ? 1 : 4)
            : n.Contains("qwen3-asr-0.6b") ? ("Accurate and lighter", 2)
            : n.Contains("parakeet") ? ("Fastest", strong ? 3 : 1)
            : n.Contains("whisper") || n.Contains("canary") || n.Contains("cohere") ? ("Another model", 5)
            : ("Your own model file", 9);
        if (chosen) return new(f, label, 0);
        return rank == 9 ? null : new(f, label, rank);
    }
}

/// <summary>
/// One loaded speech model. Not thread-safe: the LiveTranscriber calls it from a single worker thread.
/// </summary>
public sealed class SpeechEngine : IDisposable
{
    IntPtr _session;
    string? _language = "en";
    IntPtr _langPtr, _promptPtr;
    bool _useParams;

    public string Backend { get; private set; } = "";
    public bool IsOpen => _session != IntPtr.Zero;
    public string Arch { get; private set; } = "";
    public bool UsesContextHint { get; private set; }

    // Tells the model what it is about to hear, so book names come out spelled right. Book names only, never
    // chapter-and-verse examples: in a quiet moment the model can "hear" its own hint, and a reference in the hint
    // then became a card the pastor never said (seen in a real test: John 3:16, Romans 8:28, 1 Corinthians 13:4,
    // Philippians 4:13).
    const string ContextHint =
        "A church sermon. The preacher reads and quotes the Bible, naming books such as Deuteronomy, Ecclesiastes, " +
        "Habakkuk, Philippians, Thessalonians, Corinthians and Leviticus.";

    static readonly string[] HintWords = Core.SpokenText.Words(ContextHint);

    /// <summary>True when the text is the hint coming back (five or more of its words in a row), not real speech.</summary>
    public static bool IsHintEcho(string text)
    {
        var w = Core.SpokenText.Words(text);
        for (int i = 0; i + 5 <= w.Length; i++)
            for (int j = 0; j + 5 <= HintWords.Length; j++)
            {
                int k = 0;
                while (k < 5 && w[i + k] == HintWords[j + k]) k++;
                if (k == 5) return true;
            }
        // The old hint's wording too, in case a model still repeats it from an earlier run.
        var t = text.ToLowerInvariant();
        return t.Contains("the preacher quotes the bible") || t.Contains("names references such as");
    }

    static bool _backendsReady;

    public static SpeechEngine Load(string modelPath)
    {
        EnsureLoaded();
        int st;
        if (!_backendsReady)   // once per run of the app, as the engine requires
        {
            Graphics.KeepEngineOffWeakGraphics();
            st = transcribe_init_backends(EngineDir);
            if (st != OK) throw new InvalidOperationException("Speech engine could not start its graphics/CPU backends: " + Str(transcribe_status_string(st)));
            _backendsReady = true;
        }
        st = transcribe_open(modelPath, IntPtr.Zero, IntPtr.Zero, out var session);
        if (st != OK) throw new InvalidOperationException("Speech model could not be loaded: " + Str(transcribe_status_string(st)));
        var e = new SpeechEngine { _session = session };
        var model = transcribe_get_model(session);
        e.Backend = Str(transcribe_model_backend(model));
        e.Arch = Str(transcribe_model_arch_string(model));
        // Only fill in run settings if our copy of the struct matches the library exactly.
        e._useParams = (ulong)transcribe_abi_struct_size(ABI_RUN_PARAMS) == (ulong)Marshal.SizeOf<RunParams>();
        e.UsesContextHint = e._useParams && transcribe_model_supports(model, FEATURE_CONTEXT_PROMPT);
        e._langPtr = Marshal.StringToCoTaskMemUTF8("en");
        e._promptPtr = Marshal.StringToCoTaskMemUTF8(ContextHint);
        // The first reading on a graphics card takes 10–25 seconds while the card prepares itself; every one after is fast.
        // Do that first reading now, during "Getting ready…", so the pastor's first sentence is not the slow one.
        if (!e.Backend.Contains("cpu", StringComparison.OrdinalIgnoreCase))
        {
            var rnd = new Random(1);
            var warm = new float[16000 * 3];
            for (int i = 0; i < warm.Length; i++) warm[i] = (float)(Math.Sin(i * 0.05) * 0.05 + (rnd.NextDouble() - 0.5) * 0.01);
            try { e.Transcribe(warm, warm.Length); } catch { }
        }
        return e;
    }

    /// <summary>Transcribes 16 kHz mono audio. Returns the text (may be empty).</summary>
    public string Transcribe(float[] pcm, int count)
    {
        if (_session == IntPtr.Zero || count < 1600) return "";
        int st;
        if (_useParams)
        {
            var p = new RunParams();
            transcribe_run_params_init(ref p);
            if (_language != null) p.language = _langPtr;
            if (UsesContextHint) p.prompt = _promptPtr;
            st = transcribe_run(_session, pcm, count, ref p);
            if (st == ERR_UNSUPPORTED_LANGUAGE && _language != null)
            {
                _language = null;   // this model picks the language itself
                return Transcribe(pcm, count);
            }
        }
        else st = transcribe_run_default(_session, pcm, count, IntPtr.Zero);
        if (st != OK) throw new InvalidOperationException("Speech engine error: " + Str(transcribe_status_string(st)));
        var text = Str(transcribe_full_text(_session)).Trim();
        return UsesContextHint && IsHintEcho(text) ? "" : text;
    }

    public void Dispose()
    {
        if (_session != IntPtr.Zero) { transcribe_session_free(_session); _session = IntPtr.Zero; }
        if (_langPtr != IntPtr.Zero) { Marshal.FreeCoTaskMem(_langPtr); _langPtr = IntPtr.Zero; }
        if (_promptPtr != IntPtr.Zero) { Marshal.FreeCoTaskMem(_promptPtr); _promptPtr = IntPtr.Zero; }
    }
}
