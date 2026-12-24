using System.Windows;
using System.Windows.Controls;
using LiveScripture.Core;
using LiveScripture.Speech;

namespace LiveScripture;

/// <summary>Microphones and sound cards that come and go while the app is open.</summary>
public partial class MainWindow
{
    static readonly TimeSpan MicLook = TimeSpan.FromSeconds(1.5);
    const string NoMic = "(no microphone found)";

    Mic? _wantedMic;               // the one the operator chose; used again whenever it is plugged in
    Mic? _openMic;                 // the one being listened to; null when none is open
    readonly HashSet<string> _badMics = new();   // would not open: left alone until plugged in again or chosen by hand, so a working one is never interrupted
    long _retryAt;                 // when every one of them failed: the next time to try them all again
    bool _fixingMic;               // true while the code (not the operator) is changing the list
    bool _openingMic;              // Windows is opening one right now
    Func<Mic, Task>? _micOpener;       // tests only: stands in for opening a real microphone

    void SetUpMics()
    {
        var seen = MicList.Read();
        if (_s.MicId != null) _wantedMic = new Mic(_s.MicId, _s.MicName ?? "");
        else if (_s.MicIndex > 0 && _s.MicIndex < seen.Mics.Count) _wantedMic = seen.Mics[_s.MicIndex];   // settings from before 1.3.4
        ShowMics(seen.Mics, MicChoice.Pick(seen.Mics, _wantedMic, null, seen.NormalId));
        Loaded += (_, _) => WatchMics();
    }

    /// <summary>Looks at the list every moment for as long as the window is open. Looking happens off the window's own thread,
    /// and the next look only starts when the last one is done.</summary>
    async void WatchMics()
    {
        string? lastProblem = null;
        while (!_closed && !_testMode)
        {
            try
            {
                await Task.Delay(MicLook);
                var seen = await Task.Run(MicList.Read);
                if (_closed || _testMode) return;
                MicsSeen(seen);
                lastProblem = null;
            }
            catch (Exception ex) { if (ex.Message != lastProblem) App.Log(ex); lastProblem = ex.Message; }   // logged once, not every look
        }
    }

    void MicsSeen(MicList seen)
    {
        var before = MicBox.Items.OfType<Mic>().ToList();
        var shown = MicBox.SelectedItem as Mic;
        var usable = seen.Mics;
        _badMics.IntersectWith(seen.Mics.Select(m => m.Id));   // pulled out: worth trying again when it returns
        bool allBad = seen.Mics.Count > 0 && _badMics.Count == seen.Mics.Count;
        if (allBad && Environment.TickCount64 >= _retryAt) { _badMics.Clear(); allBad = false; }
        if (!allBad) usable = usable.Where(m => !_badMics.Contains(m.Id)).ToList();

        var pick = MicChoice.Pick(usable, _wantedMic, shown, seen.NormalId);
        bool changed = !before.SequenceEqual(seen.Mics);
        if (changed || pick != shown) ShowMics(seen.Mics, pick);
        if (changed) SayWhatChanged(before, seen.Mics, shown, pick);

        if (!_listening || _openingMic || allBad) return;
        if (pick == null) { _openMic = null; LevelBar.Value = 0; StatusText.Text = "No microphone is plugged in. Listening carries on by itself when one is."; return; }
        if (pick != _openMic) { _ = OpenMic(pick); return; }
        if (_live != null && _live.SinceSound >= TimeSpan.FromSeconds(5))   // still listed but silent, for example after the computer slept
        {
            LevelBar.Value = 0;
            StatusText.Text = "No sound is arriving from the microphone. Check its cable; listening carries on by itself when it is back.";
            _ = OpenMic(pick);
        }
    }

    void SayWhatChanged(List<Mic> before, IReadOnlyList<Mic> now, Mic? was, Mic? pick)
    {
        if (was != null && MicChoice.Find(now, was) == null)
            StatusText.Text = pick == null ? $"{was} was unplugged." : $"{was} was unplugged. Using {pick} now.";
        else if (pick != was && pick != null)
            StatusText.Text = was == null ? $"Microphone found: {pick}." : $"{pick} is plugged in again. Using it now.";
        else if (now.FirstOrDefault(m => !before.Contains(m)) is { } added)
            StatusText.Text = $"New microphone: {added}. Choose it at the top to use it.";
    }

    void ShowMics(IReadOnlyList<Mic> mics, Mic? pick)
    {
        _fixingMic = true;
        try
        {
            MicBox.Items.Clear();
            foreach (var m in mics) MicBox.Items.Add(m);
            if (mics.Count == 0) MicBox.Items.Add(NoMic);
            MicBox.SelectedItem = pick ?? MicBox.Items[0];
        }
        finally { _fixingMic = false; }
    }

    void Mic_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready || _fixingMic || MicBox.SelectedItem is not Mic mic) return;
        _wantedMic = mic; _badMics.Clear();
        _s.MicId = mic.Id; _s.MicName = mic.Name; _s.Save();
        if (_listening) _ = OpenMic(mic);
    }

    /// <summary>Listens to this microphone instead of whichever was open. False when Windows would not open it. Waking a sound
    /// device can take Windows many seconds, so it happens off the window's own thread, one at a time; anything that changed
    /// meanwhile (another choice, another cable) is put right by the next look.</summary>
    async Task<bool> OpenMic(Mic mic, bool starting = false)
    {
        if (_openingMic) return false;
        _openingMic = true;
        var live = _live;
        try
        {
            if (_micOpener != null) await _micOpener(mic);
            else if (live != null) await Task.Run(() => live.Start(mic));
            if (_closed) return false;
            if (!_listening && !starting) { if (live != null) await Task.Run(live.Stop); return false; }   // Stop was pressed meanwhile
            _openMic = mic;
            return true;
        }
        catch (Exception ex)
        {
            App.Log(ex);
            _openMic = null; _badMics.Add(mic.Id); _retryAt = Environment.TickCount64 + 15_000;
            LevelBar.Value = 0;
            if (_listening || starting) StatusText.Text = $"{mic} could not start: {ex.Message}";
            return false;
        }
        finally { _openingMic = false; }
    }
}
