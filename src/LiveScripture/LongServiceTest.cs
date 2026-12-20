using System.Diagnostics;
using System.IO;
using System.Windows;
using LiveScripture.Core;

namespace LiveScripture;

/// <summary>Test mode (--snapshot folder --long): a six-hour service put through the real window as fast as it will go, to see
/// whether anything slows down or fills up. Everything except the microphone and the speech model is the real thing.</summary>
public partial class MainWindow
{
    static readonly string[] Talk =
    {
        "We thank God for the privilege of being in his house again today.", "Somebody lift up your hands and give him praise in this place.",
        "There is a difference between knowing about God and walking with God every single day.", "Turn with me to John chapter three verse sixteen.",
        "I remember when I was growing up my mother would wake us up at five in the morning to pray.", "And we did not understand it then, but today I can tell you that it kept us.",
        "Now some of you are going through a season where nothing seems to be working.", "The Bible says in Romans eight twenty eight that all things work together for good.",
        "Trust in the Lord with all your heart and lean not on your own understanding.", "That is not a suggestion, that is an instruction.",
        "Look at somebody next to you and tell them that help is on the way.", "Let us go to First Corinthians thirteen verse four.",
        "And now verse five.", "Love is not what you feel when everything is going well in your house.",
        "When the bills are late and the children are sick, that is when you find out what you believe.", "Open your Bibles to Psalm ninety one verse one.",
        "He that dwells in the secret place of the most high shall abide under the shadow of the almighty.", "I want to say that again because somebody missed it.",
    };

    public async Task LongServiceAsync(string dir)
    {
        Directory.CreateDirectory(dir);
        while (_quotes == null && !StatusText.Text.StartsWith("No Bibles")) await Task.Delay(200);
        _testMode = true; _s.SaveTranscript = false; _s.AutoLive = true;
        var log = new List<string>();
        const int sentences = 6 * 60 * 60 / 5;   // one every five seconds
        var rnd = new Random(7);
        double worst = 0, sum = 0; int n = 0;
        for (int i = 0; i < sentences; i++)
        {
            var text = Talk[i % Talk.Length];
            if (i % 7 == 3) text = $"Please open {Books.All[rnd.Next(66)].Name} chapter {1 + rnd.Next(3)} verse {1 + rnd.Next(10)}.";
            var t = Stopwatch.StartNew();
            for (int d = 1; d <= 4; d++) OnDraft(text[..(text.Length * d / 5)]);   // about one a second
            OnFinal(text);
            await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);   // drawn
            var ms = t.Elapsed.TotalMilliseconds; sum += ms; n++; worst = Math.Max(worst, ms);
            if ((i + 1) % (sentences / 12) == 0)
            {
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                log.Add($"after {(i + 1) * 5 / 3600.0:0.0} h: {sum / n:0.0} ms a sentence (slowest {worst:0}), memory {GC.GetTotalMemory(true) / 1048576.0:0} MB, {_raw.Count} lines kept, {_found.Count} found, {_history.Count} shown");
                worst = sum = n = 0;
                File.WriteAllLines(Path.Combine(dir, "long.txt"), log);
            }
        }
        var s = Stopwatch.StartNew(); Notes_Click(this, new RoutedEventArgs()); UpdateLayout();
        log.Add($"opening the notes: {s.ElapsedMilliseconds} ms, {_notes!.WordCount} words, {_notes.Paragraphs.Count} paragraphs, {_notes.Named.Count} scriptures");
        Save(this, Path.Combine(dir, "long-notes.png"));
        s.Restart(); _notes.SaveWord(Path.Combine(dir, "long.docx")); log.Add($"saving as Word: {s.ElapsedMilliseconds} ms, {new FileInfo(Path.Combine(dir, "long.docx")).Length / 1024} KB");
        log.Add($"text for an AI: {_notes.ToAiText().Length} letters");
        CloseNotes(); NewSermon();
        log.Add($"after a new sermon: {_raw.Count} lines, {_found.Count} found, {_history.Count} shown");
        File.WriteAllLines(Path.Combine(dir, "long.txt"), log);
    }

    /// <summary>What is written down, and when, with a test folder standing in for Documents.</summary>
    void SavingChecks(string dir)
    {
        var log = new List<string>();
        void Is(string what, object got, object want) => log.Add($"{(Equals(got, want) ? "PASS" : "FAIL")}  {what}: {got}" + (Equals(got, want) ? "" : $" (expected {want})"));
        bool auto = _s.AutoLive; _s.AutoLive = false;
        _testFolder = Path.Combine(dir, "Documents");
        NewSermon();
        Is("nothing said, nothing saved", SaveNotesNow() ?? "none", "none");
        OnFinal("Testing, one two three."); Is("a microphone test makes no notes", SaveNotesNow() ?? "none", "none");
        Is("but every line is in the transcript file", File.ReadAllLines(_transcriptFile!).Length, _raw.Count);
        foreach (var t in Talk) OnFinal(t);
        var first = SaveNotesNow()!; Is("a sermon is saved as Word", Path.GetExtension(first), ".docx");
        Is("nothing new, not saved twice", SaveNotesNow() ?? "none", "none");
        OnFinal("One more thing before we close."); Is("said more: same file, brought up to date", SaveNotesNow() == first, true);
        File.SetLastWriteTimeUtc(first, DateTime.UtcNow.AddMinutes(5)); OnFinal("And one more."); var second = SaveNotesNow()!;
        Is("someone edited the file: it is left alone", second != first && File.Exists(first), true);
        using (File.Open(second, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { OnFinal("And the last one."); var third = SaveNotesNow()!; Is("open in Word: saved beside it", third != second, true); }
        var old = _transcriptFile; NotesNew_Click(this, new RoutedEventArgs()); OnFinal("Good evening church.");
        Is("a new sermon starts a new file", _transcriptFile != old && _raw.Count == 1, true);
        CloseNotes(); NewSermon(); _testFolder = null; _s.SaveTranscript = false; _s.AutoLive = auto;
        const uint on = Native.ES_CONTINUOUS | Native.ES_SYSTEM_REQUIRED | Native.ES_DISPLAY_REQUIRED;
        Native.SetThreadExecutionState(on); Is("Windows accepts the stay-awake request", Native.SetThreadExecutionState(Native.ES_CONTINUOUS) == on, true);
        File.WriteAllLines(Path.Combine(dir, "saving-checks.txt"), log);
    }
}
