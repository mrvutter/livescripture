using System.Diagnostics;
using System.IO;
using LiveScripture.Core;
using LiveScripture.Speech;

namespace LiveScripture;

/// <summary>Test mode: LiveScripture.exe --snapshot folder --mics
/// Plugs pretend microphones in and out of the real window and checks which one it uses. No real microphone is opened,
/// unless --open "text" is added: then inputs with that text in their name (silent virtual ones) are really switched between.
/// Also reads this computer's real list, to check it can and how long that takes. Writes mics.txt.</summary>
public partial class MainWindow
{
    public async Task MicTestAsync(string folder, string? reallyOpen)
    {
        _testMode = true;
        Directory.CreateDirectory(folder);
        var log = new List<string>(); int bad = 0;
        void Is(string what, object? got, object? want) { bool ok = Equals(got?.ToString(), want?.ToString()); if (!ok) bad++; log.Add($"{(ok ? "PASS" : "FAIL")}  {what}: {got ?? "none"}{(ok ? "" : $"  wanted {want ?? "none"}")}"); }

        Mic laptop = new("id-laptop", "Laptop"), jack = new("id-jack", "Headset"), card = new("id-card", "Sound card"), cardOther = new("id-card-2", "Sound card");
        var opened = new List<string>(); var broken = new HashSet<string>();
        Task gate = Task.CompletedTask;
        _micOpener = async m => { opened.Add(m.Name); await gate; if (broken.Contains(m.Id)) { opened.RemoveAt(opened.Count - 1); throw new InvalidOperationException("busy"); } };
        void See(params Mic[] now) => MicsSeen(new MicList(now, "id-laptop"));
        string Listed() => string.Join(",", MicBox.Items.Cast<object>());
        void Fresh(bool listening) { _wantedMic = null; _openMic = null; _badMics.Clear(); _listening = false; See(laptop); See(laptop); MicBox.SelectedItem = MicBox.Items[0]; _wantedMic = null; opened.Clear(); broken.Clear(); if (listening) { _listening = true; See(laptop); opened.Clear(); } }

        // Not listening
        Fresh(false);
        See(jack, laptop); Is("a new one shows up in the list", Listed(), "Headset,Laptop");
        Is("and does not take over by itself", MicBox.SelectedItem, "Laptop");
        See(laptop); Is("a removed one leaves the list", Listed(), "Laptop");
        See(); Is("none at all says so", Listed(), NoMic);
        See(laptop); Is("the first one back is picked", MicBox.SelectedItem, "Laptop");
        Is("nothing was opened while not listening", opened.Count, 0);

        // Listening: switch by hand, pull it out, plug it back in
        Fresh(true);
        See(jack, laptop); Is("listening goes on undisturbed when one is plugged in", opened.Count, 0);
        MicBox.SelectedItem = jack; Is("choosing it switches at once", string.Join(",", opened), "Headset");
        Is("the choice is remembered by identity", _s.MicId, "id-jack");
        See(laptop); Is("pulled out: back to the normal one", $"{MicBox.SelectedItem} {string.Join(",", opened)}", "Laptop Headset,Laptop");
        Is("and the operator is told", StatusText.Text, "Headset was unplugged. Using Laptop now.");
        Is("the choice is still remembered", _s.MicId, "id-jack");
        See(card, laptop); Is("a different one does not take over", MicBox.SelectedItem, "Laptop");
        See(card, jack, laptop); Is("the chosen one returns: used again", $"{MicBox.SelectedItem} {opened[^1]}", "Headset Headset");
        int n = opened.Count; for (int i = 0; i < 50; i++) See(card, jack, laptop); Is("looking again and again opens nothing", opened.Count - n, 0);
        See(jack, laptop, card); Is("a new order of the same ones opens nothing", opened.Count - n, 0);

        // Another USB socket gives the same card a new identity
        Fresh(true); See(card, laptop); MicBox.SelectedItem = card; See(laptop); See(laptop, cardOther);
        Is("the same card in another socket is recognised", _openMic?.Id, "id-card-2");
        Fresh(true); _wantedMic = new Mic("id-old", "Sound card"); See(card, cardOther, laptop);
        Is("two cards with one name are not guessed between", _openMic, "Laptop");

        // Everything pulled out while listening
        Fresh(true); See(); Is("none left while listening", _openMic, null); Is("still listening", _listening, true);
        See(laptop); Is("carries on when one is back", _openMic, "Laptop");

        // One that will not open
        Fresh(true); broken.Add(jack.Id); See(jack, laptop); MicBox.SelectedItem = jack; Is("a busy one is not open", _openMic, null);
        See(jack, laptop); Is("falls back to one that works", _openMic, "Laptop");
        n = opened.Count; for (int i = 0; i < 20; i++) See(jack, laptop); Is("and is not interrupted to retry the busy one", opened.Count - n, 0);
        broken.Clear(); See(laptop); See(jack, laptop); Is("plugged in again, it is tried again", _openMic, "Headset");
        Fresh(true); broken.Add(laptop.Id); _openMic = null; See(laptop); _retryAt = Environment.TickCount64 + 9999; See(laptop); Is("the only one fails: waits", _openMic, null);
        broken.Clear(); _retryAt = 0; See(laptop); Is("then tries again", _openMic, "Laptop");

        // Windows takes its time to open one
        Fresh(true); See(jack, card, laptop); var slow = new TaskCompletionSource(); gate = slow.Task;
        MicBox.SelectedItem = jack; for (int i = 0; i < 10; i++) See(jack, card, laptop); Is("a slow one is opened once, not again and again", string.Join(",", opened), "Headset");
        MicBox.SelectedItem = card; gate = Task.CompletedTask; slow.SetResult(); await Task.Delay(50); See(jack, card, laptop);
        Is("another choice made meanwhile wins", _openMic, "Sound card");
        slow = new TaskCompletionSource(); gate = slow.Task; MicBox.SelectedItem = jack; StopListening(); slow.SetResult(); await Task.Delay(50); gate = Task.CompletedTask;
        Is("Stop pressed meanwhile: nothing stays open", $"{_openMic} {_openingMic}", " False");

        // This computer's own list
        var sw = Stopwatch.StartNew(); MicList real = await Task.Run(MicList.Read); double first = sw.Elapsed.TotalMilliseconds;
        for (int i = 0; i < 200; i++) await Task.Run(MicList.Read);
        log.Add($"INFO  real list: {real.Mics.Count} microphone(s), first look {first:F1} ms, 200 more {sw.Elapsed.TotalMilliseconds - first:F0} ms");
        foreach (var m in real.Mics) log.Add($"INFO    {m.Name}  own identity: {!m.Id.StartsWith(m.Name + "#")}  normal: {m.Id == real.NormalId}  found again at {MicList.IndexOf(m)}");
        var silent = reallyOpen == null ? [] : real.Mics.Where(m => m.Name.Contains(reallyOpen)).ToList();
        if (silent.Count > 1)
        {
            var live = new LiveTranscriber(null!);   // silence only, so the speech model is never asked for
            int problems = 0; double slowest = 0; live.Problem += _ => problems++;
            for (int i = 0; i < 40; i++)
            {
                sw.Restart(); var next = silent[i % silent.Count]; await Task.Run(() => live.Start(next)); slowest = Math.Max(slowest, sw.Elapsed.TotalMilliseconds);
                await Task.Delay(i % 4 == 0 ? 5 : 150);
            }
            await Task.Delay(1000);
            Is("sound arrives after 40 real switches", live.SinceSound < TimeSpan.FromSeconds(0.5), true);
            string gone = "opened"; try { live.Start(new Mic("id-gone", "Gone")); } catch (InvalidOperationException) { gone = "refused"; }
            Is("one that is not plugged in", gone, "refused");
            Is("problems reported while switching", problems, 0);
            sw.Restart(); live.Dispose(); log.Add($"INFO  slowest switch {slowest:F0} ms, closing {sw.ElapsedMilliseconds} ms");
        }
        log.Add(bad == 0 ? "ALL PASSED" : $"{bad} FAILED");
        File.WriteAllLines(Path.Combine(folder, "mics.txt"), log);
        _listening = false; _openMic = null;
        Environment.ExitCode = bad == 0 ? 0 : 1;
    }
}
