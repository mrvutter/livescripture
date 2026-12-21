using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace LiveScripture;

/// <summary>
/// The loading window shown while the app gets the voice model ready, so Start listening is instant once the main
/// window opens. It sits on the operator's main screen (never the projector) and follows the light or dark setting.
/// </summary>
public sealed class SplashWindow : Window
{
    readonly TextBlock _status;
    readonly Border _bar;

    public SplashWindow()
    {
        Title = "Live Scripture";
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        ShowActivated = true;
        Width = 440; Height = 236;
        // The operator's main screen: the projector is a second screen.
        var area = SystemParameters.WorkArea;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + (area.Height - Height) / 2;
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/app.ico")); } catch { }   // no icon is only cosmetic

        var card = new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Margin = new Thickness(14), Padding = new Thickness(28, 26, 28, 24) };
        card.SetResourceReference(Border.BackgroundProperty, "B.Card");
        card.SetResourceReference(Border.BorderBrushProperty, "B.Line");
        card.Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 4, Opacity = 0.35, Color = Colors.Black };

        var stack = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        var icon = new Image { Width = 44, Height = 44, Margin = new Thickness(0, 0, 14, 0) };
        icon.Source = Sharpest();
        head.Children.Add(icon);
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var title = new TextBlock { Text = "Live Scripture", FontSize = 22, FontWeight = FontWeights.SemiBold };
        title.SetResourceReference(TextBlock.ForegroundProperty, "B.Text");
        var version = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version;
        var sub = new TextBlock { Text = version == null ? "" : $"Version {version.Major}.{version.Minor}.{version.Build}", FontSize = 12, Margin = new Thickness(0, 2, 0, 0) };
        sub.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
        names.Children.Add(title); names.Children.Add(sub);
        head.Children.Add(names);
        stack.Children.Add(head);

        _status = new TextBlock { Text = "Starting…", FontSize = 13, Margin = new Thickness(0, 30, 0, 10), TextWrapping = TextWrapping.Wrap };
        _status.SetResourceReference(TextBlock.ForegroundProperty, "B.Soft");
        stack.Children.Add(_status);

        // A thin bar with a short piece sliding along it: the engine gives no percentage, so the bar shows it is working, not how far.
        var track = new Grid { Height = 4, ClipToBounds = true };
        var trackBg = new Border { CornerRadius = new CornerRadius(2) };
        trackBg.SetResourceReference(Border.BackgroundProperty, "B.Field");
        _bar = new Border { Width = 110, CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = new TranslateTransform(-110, 0) };
        _bar.SetResourceReference(Border.BackgroundProperty, "B.Accent");
        track.Children.Add(trackBg); track.Children.Add(_bar);
        stack.Children.Add(track);

        var hint = new TextBlock { Text = "So Start listening works the moment you press it.", FontSize = 11.5, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "B.Muted");
        stack.Children.Add(hint);

        card.Child = stack;
        Content = card;
        TextElement.SetFontFamily(card, (FontFamily)Application.Current.FindResource("F.Text"));
        Loaded += (_, _) => Slide(track);
    }

    void Slide(FrameworkElement track)
    {
        double w = track.ActualWidth > 0 ? track.ActualWidth : 340;
        var anim = new System.Windows.Media.Animation.DoubleAnimation(-110, w, TimeSpan.FromSeconds(1.4))
        {
            RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
            EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut },
        };
        ((TranslateTransform)_bar.RenderTransform).BeginAnimation(TranslateTransform.XProperty, anim);
    }

    /// <summary>The largest picture in the app's icon file, so the logo stays sharp at this size.</summary>
    static BitmapSource? Sharpest()
    {
        try
        {
            var dec = BitmapDecoder.Create(new Uri("pack://application:,,,/app.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            return dec.Frames.OrderByDescending(f => f.PixelWidth).First();
        }
        catch { return null; }   // no logo is only cosmetic
    }

    public void Say(string text) => _status.Text = text;
}
