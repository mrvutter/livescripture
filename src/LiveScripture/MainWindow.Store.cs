using System.IO;
using System.Windows;
using System.Windows.Media;
using LiveScripture.Core;

namespace LiveScripture;

/// <summary>Test mode (--snapshot folder --store): the pictures for the Microsoft Store listing, at 1920x1080.
/// Only the public-domain King James Version is shown, and the projector background is our own picture in that folder.</summary>
public partial class MainWindow
{
    public async Task StorePicturesAsync(string dir)
    {
        while (_quotes == null && !StatusText.Text.StartsWith("No Bibles")) await Task.Delay(200);
        _testMode = true;
        _s.SaveTranscript = false;
        Directory.CreateDirectory(dir);
        if (_lib?["KJV"] is not { } kjv) { File.WriteAllText(Path.Combine(dir, "store-error.txt"), "The KJV Bible is needed for the Store pictures."); return; }
        var bg = Path.Combine(dir, "store-bg.jpg");
        _s.Style = _s.Style.Clone();
        _s.Style.BackgroundImage = File.Exists(bg) ? bg : null;
        _s.Style.BgZoom = 1; _s.Style.BgFocusX = 0.5; _s.Style.BgFocusY = 0.5;
        SetVersion("KJV");
        Width = 1600; Height = 900;
        foreach (var line in new[]
        {
            "Good morning church. Today we are talking about the love of God.",
            "Turn with me to John chapter three verse sixteen.",
            "For God so loved the world that he gave his only begotten Son.",
            "And Paul reminds us in Romans eight twenty eight that all things work together for good.",
            "Now drop down to verse thirty one. If God be for us, who can be against us?",
            "Trust in the Lord with all thine heart and lean not unto thine own understanding.",
        }) OnFinal(line);
        OnDraft("and the psalmist says in Psalm twenty three");
        FoundList.SelectedIndex = 0;
        await Task.Delay(400);
        Save(this, Path.Combine(dir, "1-operator.png"), 1.2);
        Notes_Click(this, new RoutedEventArgs()); await Task.Delay(400);
        Save(this, Path.Combine(dir, "3-sermon-notes.png"), 1.2);
        CloseNotes();
        void Slide(string file, ScriptureRef r, bool lower)
        {
            var v = new SlideView();
            var p = Passage(r, kjv);
            v.Show(_s.Style, lower, $"{p.Shown.Display} (KJV)", p.Verses);
            v.Measure(new Size(v.Width, v.Height)); v.Arrange(new Rect(0, 0, v.Width, v.Height)); v.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)v.Width, (int)v.Height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(dir, file)); enc.Save(fs);
        }
        Slide("2-projector-john-3-16.png", new ScriptureRef(43, 3, 16, 16), false);
        Slide("5-projector-psalm-23.png", new ScriptureRef(19, 23, 1, 3), false);
        var r0 = new ScriptureRef(43, 3, 16, 16);
        var sw = new StyleWindow(this, _s, new Size(1920, 1080), () => (RefText(r0, "KJV"), Passage(r0, kjv).Verses), () => { })
        { WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000, ShowInTaskbar = false, ShowActivated = false, SaveOnClose = false };
        sw.Show();
        await Task.Delay(500);
        Save(sw, Path.Combine(dir, "4-screen-look.png"), 1.5);
        sw.Close();
        File.WriteAllText(Path.Combine(dir, "store.txt"), $"Version shown: {_s.Version}; on screen: {_onAirVersion}; found: {string.Join(", ", _found.Select(f => f.Title))}");
    }

    /// <summary>Test mode (--snapshot folder --looks): the same verses drawn with different number and shadow settings, in KJV.</summary>
    public async Task LooksPicturesAsync(string dir)
    {
        while (_quotes == null && !StatusText.Text.StartsWith("No Bibles")) await Task.Delay(200);
        _testMode = true;
        Directory.CreateDirectory(dir);
        if (_lib?["KJV"] is not { } kjv) return;
        var bg = Path.Combine(dir, "store-bg.jpg");
        var log = new System.Text.StringBuilder();
        void Slide(string file, ScriptureRef r, bool lower, SlideStyle st)
        {
            var v = new SlideView();
            var p = Passage(r, kjv);
            v.Show(st, lower, $"{p.Shown.Display} (KJV)", p.Verses);
            v.Measure(new Size(v.Width, v.Height)); v.Arrange(new Rect(0, 0, v.Width, v.Height)); v.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)v.Width, (int)v.Height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(dir, file)); enc.Save(fs);
            log.AppendLine($"{file}: too long={v.TooLong}");
        }
        var std = new SlideStyle();   // the standard look, as a new install has it
        log.AppendLine($"standard background: {std.BackgroundImage} exists={File.Exists(std.BackgroundImage)}");
        Slide("a-standard-romans-8-31.png", new ScriptureRef(45, 8, 31, 31), false, std);
        Slide("b-standard-psalm-23-1-4.png", new ScriptureRef(19, 23, 1, 4), false, std);
        Slide("c-lower-third.png", new ScriptureRef(45, 8, 28, 29), true, std);
        var inline = std.Clone(); inline.NumberRaised = false; inline.RefPosition = "Above"; inline.Align = "Left";
        Slide("d-on-the-line-left.png", new ScriptureRef(19, 23, 1, 2), false, inline);
        var custom = std.Clone(); custom.NumberFontFamily = "Georgia"; custom.NumberBold = false; custom.NumberSize = 110; custom.NumberColor = "#8FD3FF";
        custom.ShadowDepth = 18; custom.ShadowAngle = 225; custom.ShadowBlur = 4; custom.ShadowOpacity = 1;
        Slide("e-own-number-and-hard-shadow.png", new ScriptureRef(43, 11, 35, 35), false, custom);
        var longP = std.Clone();
        Slide("f-long-passage.png", new ScriptureRef(19, 119, 1, 12), false, longP);
        var sw = new StyleWindow(this, _s, new Size(1920, 1080), () => ("Romans 8:31 (KJV)", Passage(new ScriptureRef(45, 8, 31, 31), kjv).Verses), () => { })
        { WindowStartupLocation = WindowStartupLocation.Manual, Left = -32000, Top = -32000, ShowInTaskbar = false, ShowActivated = false, SaveOnClose = false, Height = 2400 };
        sw.Show();
        await Task.Delay(500);
        sw.ScrollFormTo(950); await Task.Delay(300);
        Save(sw, Path.Combine(dir, "g-screen-look-form.png"));
        sw.ScrollFormTo(1500); await Task.Delay(300);
        Save(sw, Path.Combine(dir, "h-screen-look-form.png"));
        sw.Close();
        File.WriteAllText(Path.Combine(dir, "looks.txt"), log.ToString());
    }
}
