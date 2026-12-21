using System.IO;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace LiveScripture;

public partial class MainWindow
{
    /// <summary>Test: switches to Light and back the way the operator would, with pictures of each part of the window.</summary>
    async Task ThemeChecksAsync(string dir)
    {
        var log = new System.Text.StringBuilder();
        void Is(string what, string got, string want) => log.AppendLine($"{(got == want ? "PASS" : "FAIL")}  {what}: {got}" + (got == want ? "" : $"   (wanted {want})"));
        string saved = File.Exists(Settings.FilePath) ? File.ReadAllText(Settings.FilePath) : "";

        Click(AppearancePanel.Children.OfType<ToggleButton>().First(b => (string)b.Tag == "Light"));
        await Task.Delay(250);
        Is("Light: the window turns light at once", $"{AppTheme.IsLight} {((SolidColorBrush)Background).Color}", "True #FFF7F7F8");
        Is("Light: parts painted by code follow too", (((SolidColorBrush)LiveRef.Foreground).Color == ((SolidColorBrush)Ui.B("Muted")).Color).ToString(), "True");
        Is("Light: the projector preview stays dark", ((SolidColorBrush)Ui.B("Slide")).Color.ToString(), "#FF0E0E0E");
        Color C(string k) => ((SolidColorBrush)Ui.B(k)).Color;
        static double Lum(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255;
        Is("Light: the main button stays readable under the mouse", (Math.Abs(Lum(C("LightHover")) - Lum(C("OnLight"))) > 0.5).ToString(), "True");
        Is("Light: focus ring, slider knob and scroll handle stand out from the page", new[] { "Focus", "Thumb", "Scroll" }.All(k => Math.Abs(Lum(C(k)) - Lum(C("Card"))) > 0.12).ToString(), "True");
        Is("Light: only the chosen button is on", string.Join(",", AppearancePanel.Children.OfType<ToggleButton>().Where(b => b.IsChecked == true).Select(b => b.Tag)), "Light");
        Save(this, Path.Combine(dir, "light-main.png"));
        SearchBox.Text = "love your enemies"; await FindAsync(); await Task.Delay(200);
        Save(this, Path.Combine(dir, "light-find.png"));
        SearchBox.Text = "";
        SettingsLayer.Visibility = Visibility.Visible; await Task.Delay(200);
        Save(this, Path.Combine(dir, "light-settings.png"));
        SettingsLayer.Visibility = Visibility.Collapsed;
        FocusBox(BookBox); TypeKeys("ps"); await Task.Delay(150);
        Save(this, Path.Combine(dir, "light-typing.png"));
        VerseList.Focus();
        OnFinal("Turn to Psalm twenty three verse one."); await Task.Delay(200);
        Save(this, Path.Combine(dir, "light-live.png"));
        ClearScreen();

        Click(AppearancePanel.Children.OfType<ToggleButton>().First(b => (string)b.Tag == "System"));
        Is("Match Windows follows the Windows setting", AppTheme.IsLight.ToString(), AppTheme.WindowsIsLight().ToString());
        Click(AppearancePanel.Children.OfType<ToggleButton>().First(b => (string)b.Tag == "Dark"));
        Is("Dark again: exactly the old colours", $"{((SolidColorBrush)Ui.B("Window")).Color} {((SolidColorBrush)Ui.B("Text")).Color}", "#FF141414 #FFEDEDED");
        Is("test mode never saved the choice to the settings file", ((File.Exists(Settings.FilePath) ? File.ReadAllText(Settings.FilePath) : "") == saved).ToString(), "True");
        File.WriteAllText(Path.Combine(dir, "theme-checks.txt"), log.ToString());

        static void Click(ButtonBase b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
    }
}
