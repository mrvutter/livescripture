using System.Collections.Concurrent;
using System.Diagnostics;
using LiveScripture.Core;
using NAudio.Wave;

namespace LiveScripture.Speech;

/// <summary>
/// Listens to a microphone and produces text as the pastor speaks.
///
/// The accurate model (Qwen3-ASR) works on whole phrases, not word by word, so this:
///  1. notices when somebody speaks (see VoiceGate) and cuts the sound into phrases at natural pauses (or every ~12 seconds if there is no pause),
///  2. about once a second re-reads the phrase still being spoken and shows it as a grey "draft",
///  3. when the phrase ends, reads it once more and makes it final (black).
/// All speech work happens on one background thread; if the PC falls behind, drafts are skipped, never finals.
/// </summary>
public sealed class LiveTranscriber : IDisposable
{
    const int Rate = 16000;
    const int FrameMs = 30, FrameLen = Rate * FrameMs / 1000;
    const int PreRollFrames = 16;          // 0.48 s kept from before speech is noticed
    const int LeastVoiceFrames = 7;        // 0.21 s: anything shorter is a knock or a cough, not a word
    const int EndSilenceFrames = 22;       // 0.66 s of quiet ends a phrase
    const int MaxPhraseFrames = 400;       // 12 s: cut at the quietest moment of the last 3 s
    static readonly TimeSpan DraftEvery = TimeSpan.FromMilliseconds(900);

    readonly SpeechEngine _engine;
    volatile WaveInEvent? _mic;
    readonly Thread _worker;
    readonly BlockingCollection<Job> _jobs = new();
    volatile Job? _pendingDraft;
    readonly AutoResetEvent _draftSignal = new(false);
    volatile bool _closing, _disposed;   // closing: no microphone may be opened any more; disposed: the speech thread may end

    // capture state: the microphone's thread fills it, and switching microphones empties it, so both take this lock
    readonly object _capture = new();
    readonly object _switching = new();   // one opening or closing at a time
    readonly VoiceGate _gate = new();
    readonly List<float> _frameBuf = new();
    readonly Queue<float[]> _preRoll = new();
    readonly List<float[]> _phrase = new();
    readonly List<float> _phraseEnergy = new();
    bool _inSpeech;
    int _silentFrames;
    int _voiceFrames;
    DateTime _lastDraft = DateTime.MinValue;
    long _phraseId;

    /// <summary>Text of the phrase still being spoken (may change).</summary>
    public event Action<string>? Draft;
    /// <summary>A finished phrase.</summary>
    public event Action<string>? Final;
    /// <summary>Input level 0..1 for the meter, about 30 times a second.</summary>
    public event Action<float>? Level;
    /// <summary>Something went wrong (shown to the operator; listening continues where possible).</summary>
    public event Action<string>? Problem;
    /// <summary>How long the last final phrase took to read, and how long the phrase was.</summary>
    public event Action<TimeSpan, TimeSpan>? Timing;

    public int FinalsWaiting => _jobs.Count;

    long _lastSound = Environment.TickCount64;
    /// <summary>How long since the microphone last delivered anything (silence counts as something). A microphone that was
    /// unplugged, or lost while the computer slept, simply goes quiet like this, often with no error.</summary>
    public TimeSpan SinceSound => TimeSpan.FromMilliseconds(Environment.TickCount64 - Volatile.Read(ref _lastSound));

    sealed record Job(long PhraseId, float[] Audio, bool IsFinal);

    public LiveTranscriber(SpeechEngine engine)
    {
        _engine = engine;
        _worker = new Thread(Work) { IsBackground = true, Name = "speech", Priority = ThreadPriority.AboveNormal };
        _worker.Start();
    }

    /// <summary>Listens to this microphone. The one before it, if any, is closed first; what was being said is kept.</summary>
    public void Start(Mic mic)
    {
        lock (_switching) Open(mic);
    }

    void Open(Mic mic)
    {
        Close();
        if (_closing) throw new ObjectDisposedException(nameof(LiveTranscriber));
        int index = MicList.IndexOf(mic);   // looked up now: places in the list move when something is plugged in or pulled out
        if (index < 0) throw new InvalidOperationException("it is no longer plugged in");
        var m = new WaveInEvent { DeviceNumber = index, WaveFormat = new WaveFormat(Rate, 16, 1), BufferMilliseconds = 60, NumberOfBuffers = 4 };
        m.DataAvailable += OnAudio;
        m.RecordingStopped += (_, e) => { if (e.Exception != null && ReferenceEquals(m, _mic)) Problem?.Invoke("Microphone stopped: " + e.Exception.Message); };
        lock (_capture) { _mic = m; _gate.Reset(); }
        try { m.StartRecording(); }
        catch { lock (_capture) _mic = null; m.Dispose(); throw; }
        Volatile.Write(ref _lastSound, Environment.TickCount64);
    }

    public void Stop() { lock (_switching) Close(); }

    void Close()
    {
        var m = _mic;
        if (m == null) return;
        lock (_capture)   // from here on, sound still arriving from the old microphone is ignored
        {
            _mic = null;
            if (_inSpeech) EndPhrase(_phrase.Count);
            _inSpeech = false;
            _frameBuf.Clear(); _preRoll.Clear();
        }
        try { m.StopRecording(); } catch { }   // already gone when it was pulled out
        try { m.Dispose(); } catch { }
    }

    void OnAudio(object? sender, WaveInEventArgs e)
    {
        lock (_capture)
        {
            if (!ReferenceEquals(sender, _mic)) return;   // the last sound of a microphone just switched away from
            Volatile.Write(ref _lastSound, Environment.TickCount64);
            for (int i = 0; i + 1 < e.BytesRecorded; i += 2)
            {
                _frameBuf.Add(BitConverter.ToInt16(e.Buffer, i) / 32768f);
                if (_frameBuf.Count == FrameLen) { OnFrame(_frameBuf.ToArray()); _frameBuf.Clear(); }
            }
        }
    }

