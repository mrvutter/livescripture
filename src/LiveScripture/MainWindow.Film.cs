using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using LiveScripture.Core;

namespace LiveScripture;

/// <summary>Test mode (--snapshot folder --film): the stills for the how-to film, at 3840x2160 so the camera can zoom in, one per moment of a
/// sermon. Only the public-domain King James Version is used and shown; the projector is never touched.</summary>
public partial class MainWindow
{
    public async Task FilmPicturesAsync(string dir)
    {
        while ((_quotes == null || _keys == null) && !StatusText.Text.StartsWith("No Bibles")) await Task.Delay(200);
        _testMode = true;
        _s.SaveTranscript = false;
        _s.AutoLive = true;
        Directory.CreateDirectory(dir);
        if (_lib?["KJV"] is not { } kjv) { File.WriteAllText(Path.Combine(dir, "film-error.txt"), "The KJV Bible is needed for the film."); return; }
        _s.Style = new SlideStyle();   // the look a new install has
        SetVersion("KJV");
        // A new install has the KJV only: show just that one.
        foreach (var b in VersionPanel.Children.OfType<FrameworkElement>()) b.Visibility = (b.Tag as string) == "KJV" ? Visibility.Visible : Visibility.Collapsed;
        Width = 1616; Height = 939;   // the inside of the window is then 1600x900, a 16:9 picture
        var log = new System.Text.StringBuilder();
        async Task Still(string name)
        {
            await Task.Delay(400);
            Save(this, Path.Combine(dir, name), 2.4);
            log.AppendLine($"{name}: found [{string.Join(", ", _found.Select(f => f.Title))}]  preview {_sel?.Display}  on screen {(_onScreen ? _onAir?.Display : "nothing")}");
        }
        void Listening()
        {
            ListenText.Text = "Stop listening";
            ListenMark.CornerRadius = new CornerRadius(1.5);
            ListenButton.Style = (Style)FindResource("Quiet");
            LevelBar.Value = 0.55;
            StatusText.Text = "Listening on the graphics card";
        }

        await Still("f0-ready.png");
        Listening();
        OnFinal("Good morning church. Today we are talking about the love of God.");
        await Still("f1-listening.png");
        OnFinal("Turn with me to John chapter three verse sixteen.");
        await Still("f2-john-3-16.png");
        OnFinal("As David said, the Lord is my shepherd, I shall not want.");
        FoundList.SelectedIndex = 0;
        await Still("f3-shepherd-card.png");
        ShowByHand();
        await Still("f4-shepherd-shown.png");
        OnFinal("And when he saw Mary crying, Jesus wept.");
        FoundList.SelectedIndex = 0;
        await Still("f5-jesus-wept.png");
        OnFinal("So hold on, because the joy of the Lord is your strength.");
        FoundList.SelectedIndex = 0;
        await Still("f6-joy-strength.png");

        void Slide(string file, ScriptureRef r)
        {
            var v = new SlideView();
            var p = Passage(r, kjv);
            v.Show(_s.Style, false, $"{p.Shown.Display} (KJV)", p.Verses);
            v.Measure(new Size(v.Width, v.Height)); v.Arrange(new Rect(0, 0, v.Width, v.Height)); v.UpdateLayout();
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)v.Width, (int)v.Height, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(v);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using var fs = File.Create(Path.Combine(dir, file)); enc.Save(fs);
        }
        Slide("s1-john-3-16.png", new ScriptureRef(43, 3, 16, 16));
        Slide("s2-psalm-23-1.png", new ScriptureRef(19, 23, 1, 1));
        Slide("s3-john-11-35.png", new ScriptureRef(43, 11, 35, 35));
        File.WriteAllText(Path.Combine(dir, "film.txt"), log.ToString());
    }
}