    /// <summary>For tests: hears a recording (16 kHz) as if it came from the microphone, then ends the last phrase.</summary>
    internal void Hear(float[] pcm, bool last = true)
    {
        lock (_capture)
        {
            for (int i = 0; i + FrameLen <= pcm.Length; i += FrameLen) OnFrame(pcm.AsSpan(i, FrameLen).ToArray());
            if (last && _inSpeech) EndPhrase(_phrase.Count);
        }
    }

    void OnFrame(float[] f)
    {
        double sum = 0; foreach (var s in f) sum += s * s;
        float rms = (float)Math.Sqrt(sum / f.Length);
        Level?.Invoke(Math.Min(1f, rms * 8));

        var (starts, loud, loudness) = _gate.Next(f);

        if (!_inSpeech)
        {
            _preRoll.Enqueue(f);
            if (_preRoll.Count > PreRollFrames) _preRoll.Dequeue();
            if (starts)
            {
                _inSpeech = true; _silentFrames = 0; _voiceFrames = 3; _phraseId++;
                _phrase.Clear(); _phraseEnergy.Clear();
                foreach (var p in _preRoll) { _phrase.Add(p); _phraseEnergy.Add(0); }
                _preRoll.Clear();
            }
            return;
        }

        _phrase.Add(f); _phraseEnergy.Add(loudness);
        if (loud) _voiceFrames++;
        _silentFrames = loud ? 0 : _silentFrames + 1;

        if (_silentFrames >= EndSilenceFrames) { EndPhrase(_phrase.Count); return; }
        if (_phrase.Count >= MaxPhraseFrames)
        {
            // No pause for 12 s: cut at the quietest frame of the last 3 s so we don't split a word.
            int from = _phrase.Count - 100, cut = from;
            for (int i = from; i < _phrase.Count; i++) if (_phraseEnergy[i] < _phraseEnergy[cut]) cut = i;
            EndPhrase(cut + 1);
            return;
        }
        if (DateTime.UtcNow - _lastDraft > DraftEvery && _phrase.Count > 25)
        {
            _lastDraft = DateTime.UtcNow;
            _pendingDraft = new Job(_phraseId, Flatten(_phrase, _phrase.Count), false);
            _draftSignal.Set();
        }
    }

    void EndPhrase(int frames)
    {
        var audio = Flatten(_phrase, frames);
        var rest = _phrase.Skip(frames).ToList();
        var restE = _phraseEnergy.Skip(frames).ToList();
        _pendingDraft = null;
        if (frames > 15 && _voiceFrames >= LeastVoiceFrames) _jobs.Add(new Job(_phraseId, audio, true));
        _draftSignal.Set();
        if (rest.Count > 0)
        {
            // carry on straight into the next phrase
            _phraseId++;
            _phrase.Clear(); _phrase.AddRange(rest);
            _phraseEnergy.Clear(); _phraseEnergy.AddRange(restE);
            _silentFrames = 0; _voiceFrames = LeastVoiceFrames;   // still the same voice
        }
        else { _inSpeech = false; _phrase.Clear(); _phraseEnergy.Clear(); }
    }

    static float[] Flatten(List<float[]> frames, int count)
    {
        var a = new float[count * FrameLen];
        for (int i = 0; i < count; i++) Array.Copy(frames[i], 0, a, i * FrameLen, FrameLen);
        Lift(a);
        return a;
    }

    /// <summary>Brings a whisper or a far voice up to a normal speaking level. Loud speech is left as it is.</summary>
    static void Lift(float[] a)
    {
        float peak = 0; foreach (var x in a) peak = Math.Max(peak, Math.Abs(x));
        if (peak is < 0.0005f or > 0.3f) return;
        float gain = Math.Min(100f, 0.5f / peak);
        for (int i = 0; i < a.Length; i++) a[i] *= gain;
    }

    void Work()
    {
        long lastFinalPhrase = 0;
        while (!_disposed || _jobs.Count > 0)   // on shutdown, finish phrases already heard, skip drafts
        {
            Job? job = null;
            if (!_jobs.TryTake(out job))
            {
                var d = _pendingDraft;
                if (d != null && !_disposed && d.PhraseId > lastFinalPhrase) { _pendingDraft = null; job = d; }
            }
            if (job == null) { _draftSignal.WaitOne(200); continue; }   // signalled for both drafts and finals
            try
            {
                var sw = Stopwatch.StartNew();
                var text = _engine.Transcribe(job.Audio, job.Audio.Length);
                if (job.IsFinal)
                {
                    lastFinalPhrase = Math.Max(lastFinalPhrase, job.PhraseId);
                    Timing?.Invoke(sw.Elapsed, TimeSpan.FromSeconds(job.Audio.Length / (double)Rate));
                    if (text.Length > 0) Final?.Invoke(text);
                    Draft?.Invoke("");
                }
                else if (job.PhraseId > lastFinalPhrase) Draft?.Invoke(text);
            }
            catch (Exception ex) { Problem?.Invoke(ex.Message); }
        }
    }

    /// <summary>Stops the microphone and waits for the speech thread to finish, so the engine is never freed
    /// while it is still reading a phrase.</summary>
    public void Dispose()
    {
        _closing = true;
        Stop();
        _disposed = true;
        _draftSignal.Set();
        if (Thread.CurrentThread != _worker) _worker.Join(TimeSpan.FromSeconds(30));
    }
}
